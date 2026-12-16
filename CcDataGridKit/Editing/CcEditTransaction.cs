using System;
using System.Collections.Generic;
using System.Threading;

namespace CcDataGridKit
{
    /// <summary>Final state of an edit transaction.</summary>
    public enum CcTransactionResult
    {
        Pending,
        Committed,
        RolledBack,
        Cancelled,
    }

    /// <summary>Thrown when a value is rejected by a column validator.</summary>
    public sealed class CcValidationException : Exception
    {
        public CcValidationException(string field, object value, string message)
            : base(message)
        {
            Field = field;
            Value = value;
        }

        public string Field { get; }

        public object Value { get; }
    }

    /// <summary>
    /// A batch of edits recorded as a single undo step. Designed to be easy to use from IronPython:
    /// fields are addressed by name and there are explicit Commit / Rollback methods.
    /// <para>
    /// Value changes are applied immediately on the calling thread. Row additions and removals are queued
    /// and applied on the UI thread when <see cref="Commit"/> is called. Disposing an uncommitted transaction
    /// rolls it back.
    /// </para>
    /// </summary>
    public sealed class CcEditTransaction : IDisposable
    {
        private readonly CcDataEngine _engine;
        private readonly CcChangeSet _set = new CcChangeSet(CcChangeSource.Transaction);
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private int _lastProgressTick;

        internal CcEditTransaction(CcDataEngine engine)
        {
            _engine = engine;
            Progress = double.NaN;
        }

        public CcTransactionResult Result { get; private set; }

        public bool IsCompleted
        {
            get { return Result != CcTransactionResult.Pending; }
        }

        /// <summary>True after the user pressed Cancel on the busy overlay (or <see cref="RequestCancel"/> was called).</summary>
        public bool IsCancellationRequested
        {
            get { return _cts.IsCancellationRequested; }
        }

        public CancellationToken CancellationToken
        {
            get { return _cts.Token; }
        }

        /// <summary>Last reported progress in the range 0..1, or NaN when unknown.</summary>
        public double Progress { get; private set; }

        public string ProgressText { get; private set; }

        /// <summary>Number of recorded operations so far.</summary>
        public int ChangeCount
        {
            get { return _set.Ops.Count; }
        }

        internal CcChangeSet ChangeSet
        {
            get { return _set; }
        }

        public object Get(object row, string field)
        {
            return ResolveAccessor(field).Get(row);
        }

        public void Set(object row, string field, object value)
        {
            EnsurePending();
            if (row == null)
            {
                throw new ArgumentNullException(nameof(row));
            }
            IColumnAccessor accessor = ResolveAccessor(field);
            if (!accessor.CanWrite)
            {
                throw new InvalidOperationException("Field '" + field + "' is read-only.");
            }
            object converted = CcConvert.ChangeType(value, accessor.ValueType);
            Func<object, IColumnAccessor, object, string> validator = _engine.RejectValidator;
            if (validator != null)
            {
                string error = validator(row, accessor, converted);
                if (error != null)
                {
                    throw new CcValidationException(field, value, error);
                }
            }
            object old = accessor.Get(row);
            if (Equals(old, converted))
            {
                return;
            }
            CcDataEngine.WriteValue(row, accessor, converted);
            _set.Ops.Add(CcOp.Set(row, accessor, old, converted));
        }

        /// <summary>Creates a new row with the grid's row factory, queues it for insertion at the end and returns it.</summary>
        public object AddRow()
        {
            EnsurePending();
            object row = _engine.CreateRow();
            AddRow(row);
            return row;
        }

        /// <summary>Queues an existing row object for insertion at the end of the source collection.</summary>
        public void AddRow(object row)
        {
            EnsurePending();
            if (row == null)
            {
                throw new ArgumentNullException(nameof(row));
            }
            _set.Ops.Add(new CcOp { Kind = CcOpKind.InsertRow, Row = row, Index = -1 });
        }

        /// <summary>Queues a row for removal.</summary>
        public void RemoveRow(object row)
        {
            EnsurePending();
            if (row == null)
            {
                throw new ArgumentNullException(nameof(row));
            }
            _set.Ops.Add(new CcOp { Kind = CcOpKind.RemoveRow, Row = row, Index = -1 });
        }

        /// <summary>Reports progress (0..1) to the busy overlay. Calls are throttled.</summary>
        public void ReportProgress(double fraction, string text = null)
        {
            Progress = fraction;
            ProgressText = text;
            int now = Environment.TickCount;
            if (unchecked(now - _lastProgressTick) < 50 && fraction < 1d)
            {
                return;
            }
            _lastProgressTick = now;
            _engine.ReportProgress(this);
        }

        public void RequestCancel()
        {
            _cts.Cancel();
        }

        /// <summary>
        /// Applies queued row operations and records the whole transaction as one undo step.
        /// Returns false when the change was cancelled by the undo-limit handler (the transaction is then rolled back).
        /// </summary>
        public bool Commit()
        {
            EnsurePending();
            bool committed = false;
            try
            {
                _engine.InvokeUi(delegate
                {
                    if (_set.IsEmpty)
                    {
                        Result = CcTransactionResult.Committed;
                        committed = true;
                        return;
                    }
                    int firstDeferred = FirstDeferredRowOp();
                    bool record = true;
                    if (_engine.Undo.ExceedsLimit(_set.CellCount))
                    {
                        Func<long, bool> limit = _engine.LimitExceeding;
                        if (_engine.Undo.IsEnabled && limit != null && limit(_set.CellCount))
                        {
                            RevertValues();
                            Result = CcTransactionResult.Cancelled;
                            return;
                        }
                        record = false;
                    }
                    if (firstDeferred >= 0)
                    {
                        ApplyDeferredRowOps();
                    }
                    _engine.Commit(_set, record);
                    Result = CcTransactionResult.Committed;
                    committed = true;
                });
            }
            finally
            {
                if (Result == CcTransactionResult.Pending)
                {
                    Result = CcTransactionResult.RolledBack;
                }
                _engine.EndTransaction(this);
            }
            return committed;
        }

        /// <summary>Reverts every value change made by this transaction. Queued row operations are discarded.</summary>
        public void Rollback()
        {
            if (IsCompleted)
            {
                return;
            }
            try
            {
                RevertValues();
                Result = IsCancellationRequested ? CcTransactionResult.Cancelled : CcTransactionResult.RolledBack;
            }
            finally
            {
                _engine.EndTransaction(this);
            }
        }

        public void Dispose()
        {
            if (!IsCompleted)
            {
                Rollback();
            }
            _cts.Dispose();
        }

        private void RevertValues()
        {
            // Only SetValue ops have been applied; ApplyBackward skips row ops with Index -1.
            _engine.ApplyBackward(_set, _set.Ops.Count);
        }

        private int FirstDeferredRowOp()
        {
            for (int i = 0; i < _set.Ops.Count; i++)
            {
                if (_set.Ops[i].Kind != CcOpKind.SetValue)
                {
                    return i;
                }
            }
            return -1;
        }

        private void ApplyDeferredRowOps()
        {
            // Row ops are applied in recorded order. Consecutive removals are batched in descending
            // source order so each removal is O(1) to locate and later indexes stay valid.
            List<CcOp> ops = _set.Ops;
            List<CcOp> rebuilt = new List<CcOp>(ops.Count);
            int i = 0;
            while (i < ops.Count)
            {
                CcOp op = ops[i];
                if (op.Kind == CcOpKind.RemoveRow)
                {
                    List<object> rows = new List<object>();
                    while (i < ops.Count && ops[i].Kind == CcOpKind.RemoveRow)
                    {
                        rows.Add(ops[i].Row);
                        i++;
                    }
                    CcChangeSet removal = _engine.BuildRemoveRows(rows, CcChangeSource.Transaction);
                    _engine.ApplyForward(removal, 0);
                    rebuilt.AddRange(removal.Ops);
                    continue;
                }
                if (op.Kind == CcOpKind.InsertRow)
                {
                    CcChangeSet single = new CcChangeSet(CcChangeSource.Transaction);
                    single.Ops.Add(op);
                    _engine.ApplyForward(single, 0);
                    rebuilt.Add(single.Ops[0]);
                }
                else
                {
                    rebuilt.Add(op);
                }
                i++;
            }
            ops.Clear();
            ops.AddRange(rebuilt);
        }

        private IColumnAccessor ResolveAccessor(string field)
        {
            IColumnAccessor accessor = _engine.GetAccessor(field);
            if (accessor == null)
            {
                throw new ArgumentException("Unknown field '" + field + "'.", nameof(field));
            }
            return accessor;
        }

        private void EnsurePending()
        {
            if (IsCompleted)
            {
                throw new InvalidOperationException("The transaction has already completed (" + Result + ").");
            }
        }
    }
}
