using System;
using System.Collections.Generic;

namespace CcDataGridKit
{
    /// <summary>
    /// An inclusive rectangle of cells in view coordinates: row indexes of the visible (filtered and sorted) rows and
    /// column display indexes.
    /// </summary>
    public struct CcCellRange : IEquatable<CcCellRange>
    {
        public CcCellRange(int row1, int col1, int row2, int col2, bool isFullRow = false)
        {
            Top = Math.Min(row1, row2);
            Bottom = Math.Max(row1, row2);
            Left = Math.Min(col1, col2);
            Right = Math.Max(col1, col2);
            IsFullRow = isFullRow;
        }

        public int Top { get; }

        public int Left { get; }

        public int Bottom { get; }

        public int Right { get; }

        /// <summary>True when the range was created by selecting row headers.</summary>
        public bool IsFullRow { get; }

        public int RowCount
        {
            get { return Bottom - Top + 1; }
        }

        public int ColumnCount
        {
            get { return Right - Left + 1; }
        }

        public long CellCount
        {
            get { return (long)RowCount * ColumnCount; }
        }

        public bool IsSingleCell
        {
            get { return Top == Bottom && Left == Right; }
        }

        public bool Contains(int row, int col)
        {
            return row >= Top && row <= Bottom && col >= Left && col <= Right;
        }

        public bool Equals(CcCellRange other)
        {
            return Top == other.Top && Left == other.Left && Bottom == other.Bottom && Right == other.Right && IsFullRow == other.IsFullRow;
        }

        public override bool Equals(object obj)
        {
            return obj is CcCellRange && Equals((CcCellRange)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (((Top * 397) ^ Left) * 397 ^ Bottom) * 397 ^ Right;
            }
        }

        public override string ToString()
        {
            return "R" + Top + "C" + Left + ":R" + Bottom + "C" + Right + (IsFullRow ? " (rows)" : string.Empty);
        }
    }

    /// <summary>Selection stored as a list of rectangles, so selecting 500k x 30 cells costs O(1).</summary>
    internal sealed class CcSelectionModel
    {
        private readonly List<CcCellRange> _ranges = new List<CcCellRange>();

        public IReadOnlyList<CcCellRange> Ranges
        {
            get { return _ranges; }
        }

        public int AnchorRow { get; private set; } = -1;

        public int AnchorColumn { get; private set; } = -1;

        public bool IsEmpty
        {
            get { return _ranges.Count == 0; }
        }

        public void Clear()
        {
            _ranges.Clear();
            AnchorRow = -1;
            AnchorColumn = -1;
        }

        public void SelectSingle(int row, int col, bool fullRow, int lastColumn)
        {
            _ranges.Clear();
            AnchorRow = row;
            AnchorColumn = col;
            _ranges.Add(fullRow ? new CcCellRange(row, 0, row, lastColumn, true) : new CcCellRange(row, col, row, col));
        }

        public void Add(int row, int col, bool fullRow, int lastColumn)
        {
            AnchorRow = row;
            AnchorColumn = col;
            _ranges.Add(fullRow ? new CcCellRange(row, 0, row, lastColumn, true) : new CcCellRange(row, col, row, col));
        }

        /// <summary>Replaces the last range with a rectangle from the anchor to the given cell.</summary>
        public void ExtendTo(int row, int col, bool fullRow, int lastColumn)
        {
            if (AnchorRow < 0)
            {
                SelectSingle(row, col, fullRow, lastColumn);
                return;
            }
            CcCellRange range = fullRow
                ? new CcCellRange(AnchorRow, 0, row, lastColumn, true)
                : new CcCellRange(AnchorRow, AnchorColumn, row, col);
            if (_ranges.Count == 0)
            {
                _ranges.Add(range);
            }
            else
            {
                _ranges[_ranges.Count - 1] = range;
            }
        }

        public void SetRanges(IEnumerable<CcCellRange> ranges, int anchorRow, int anchorCol)
        {
            _ranges.Clear();
            _ranges.AddRange(ranges);
            AnchorRow = anchorRow;
            AnchorColumn = anchorCol;
        }

        public bool Contains(int row, int col)
        {
            for (int i = 0; i < _ranges.Count; i++)
            {
                if (_ranges[i].Contains(row, col))
                {
                    return true;
                }
            }
            return false;
        }

        public bool ContainsRow(int row)
        {
            for (int i = 0; i < _ranges.Count; i++)
            {
                if (row >= _ranges[i].Top && row <= _ranges[i].Bottom)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True when all ranges are full-row selections.</summary>
        public bool IsFullRowSelection
        {
            get
            {
                if (_ranges.Count == 0)
                {
                    return false;
                }
                for (int i = 0; i < _ranges.Count; i++)
                {
                    if (!_ranges[i].IsFullRow)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>Distinct selected row indexes in ascending order.</summary>
        public List<int> GetSelectedRows()
        {
            List<int> rows = new List<int>();
            if (_ranges.Count == 1)
            {
                for (int r = _ranges[0].Top; r <= _ranges[0].Bottom; r++)
                {
                    rows.Add(r);
                }
                return rows;
            }
            HashSet<int> set = new HashSet<int>();
            foreach (CcCellRange range in _ranges)
            {
                for (int r = range.Top; r <= range.Bottom; r++)
                {
                    set.Add(r);
                }
            }
            rows.AddRange(set);
            rows.Sort();
            return rows;
        }

        /// <summary>Clamps all ranges to the given size; ranges outside are removed.</summary>
        public void Clamp(int rowCount, int columnCount)
        {
            for (int i = _ranges.Count - 1; i >= 0; i--)
            {
                CcCellRange r = _ranges[i];
                if (r.Top >= rowCount || r.Left >= columnCount)
                {
                    _ranges.RemoveAt(i);
                    continue;
                }
                _ranges[i] = new CcCellRange(r.Top, r.Left, Math.Min(r.Bottom, rowCount - 1), Math.Min(r.Right, columnCount - 1), r.IsFullRow);
            }
            if (AnchorRow >= rowCount || AnchorColumn >= columnCount)
            {
                AnchorRow = _ranges.Count > 0 ? _ranges[_ranges.Count - 1].Top : -1;
                AnchorColumn = _ranges.Count > 0 ? _ranges[_ranges.Count - 1].Left : -1;
            }
        }
    }
}
