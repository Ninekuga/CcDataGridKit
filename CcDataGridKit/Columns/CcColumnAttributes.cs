using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Windows;

namespace CcDataGridKit
{
    /// <summary>Describes a POCO property as a grid column (used when GenerateColumnsFromAttributes is true).</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class CcColumnAttribute : Attribute
    {
        public CcColumnAttribute()
        {
            Order = int.MaxValue;
            ClipboardMode = CcClipboardMode.CopyAndPaste;
            CanFilter = true;
            Width = double.NaN;
        }

        public string Header { get; set; }

        public int Order { get; set; }

        public bool IsReadOnly { get; set; }

        public CcClipboardMode ClipboardMode { get; set; }

        public bool CanFilter { get; set; }

        public bool CanSort { get; set; }

        public double Width { get; set; }

        /// <summary>.NET format string for numeric columns.</summary>
        public string Format { get; set; }
    }

    /// <summary>Generates an additional (or the only) hexadecimal column for an integer property.</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CcHexAttribute : Attribute
    {
        public CcHexAttribute()
        {
            Prefix = "0x";
            PadWidth = -1;
            UpperCase = true;
        }

        public string Header { get; set; }

        public string Prefix { get; set; }

        /// <summary>-1 = pad to the type width (default), 0 = no padding, N = pad to N digits.</summary>
        public int PadWidth { get; set; }

        public bool UpperCase { get; set; }

        /// <summary>When true the decimal column is generated as well, followed by the hexadecimal one.</summary>
        public bool AlsoShowDecimal { get; set; }
    }

    /// <summary>Excludes a property from generated columns.</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CcColumnIgnoreAttribute : Attribute
    {
    }

    /// <summary>Builds columns from public properties and CcDataGridKit attributes.</summary>
    public static class CcColumnGenerator
    {
        public static IList<CcColumn> Generate(Type rowType)
        {
            List<KeyValuePair<int, CcColumn>> result = new List<KeyValuePair<int, CcColumn>>();
            if (rowType == null)
            {
                return new List<CcColumn>();
            }
            PropertyInfo[] props = rowType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            int seq = 0;
            foreach (PropertyInfo p in props)
            {
                if (p.GetIndexParameters().Length > 0 || p.GetGetMethod() == null || p.IsDefined(typeof(CcColumnIgnoreAttribute), true))
                {
                    continue;
                }
                CcColumnAttribute ca = p.GetCustomAttribute<CcColumnAttribute>(true);
                CcHexAttribute hex = p.GetCustomAttribute<CcHexAttribute>(true);
                BrowsableAttribute browsable = p.GetCustomAttribute<BrowsableAttribute>(true);
                if (browsable != null && !browsable.Browsable)
                {
                    continue;
                }
                int order = ca != null && ca.Order != int.MaxValue ? ca.Order : 100000 + seq;
                seq++;
                Type t = CcConvert.Underlying(p.PropertyType);
                if (hex != null && CcConvert.IsInteger(t))
                {
                    if (hex.AlsoShowDecimal)
                    {
                        result.Add(new KeyValuePair<int, CcColumn>(order, Configure(new CcNumericColumn(), p, ca)));
                    }
                    CcHexColumn hc = new CcHexColumn
                    {
                        Prefix = hex.Prefix,
                        UpperCase = hex.UpperCase,
                        PadWidth = hex.PadWidth < 0 ? (int?)null : hex.PadWidth,
                    };
                    Configure(hc, p, ca);
                    hc.Key = p.Name + ".Hex";
                    if (!string.IsNullOrEmpty(hex.Header))
                    {
                        hc.Header = hex.Header;
                    }
                    else if (hex.AlsoShowDecimal)
                    {
                        hc.Header = hc.Header + " (Hex)";
                    }
                    result.Add(new KeyValuePair<int, CcColumn>(order, hc));
                    continue;
                }
                CcColumn column;
                if (t == typeof(bool))
                {
                    column = new CcCheckBoxColumn();
                }
                else if (t.IsEnum)
                {
                    column = new CcComboBoxColumn();
                }
                else if (CcConvert.IsNumeric(t))
                {
                    CcNumericColumn nc = new CcNumericColumn();
                    if (ca != null && !string.IsNullOrEmpty(ca.Format))
                    {
                        nc.Format = ca.Format;
                    }
                    column = nc;
                }
                else
                {
                    column = new CcTextColumn();
                }
                result.Add(new KeyValuePair<int, CcColumn>(order, Configure(column, p, ca)));
            }
            return result.OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList();
        }

        private static CcColumn Configure(CcColumn column, PropertyInfo p, CcColumnAttribute ca)
        {
            column.Field = p.Name;
            column.Header = ca != null && !string.IsNullOrEmpty(ca.Header) ? ca.Header : p.Name;
            bool writable = p.CanWrite && p.GetSetMethod() != null;
            column.IsReadOnly = !writable || (ca != null && ca.IsReadOnly);
            if (ca != null)
            {
                column.ClipboardMode = ca.ClipboardMode;
                column.CanFilter = ca.CanFilter;
                column.CanSort = ca.CanSort;
                if (!double.IsNaN(ca.Width))
                {
                    column.Width = ca.Width;
                }
            }
            return column;
        }
    }
}
