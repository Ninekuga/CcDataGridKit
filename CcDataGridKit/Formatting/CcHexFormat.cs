using System;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>
    /// Hexadecimal integer format.
    /// <list type="bullet">
    /// <item>Negative values are shown as two's complement of the value type width.</item>
    /// <item><see cref="PadWidth"/>: null = pad to the type width, 0 = no padding, N = pad to N digits (never truncates).</item>
    /// <item>Parsing accepts <c>0x1F</c>, <c>0X1f</c>, <c>1F</c> and <c>1Fh</c>.</item>
    /// </list>
    /// </summary>
    public class CcHexFormat : CcNumericFormat
    {
        public CcHexFormat(Type valueType, string prefix, int? padWidth, bool upperCase, double? min, double? max)
            : base(valueType, null, min, max)
        {
            Type t = CcConvert.Underlying(valueType);
            if (!CcConvert.IsInteger(t))
            {
                throw new ArgumentException("Hex format requires an integer value type, but got " + t.Name + ".", nameof(valueType));
            }
            Prefix = prefix ?? string.Empty;
            PadWidth = padWidth;
            UpperCase = upperCase;
            ByteWidth = GetByteWidth(t);
        }

        public string Prefix { get; }

        public int? PadWidth { get; }

        public bool UpperCase { get; }

        public int ByteWidth { get; }

        public override string Format(object row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            ulong bits = ToBits(value, ByteWidth);
            string hex = bits.ToString(UpperCase ? "X" : "x", CultureInfo.InvariantCulture);
            int pad = PadWidth.HasValue ? PadWidth.Value : ByteWidth * 2;
            if (pad > 0 && hex.Length < pad)
            {
                hex = hex.PadLeft(pad, '0');
            }
            return Prefix + hex;
        }

        public override bool TryParse(object row, string text, out object value, out string error)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                value = CcConvert.GetClearValue(ValueType);
                error = null;
                return true;
            }
            ulong bits;
            if (!TryParseBits(text, out bits))
            {
                value = null;
                error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_InvalidHex"), text);
                return false;
            }
            Type t = CcConvert.Underlying(ValueType);
            if (!TryFromBits(bits, t, out value))
            {
                error = string.Format(CultureInfo.InvariantCulture, CcLocalization.Get("Error_OutOfRange"), text, t.Name);
                return false;
            }
            error = null;
            return true;
        }

        /// <summary>Parses hex text (with optional 0x prefix or h suffix) into raw bits.</summary>
        public static bool TryParseBits(string text, out ulong bits)
        {
            bits = 0;
            if (text == null)
            {
                return false;
            }
            string s = text.Trim().Replace("_", string.Empty);
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(2);
            }
            else if (s.EndsWith("h", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(0, s.Length - 1);
            }
            if (s.Length == 0)
            {
                return false;
            }
            // Leading zeros are allowed beyond 16 digits; significant digits are not.
            s = s.TrimStart('0');
            if (s.Length == 0)
            {
                return true;
            }
            if (s.Length > 16)
            {
                return false;
            }
            return ulong.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bits);
        }

        /// <summary>Returns the two's complement bit pattern of an integer value limited to its type width.</summary>
        public static ulong ToBits(object value, int byteWidth)
        {
            ulong bits;
            if (value is ulong)
            {
                bits = (ulong)value;
            }
            else if (value is uint || value is ushort || value is byte)
            {
                bits = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
            }
            else
            {
                bits = unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));
            }
            if (byteWidth < 8)
            {
                bits &= (1UL << (byteWidth * 8)) - 1UL;
            }
            return bits;
        }

        /// <summary>
        /// Converts raw bits to the target integer type. Bits above the type width cause an overflow; for signed
        /// types the full-width pattern is reinterpreted as two's complement (0xFFFFFFFF becomes -1 for int).
        /// </summary>
        public static bool TryFromBits(ulong bits, Type type, out object value)
        {
            value = null;
            int width = GetByteWidth(type);
            if (width < 8 && bits >> (width * 8) != 0)
            {
                return false;
            }
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Byte: value = (byte)bits; return true;
                case TypeCode.SByte: value = unchecked((sbyte)(byte)bits); return true;
                case TypeCode.UInt16: value = (ushort)bits; return true;
                case TypeCode.Int16: value = unchecked((short)(ushort)bits); return true;
                case TypeCode.UInt32: value = (uint)bits; return true;
                case TypeCode.Int32: value = unchecked((int)(uint)bits); return true;
                case TypeCode.UInt64: value = bits; return true;
                case TypeCode.Int64: value = unchecked((long)bits); return true;
                default: return false;
            }
        }

        public static int GetByteWidth(Type type)
        {
            switch (Type.GetTypeCode(CcConvert.Underlying(type)))
            {
                case TypeCode.Byte:
                case TypeCode.SByte:
                    return 1;
                case TypeCode.Int16:
                case TypeCode.UInt16:
                    return 2;
                case TypeCode.Int32:
                case TypeCode.UInt32:
                    return 4;
                default:
                    return 8;
            }
        }
    }
}
