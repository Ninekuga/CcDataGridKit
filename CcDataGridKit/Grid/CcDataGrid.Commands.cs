using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        /// <summary>The key bindings added to every grid. Remove entries from the grid's InputBindings to disable them.</summary>
        public static IEnumerable<KeyBinding> DefaultInputBindings
        {
            get
            {
                yield return new KeyBinding(CcCommands.Copy, Key.C, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Copy, Key.Insert, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Cut, Key.X, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Paste, Key.V, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Paste, Key.Insert, ModifierKeys.Shift);
                yield return new KeyBinding(CcCommands.Undo, Key.Z, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Redo, Key.Y, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Redo, Key.Z, ModifierKeys.Control | ModifierKeys.Shift);
                yield return new KeyBinding(CcCommands.FillDown, Key.D, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.SelectAll, Key.A, ModifierKeys.Control);
                yield return new KeyBinding(CcCommands.Delete, Key.Delete, ModifierKeys.None);
            }
        }

        private void InitializeCommands()
        {
            foreach (KeyBinding kb in DefaultInputBindings)
            {
                InputBindings.Add(kb);
            }

            Bind(CcCommands.Copy, (s, e) => CopySelection(), CanCopy);
            Bind(ApplicationCommands.Copy, (s, e) => CopySelection(), CanCopy);
            Bind(CcCommands.Cut, (s, e) => CutSelection(), (s, e) => e.CanExecute = AllowClearCells && CanEditData() && !_selection.IsEmpty);
            Bind(ApplicationCommands.Cut, (s, e) => CutSelection(), (s, e) => e.CanExecute = AllowClearCells && CanEditData() && !_selection.IsEmpty);
            Bind(CcCommands.Paste, (s, e) => PasteFromClipboard(), CanPaste);
            Bind(ApplicationCommands.Paste, (s, e) => PasteFromClipboard(), CanPaste);
            Bind(CcCommands.Undo, (s, e) => Undo(), (s, e) => e.CanExecute = CanEditData() && Engine.Undo.CanUndo);
            Bind(ApplicationCommands.Undo, (s, e) => Undo(), (s, e) => e.CanExecute = CanEditData() && Engine.Undo.CanUndo);
            Bind(CcCommands.Redo, (s, e) => Redo(), (s, e) => e.CanExecute = CanEditData() && Engine.Undo.CanRedo);
            Bind(ApplicationCommands.Redo, (s, e) => Redo(), (s, e) => e.CanExecute = CanEditData() && Engine.Undo.CanRedo);
            Bind(CcCommands.FillDown, (s, e) => FillDown(), (s, e) => e.CanExecute = CanEditData() && _selection.Ranges.Count == 1);
            Bind(CcCommands.SelectAll, (s, e) => SelectAllVisible(), (s, e) => e.CanExecute = !IsEditingCell() && _view.Count > 0);
            Bind(ApplicationCommands.SelectAll, (s, e) => SelectAllVisible(), (s, e) => e.CanExecute = !IsEditingCell() && _view.Count > 0);
            Bind(CcCommands.Delete, (s, e) => ExecuteDelete(), (s, e) => e.CanExecute = CanEditData() && CanDeleteOrClear());
            Bind(CcCommands.ClearCells, (s, e) => ClearSelectedCells(), (s, e) => e.CanExecute = AllowClearCells && CanEditData() && !_selection.IsEmpty);
            Bind(CcCommands.DeleteRows, (s, e) => DeleteSelectedRows(), (s, e) => e.CanExecute = AllowDeleteRows && CanEditData() && !_selection.IsEmpty);
            Bind(CcCommands.InsertRow, (s, e) => InsertRow(), (s, e) => e.CanExecute = AllowAddRows && CanEditData());
            Bind(CcCommands.AddRow, (s, e) => AddRow(), (s, e) => e.CanExecute = AllowAddRows && CanEditData());
            Bind(CcCommands.ReapplyFilter, (s, e) => ReapplyFilter(), (s, e) => e.CanExecute = !IsBusy);
            Bind(CcCommands.ClearAllFilters, (s, e) => ClearFilters(), (s, e) => e.CanExecute = !IsBusy && HasActiveFilter);
            Bind(CcCommands.ClearColumnFilter, (s, e) => SetColumnFilter(e.Parameter as CcColumn, null), (s, e) => e.CanExecute = !IsBusy && e.Parameter is CcColumn && ((CcColumn)e.Parameter).IsFiltered);
            Bind(CcCommands.OpenColumnFilter, (s, e) => OpenColumnFilter(e.Parameter as CcColumn, e.OriginalSource as FrameworkElement), (s, e) => e.CanExecute = !IsBusy && e.Parameter is CcColumn);
            Bind(CcCommands.SortAscending, (s, e) => SortBy(e.Parameter as CcColumn, ListSortDirection.Ascending), CanSortColumn);
            Bind(CcCommands.SortDescending, (s, e) => SortBy(e.Parameter as CcColumn, ListSortDirection.Descending), CanSortColumn);
            Bind(CcCommands.ClearSort, (s, e) => ClearSort(), (s, e) => e.CanExecute = !IsBusy && IsSorted);
            Bind(CcCommands.ToggleColumnVisibility, (s, e) =>
            {
                CcColumn c = e.Parameter as CcColumn;
                if (c != null)
                {
                    c.IsVisible = !c.IsVisible;
                }
            }, (s, e) => e.CanExecute = e.Parameter is CcColumn);
            Bind(CcCommands.CancelBusy, (s, e) => CancelBusy(), (s, e) => e.CanExecute = IsBusy && BusyCanCancel);
            Bind(CcCommands.CloseStatus, (s, e) => ShowStatus(null), (s, e) => e.CanExecute = true);
            Bind(CcCommands.GoToCell, (s, e) =>
            {
                CcCellIssue issue = e.Parameter as CcCellIssue;
                if (issue != null)
                {
                    GoToCell(issue.Row, issue.Column);
                }
            }, (s, e) => e.CanExecute = e.Parameter is CcCellIssue);
        }

        private void Bind(ICommand command, ExecutedRoutedEventHandler executed, CanExecuteRoutedEventHandler canExecute)
        {
            CommandBindings.Add(new CommandBinding(command, executed, (s, e) =>
            {
                canExecute(s, e);
                e.Handled = true;
            }));
        }

        private void CanCopy(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = !IsEditingCell() && !IsBusy && !_selection.IsEmpty;
        }

        private void CanPaste(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = CanEditData() && (!_selection.IsEmpty || CurrentCell.IsValid);
        }

        private void CanSortColumn(object sender, CanExecuteRoutedEventArgs e)
        {
            CcColumn c = e.Parameter as CcColumn;
            e.CanExecute = !IsBusy && AllowSorting && c != null && c.CanSort;
        }

        private bool CanEditData()
        {
            return !IsEditingCell() && CanRunDataCommand();
        }

        private bool IsEditingCell()
        {
            DataGridCellInfo info = CurrentCell;
            if (!info.IsValid)
            {
                return false;
            }
            DataGridCell cell = GetCell(info.Item, info.Column);
            return cell != null && cell.IsEditing;
        }

        private bool CanDeleteOrClear()
        {
            if (_selection.IsEmpty)
            {
                return false;
            }
            if (_selection.IsFullRowSelection && AllowDeleteRows)
            {
                return true;
            }
            return AllowClearCells;
        }

        private void ExecuteDelete()
        {
            if (_selection.IsFullRowSelection && AllowDeleteRows)
            {
                DeleteSelectedRows();
            }
            else if (AllowClearCells)
            {
                ClearSelectedCells();
            }
        }

        private void CancelBusy()
        {
            CcEditTransaction tx = _busyTransaction;
            if (tx != null)
            {
                tx.RequestCancel();
                BusyText = CcLocalization.Get("Busy_Cancel") + "...";
                return;
            }
            CancelViewBuild();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (IsBusy)
            {
                e.Handled = true;
                return;
            }
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys mods = Keyboard.Modifiers;
            bool editing = IsEditingCell();

            if (key == Key.Tab && (mods & ~ModifierKeys.Shift) == ModifierKeys.None)
            {
                if (MoveTab((mods & ModifierKeys.Shift) != 0))
                {
                    e.Handled = true;
                    return;
                }
            }
            else if (key == Key.Space && mods == ModifierKeys.None && !editing)
            {
                if (ToggleSelectedCheckBoxes())
                {
                    e.Handled = true;
                    return;
                }
            }
            else if (key == Key.Down && mods == ModifierKeys.Alt && !editing)
            {
                CcComboBoxColumn combo = CurrentCell.Column as CcComboBoxColumn;
                if (combo != null && !combo.IsEffectivelyReadOnly)
                {
                    combo.OpenDropDownOnEdit = true;
                    if (!base.BeginEdit())
                    {
                        combo.OpenDropDownOnEdit = false;
                    }
                    e.Handled = true;
                    return;
                }
            }
            base.OnPreviewKeyDown(e);
        }

        /// <summary>Tab / Shift+Tab: moves to the next editable cell (skipping read-only and button columns), wrapping rows.</summary>
        private bool MoveTab(bool backwards)
        {
            DataGridCellInfo info = CurrentCell;
            if (!info.IsValid || info.Column == null)
            {
                return false;
            }
            int row = _view.IndexOf(info.Item);
            if (row < 0)
            {
                return false;
            }
            List<CcColumn> editable = new List<CcColumn>();
            foreach (CcColumn c in GetDisplayColumns())
            {
                if (!c.IsEffectivelyReadOnly && !(c is CcButtonColumn))
                {
                    editable.Add(c);
                }
            }
            if (editable.Count == 0)
            {
                return false;
            }
            if (!CommitEdit(DataGridEditingUnit.Cell, true))
            {
                return true; // Invalid value: stay in the cell.
            }
            CommitEdit(DataGridEditingUnit.Row, true);
            int display = info.Column.DisplayIndex;
            CcColumn target = null;
            if (!backwards)
            {
                foreach (CcColumn c in editable)
                {
                    if (c.DisplayIndex > display)
                    {
                        target = c;
                        break;
                    }
                }
                if (target == null)
                {
                    if (row + 1 >= _view.Count)
                    {
                        return true;
                    }
                    row++;
                    target = editable[0];
                }
            }
            else
            {
                for (int i = editable.Count - 1; i >= 0; i--)
                {
                    if (editable[i].DisplayIndex < display)
                    {
                        target = editable[i];
                        break;
                    }
                }
                if (target == null)
                {
                    if (row == 0)
                    {
                        return true;
                    }
                    row--;
                    target = editable[editable.Count - 1];
                }
            }
            _selection.SelectSingle(row, target.DisplayIndex, false, Columns.Count - 1);
            BumpSelection();
            FocusCell(row, target);
            return true;
        }

        protected override void OnContextMenuOpening(ContextMenuEventArgs e)
        {
            if (!ShowContextMenu || IsBusy)
            {
                base.OnContextMenuOpening(e);
                return;
            }
            DependencyObject source = e.OriginalSource as DependencyObject;
            if (FindAncestor<TextBox>(source) != null || FindAncestor<ScrollBar>(source) != null || IsInsideNonGridChrome(source))
            {
                base.OnContextMenuOpening(e);
                return;
            }
            CommitPendingEdit();
            CcContextMenuArea area;
            object row = null;
            CcColumn column = null;
            DataGridColumnHeader colHeader = FindAncestor<DataGridColumnHeader>(source);
            if (colHeader != null)
            {
                area = CcContextMenuArea.ColumnHeader;
                column = colHeader.Column as CcColumn;
            }
            else if (FindAncestor<DataGridRowHeader>(source) != null)
            {
                area = CcContextMenuArea.RowHeader;
                DataGridRow r = FindAncestor<DataGridRow>(source);
                row = r == null ? null : r.Item;
            }
            else
            {
                DataGridCell cell = FindAncestor<DataGridCell>(source);
                if (cell == null)
                {
                    base.OnContextMenuOpening(e);
                    return;
                }
                area = CcContextMenuArea.Cell;
                row = cell.DataContext;
                column = cell.Column as CcColumn;
            }

            List<object> items = BuildMenuItems(area, column);
            CcContextMenuBuildingEventArgs args = new CcContextMenuBuildingEventArgs(area, row, column, items);
            EventHandler<CcContextMenuBuildingEventArgs> h = ContextMenuBuilding;
            if (h != null)
            {
                h(this, args);
            }
            e.Handled = true;
            if (args.Cancel || items.Count == 0)
            {
                return;
            }
            ContextMenu menu = new ContextMenu { PlacementTarget = source as UIElement ?? this };
            foreach (object item in items)
            {
                menu.Items.Add(item);
            }
            menu.IsOpen = true;
        }

        private List<object> BuildMenuItems(CcContextMenuArea area, CcColumn column)
        {
            List<object> items = new List<object>();
            if (area == CcContextMenuArea.ColumnHeader)
            {
                if (column != null && ShowColumnFilter && column.CanFilter)
                {
                    items.Add(MenuItem("Menu_Filter", CcCommands.OpenColumnFilter, null, column));
                    items.Add(MenuItem("Menu_ClearColumnFilter", CcCommands.ClearColumnFilter, null, column));
                }
                if (ShowColumnFilter || ShowQuickSearch || HasActiveFilter)
                {
                    items.Add(MenuItem("Menu_ClearAllFilters", CcCommands.ClearAllFilters, null, null));
                    items.Add(MenuItem("Menu_ReapplyFilter", CcCommands.ReapplyFilter, null, null));
                }
                if (column != null && AllowSorting && column.CanSort)
                {
                    AddSeparator(items);
                    items.Add(MenuItem("Menu_SortAscending", CcCommands.SortAscending, null, column));
                    items.Add(MenuItem("Menu_SortDescending", CcCommands.SortDescending, null, column));
                    items.Add(MenuItem("Menu_ClearSort", CcCommands.ClearSort, null, null));
                }
                if (ShowColumnChooser)
                {
                    AddSeparator(items);
                    MenuItem chooser = new MenuItem { Header = CcLocalization.Get("Menu_Columns") };
                    foreach (DataGridColumn dc in Columns)
                    {
                        CcColumn cc = dc as CcColumn;
                        if (cc == null)
                        {
                            continue;
                        }
                        chooser.Items.Add(new MenuItem
                        {
                            Header = cc.Header,
                            IsCheckable = false,
                            IsChecked = cc.IsVisible,
                            Command = CcCommands.ToggleColumnVisibility,
                            CommandParameter = cc,
                            CommandTarget = this,
                        });
                    }
                    items.Add(chooser);
                }
                return items;
            }

            items.Add(MenuItem("Menu_Undo", CcCommands.Undo, "Ctrl+Z", null));
            items.Add(MenuItem("Menu_Redo", CcCommands.Redo, "Ctrl+Y", null));
            AddSeparator(items);
            if (AllowClearCells)
            {
                items.Add(MenuItem("Menu_Cut", CcCommands.Cut, "Ctrl+X", null));
            }
            items.Add(MenuItem("Menu_Copy", CcCommands.Copy, "Ctrl+C", null));
            items.Add(MenuItem("Menu_Paste", CcCommands.Paste, "Ctrl+V", null));
            if (area == CcContextMenuArea.Cell)
            {
                items.Add(MenuItem("Menu_FillDown", CcCommands.FillDown, "Ctrl+D", null));
                if (AllowClearCells)
                {
                    items.Add(MenuItem("Menu_Clear", CcCommands.ClearCells, "Del", null));
                }
            }
            if (AllowAddRows || AllowDeleteRows)
            {
                AddSeparator(items);
                if (AllowAddRows)
                {
                    items.Add(MenuItem("Menu_InsertRow", CcCommands.InsertRow, null, null));
                    items.Add(MenuItem("Menu_AddRow", CcCommands.AddRow, null, null));
                }
                if (AllowDeleteRows)
                {
                    items.Add(MenuItem("Menu_DeleteRows", CcCommands.DeleteRows, area == CcContextMenuArea.RowHeader ? "Del" : null, null));
                }
            }
            AddSeparator(items);
            items.Add(MenuItem("Menu_SelectAll", CcCommands.SelectAll, "Ctrl+A", null));
            return items;
        }

        private MenuItem MenuItem(string textKey, ICommand command, string gesture, object parameter)
        {
            return new MenuItem
            {
                Header = CcLocalization.Get(textKey),
                Command = command,
                CommandTarget = this,
                CommandParameter = parameter,
                InputGestureText = gesture ?? string.Empty,
            };
        }

        private static void AddSeparator(List<object> items)
        {
            if (items.Count > 0 && !(items[items.Count - 1] is Separator))
            {
                items.Add(new Separator());
            }
        }
    }
}
