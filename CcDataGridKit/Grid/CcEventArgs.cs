using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;

namespace CcDataGridKit
{
    /// <summary>Raised once per operation after data changed (edit, paste, fill, clear, transaction, undo, redo).</summary>
    public sealed class CcDataChangedEventArgs : EventArgs
    {
        internal CcDataChangedEventArgs(CcChangeSource source, IReadOnlyList<CcCellChange> changes, IReadOnlyList<object> addedRows, IReadOnlyList<object> removedRows)
        {
            Source = source;
            Changes = changes;
            AddedRows = addedRows;
            RemovedRows = removedRows;
        }

        public CcChangeSource Source { get; }

        /// <summary>Cell changes, materialized lazily.</summary>
        public IReadOnlyList<CcCellChange> Changes { get; }

        public IReadOnlyList<object> AddedRows { get; }

        public IReadOnlyList<object> RemovedRows { get; }
    }

    public sealed class CcRowsEventArgs : EventArgs
    {
        internal CcRowsEventArgs(IReadOnlyList<object> rows, CcChangeSource source)
        {
            Rows = rows;
            Source = source;
        }

        public IReadOnlyList<object> Rows { get; }

        public CcChangeSource Source { get; }
    }

    /// <summary>One failed or skipped cell reported in the status bar.</summary>
    public sealed class CcCellIssue
    {
        public CcCellIssue(object row, CcColumn column, string text, string message)
        {
            Row = row;
            Column = column;
            Text = text;
            Message = message;
        }

        public object Row { get; }

        public CcColumn Column { get; }

        /// <summary>The text that could not be applied.</summary>
        public string Text { get; }

        public string Message { get; }

        public string Display
        {
            get
            {
                string header = Column == null || Column.Header == null ? string.Empty : Column.Header.ToString();
                return "[" + header + "] '" + Text + "': " + Message;
            }
        }

        public override string ToString()
        {
            return Display;
        }
    }

    public sealed class CcPasteCompletedEventArgs : EventArgs
    {
        internal CcPasteCompletedEventArgs(int pasted, int failed, int skipped, int truncatedRows, int truncatedColumns, IReadOnlyList<CcCellIssue> failures, bool cancelled)
        {
            Pasted = pasted;
            Failed = failed;
            Skipped = skipped;
            TruncatedRows = truncatedRows;
            TruncatedColumns = truncatedColumns;
            Failures = failures;
            Cancelled = cancelled;
        }

        public int Pasted { get; }

        public int Failed { get; }

        public int Skipped { get; }

        public int TruncatedRows { get; }

        public int TruncatedColumns { get; }

        /// <summary>Details of failed cells (at most 10,000 entries).</summary>
        public IReadOnlyList<CcCellIssue> Failures { get; }

        public bool Cancelled { get; }
    }

    public sealed class CcUndoHistoryClearedEventArgs : EventArgs
    {
        internal CcUndoHistoryClearedEventArgs(CcUndoClearReason reason)
        {
            Reason = reason;
        }

        public CcUndoClearReason Reason { get; }
    }

    /// <summary>Raised before a large operation. Set Cancel to abort it.</summary>
    public sealed class CcLimitExceedingEventArgs : CancelEventArgs
    {
        internal CcLimitExceedingEventArgs(long cellCount, long limit)
        {
            CellCount = cellCount;
            Limit = limit;
        }

        public long CellCount { get; }

        public long Limit { get; }
    }

    public sealed class CcViewChangedEventArgs : EventArgs
    {
        internal CcViewChangedEventArgs(int visibleRows, int totalRows, TimeSpan elapsed)
        {
            VisibleRows = visibleRows;
            TotalRows = totalRows;
            Elapsed = elapsed;
        }

        public int VisibleRows { get; }

        public int TotalRows { get; }

        public TimeSpan Elapsed { get; }
    }

    public sealed class CcSelectionChangedEventArgs : EventArgs
    {
        internal CcSelectionChangedEventArgs(IReadOnlyList<CcCellRange> ranges)
        {
            Ranges = ranges;
        }

        public IReadOnlyList<CcCellRange> Ranges { get; }
    }

    public sealed class CcTransactionEventArgs : EventArgs
    {
        internal CcTransactionEventArgs(CcEditTransaction transaction)
        {
            Transaction = transaction;
        }

        public CcEditTransaction Transaction { get; }

        public CcTransactionResult Result
        {
            get { return Transaction.Result; }
        }
    }

    /// <summary>Area of the grid a context menu was requested for.</summary>
    public enum CcContextMenuArea
    {
        Cell,
        RowHeader,
        ColumnHeader,
    }

    /// <summary>
    /// Raised before the context menu opens. Add, remove or replace entries in <see cref="Items"/>
    /// (MenuItem / Separator instances); set Cancel or clear the list to show no menu.
    /// </summary>
    public sealed class CcContextMenuBuildingEventArgs : CancelEventArgs
    {
        internal CcContextMenuBuildingEventArgs(CcContextMenuArea area, object row, CcColumn column, IList<object> items)
        {
            Area = area;
            Row = row;
            Column = column;
            Items = items;
        }

        public CcContextMenuArea Area { get; }

        public object Row { get; }

        public CcColumn Column { get; }

        public IList<object> Items { get; }
    }

    /// <summary>A validation error of a cell.</summary>
    public sealed class CcCellError
    {
        public CcCellError(object row, string field, string message)
        {
            Row = row;
            Field = field;
            Message = message;
        }

        public object Row { get; }

        public string Field { get; }

        public string Message { get; }

        public override string ToString()
        {
            return Field + ": " + Message;
        }
    }

    /// <summary>Lazily materialized view of the SetValue ops of a change set.</summary>
    internal sealed class CcCellChangeList : IReadOnlyList<CcCellChange>
    {
        private readonly List<CcOp> _ops;
        private readonly List<int> _indexes;
        private readonly bool _inverse;

        public CcCellChangeList(List<CcOp> ops, bool inverse)
        {
            _ops = ops;
            _inverse = inverse;
            _indexes = new List<int>();
            for (int i = 0; i < ops.Count; i++)
            {
                if (ops[i].Kind == CcOpKind.SetValue)
                {
                    _indexes.Add(i);
                }
            }
        }

        public int Count
        {
            get { return _indexes.Count; }
        }

        public CcCellChange this[int index]
        {
            get
            {
                CcOp op = _ops[_indexes[index]];
                return _inverse
                    ? new CcCellChange(op.Row, op.Accessor.Field, op.NewValue, op.OldValue)
                    : new CcCellChange(op.Row, op.Accessor.Field, op.OldValue, op.NewValue);
            }
        }

        public IEnumerator<CcCellChange> GetEnumerator()
        {
            for (int i = 0; i < _indexes.Count; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
