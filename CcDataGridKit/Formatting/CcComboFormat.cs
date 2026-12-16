using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;

namespace CcDataGridKit
{
    /// <summary>One selectable ComboBox entry: the stored value and its display text.</summary>
    public sealed class CcComboItem
    {
        public CcComboItem(object value, string display)
        {
            Value = value;
            Display = display ?? string.Empty;
        }

        public object Value { get; }

        public string Display { get; }

        public override string ToString()
        {
            return Display;
        }
    }

    /// <summary>
    /// ComboBox format: maps values to display text and back using either a static item list (shared by the
    /// column) or a per-row selector. Matching on parse is case-insensitive against display text and value text.
    /// </summary>
    public class CcComboFormat : CcValueFormat
    {
        private readonly Lookup _static;
        private readonly Func<object, IEnumerable> _selector;
        private readonly string _displayMemberPath;
        private readonly string _valueMemberPath;

        public CcComboFormat(Type valueType, IEnumerable items, Func<object, IEnumerable> selector, string displayMemberPath, string valueMemberPath, bool isEditable)
            : base(valueType)
        {
            _selector = selector;
            _displayMemberPath = displayMemberPath;
            _valueMemberPath = valueMemberPath;
            IsEditable = isEditable;
            if (items == null && selector == null && CcConvert.Underlying(ValueType).IsEnum)
            {
                items = GetEnumItems(CcConvert.Underlying(ValueType));
            }
            if (items != null)
            {
                _static = new Lookup(items, displayMemberPath, valueMemberPath);
            }
        }

        public bool IsEditable { get; }

        /// <summary>Builds <see cref="CcComboItem"/> entries for an enum, using <see cref="DescriptionAttribute"/> when present.</summary>
        public static IList<CcComboItem> GetEnumItems(Type enumType)
        {
            List<CcComboItem> list = new List<CcComboItem>();
            foreach (FieldInfo f in enumType.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                DescriptionAttribute d = (DescriptionAttribute)Attribute.GetCustomAttribute(f, typeof(DescriptionAttribute));
                list.Add(new CcComboItem(f.GetValue(null), d != null ? d.Description : f.Name));
            }
            return list;
        }

        public override string Format(object row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            Lookup lookup = GetLookup(row);
            string display;
            if (lookup != null && lookup.TryGetDisplay(value, out display))
            {
                return display;
            }
            return base.Format(row, value);
        }

        public override bool TryParse(object row, string text, out object value, out string error)
        {
            string s = text == null ? string.Empty : text.Trim();
            error = null;
            if (s.Length == 0)
            {
                value = CcConvert.GetClearValue(ValueType);
                return true;
            }
            Lookup lookup = GetLookup(row);
            if (lookup != null && lookup.TryGetValue(s, out value))
            {
                return CcConvert.TryChangeType(value, ValueType, Culture, out value, out error);
            }
            if (IsEditable || lookup == null)
            {
                return CcConvert.TryChangeType(s, ValueType, Culture, out value, out error);
            }
            value = null;
            error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_NotInList"), text);
            return false;
        }

        private Lookup GetLookup(object row)
        {
            if (_selector != null && row != null)
            {
                IEnumerable items = _selector(row);
                return items == null ? _static : new Lookup(items, _displayMemberPath, _valueMemberPath);
            }
            return _static;
        }

        internal static object ReadMember(object item, string path)
        {
            if (item == null || string.IsNullOrEmpty(path))
            {
                return item;
            }
            CcComboItem ci = item as CcComboItem;
            if (ci != null)
            {
                if (path == "Value")
                {
                    return ci.Value;
                }
                if (path == "Display")
                {
                    return ci.Display;
                }
            }
            PropertyInfo p = item.GetType().GetProperty(path, BindingFlags.Public | BindingFlags.Instance);
            return p == null ? null : p.GetValue(item, null);
        }

        private sealed class Lookup
        {
            private readonly Dictionary<object, string> _valueToDisplay = new Dictionary<object, string>();
            private readonly Dictionary<string, object> _textToValue = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

            public Lookup(IEnumerable items, string displayMemberPath, string valueMemberPath)
            {
                foreach (object item in items)
                {
                    object v;
                    string d;
                    CcComboItem ci = item as CcComboItem;
                    if (ci != null && string.IsNullOrEmpty(valueMemberPath) && string.IsNullOrEmpty(displayMemberPath))
                    {
                        v = ci.Value;
                        d = ci.Display;
                    }
                    else
                    {
                        v = ReadMember(item, valueMemberPath);
                        object dv = ReadMember(item, displayMemberPath);
                        d = dv == null ? string.Empty : Convert.ToString(dv, CultureInfo.CurrentCulture);
                    }
                    if (v != null && !_valueToDisplay.ContainsKey(v))
                    {
                        _valueToDisplay.Add(v, d);
                    }
                    if (!_textToValue.ContainsKey(d))
                    {
                        _textToValue.Add(d, v);
                    }
                    string vt = v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture);
                    if (vt != null && !_textToValue.ContainsKey(vt))
                    {
                        _textToValue.Add(vt, v);
                    }
                }
            }

            public bool TryGetDisplay(object value, out string display)
            {
                return _valueToDisplay.TryGetValue(value, out display);
            }

            public bool TryGetValue(string text, out object value)
            {
                return _textToValue.TryGetValue(text, out value);
            }
        }
    }
}
