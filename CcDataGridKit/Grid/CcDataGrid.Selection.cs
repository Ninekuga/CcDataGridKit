using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        private enum DragMode
        {
            None,
            Cells,
            Rows,
            Reorder,
        }

        private DragMode _dragMode;
        private bool _ignoreCurrentCellChange;
        private List<object> _reorderRows;

        #region Public selection API

        /// <summary>True when the cell of the given row and column is selected.</summary>
        public bool IsCellSelected(object row, DataGridColumn column)
        {
            if (row == null || column == null || _selection.IsEmpty)
            {
                return false;
            }
            int r = _view.IndexOf(row);
            return r >= 0 && _selection.Contains(r, column.DisplayIndex);
        }

        /// <summary>Selects a rectangle (view row indexes, column display indexes).</summary>
        public void SelectRange(int row1, int col1, int row2, int col2)
        {
            if (_view.Count == 0 || Columns.Count == 0)
            {
                return;
            }
            row1 = Clamp(row1, 0, _view.Count - 1);
            row2 = Clamp(row2, 0, _view.Count - 1);
            col1 = Clamp(col1, 0, Columns.Count - 1);
            col2 = Clamp(col2, 0, Columns.Count - 1);
            _selection.SetRanges(new[] { new CcCellRange(row1, col1, row2, col2) }, row1, col1);
            BumpSelection();
        }

        /// <summary>Selects all visible rows and columns.</summary>
        public void SelectAllVisible()
        {
            if (_view.Count == 0 || Columns.Count == 0)
            {
                return;
            }
            _selection.SetRanges(new[] { new CcCellRange(0, 0, _view.Count - 1, Columns.Count - 1, true) }, 0, 0);
            BumpSelection();
        }

        public void ClearCellSelection()
        {
            _selection.Clear();
            BumpSelection();
        }

        /// <summary>Scrolls to a cell, makes it current and selects it.</summary>
        public void GoToCell(object row, CcColumn column)
        {
            int r = _view.IndexOf(row);
            if (r < 0 || column == null)
            {
                return;
            }
            _selection.SelectSingle(r, column.DisplayIndex, false, Columns.Count - 1);
            BumpSelection();
            FocusCell(r, column);
        }

        #endregion

        internal void BumpSelection()
        {
            SelectionVersion = unchecked(SelectionVersion + 1);
            EventHandler<CcSelectionChangedEventArgs> h = CcSelectionChanged;
            if (h != null)
            {
                h(this, new CcSelectionChangedEventArgs(_selection.Ranges));
            }
        }

        /// <summary>Scrolls to a cell, sets it as the current cell and gives it keyboard focus.</summary>
        internal void FocusCell(int viewRow, DataGridColumn column)
        {
            if (viewRow < 0 || viewRow >= _view.Count || column == null)
            {
                return;
            }
            object item = _view[viewRow];
            _ignoreCurrentCellChange = true;
            try
            {
                ScrollIntoView(item, column);
                DataGridCellInfo info = new DataGridCellInfo(item, column);
                CurrentCell = info;
                UnselectAllCells();
                SelectedCells.Add(info);
            }
            finally
            {
                _ignoreCurrentCellChange = false;
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                DataGridCell cell = GetCell(item, column);
                if (cell != null)
                {
                    cell.Focus();
                }
                else
                {
                    Focus();
                }
            }));
        }

        internal DataGridCell GetCell(object item, DataGridColumn column)
        {
            DataGridRow row = ItemContainerGenerator.ContainerFromItem(item) as DataGridRow;
            if (row == null)
            {
                return null;
            }
            FrameworkElement content = column.GetCellContent(row);
            return content == null ? null : FindAncestor<DataGridCell>(content);
        }

        protected override void OnCurrentCellChanged(EventArgs e)
        {
            base.OnCurrentCellChanged(e);
            if (_ignoreCurrentCellChange || _dragMode != DragMode.None)
            {
                return;
            }
            DataGridCellInfo info = CurrentCell;
            if (!info.IsValid || info.Column == null)
            {
                return;
            }
            int r = _view.IndexOf(info.Item);
            if (r < 0)
            {
                return;
            }
            int c = info.Column.DisplayIndex;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 && Mouse.LeftButton != MouseButtonState.Pressed)
            {
                _selection.ExtendTo(r, c, false, Columns.Count - 1);
            }
            else
            {
                _selection.SelectSingle(r, c, false, Columns.Count - 1);
            }
            BumpSelection();
        }

        protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            DependencyObject source = e.OriginalSource as DependencyObject;
            if (IsInsideNonGridChrome(source))
            {
                // Toolbar, status bar and busy overlay (its Cancel button must work while busy).
                base.OnPreviewMouseLeftButtonDown(e);
                return;
            }
            if (IsBusy)
            {
                e.Handled = true;
                return;
            }
            if (FindAncestor<ScrollBar>(source) != null || FindAncestor<DataGridColumnHeader>(source) != null)
            {
                base.OnPreviewMouseLeftButtonDown(e);
                return;
            }

            DataGridRowHeader rowHeader = FindAncestor<DataGridRowHeader>(source);
            if (rowHeader != null)
            {
                HandleRowHeaderMouseDown(rowHeader, e);
                base.OnPreviewMouseLeftButtonDown(e);
                return;
            }

            DataGridCell cell = FindAncestor<DataGridCell>(source);
            if (cell != null && cell.Column != null)
            {
                if (cell.IsEditing)
                {
                    base.OnPreviewMouseLeftButtonDown(e);
                    return;
                }
                int r = _view.IndexOf(cell.DataContext);
                int c = cell.Column.DisplayIndex;
                if (r >= 0)
                {
                    ModifierKeys mods = Keyboard.Modifiers;
                    if ((mods & ModifierKeys.Shift) != 0)
                    {
                        _selection.ExtendTo(r, c, false, Columns.Count - 1);
                    }
                    else if ((mods & ModifierKeys.Control) != 0)
                    {
                        _selection.Add(r, c, false, Columns.Count - 1);
                    }
                    else
                    {
                        _selection.SelectSingle(r, c, false, Columns.Count - 1);
                    }
                    _ignoreCurrentCellChange = true;
                    _dragMode = DragMode.Cells;
                    BumpSelection();
                    if (e.ClickCount == 2 && !cell.IsReadOnly)
                    {
                        // Double click starts editing with the content kept (Excel behavior).
                        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => BeginEdit()));
                    }
                }
            }
            base.OnPreviewMouseLeftButtonDown(e);
        }

        protected override void OnPreviewMouseMove(MouseEventArgs e)
        {
            base.OnPreviewMouseMove(e);
            if (_dragMode == DragMode.None || _dragMode == DragMode.Reorder || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }
            Point p = e.GetPosition(this);
            AutoScroll(p);
            IInputElement hit = InputHitTest(p);
            DependencyObject d = hit as DependencyObject;
            if (_dragMode == DragMode.Cells)
            {
                DataGridCell cell = FindAncestor<DataGridCell>(d);
                if (cell != null && cell.Column != null)
                {
                    int r = _view.IndexOf(cell.DataContext);
                    if (r >= 0)
                    {
                        _selection.ExtendTo(r, cell.Column.DisplayIndex, false, Columns.Count - 1);
                        BumpSelection();
                    }
                }
            }
            else if (_dragMode == DragMode.Rows)
            {
                DataGridRow row = FindAncestor<DataGridRow>(d);
                if (row != null)
                {
                    int r = _view.IndexOf(row.Item);
                    if (r >= 0)
                    {
                        _selection.ExtendTo(r, 0, true, Columns.Count - 1);
                        BumpSelection();
                    }
                }
            }
        }

        protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseLeftButtonUp(e);
            if (_dragMode == DragMode.Reorder)
            {
                FinishRowReorder(e);
            }
            _dragMode = DragMode.None;
            _ignoreCurrentCellChange = false;
            if (IsMouseCaptured)
            {
                ReleaseMouseCapture();
            }
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_dragMode == DragMode.Reorder)
            {
                _dragMode = DragMode.None;
                Cursor = null;
            }
        }

        protected override void OnPreviewMouseRightButtonDown(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseRightButtonDown(e);
            if (IsBusy)
            {
                e.Handled = true;
                return;
            }
            DependencyObject source = e.OriginalSource as DependencyObject;
            DataGridCell cell = FindAncestor<DataGridCell>(source);
            if (cell != null && cell.Column != null && !cell.IsEditing)
            {
                int r = _view.IndexOf(cell.DataContext);
                if (r >= 0 && !_selection.Contains(r, cell.Column.DisplayIndex))
                {
                    _selection.SelectSingle(r, cell.Column.DisplayIndex, false, Columns.Count - 1);
                    BumpSelection();
                    FocusCell(r, cell.Column);
                }
                return;
            }
            DataGridRowHeader header = FindAncestor<DataGridRowHeader>(source);
            DataGridRow row = header == null ? null : FindAncestor<DataGridRow>(header);
            if (row != null)
            {
                int r = _view.IndexOf(row.Item);
                if (r >= 0 && !(_selection.IsFullRowSelection && _selection.ContainsRow(r)))
                {
                    _selection.SelectSingle(r, 0, true, Columns.Count - 1);
                    BumpSelection();
                }
            }
        }

        private void HandleRowHeaderMouseDown(DataGridRowHeader header, MouseButtonEventArgs e)
        {
            DataGridRow row = FindAncestor<DataGridRow>(header);
            if (row == null)
            {
                return;
            }
            int r = _view.IndexOf(row.Item);
            if (r < 0)
            {
                return;
            }
            ModifierKeys mods = Keyboard.Modifiers;
            e.Handled = true;
            if (AllowRowReorder && !IsSorted && mods == ModifierKeys.None && _selection.IsFullRowSelection && _selection.ContainsRow(r))
            {
                _reorderRows = new List<object>();
                foreach (int vr in _selection.GetSelectedRows())
                {
                    _reorderRows.Add(_view[vr]);
                }
                _dragMode = DragMode.Reorder;
                CaptureMouse();
                Cursor = Cursors.SizeNS;
                return;
            }
            if ((mods & ModifierKeys.Shift) != 0)
            {
                _selection.ExtendTo(r, 0, true, Columns.Count - 1);
            }
            else if ((mods & ModifierKeys.Control) != 0)
            {
                _selection.Add(r, 0, true, Columns.Count - 1);
            }
            else
            {
                _selection.SelectSingle(r, 0, true, Columns.Count - 1);
            }
            _dragMode = DragMode.Rows;
            BumpSelection();
            DataGridColumn first = FirstVisibleColumn();
            if (first != null)
            {
                _ignoreCurrentCellChange = true;
                try
                {
                    CurrentCell = new DataGridCellInfo(row.Item, first);
                }
                finally
                {
                    _ignoreCurrentCellChange = false;
                }
            }
            Focus();
        }

        private void FinishRowReorder(MouseButtonEventArgs e)
        {
            Cursor = null;
            List<object> rows = _reorderRows;
            _reorderRows = null;
            if (rows == null || rows.Count == 0)
            {
                return;
            }
            Point p = e.GetPosition(this);
            DataGridRow target = FindAncestor<DataGridRow>(InputHitTest(p) as DependencyObject);
            object targetRow;
            if (target != null)
            {
                targetRow = target.Item;
                // Dropping on the lower half of a row means "after it".
                Point inRow = e.GetPosition(target);
                if (inRow.Y > target.ActualHeight / 2)
                {
                    int vi = _view.IndexOf(targetRow);
                    targetRow = vi + 1 < _view.Count ? _view[vi + 1] : null;
                }
            }
            else
            {
                return;
            }
            MoveRows(rows, targetRow);
        }

        private void AutoScroll(Point p)
        {
            ScrollViewer sv = FindChild<ScrollViewer>(this);
            if (sv == null)
            {
                return;
            }
            if (p.Y < ColumnHeaderHeightOrDefault())
            {
                sv.LineUp();
            }
            else if (p.Y > ActualHeight - 8)
            {
                sv.LineDown();
            }
            if (p.X < RowHeaderActualWidth)
            {
                sv.LineLeft();
            }
            else if (p.X > ActualWidth - 8)
            {
                sv.LineRight();
            }
        }

        private double ColumnHeaderHeightOrDefault()
        {
            return double.IsNaN(ColumnHeaderHeight) ? 28 : ColumnHeaderHeight;
        }

        private bool IsInsideNonGridChrome(DependencyObject source)
        {
            // Toolbar, status bar and overlay parts of the template are not cells.
            FrameworkElement fe = source as FrameworkElement;
            while (source != null && !(source is DataGridRowsPresenter) && !ReferenceEquals(source, this))
            {
                fe = source as FrameworkElement;
                if (fe != null && fe.Name != null && fe.Name.StartsWith("PART_Cc", StringComparison.Ordinal))
                {
                    return true;
                }
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            return false;
        }

        private DataGridColumn FirstVisibleColumn()
        {
            for (int i = 0; i < Columns.Count; i++)
            {
                DataGridColumn c = ColumnFromDisplayIndex(i);
                if (c.Visibility == Visibility.Visible)
                {
                    return c;
                }
            }
            return null;
        }

        private static int Clamp(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
