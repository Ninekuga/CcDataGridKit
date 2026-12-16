using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        private const int MaxIssueDetails = 10000;

        /// <summary>Copies the selection as tab-separated text. Returns false when nothing was copied.</summary>
        public bool CopySelection()
        {
            string text = GetSelectionText();
            if (text == null)
            {
                return false;
            }
            if (!TrySetClipboardText(text))
            {
                ShowStatus(CcLocalization.Get("Status_ClipboardUnavailable"));
                return false;
            }
            return true;
        }

        /// <summary>Copy followed by clearing the copied cells (requires AllowClearCells).</summary>
        public void CutSelection()
        {
            if (!AllowClearCells || !CanRunDataCommand())
            {
                return;
            }
            if (CopySelection())
            {
                ClearSelectedCells();
            }
        }

        /// <summary>Returns the selection as tab-separated text, or null when it cannot be copied.</summary>
        public string GetSelectionText()
        {
            if (_selection.IsEmpty || _view.Count == 0)
            {
                return null;
            }
            if (_selection.Ranges.Count != 1)
            {
                ShowStatus(CcLocalization.Get("Status_MultiSelectionNotSupported"));
                return null;
            }
            CcCellRange range = _selection.Ranges[0];
            List<CcColumn> columns = new List<CcColumn>();
            foreach (CcColumn c in ColumnsInRange(range))
            {
                if (c.ClipboardMode != CcClipboardMode.None)
                {
                    columns.Add(c);
                }
            }
            if (columns.Count == 0)
            {
                return null;
            }
            int bottom = Math.Min(range.Bottom, _view.Count - 1);
            long cells = (long)(bottom - range.Top + 1) * columns.Count;
            if (cells > CopyCellLimit)
            {
                EventHandler<CcLimitExceedingEventArgs> h = CopyLimitExceeding;
                if (h != null)
                {
                    CcLimitExceedingEventArgs args = new CcLimitExceedingEventArgs(cells, CopyCellLimit);
                    h(this, args);
                    if (args.Cancel)
                    {
                        ShowStatus(CcLocalization.Get("Status_CopyCancelled"));
                        return null;
                    }
                }
            }
            CcValueFormat[] formats = new CcValueFormat[columns.Count];
            IColumnAccessor[] accessors = new IColumnAccessor[columns.Count];
            for (int i = 0; i < columns.Count; i++)
            {
                formats[i] = columns[i].GetFormat();
                accessors[i] = columns[i].Accessor;
            }
            StringBuilder sb = new StringBuilder((int)Math.Min(int.MaxValue / 2, cells * 8));
            for (int r = range.Top; r <= bottom; r++)
            {
                object row = _view[r];
                for (int c = 0; c < columns.Count; c++)
                {
                    if (c > 0)
                    {
                        sb.Append('\t');
                    }
                    CcTsv.AppendField(sb, formats[c].Format(row, accessors[c].Get(row)));
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Pastes clipboard text into the selection (Excel rules, one undo step).</summary>
        public void PasteFromClipboard()
        {
            if (!CanRunDataCommand())
            {
                return;
            }
            string text = TryGetClipboardText();
            if (string.IsNullOrEmpty(text))
            {
                ShowStatus(CcLocalization.Get("Status_ClipboardEmpty"));
                return;
            }
            PasteText(text);
        }

        /// <summary>Pastes tab-separated text into the current selection.</summary>
        public CcPasteCompletedEventArgs PasteText(string text)
        {
            if (!CanRunDataCommand() || _view.Count == 0)
            {
                return null;
            }
            CommitPendingEdit();
            if (_selection.IsEmpty)
            {
                DataGridCellInfo current = CurrentCell;
                if (!current.IsValid || current.Column == null)
                {
                    return null;
                }
                int cr = _view.IndexOf(current.Item);
                if (cr < 0)
                {
                    return null;
                }
                _selection.SelectSingle(cr, current.Column.DisplayIndex, false, Columns.Count - 1);
            }
            if (_selection.Ranges.Count != 1)
            {
                ShowStatus(CcLocalization.Get("Status_MultiSelectionNotSupported"));
                return null;
            }

            List<string[]> clip = CcTsv.Parse(text);
            List<CcColumn> slots = new List<CcColumn>();
            List<int> slotIndexes = new List<int>();
            foreach (CcColumn c in GetDisplayColumns())
            {
                if (c.ClipboardMode != CcClipboardMode.None)
                {
                    slots.Add(c);
                    slotIndexes.Add(c.DisplayIndex);
                }
            }
            CcCellRange range = _selection.Ranges[0];
            CcPastePlan plan = CcPastePlanner.Plan(clip, range, _view.Count, slotIndexes);

            CcValueFormat[] formats = new CcValueFormat[slots.Count];
            for (int i = 0; i < slots.Count; i++)
            {
                formats[i] = slots[i].GetFormat();
            }
            CcChangeSet set = new CcChangeSet(CcChangeSource.Paste);
            List<CcCellIssue> issues = new List<CcCellIssue>();
            int pasted = 0, failed = 0, skipped = 0;
            int minRow = int.MaxValue, maxRow = -1, minSlot = int.MaxValue, maxSlot = -1;
            foreach (CcPasteTarget t in plan.Targets)
            {
                minRow = Math.Min(minRow, t.Row);
                maxRow = Math.Max(maxRow, t.Row);
                minSlot = Math.Min(minSlot, t.Slot);
                maxSlot = Math.Max(maxSlot, t.Slot);
                CcColumn column = slots[t.Slot];
                if (!column.IsPasteTarget || column.Accessor == null)
                {
                    skipped++;
                    continue;
                }
                object row = _view[t.Row];
                object value;
                string error;
                if (!formats[t.Slot].TryParse(row, t.Text, out value, out error))
                {
                    failed++;
                    if (issues.Count < MaxIssueDetails)
                    {
                        issues.Add(new CcCellIssue(row, column, t.Text, error));
                    }
                    continue;
                }
                IColumnAccessor accessor = column.Accessor;
                error = ValidateReject(row, accessor, value);
                if (error != null)
                {
                    failed++;
                    if (issues.Count < MaxIssueDetails)
                    {
                        issues.Add(new CcCellIssue(row, column, t.Text, error));
                    }
                    continue;
                }
                pasted++;
                object old = accessor.Get(row);
                if (!Equals(old, value))
                {
                    set.Ops.Add(CcOp.Set(row, accessor, old, value));
                }
            }

            bool cancelled = !Engine.Execute(set);
            if (!cancelled && maxRow >= 0)
            {
                _selection.SetRanges(new[] { new CcCellRange(minRow, slotIndexes[minSlot], maxRow, slotIndexes[maxSlot]) }, minRow, slotIndexes[minSlot]);
                BumpSelection();
            }

            CcPasteCompletedEventArgs result = new CcPasteCompletedEventArgs(cancelled ? 0 : pasted, failed, skipped, plan.TruncatedRows, plan.TruncatedColumns, issues, cancelled);
            if (!cancelled && (failed > 0 || plan.TruncatedRows > 0 || plan.TruncatedColumns > 0 || skipped > 0))
            {
                ShowStatus(CcLocalization.Format("Status_PasteSummary", pasted, failed, skipped, plan.TruncatedRows, plan.TruncatedColumns), issues);
            }
            EventHandler<CcPasteCompletedEventArgs> h = PasteCompleted;
            if (h != null)
            {
                h(this, result);
            }
            return result;
        }

        private static bool TrySetClipboardText(string text)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    Clipboard.SetDataObject(text, true);
                    return true;
                }
                catch (COMException)
                {
                    Thread.Sleep(50);
                }
                catch (ExternalException)
                {
                    Thread.Sleep(50);
                }
            }
            return false;
        }

        private static string TryGetClipboardText()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    return Clipboard.ContainsText() ? Clipboard.GetText() : null;
                }
                catch (COMException)
                {
                    Thread.Sleep(50);
                }
                catch (ExternalException)
                {
                    Thread.Sleep(50);
                }
            }
            return null;
        }
    }
}
