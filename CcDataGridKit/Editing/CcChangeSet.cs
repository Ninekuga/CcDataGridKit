using System.Collections.Generic;

namespace CcDataGridKit
{
    /// <summary>Origin of a data change.</summary>
    public enum CcChangeSource
    {
        User,
        Paste,
        FillDown,
        Clear,
        Transaction,
        Undo,
        Redo,
        RowReorder,
        AddRows,
        DeleteRows,
    }

    internal enum CcOpKind : byte
    {
        SetValue,
        InsertRow,
        RemoveRow,
        MoveRow,
    }

    /// <summary>One atomic change. Stored as a struct to keep allocations low for 500k-cell batches.</summary>
    internal struct CcOp
    {
        public CcOpKind Kind;
        public object Row;
        public IColumnAccessor Accessor;
        public object OldValue;
        public object NewValue;

        /// <summary>InsertRow/RemoveRow: index in the source collection; MoveRow: index before the move. -1 means not resolved yet (deferred by a transaction).</summary>
        public int Index;

        /// <summary>MoveRow: index after the move.</summary>
        public int Index2;

        public static CcOp Set(object row, IColumnAccessor accessor, object oldValue, object newValue)
        {
            return new CcOp { Kind = CcOpKind.SetValue, Row = row, Accessor = accessor, OldValue = oldValue, NewValue = newValue, Index = -1 };
        }
    }

    /// <summary>All changes made by one operation (one undo step).</summary>
    internal sealed class CcChangeSet
    {
        public CcChangeSet(CcChangeSource source)
        {
            Source = source;
            Ops = new List<CcOp>();
        }

        public CcChangeSource Source { get; }

        public List<CcOp> Ops { get; }

        /// <summary>Cell count used for the undo limit: each SetValue counts 1 and each row operation counts 1.</summary>
        public long CellCount
        {
            get { return Ops.Count; }
        }

        public bool IsEmpty
        {
            get { return Ops.Count == 0; }
        }
    }

    /// <summary>Public information about a single cell change.</summary>
    public sealed class CcCellChange
    {
        internal CcCellChange(object row, string field, object oldValue, object newValue)
        {
            Row = row;
            Field = field;
            OldValue = oldValue;
            NewValue = newValue;
        }

        public object Row { get; }

        public string Field { get; }

        public object OldValue { get; }

        public object NewValue { get; }
    }
}
