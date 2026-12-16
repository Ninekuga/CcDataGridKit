using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        // Marked validation errors: row -> field -> message.
        private readonly Dictionary<object, Dictionary<string, string>> _errors =
            new Dictionary<object, Dictionary<string, string>>(CcReferenceComparer.Instance);

        #region Public editing API

        public void Undo()
        {
            if (!CanRunDataCommand())
            {
                return;
            }
            Engine.UndoStep();
        }

        public void Redo()
        {
            if (!CanRunDataCommand())
            {
                return;
            }
            Engine.RedoStep();
        }

        /// <summary>Creates a row with <see cref="RowFactory"/>, appends it and selects it. Returns the row.</summary>
        public object AddRow()
        {
            if (!CanRunDataCommand())
            {
                return null;
            }
            object row = Engine.CreateRow();
            ExecuteRowInsert(new List<object> { row }, Engine.Source.Count, CcChangeSource.AddRows);
            return row;
        }

        /// <summary>Inserts a new row before the current row (source order). Returns the row.</summary>
        public object InsertRow()
        {
            if (!CanRunDataCommand())
            {
                return null;
            }
            object row = Engine.CreateRow();
            int index = Engine.Source.Count;
            object current = CurrentCell.IsValid ? CurrentCell.Item : null;
            if (current != null)
            {
                int si = Engine.IndexOfSource(current);
                if (si >= 0)
                {
                    index = si;
                }
            }
            ExecuteRowInsert(new List<object> { row }, index, CcChangeSource.AddRows);
            return row;
        }

        /// <summary>Removes rows (one undo step).</summary>
        public void RemoveRows(IEnumerable<object> rows)
        {
            if (!CanRunDataCommand())
            {
                return;
            }
            CcChangeSet set = Engine.BuildRemoveRows(rows, CcChangeSource.DeleteRows);
            if (!set.IsEmpty)
            {
                Engine.Execute(set);
            }
        }

        /// <summary>Moves rows before <paramref name="targetRow"/> (null = to the end). Not allowed while sorted.</summary>
        public void MoveRows(IList<object> rows, object targetRow)
        {
            if (!CanRunDataCommand() || IsSorted)
            {
                return;
            }
            CcChangeSet set = Engine.BuildMoveRows(rows, targetRow);
            if (!set.IsEmpty)
            {
                Engine.Execute(set);
            }
        }

        /// <summary>Returns marked errors and errors reported by rows implementing INotifyDataErrorInfo.</summary>
        public IList<CcCellError> GetErrors()
        {
            List<CcCellError> list = new List<CcCellError>();
            foreach (KeyValuePair<object, Dictionary<string, string>> row in _errors)
            {
                foreach (KeyValuePair<string, string> f in row.Value)
                {
                    list.Add(new CcCellError(row.Key, f.Key, f.Value));
                }
            }
            HashSet<string> fields = new HashSet<string>(StringComparer.Ordinal);
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null && !string.IsNullOrEmpty(cc.Field))
                {
                    fields.Add(cc.Field);
                }
            }
            foreach (object row in Engine.Source)
            {
                INotifyDataErrorInfo info = row as INotifyDataErrorInfo;
                if (info == null || !info.HasErrors)
                {
                    continue;
                }
                foreach (string field in fields)
                {
                    System.Collections.IEnumerable errs = info.GetErrors(field);
                    if (errs == null)
                    {
                        continue;
                    }
                    foreach (object err in errs)
                    {
                        if (err != null)
                        {
                            list.Add(new CcCellError(row, field, err.ToString()));
                        }
                    }
                }
            }
            return list;
        }

        /// <summary>The marked validation error of a cell, or null.</summary>
        public string GetCellError(object row, string field)
        {
            Dictionary<string, string> map;
            string message;
            if (row != null && field != null && _errors.TryGetValue(row, out map) && map.TryGetValue(field, out message))
            {
                return message;
            }
            return null;
        }

        #endregion

        #region Cell commit (called by columns)

        internal bool CommitCellText(object row, CcColumn column, string text, FrameworkElement editor)
        {
            if (row == null || column.IsEffectivelyReadOnly)
            {
                return true;
            }
            object value;
            string error;
            if (!column.GetFormat().TryParse(row, text, out value, out error))
            {
                ShowEditorError(editor, error);
                return false;
            }
            return CommitCellValue(row, column, value, editor);
        }

        internal bool CommitCellValue(object row, CcColumn column, object value, FrameworkElement editor)
        {
            IColumnAccessor accessor = column.Accessor;
            if (row == null || accessor == null || column.IsEffectivelyReadOnly || IsBusy)
            {
                // Nothing that can be written (row unknown, read-only or busy): end the edit without a change.
                return true;
            }
            object converted;
            string error;
            if (!CcConvert.TryChangeType(value, accessor.ValueType, column.GetFormat().Culture, out converted, out error))
            {
                ShowEditorError(editor, error);
                return false;
            }
            error = ValidateReject(row, accessor, converted);
            if (error != null)
            {
                ShowEditorError(editor, error);
                return false;
            }
            object old = accessor.Get(row);
            if (Equals(old, converted))
            {
                return true;
            }
            CcChangeSet set = new CcChangeSet(CcChangeSource.User);
            set.Ops.Add(CcOp.Set(row, accessor, old, converted));
            try
            {
                Engine.Execute(set);
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException || ex is StackOverflowException))
            {
                // A throwing property setter must not take the host application down from inside WPF's commit
                // pipeline: report it on the editor and keep the cell in edit mode.
                ShowEditorError(editor, ex.Message);
                return false;
            }
            return true;
        }

        internal void ToggleCheckBoxFromClick(object row, CcCheckBoxColumn column)
        {
            if (IsBusy || column.IsEffectivelyReadOnly || row == null)
            {
                return;
            }
            CommitPendingEdit();
            int r = _view.IndexOf(row);
            if (r >= 0 && !_selection.Contains(r, column.DisplayIndex))
            {
                _selection.SelectSingle(r, column.DisplayIndex, false, Columns.Count - 1);
                BumpSelection();
            }
            IColumnAccessor accessor = column.Accessor;
            object old = accessor.Get(row);
            bool newValue = !(old is bool && (bool)old);
            CcChangeSet set = new CcChangeSet(CcChangeSource.User);
            set.Ops.Add(CcOp.Set(row, accessor, old, newValue));
            Engine.Execute(set);
        }

        /// <summary>Space key: sets every selected check box to the inverse of the current cell (one undo step).</summary>
        internal bool ToggleSelectedCheckBoxes()
        {
            DataGridCellInfo current = CurrentCell;
            CcCheckBoxColumn currentColumn = current.Column as CcCheckBoxColumn;
            if (!current.IsValid || currentColumn == null || currentColumn.IsEffectivelyReadOnly || !CanRunDataCommand())
            {
                return false;
            }
            object currentValue = currentColumn.Accessor.Get(current.Item);
            bool target = !(currentValue is bool && (bool)currentValue);
            CcChangeSet set = new CcChangeSet(CcChangeSource.User);
            ForEachSelectedCell((row, column) =>
            {
                CcCheckBoxColumn cb = column as CcCheckBoxColumn;
                if (cb == null || cb.IsEffectivelyReadOnly)
                {
                    return;
                }
                object old = cb.Accessor.Get(row);
                if (!Equals(old, target))
                {
                    set.Ops.Add(CcOp.Set(row, cb.Accessor, old, target));
                }
            });
            if (set.IsEmpty && !Equals(currentValue, target))
            {
                set.Ops.Add(CcOp.Set(current.Item, currentColumn.Accessor, currentValue, target));
            }
            Engine.Execute(set);
            return true;
        }

        #endregion

        #region Batch commands

        /// <summary>Ctrl+D: copies the first row of the selection to the other rows (or the row above for a single row).</summary>
        public void FillDown()
        {
            if (!CanRunDataCommand())
            {
                return;
            }
            if (_selection.Ranges.Count != 1)
            {
                ShowStatus(CcLocalization.Get("Status_MultiSelectionNotSupported"));
                return;
            }
            CcCellRange range = _selection.Ranges[0];
            int sourceRow = range.RowCount == 1 ? range.Top - 1 : range.Top;
            int firstTarget = range.RowCount == 1 ? range.Top : range.Top + 1;
            if (sourceRow < 0)
            {
                return;
            }
            CcChangeSet set = new CcChangeSet(CcChangeSource.FillDown);
            int rejected = 0;
            foreach (CcColumn column in ColumnsInRange(range))
            {
                if (column.IsEffectivelyReadOnly || column is CcButtonColumn)
                {
                    continue;
                }
                IColumnAccessor accessor = column.Accessor;
                object value = accessor.Get(_view[sourceRow]);
                for (int r = firstTarget; r <= range.Bottom; r++)
                {
                    object row = _view[r];
                    object old = accessor.Get(row);
                    if (Equals(old, value))
                    {
                        continue;
                    }
                    if (ValidateReject(row, accessor, value) != null)
                    {
                        rejected++;
                        continue;
                    }
                    set.Ops.Add(CcOp.Set(row, accessor, old, value));
                }
            }
            Engine.Execute(set);
            if (rejected > 0)
            {
                ShowStatus(CcLocalization.Format("Status_ValidationFailed", rejected));
            }
        }

        /// <summary>Delete key on cells: writes the clear value of each column type (one undo step).</summary>
        public void ClearSelectedCells()
        {
            if (!CanRunDataCommand() || _selection.IsEmpty)
            {
                return;
            }
            CcChangeSet set = new CcChangeSet(CcChangeSource.Clear);
            int rejected = 0;
            HashSet<long> seen = _selection.Ranges.Count > 1 ? new HashSet<long>() : null;
            ForEachSelectedCell((row, column) =>
            {
                if (column.IsEffectivelyReadOnly || column is CcButtonColumn)
                {
                    return;
                }
                IColumnAccessor accessor = column.Accessor;
                object clear = CcConvert.GetClearValue(accessor.ValueType);
                object old = accessor.Get(row);
                if (Equals(old, clear))
                {
                    return;
                }
                if (ValidateReject(row, accessor, clear) != null)
                {
                    rejected++;
                    return;
                }
                set.Ops.Add(CcOp.Set(row, accessor, old, clear));
            }, seen);
            Engine.Execute(set);
            if (rejected > 0)
            {
                ShowStatus(CcLocalization.Format("Status_ValidationFailed", rejected));
            }
        }

        public void DeleteSelectedRows()
        {
            if (!CanRunDataCommand() || _selection.IsEmpty)
            {
                return;
            }
            List<object> rows = new List<object>();
            foreach (int r in _selection.GetSelectedRows())
            {
                if (r < _view.Count)
                {
                    rows.Add(_view[r]);
                }
            }
            RemoveRows(rows);
        }

        private void ExecuteRowInsert(List<object> rows, int index, CcChangeSource source)
        {
            CcChangeSet set = Engine.BuildInsertRows(rows, index, source);
            if (Engine.Execute(set))
            {
                int r = _view.IndexOf(rows[0]);
                DataGridColumn first = FirstEditableColumn() ?? FirstVisibleColumn();
                if (r >= 0 && first != null)
                {
                    _selection.SelectSingle(r, first.DisplayIndex, false, Columns.Count - 1);
                    BumpSelection();
                    FocusCell(r, first);
                }
            }
        }

        private DataGridColumn FirstEditableColumn()
        {
            for (int i = 0; i < Columns.Count; i++)
            {
                CcColumn c = ColumnFromDisplayIndex(i) as CcColumn;
                if (c != null && c.Visibility == Visibility.Visible && !c.IsEffectivelyReadOnly)
                {
                    return c;
                }
            }
            return null;
        }

        /// <summary>Visits every selected cell once per range (and once overall when <paramref name="seen"/> is given).</summary>
        private void ForEachSelectedCell(Action<object, CcColumn> action, HashSet<long> seen = null)
        {
            foreach (CcCellRange range in _selection.Ranges)
            {
                List<CcColumn> columns = ColumnsInRange(range);
                int bottom = Math.Min(range.Bottom, _view.Count - 1);
                for (int r = range.Top; r <= bottom; r++)
                {
                    object row = _view[r];
                    foreach (CcColumn column in columns)
                    {
                        if (seen != null && !seen.Add(((long)r << 16) | (uint)column.DisplayIndex))
                        {
                            continue;
                        }
                        action(row, column);
                    }
                }
            }
        }

        /// <summary>Visible CcColumns whose display index lies in the range, in display order.</summary>
        private List<CcColumn> ColumnsInRange(CcCellRange range)
        {
            List<CcColumn> list = new List<CcColumn>();
            int right = Math.Min(range.Right, Columns.Count - 1);
            for (int d = range.Left; d <= right; d++)
            {
                CcColumn c = ColumnFromDisplayIndex(d) as CcColumn;
                if (c != null && c.Visibility == Visibility.Visible && c.Accessor != null)
                {
                    list.Add(c);
                }
            }
            return list;
        }

        #endregion

        #region Validation

        /// <summary>Reject-mode formats per field, captured on the UI thread when a transaction starts.</summary>
        private volatile Dictionary<string, List<CcValueFormat>> _rejectSnapshot;

        private Dictionary<string, List<CcValueFormat>> BuildRejectSnapshot()
        {
            Dictionary<string, List<CcValueFormat>> map = new Dictionary<string, List<CcValueFormat>>(StringComparer.Ordinal);
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc == null || cc.ValidationMode != CcValidationMode.Reject || string.IsNullOrEmpty(cc.Field))
                {
                    continue;
                }
                List<CcValueFormat> list;
                if (!map.TryGetValue(cc.Field, out list))
                {
                    list = new List<CcValueFormat>();
                    map.Add(cc.Field, list);
                }
                list.Add(cc.GetFormat());
            }
            return map;
        }

        /// <summary>Returns the first error of a Reject-mode column bound to the field, or null. Safe on any thread.</summary>
        internal string ValidateReject(object row, IColumnAccessor accessor, object value)
        {
            string field = accessor.Field;
            if (!Dispatcher.CheckAccess())
            {
                Dictionary<string, List<CcValueFormat>> snapshot = _rejectSnapshot;
                List<CcValueFormat> formats;
                if (snapshot == null || !snapshot.TryGetValue(field, out formats))
                {
                    return null;
                }
                foreach (CcValueFormat format in formats)
                {
                    string error = format.Validate(row, value);
                    if (error != null)
                    {
                        return error;
                    }
                }
                return null;
            }
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc == null || cc.ValidationMode != CcValidationMode.Reject || !string.Equals(cc.Field, field, StringComparison.Ordinal))
                {
                    continue;
                }
                string error = cc.GetFormat().Validate(row, value);
                if (error != null)
                {
                    return error;
                }
            }
            return null;
        }

        /// <summary>Re-validates Mark-mode columns for the fields changed by a change set.</summary>
        private void UpdateMarkedErrors(CcChangeSet set)
        {
            List<CcColumn> markColumns = null;
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null && cc.ValidationMode == CcValidationMode.Mark && cc.Accessor != null)
                {
                    if (markColumns == null)
                    {
                        markColumns = new List<CcColumn>();
                    }
                    markColumns.Add(cc);
                }
            }
            bool changed = false;
            foreach (CcOp op in set.Ops)
            {
                if (op.Kind == CcOpKind.RemoveRow || op.Kind == CcOpKind.InsertRow)
                {
                    // Errors of removed rows are kept so they reappear on undo; GetErrors filters nothing here by design.
                    continue;
                }
                if (op.Kind != CcOpKind.SetValue || markColumns == null)
                {
                    continue;
                }
                foreach (CcColumn column in markColumns)
                {
                    if (!string.Equals(column.Field, op.Accessor.Field, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    string error = column.GetFormat().Validate(op.Row, op.Accessor.Get(op.Row));
                    changed |= SetMarkedError(op.Row, column.Field, error);
                }
            }
            if (changed)
            {
                BumpErrors();
            }
        }

        private bool SetMarkedError(object row, string field, string error)
        {
            Dictionary<string, string> map;
            if (error == null)
            {
                if (_errors.TryGetValue(row, out map) && map.Remove(field))
                {
                    if (map.Count == 0)
                    {
                        _errors.Remove(row);
                    }
                    return true;
                }
                return false;
            }
            if (!_errors.TryGetValue(row, out map))
            {
                map = new Dictionary<string, string>(StringComparer.Ordinal);
                _errors.Add(row, map);
            }
            string old;
            if (map.TryGetValue(field, out old) && old == error)
            {
                return false;
            }
            map[field] = error;
            return true;
        }

        private void BumpErrors()
        {
            ErrorVersion = unchecked(ErrorVersion + 1);
        }

        private void ShowEditorError(FrameworkElement editor, string error)
        {
            if (editor != null)
            {
                ToolTip tip = new ToolTip { Content = error, PlacementTarget = editor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                ToolTipService.SetToolTip(editor, tip);
                Control control = editor as Control;
                if (control != null && ErrorBrush != null)
                {
                    control.BorderBrush = ErrorBrush;
                    control.BorderThickness = new Thickness(1);
                }
                tip.IsOpen = true;
                DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    tip.IsOpen = false;
                };
                timer.Start();
            }
            ShowStatus(error);
        }

        #endregion

        #region Engine notifications

        private void OnEngineApplied(object sender, CcAppliedEventArgs e)
        {
            CcChangeSet set = e.Set;
            bool inverse = e.Kind == CcApplyKind.Undo;
            List<object> added = null;
            List<object> removed = null;
            bool hasMoves = false;
            foreach (CcOp op in set.Ops)
            {
                switch (op.Kind)
                {
                    case CcOpKind.InsertRow:
                        if (inverse)
                        {
                            (removed ?? (removed = new List<object>())).Add(op.Row);
                        }
                        else if (op.Index >= 0)
                        {
                            (added ?? (added = new List<object>())).Add(op.Row);
                        }
                        break;
                    case CcOpKind.RemoveRow:
                        if (op.Index < 0)
                        {
                            break;
                        }
                        if (inverse)
                        {
                            (added ?? (added = new List<object>())).Add(op.Row);
                        }
                        else
                        {
                            (removed ?? (removed = new List<object>())).Add(op.Row);
                        }
                        break;
                    case CcOpKind.MoveRow:
                        hasMoves = true;
                        break;
                }
            }

            if (added != null || removed != null || hasMoves)
            {
                UpdateViewForRowChanges(added, removed);
            }
            else if (Engine.RowType != null && !typeof(INotifyPropertyChanged).IsAssignableFrom(Engine.RowType))
            {
                RefreshRealizedCells();
            }

            UpdateMarkedErrors(set);

            if (e.Kind != CcApplyKind.Do)
            {
                SelectAffectedCells(set);
            }

            EventHandler<CcDataChangedEventArgs> changed = DataChanged;
            if (changed != null)
            {
                CcChangeSource source = e.Kind == CcApplyKind.Undo ? CcChangeSource.Undo : (e.Kind == CcApplyKind.Redo ? CcChangeSource.Redo : set.Source);
                changed(this, new CcDataChangedEventArgs(source, new CcCellChangeList(set.Ops, inverse),
                    (IReadOnlyList<object>)added ?? new object[0], (IReadOnlyList<object>)removed ?? new object[0]));
            }
            if (added != null && RowsAdded != null)
            {
                RowsAdded(this, new CcRowsEventArgs(added, set.Source));
            }
            if (removed != null && RowsRemoved != null)
            {
                RowsRemoved(this, new CcRowsEventArgs(removed, set.Source));
            }
        }

        /// <summary>
        /// Keeps the current filter membership (Q15: no automatic re-filtering): removed rows leave the view and added
        /// rows always become visible. Without sorting the view follows the source order.
        /// </summary>
        private void UpdateViewForRowChanges(List<object> added, List<object> removed)
        {
            CommitPendingEdit();
            HashSet<object> removedSet = removed == null ? null : new HashSet<object>(removed, CcReferenceComparer.Instance);
            List<object> rows;
            if (_sortColumns.Count == 0)
            {
                HashSet<object> member = new HashSet<object>(_view.Rows, CcReferenceComparer.Instance);
                if (added != null)
                {
                    member.UnionWith(added);
                }
                rows = new List<object>(member.Count);
                foreach (object r in Engine.Source)
                {
                    if (member.Contains(r) && (removedSet == null || !removedSet.Contains(r)))
                    {
                        rows.Add(r);
                    }
                }
            }
            else
            {
                rows = new List<object>(_view.Count + (added == null ? 0 : added.Count));
                foreach (object r in _view.Rows)
                {
                    if (removedSet == null || !removedSet.Contains(r))
                    {
                        rows.Add(r);
                    }
                }
                if (added != null)
                {
                    HashSet<object> present = new HashSet<object>(rows, CcReferenceComparer.Instance);
                    foreach (object r in added)
                    {
                        if (Engine.IndexOfSource(r) >= 0 && present.Add(r))
                        {
                            rows.Add(r);
                        }
                    }
                }
            }
            SetView(rows);
        }

        /// <summary>After undo / redo: selects the affected cells that are visible and reports hidden ones.</summary>
        private void SelectAffectedCells(CcChangeSet set)
        {
            int top = int.MaxValue, bottom = -1, left = int.MaxValue, right = -1;
            HashSet<object> hidden = null;
            Dictionary<string, List<int>> fieldColumns = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc == null || string.IsNullOrEmpty(cc.Field) || cc.Visibility != Visibility.Visible)
                {
                    continue;
                }
                List<int> list;
                if (!fieldColumns.TryGetValue(cc.Field, out list))
                {
                    list = new List<int>();
                    fieldColumns.Add(cc.Field, list);
                }
                list.Add(cc.DisplayIndex);
            }
            foreach (CcOp op in set.Ops)
            {
                int r = _view.IndexOf(op.Row);
                if (r < 0)
                {
                    if (op.Kind == CcOpKind.SetValue && Engine.IndexOfSource(op.Row) >= 0)
                    {
                        (hidden ?? (hidden = new HashSet<object>(CcReferenceComparer.Instance))).Add(op.Row);
                    }
                    continue;
                }
                top = Math.Min(top, r);
                bottom = Math.Max(bottom, r);
                List<int> cols;
                if (op.Kind == CcOpKind.SetValue && fieldColumns.TryGetValue(op.Accessor.Field, out cols))
                {
                    foreach (int d in cols)
                    {
                        left = Math.Min(left, d);
                        right = Math.Max(right, d);
                    }
                }
                else
                {
                    left = 0;
                    right = Math.Max(right, Columns.Count - 1);
                }
            }
            if (bottom >= 0 && right >= 0)
            {
                _selection.SetRanges(new[] { new CcCellRange(top, left, bottom, right) }, top, left);
                BumpSelection();
                DataGridColumn column = ColumnFromDisplayIndex(left);
                ScrollIntoView(_view[top], column);
            }
            if (hidden != null)
            {
                ShowStatus(CcLocalization.Format("Status_UndoHidden", hidden.Count));
            }
        }

        private void OnEngineHistoryCleared(object sender, CcUndoClearReason reason)
        {
            UpdateUndoState();
            if (reason == CcUndoClearReason.ExternalChange && Engine.Source.Count > 0)
            {
                if (Engine.RowType != null && !typeof(INotifyPropertyChanged).IsAssignableFrom(Engine.RowType))
                {
                    RefreshRealizedCells();
                }
            }
            else if (reason == CcUndoClearReason.LimitExceeded)
            {
                ShowStatus(CcLocalization.Get("Status_LimitExceeded"));
            }
            EventHandler<CcUndoHistoryClearedEventArgs> h = UndoHistoryCleared;
            if (h != null)
            {
                h(this, new CcUndoHistoryClearedEventArgs(reason));
            }
        }

        private void OnEngineExternalCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            // Rows were added or removed outside the grid: rebuild the view from the source.
            CommitPendingEdit();
            ReapplyFilter();
        }

        private bool OnEngineLimitExceeding(long cells)
        {
            EventHandler<CcLimitExceedingEventArgs> h = UndoLimitExceeding;
            if (h == null)
            {
                return false;
            }
            CcLimitExceedingEventArgs args = new CcLimitExceedingEventArgs(cells, MaxUndoCells);
            h(this, args);
            return args.Cancel;
        }

        private void OnTransactionStarted(object sender, CcEditTransaction tx)
        {
            CommitPendingEdit();
            SetBusy(true, CcLocalization.Get("Busy_Working"), true);
            _busyTransaction = tx;
            EventHandler<CcTransactionEventArgs> h = TransactionStarted;
            if (h != null)
            {
                h(this, new CcTransactionEventArgs(tx));
            }
        }

        private void OnTransactionEnded(object sender, CcEditTransaction tx)
        {
            _busyTransaction = null;
            SetBusy(false, null, false);
            EventHandler<CcTransactionEventArgs> h = TransactionEnded;
            if (h != null)
            {
                h(this, new CcTransactionEventArgs(tx));
            }
        }

        private void OnTransactionProgress(object sender, CcEditTransaction tx)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (!ReferenceEquals(_busyTransaction, tx))
                {
                    return;
                }
                double p = tx.Progress;
                BusyIsIndeterminate = double.IsNaN(p);
                BusyProgress = double.IsNaN(p) ? 0 : Math.Max(0, Math.Min(1, p)) * 100;
                if (!string.IsNullOrEmpty(tx.ProgressText))
                {
                    BusyText = tx.ProgressText;
                }
            }));
        }

        private CcEditTransaction _busyTransaction;

        #endregion

        internal bool CanRunDataCommand()
        {
            return !IsBusy && !Engine.IsTransactionActive;
        }

        /// <summary>Commits a pending cell edit; cancels it when the value is invalid.</summary>
        internal void CommitPendingEdit()
        {
            try
            {
                if (!CommitEdit(DataGridEditingUnit.Cell, true))
                {
                    CancelEdit(DataGridEditingUnit.Cell);
                }
                if (!CommitEdit(DataGridEditingUnit.Row, true))
                {
                    CancelEdit(DataGridEditingUnit.Row);
                }
            }
            catch (InvalidOperationException)
            {
                // The grid may not be ready (no template yet); nothing to commit.
            }
        }
    }
}
