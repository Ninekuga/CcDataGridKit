using System;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;

namespace CcDataGridKit
{
    /// <summary>
    /// Lenient type conversion helpers shared by accessors, the transaction API (IronPython passes int/BigInteger/double/str) and parsers.
    /// </summary>
    public static class CcConvert
    {
        /// <summary>Returns the "clear value" of a type: null for reference and Nullable types, empty string for string, default for other value types.</summary>
        public static object GetClearValue(Type type)
        {
            if (type == null || type == typeof(object))
            {
                return null;
            }
            if (type == typeof(string))
            {
                return string.Empty;
            }
            if (!type.IsValueType || Nullable.GetUnderlyingType(type) != null)
            {
                return null;
            }
            return Activator.CreateInstance(type);
        }

        public static bool IsNullable(Type type)
        {
            return type == null || !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
        }

        public static Type Underlying(Type type)
        {
            return Nullable.GetUnderlyingType(type) ?? type;
        }

        public static bool IsNumeric(Type type)
        {
            type = Underlying(type);
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return !type.IsEnum;
                default:
                    return false;
            }
        }

        public static bool IsInteger(Type type)
        {
            type = Underlying(type);
            if (type.IsEnum)
            {
                return false;
            }
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Converts value to targetType. Throws <see cref="FormatException"/> or <see cref="OverflowException"/> on failure.
        /// </summary>
        public static object ChangeType(object value, Type targetType, IFormatProvider provider = null)
        {
            if (targetType == null || targetType == typeof(object))
            {
                return value;
            }
            if (provider == null)
            {
                provider = CultureInfo.InvariantCulture;
            }

            if (value == null || value is DBNull)
            {
                if (IsNullable(targetType))
                {
                    return null;
                }
                return Activator.CreateInstance(targetType);
            }

            Type valueType = value.GetType();
            if (targetType.IsAssignableFrom(valueType))
            {
                return value;
            }

            Type underlying = Underlying(targetType);
            if (underlying.IsAssignableFrom(valueType))
            {
                return value;
            }

            if (underlying == typeof(string))
            {
                return Convert.ToString(value, provider);
            }

            if (value is string text)
            {
                if (text.Length == 0 && IsNullable(targetType))
                {
                    return null;
                }
                if (underlying.IsEnum)
                {
                    return Enum.Parse(underlying, text.Trim(), true);
                }
                if (underlying == typeof(bool))
                {
                    return ParseBool(text);
                }
                if (underlying == typeof(Guid))
                {
                    return Guid.Parse(text);
                }
                if (underlying == typeof(TimeSpan))
                {
                    return TimeSpan.Parse(text, provider);
                }
                if (underlying == typeof(DateTimeOffset))
                {
                    return DateTimeOffset.Parse(text, provider);
                }
                if (typeof(IConvertible).IsAssignableFrom(underlying))
                {
                    return Convert.ChangeType(text, underlying, provider);
                }
                TypeConverter converter = TypeDescriptor.GetConverter(underlying);
                if (converter != null && converter.CanConvertFrom(typeof(string)))
                {
                    return converter.ConvertFromString(null, provider as CultureInfo ?? CultureInfo.InvariantCulture, text);
                }
                throw new FormatException("Cannot convert '" + text + "' to " + underlying.Name + ".");
            }

            if (value is BigInteger big)
            {
                if (underlying == typeof(BigInteger))
                {
                    return big;
                }
                if (underlying == typeof(double))
                {
                    return (double)big;
                }
                if (underlying == typeof(float))
                {
                    return (float)big;
                }
                if (underlying == typeof(decimal))
                {
                    return (decimal)big;
                }
                if (underlying == typeof(ulong))
                {
                    return (ulong)big;
                }
                return ChangeType((long)big, targetType, provider);
            }

            if (underlying.IsEnum)
            {
                if (IsNumeric(valueType))
                {
                    return Enum.ToObject(underlying, Convert.ChangeType(value, Enum.GetUnderlyingType(underlying), provider));
                }
            }

            if (underlying == typeof(bool) && IsNumeric(valueType))
            {
                return Convert.ToDouble(value, provider) != 0d;
            }

            if (IsInteger(underlying) && (valueType == typeof(double) || valueType == typeof(float) || valueType == typeof(decimal)))
            {
                decimal d = Convert.ToDecimal(value, provider);
                if (decimal.Truncate(d) != d)
                {
                    throw new FormatException("Value '" + value + "' is not an integer.");
                }
            }

            if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(underlying))
            {
                return Convert.ChangeType(value, underlying, provider);
            }

            TypeConverter tc = TypeDescriptor.GetConverter(underlying);
            if (tc != null && tc.CanConvertFrom(valueType))
            {
                return tc.ConvertFrom(null, provider as CultureInfo ?? CultureInfo.InvariantCulture, value);
            }
            throw new FormatException("Cannot convert " + valueType.Name + " to " + underlying.Name + ".");
        }

        /// <summary>Tries to convert; returns false and an error message on failure.</summary>
        public static bool TryChangeType(object value, Type targetType, IFormatProvider provider, out object result, out string error)
        {
            try
            {
                result = ChangeType(value, targetType, provider);
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException || ex is ArgumentException || ex is NotSupportedException)
            {
                result = null;
                error = ex.Message;
                return false;
            }
        }

        private static bool ParseBool(string text)
        {
            string t = text.Trim();
            if (string.Equals(t, "1", StringComparison.Ordinal) || string.Equals(t, "yes", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "y", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (string.Equals(t, "0", StringComparison.Ordinal) || string.Equals(t, "no", StringComparison.OrdinalIgnoreCase) || string.Equals(t, "n", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return bool.Parse(t);
        }
    }
}
