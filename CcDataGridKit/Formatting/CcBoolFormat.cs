using System;
using System.Collections.Generic;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>Boolean format with configurable accepted true / false strings (case-insensitive).</summary>
    public class CcBoolFormat : CcValueFormat
    {
        public static readonly string[] DefaultTrueStrings = { "True", "1", "Yes", "Y" };
        public static readonly string[] DefaultFalseStrings = { "False", "0", "No", "N" };

        private readonly HashSet<string> _true;
        private readonly HashSet<string> _false;

        public CcBoolFormat(Type valueType, IEnumerable<string> trueStrings, IEnumerable<string> falseStrings)
            : base(valueType)
        {
            _true = new HashSet<string>(trueStrings ?? DefaultTrueStrings, StringComparer.OrdinalIgnoreCase);
            _false = new HashSet<string>(falseStrings ?? DefaultFalseStrings, StringComparer.OrdinalIgnoreCase);
        }

        public override string Format(object row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            return Convert.ToBoolean(value, CultureInfo.InvariantCulture) ? bool.TrueString : bool.FalseString;
        }

        public override bool TryParse(object row, string text, out object value, out string error)
        {
            string s = text == null ? string.Empty : text.Trim();
            error = null;
            if (s.Length == 0)
            {
                value = CcConvert.IsNullable(ValueType) ? null : (object)false;
                return true;
            }
            if (_true.Contains(s))
            {
                value = true;
                return true;
            }
            if (_false.Contains(s))
            {
                value = false;
                return true;
            }
            value = null;
            error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_InvalidBool"), text);
            return false;
        }
    }
}
