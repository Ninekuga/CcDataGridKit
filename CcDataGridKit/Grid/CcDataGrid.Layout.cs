using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        /// <summary>Serializes the column order, widths and visibility as XML. Columns are identified by EffectiveKey.</summary>
        public string GetLayout()
        {
            XElement root = new XElement("CcDataGridLayout", new XAttribute("Version", 1));
            foreach (DataGridColumn c in Columns.OrderBy(c => c.DisplayIndex))
            {
                CcColumn cc = c as CcColumn;
                if (cc == null)
                {
                    continue;
                }
                XElement e = new XElement("Column",
                    new XAttribute("Key", cc.EffectiveKey),
                    new XAttribute("DisplayIndex", cc.DisplayIndex),
                    new XAttribute("Visible", cc.IsVisible));
                if (!cc.Width.IsAuto && !cc.Width.IsSizeToCells && !cc.Width.IsSizeToHeader && !cc.Width.IsStar)
                {
                    e.Add(new XAttribute("Width", cc.ActualWidth.ToString("R", CultureInfo.InvariantCulture)));
                }
                root.Add(e);
            }
            return root.ToString();
        }

        /// <summary>Restores a layout produced by <see cref="GetLayout"/>. Unknown keys are ignored.</summary>
        public void ApplyLayout(string layout)
        {
            if (string.IsNullOrWhiteSpace(layout))
            {
                return;
            }
            XElement root = XElement.Parse(layout);
            List<KeyValuePair<CcColumn, int>> order = new List<KeyValuePair<CcColumn, int>>();
            foreach (XElement e in root.Elements("Column"))
            {
                string key = (string)e.Attribute("Key");
                CcColumn column = FindColumnByKey(key);
                if (column == null)
                {
                    continue;
                }
                XAttribute visible = e.Attribute("Visible");
                if (visible != null)
                {
                    column.IsVisible = (bool)visible;
                }
                XAttribute width = e.Attribute("Width");
                double w;
                if (width != null && double.TryParse(width.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out w) && w > 0)
                {
                    column.Width = new DataGridLength(w);
                }
                XAttribute index = e.Attribute("DisplayIndex");
                if (index != null)
                {
                    order.Add(new KeyValuePair<CcColumn, int>(column, (int)index));
                }
            }
            foreach (KeyValuePair<CcColumn, int> kv in order.OrderBy(kv => kv.Value))
            {
                int target = Math.Max(0, Math.Min(Columns.Count - 1, kv.Value));
                kv.Key.DisplayIndex = target;
            }
            _selection.Clear();
            BumpSelection();
        }

        private CcColumn FindColumnByKey(string key)
        {
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null && string.Equals(cc.EffectiveKey, key, StringComparison.Ordinal))
                {
                    return cc;
                }
            }
            return null;
        }
    }
}
