using System;
using System.Collections.Generic;

namespace CcDataGridKit
{
    internal struct CcPasteTarget
    {
        public int Row;

        /// <summary>Index into the list of clipboard slot columns (columns whose ClipboardMode is not None).</summary>
        public int Slot;

        public string Text;
    }

    internal sealed class CcPastePlan
    {
        public CcPastePlan()
        {
            Targets = new List<CcPasteTarget>();
        }

        public List<CcPasteTarget> Targets { get; }

        public int TruncatedRows { get; set; }

        public int TruncatedColumns { get; set; }
    }

    /// <summary>
    /// Decides which cells receive which clipboard values (Excel rules):
    /// a 1x1 clipboard fills the whole selection; a selection that is an exact multiple of the clipboard size is tiled;
    /// otherwise the clipboard is pasted once at the top-left of the selection and truncated at the last row / column.
    /// </summary>
    internal static class CcPastePlanner
    {
        /// <param name="clip">Parsed clipboard rows.</param>
        /// <param name="selection">The single selected range (view rows x column display indexes).</param>
        /// <param name="viewRowCount">Number of visible rows.</param>
        /// <param name="slotDisplayIndexes">Display indexes of the clipboard slot columns, ascending.</param>
        public static CcPastePlan Plan(IList<string[]> clip, CcCellRange selection, int viewRowCount, IList<int> slotDisplayIndexes)
        {
            CcPastePlan plan = new CcPastePlan();
            int clipRows = clip.Count;
            int clipCols = 0;
            for (int i = 0; i < clipRows; i++)
            {
                clipCols = Math.Max(clipCols, clip[i].Length);
            }
            if (clipRows == 0 || clipCols == 0 || viewRowCount == 0 || slotDisplayIndexes.Count == 0)
            {
                return plan;
            }

            int startSlot = -1;
            int slotsInRange = 0;
            for (int s = 0; s < slotDisplayIndexes.Count; s++)
            {
                int d = slotDisplayIndexes[s];
                if (d >= selection.Left && startSlot < 0)
                {
                    startSlot = s;
                }
                if (d >= selection.Left && d <= selection.Right)
                {
                    slotsInRange++;
                }
            }
            if (startSlot < 0)
            {
                return plan;
            }

            int top = selection.Top;
            int bottom = Math.Min(selection.Bottom, viewRowCount - 1);
            int selRows = bottom - top + 1;

            if (clipRows == 1 && clipCols == 1)
            {
                string text = Cell(clip, 0, 0);
                for (int r = top; r <= bottom; r++)
                {
                    for (int s = 0; s < slotsInRange; s++)
                    {
                        plan.Targets.Add(new CcPasteTarget { Row = r, Slot = startSlot + s, Text = text });
                    }
                }
                return plan;
            }

            bool selectionIsLarger = selRows > 1 || slotsInRange > 1;
            if (selectionIsLarger && slotsInRange > 0 && selRows % clipRows == 0 && slotsInRange % clipCols == 0)
            {
                for (int r = 0; r < selRows; r++)
                {
                    for (int s = 0; s < slotsInRange; s++)
                    {
                        plan.Targets.Add(new CcPasteTarget { Row = top + r, Slot = startSlot + s, Text = Cell(clip, r % clipRows, s % clipCols) });
                    }
                }
                return plan;
            }

            int lastRow = top + clipRows - 1;
            int lastSlot = startSlot + clipCols - 1;
            if (lastRow >= viewRowCount)
            {
                plan.TruncatedRows = lastRow - viewRowCount + 1;
                lastRow = viewRowCount - 1;
            }
            if (lastSlot >= slotDisplayIndexes.Count)
            {
                plan.TruncatedColumns = lastSlot - slotDisplayIndexes.Count + 1;
                lastSlot = slotDisplayIndexes.Count - 1;
            }
            for (int r = top; r <= lastRow; r++)
            {
                for (int s = startSlot; s <= lastSlot; s++)
                {
                    plan.Targets.Add(new CcPasteTarget { Row = r, Slot = s, Text = Cell(clip, r - top, s - startSlot) });
                }
            }
            return plan;
        }

        private static string Cell(IList<string[]> clip, int r, int c)
        {
            string[] row = clip[r];
            return c < row.Length ? row[c] : string.Empty;
        }
    }
}
