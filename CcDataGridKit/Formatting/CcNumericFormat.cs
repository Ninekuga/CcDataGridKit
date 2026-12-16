using System;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>Decimal number format with optional .NET format string and range validation.</summary>
    public class CcNumericFormat : CcValueFormat
    {
        public CcNumericFormat(Type valueType, string formatString, double? min, double? max)
            : base(valueType)
        {
            FormatString = formatString;
            Min = min;
            Max = max;
        }

        public string FormatString { get; }

        public double? Min { get; }

        public double? Max { get; }

        public override string Format(object row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            IFormattable f = value as IFormattable;
            return f != null ? f.ToString(FormatString, Culture) : value.ToString();
        }

        public override bool TryParse(object row, string text, out object value, out string error)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                value = CcConvert.GetClearValue(ValueType);
                error = null;
                return true;
            }
            Type t = CcConvert.Underlying(ValueType);
            string s = text.Trim();

            // Accept text produced by percent formats ("P1" -> "86.9%"): strip the symbol and scale back.
            bool percent = false;
            string percentSymbol = Culture.NumberFormat.PercentSymbol;
            if (s.EndsWith(percentSymbol, StringComparison.Ordinal) || s.EndsWith("%", StringComparison.Ordinal))
            {
                percent = true;
                s = s.Substring(0, s.Length - (s.EndsWith(percentSymbol, StringComparison.Ordinal) ? percentSymbol.Length : 1)).TrimEnd();
            }
            else if (s.StartsWith(percentSymbol, StringComparison.Ordinal))
            {
                percent = true;
                s = s.Substring(percentSymbol.Length).TrimStart();
            }

            if (t == typeof(double) || t == typeof(float))
            {
                double d;
                if (!double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands | NumberStyles.AllowCurrencySymbol, Culture, out d))
                {
                    return Fail(text, out value, out error);
                }
                if (percent)
                {
                    d /= 100;
                }
                if (t == typeof(float) && (d > float.MaxValue || d < float.MinValue))
                {
                    return Overflow(text, out value, out error);
                }
                value = t == typeof(float) ? (object)(float)d : d;
                error = null;
                return true;
            }
            decimal m;
            if (!decimal.TryParse(s, NumberStyles.Number | NumberStyles.AllowExponent | NumberStyles.AllowCurrencySymbol, Culture, out m))
            {
                return Fail(text, out value, out error);
            }
            if (percent)
            {
                m /= 100;
            }
            if (t == typeof(decimal))
            {
                value = m;
                error = null;
                return true;
            }
            if (decimal.Truncate(m) != m)
            {
                value = null;
                error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_NotInteger"), text);
                return false;
            }
            try
            {
                value = Convert.ChangeType(m, t, CultureInfo.InvariantCulture);
                error = null;
                return true;
            }
            catch (OverflowException)
            {
                return Overflow(text, out value, out error);
            }
        }

        public override string Validate(object row, object value)
        {
            if (value == null || (!Min.HasValue && !Max.HasValue))
            {
                return null;
            }
            double d;
            try
            {
                d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }
            catch (InvalidCastException)
            {
                return null;
            }
            if (Min.HasValue && d < Min.Value)
            {
                return string.Format(Culture, CcLocalization.Get("Error_BelowMin"), Min.Value);
            }
            if (Max.HasValue && d > Max.Value)
            {
                return string.Format(Culture, CcLocalization.Get("Error_AboveMax"), Max.Value);
            }
            return null;
        }

        private bool Fail(string text, out object value, out string error)
        {
            value = null;
            error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_InvalidNumber"), text);
            return false;
        }

        private bool Overflow(string text, out object value, out string error)
        {
            value = null;
            error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_OutOfRange"), text, CcConvert.Underlying(ValueType).Name);
            return false;
        }
    }
}
