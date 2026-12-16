using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Threading;

namespace CcDataGridKit
{
    /// <summary>Abstraction of the UI thread so the engine can be unit tested without WPF.</summary>
    internal interface ICcUiThread
    {
        bool CheckAccess();

        void Invoke(Action action);

        void BeginInvoke(Action action);
    }

    internal enum CcApplyKind
    {
        Do,
        Undo,
        Redo,
    }

    internal sealed class CcAppliedEventArgs : EventArgs
    {
        public CcAppliedEventArgs(CcChangeSet set, CcApplyKind kind)
        {
            Set = set;
            Kind = kind;
        }

        public CcChangeSet Set { get; }

        public CcApplyKind Kind { get; }
    }

    /// <summary>
    /// Owns the source collection, applies change sets, records undo history, detects external changes
    /// and runs transactions. Contains no WPF dependencies.
    /// </summary>
    internal sealed class CcDataEngine
    {
        [ThreadStatic]
        private static int t_internalWrite;

        private readonly ICcUiThread _ui;
        private readonly object _txLock = new object();
        private readonly PropertyChangedEventHandler _rowChangedHandler;
        private readonly Dictionary<string, IColumnAccessor> _accessors = new Dictionary<string, IColumnAccessor>(StringComparer.Ordinal);
        private Dictionary<object, int> _indexMap;
        private IList _source;
        private CcEditTransaction _activeTransaction;
        private int _externalClearPending;

        public CcDataEngine(ICcUiThread ui)
        {
            _ui = ui;
            _rowChangedHandler = OnRowPropertyChanged;
            Undo = new CcUndoManager();
            _source = new ArrayList();
        }

        /// <summary>Raised on the UI thread after a change set was applied (do, undo or redo).</summary>
        public event EventHandler<CcAppliedEventArgs> Applied;

        /// <summary>Raised on the UI thread when the history was cleared.</summary>
        public event EventHandler<CcUndoClearReason> HistoryCleared;

        /// <summary>Raised on the UI thread when the source collection was changed outside the engine.</summary>
        public event EventHandler<NotifyCollectionChangedEventArgs> ExternalCollectionChanged;

        /// <summary>Raised before a change too large to be recorded is applied. Return true to cancel.</summary>
        public Func<long, bool> LimitExceeding { get; set; }

        /// <summary>Validation hook used by transactions: returns an error message to reject a value.</summary>
        public Func<object, IColumnAccessor, object, string> RejectValidator { get; set; }

        public event EventHandler<CcEditTransaction> TransactionStarted;

        public event EventHandler<CcEditTransaction> TransactionEnded;

        public event EventHandler<CcEditTransaction> TransactionProgress;

        public CcUndoManager Undo { get; }

        public IList Source
        {
            get { return _source; }
        }

        public Type RowType { get; private set; }

        public CcDynamicSchema Schema { get; private set; }

        /// <summary>Optional row factory; defaults to schema.NewRow() or the parameterless constructor of RowType.</summary>
        public Func<object> RowFactory { get; set; }

        public bool IsTransactionActive
        {
            get { return _activeTransaction != null; }
        }

        public CcEditTransaction ActiveTransaction
        {
            get { return _activeTransaction; }
        }

        internal static bool IsInternalWrite
        {
            get { return t_internalWrite > 0; }
        }

        public void SetSource(IList source, CcDynamicSchema schema, Type rowType)
        {
            Detach();
            _source = source ?? new ArrayList();
            Schema = schema;
            RowType = rowType;
            if (Schema == null)
            {
                foreach (object o in _source)
                {
                    CcDynamicRow dr = o as CcDynamicRow;
                    if (dr != null)
                    {
                        Schema = dr.Schema;
                    }
                    break;
                }
            }
            if (RowType == null)
            {
                RowType = Schema != null ? typeof(CcDynamicRow) : InferRowType(_source);
            }
            _accessors.Clear();
            _indexMap = null;
            Attach();
            Undo.Clear(true);
            RaiseHistoryCleared(CcUndoClearReason.SourceChanged);
        }

        public IColumnAccessor GetAccessor(string field)
        {
            if (string.IsNullOrEmpty(field))
            {
                return null;
            }
            IColumnAccessor accessor;
            lock (_accessors)
            {
                if (_accessors.TryGetValue(field, out accessor))
                {
                    return accessor;
                }
                if (Schema != null)
                {
                    accessor = Schema.GetAccessor(field);
                }
                else if (RowType != null)
                {
                    accessor = PocoAccessor.Get(RowType, field);
                }
                if (accessor != null)
                {
                    _accessors[field] = accessor;
                }
            }
            return accessor;
        }

        public object CreateRow()
        {
            if (RowFactory != null)
            {
                return RowFactory();
            }
            if (Schema != null)
            {
                return Schema.NewRow();
            }
            if (RowType != null && RowType.GetConstructor(Type.EmptyTypes) != null)
            {
                return Activator.CreateInstance(RowType);
            }
            throw new InvalidOperationException("Cannot create a new row: set RowFactory or use a row type with a parameterless constructor.");
        }

        public int IndexOfSource(object row)
        {
            Dictionary<object, int> map = _indexMap;
            if (map == null)
            {
                map = new Dictionary<object, int>(_source.Count, CcReferenceComparer.Instance);
                for (int i = 0; i < _source.Count; i++)
                {
                    object r = _source[i];
                    if (r != null && !map.ContainsKey(r))
                    {
                        map.Add(r, i);
                    }
                }
                _indexMap = map;
            }
            int index;
            return row != null && map.TryGetValue(row, out index) ? index : -1;
        }

        /// <summary>Writes a value marking the write as internal so it is not treated as an external change.</summary>
        public static void WriteValue(object row, IColumnAccessor accessor, object value)
        {
            t_internalWrite++;
            try
            {
                accessor.Set(row, value);
            }
            finally
            {
                t_internalWrite--;
            }
        }

        /// <summary>
        /// Applies a new change set (ops not applied yet) and records it.
        /// Returns false when the operation was cancelled through <see cref="LimitExceeding"/>.
        /// </summary>
        public bool Execute(CcChangeSet set)
        {
            if (set == null || set.IsEmpty)
            {
                return true;
            }
            bool record = true;
            if (Undo.ExceedsLimit(set.CellCount))
            {
                if (Undo.IsEnabled && LimitExceeding != null && LimitExceeding(set.CellCount))
                {
                    return false;
                }
                record = false;
            }
            ApplyForward(set, 0);
            Commit(set, record);
            return true;
        }

        public bool UndoStep()
        {
            CcChangeSet set = Undo.PopUndo();
            if (set == null)
            {
                return false;
            }
            ApplyBackward(set, set.Ops.Count);
            RaiseApplied(set, CcApplyKind.Undo);
            return true;
        }

        public bool RedoStep()
        {
            CcChangeSet set = Undo.PopRedo();
            if (set == null)
            {
                return false;
            }
            ApplyForward(set, 0);
            RaiseApplied(set, CcApplyKind.Redo);
            return true;
        }

        public CcEditTransaction BeginTransaction()
        {
            lock (_txLock)
            {
                if (_activeTransaction != null)
                {
                    throw new InvalidOperationException("Another edit transaction is already active. Only one transaction is allowed at a time.");
                }
                _activeTransaction = new CcEditTransaction(this);
            }
            CcEditTransaction tx = _activeTransaction;
            InvokeUi(delegate
            {
                EventHandler<CcEditTransaction> h = TransactionStarted;
                if (h != null)
                {
                    h(this, tx);
                }
            });
            return tx;
        }

        /// <summary>Builds a change set that removes the given rows (descending source order) and applies it.</summary>
        public CcChangeSet BuildRemoveRows(IEnumerable<object> rows, CcChangeSource source)
        {
            CcChangeSet set = new CcChangeSet(source);
            List<KeyValuePair<int, object>> items = new List<KeyValuePair<int, object>>();
            HashSet<object> seen = new HashSet<object>(CcReferenceComparer.Instance);
            foreach (object row in rows)
            {
                if (row == null || !seen.Add(row))
                {
                    continue;
                }
                int index = IndexOfSource(row);
                if (index >= 0)
                {
                    items.Add(new KeyValuePair<int, object>(index, row));
                }
            }
            items.Sort((a, b) => b.Key.CompareTo(a.Key));
            foreach (KeyValuePair<int, object> item in items)
            {
                set.Ops.Add(new CcOp { Kind = CcOpKind.RemoveRow, Row = item.Value, Index = item.Key });
            }
            return set;
        }

        public CcChangeSet BuildInsertRows(IList<object> rows, int index, CcChangeSource source)
        {
            CcChangeSet set = new CcChangeSet(source);
            int at = index < 0 || index > _source.Count ? _source.Count : index;
            for (int i = 0; i < rows.Count; i++)
            {
                set.Ops.Add(new CcOp { Kind = CcOpKind.InsertRow, Row = rows[i], Index = at + i });
            }
            return set;
        }

        /// <summary>Moves rows so they are placed before <paramref name="targetRow"/> (null = end), keeping their order.</summary>
        public CcChangeSet BuildMoveRows(IList<object> rows, object targetRow)
        {
            CcChangeSet set = new CcChangeSet(CcChangeSource.RowReorder);
            List<object> current = new List<object>(_source.Count);
            foreach (object r in _source)
            {
                current.Add(r);
            }
            HashSet<object> moving = new HashSet<object>(rows, CcReferenceComparer.Instance);
            if (targetRow != null && moving.Contains(targetRow))
            {
                return set;
            }
            // Simulate the moves one by one so each MoveRow op records exact indexes.
            List<object> ordered = new List<object>();
            foreach (object r in current)
            {
                if (moving.Contains(r))
                {
                    ordered.Add(r);
                }
            }
            for (int i = 0; i < ordered.Count; i++)
            {
                object row = ordered[i];
                int from = current.IndexOf(row);
                current.RemoveAt(from);
                int to;
                if (targetRow == null)
                {
                    to = current.Count;
                }
                else
                {
                    to = current.IndexOf(targetRow);
                }
                current.Insert(to, row);
                if (from != to)
                {
                    set.Ops.Add(new CcOp { Kind = CcOpKind.MoveRow, Row = row, Index = from, Index2 = to });
                }
            }
            return set;
        }

        internal void ApplyForward(CcChangeSet set, int startIndex)
        {
            List<CcOp> ops = set.Ops;
            t_internalWrite++;
            try
            {
                for (int i = startIndex; i < ops.Count; i++)
                {
                    CcOp op = ops[i];
                    switch (op.Kind)
                    {
                        case CcOpKind.SetValue:
                            op.Accessor.Set(op.Row, op.NewValue);
                            break;
                        case CcOpKind.InsertRow:
                            {
                                int at = op.Index < 0 || op.Index > _source.Count ? _source.Count : op.Index;
                                _source.Insert(at, op.Row);
                                SubscribeRow(op.Row);
                                if (op.Index != at)
                                {
                                    op.Index = at;
                                    ops[i] = op;
                                }
                                InvalidateIndex();
                                break;
                            }
                        case CcOpKind.RemoveRow:
                            {
                                int at = op.Index;
                                if (at < 0 || at >= _source.Count || !ReferenceEquals(_source[at], op.Row))
                                {
                                    at = IndexOfSource(op.Row);
                                }
                                if (at >= 0)
                                {
                                    _source.RemoveAt(at);
                                    UnsubscribeRow(op.Row);
                                    InvalidateIndex();
                                }
                                if (op.Index != at)
                                {
                                    op.Index = at;
                                    ops[i] = op;
                                }
                                break;
                            }
                        case CcOpKind.MoveRow:
                            MoveInSource(op.Index, op.Index2);
                            break;
                    }
                }
            }
            finally
            {
                t_internalWrite--;
            }
        }

        internal void ApplyBackward(CcChangeSet set, int endExclusive)
        {
            List<CcOp> ops = set.Ops;
            t_internalWrite++;
            try
            {
                for (int i = endExclusive - 1; i >= 0; i--)
                {
                    CcOp op = ops[i];
                    switch (op.Kind)
                    {
                        case CcOpKind.SetValue:
                            op.Accessor.Set(op.Row, op.OldValue);
                            break;
                        case CcOpKind.InsertRow:
                            {
                                int at = op.Index;
                                if (at < 0 || at >= _source.Count || !ReferenceEquals(_source[at], op.Row))
                                {
                                    at = IndexOfSource(op.Row);
                                }
                                if (at >= 0)
                                {
                                    _source.RemoveAt(at);
                                    UnsubscribeRow(op.Row);
                                    InvalidateIndex();
                                }
                                break;
                            }
                        case CcOpKind.RemoveRow:
                            {
                                if (op.Index < 0)
                                {
                                    break; // Never applied (deferred transaction op).
                                }
                                int at = op.Index > _source.Count ? _source.Count : op.Index;
                                _source.Insert(at, op.Row);
                                SubscribeRow(op.Row);
                                InvalidateIndex();
                                break;
                            }
                        case CcOpKind.MoveRow:
                            MoveInSource(op.Index2, op.Index);
                            break;
                    }
                }
            }
            finally
            {
                t_internalWrite--;
            }
        }

        internal void Commit(CcChangeSet set, bool record)
        {
            if (record)
            {
                Undo.Push(set);
            }
            else
            {
                Undo.Clear(false);
                RaiseHistoryCleared(CcUndoClearReason.LimitExceeded);
            }
            RaiseApplied(set, CcApplyKind.Do);
        }

        internal void EndTransaction(CcEditTransaction tx)
        {
            lock (_txLock)
            {
                if (ReferenceEquals(_activeTransaction, tx))
                {
                    _activeTransaction = null;
                }
            }
            InvokeUi(delegate
            {
                EventHandler<CcEditTransaction> h = TransactionEnded;
                if (h != null)
                {
                    h(this, tx);
                }
            });
        }

        internal void ReportProgress(CcEditTransaction tx)
        {
            EventHandler<CcEditTransaction> h = TransactionProgress;
            if (h != null)
            {
                h(this, tx);
            }
        }

        internal void InvokeUi(Action action)
        {
            if (_ui == null || _ui.CheckAccess())
            {
                action();
            }
            else
            {
                _ui.Invoke(action);
            }
        }

        internal void ClearHistory(CcUndoClearReason reason, bool dataMatchesSavedState)
        {
            Undo.Clear(dataMatchesSavedState);
            RaiseHistoryCleared(reason);
        }

        internal void InvalidateIndex()
        {
            _indexMap = null;
        }

        private void MoveInSource(int from, int to)
        {
            object row = _source[from];
            _source.RemoveAt(from);
            _source.Insert(to, row);
            InvalidateIndex();
        }

        private void RaiseApplied(CcChangeSet set, CcApplyKind kind)
        {
            EventHandler<CcAppliedEventArgs> h = Applied;
            if (h != null)
            {
                h(this, new CcAppliedEventArgs(set, kind));
            }
        }

        private void RaiseHistoryCleared(CcUndoClearReason reason)
        {
            EventHandler<CcUndoClearReason> h = HistoryCleared;
            if (h != null)
            {
                h(this, reason);
            }
        }

        private void Attach()
        {
            INotifyCollectionChanged incc = _source as INotifyCollectionChanged;
            if (incc != null)
            {
                incc.CollectionChanged += OnSourceCollectionChanged;
            }
            foreach (object row in _source)
            {
                SubscribeRow(row);
            }
        }

        private void Detach()
        {
            if (_source == null)
            {
                return;
            }
            INotifyCollectionChanged incc = _source as INotifyCollectionChanged;
            if (incc != null)
            {
                incc.CollectionChanged -= OnSourceCollectionChanged;
            }
            foreach (object row in _source)
            {
                UnsubscribeRow(row);
            }
        }

        private void SubscribeRow(object row)
        {
            INotifyPropertyChanged inpc = row as INotifyPropertyChanged;
            if (inpc != null)
            {
                inpc.PropertyChanged -= _rowChangedHandler;
                inpc.PropertyChanged += _rowChangedHandler;
            }
        }

        private void UnsubscribeRow(object row)
        {
            INotifyPropertyChanged inpc = row as INotifyPropertyChanged;
            if (inpc != null)
            {
                inpc.PropertyChanged -= _rowChangedHandler;
            }
        }

        private void OnRowPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (t_internalWrite > 0)
            {
                return;
            }
            ScheduleExternalClear();
        }

        private void OnSourceCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            InvalidateIndex();
            if (t_internalWrite > 0)
            {
                return;
            }
            if (e.NewItems != null)
            {
                foreach (object r in e.NewItems)
                {
                    SubscribeRow(r);
                }
            }
            if (e.OldItems != null)
            {
                foreach (object r in e.OldItems)
                {
                    UnsubscribeRow(r);
                }
            }
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (object r in _source)
                {
                    SubscribeRow(r);
                }
            }
            Action notify = delegate
            {
                EventHandler<NotifyCollectionChangedEventArgs> h = ExternalCollectionChanged;
                if (h != null)
                {
                    h(this, e);
                }
            };
            if (_ui == null || _ui.CheckAccess())
            {
                notify();
            }
            else
            {
                _ui.BeginInvoke(notify);
            }
            ScheduleExternalClear();
        }

        private void ScheduleExternalClear()
        {
            if (Interlocked.Exchange(ref _externalClearPending, 1) == 1)
            {
                return;
            }
            Action clear = delegate
            {
                Interlocked.Exchange(ref _externalClearPending, 0);
                if (Undo.CanUndo || Undo.CanRedo || !Undo.IsDirty)
                {
                    ClearHistory(CcUndoClearReason.ExternalChange, false);
                }
            };
            if (_ui == null || _ui.CheckAccess())
            {
                clear();
            }
            else
            {
                _ui.BeginInvoke(clear);
            }
        }

        private static Type InferRowType(IList list)
        {
            Type listType = list.GetType();
            foreach (Type itf in listType.GetInterfaces())
            {
                if (itf.IsGenericType && itf.GetGenericTypeDefinition() == typeof(IList<>))
                {
                    Type arg = itf.GetGenericArguments()[0];
                    if (arg != typeof(object))
                    {
                        return arg;
                    }
                }
            }
            foreach (object o in list)
            {
                if (o != null)
                {
                    return o.GetType();
                }
            }
            return null;
        }
    }

    /// <summary>Reference equality comparer (.NET Framework 4.8 has no built-in one).</summary>
    internal sealed class CcReferenceComparer : IEqualityComparer<object>
    {
        public static readonly CcReferenceComparer Instance = new CcReferenceComparer();

        public new bool Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        public int GetHashCode(object obj)
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }
    }
}
