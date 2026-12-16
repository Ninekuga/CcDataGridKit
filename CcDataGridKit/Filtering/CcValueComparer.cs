using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>
    /// Compares raw cell values for sorting and comparison filters. Nulls sort first, numbers of different types
    /// compare numerically, strings use the current culture (case-insensitive for equality).
    /// </summary>
    public sealed class CcValueComparer : IComparer<object>, IComparer, IEqualityComparer<object>
    {
        public static readonly CcValueComparer Instance = new CcValueComparer();

        private readonly StringComparer _strings = StringComparer.CurrentCultureIgnoreCase;
        private readonly StringComparer _sortStrings = StringComparer.CurrentCulture;

        public int Compare(object x, object y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }
            if (x == null)
            {
                return -1;
            }
            if (y == null)
            {
                return 1;
            }
            string sx = x as string;
            if (sx != null)
            {
                string sy = y as string;
                if (sy != null)
                {
                    int c = _strings.Compare(sx, sy);
                    return c != 0 ? c : _sortStrings.Compare(sx, sy);
                }
            }
            Type tx = x.GetType();
            Type ty = y.GetType();
            if (tx == ty)
            {
                IComparable cx = x as IComparable;
                if (cx != null)
                {
                    return cx.CompareTo(y);
                }
            }
            if (CcConvert.IsNumeric(tx) && CcConvert.IsNumeric(ty))
            {
                if (tx == typeof(double) || ty == typeof(double) || tx == typeof(float) || ty == typeof(float))
                {
                    return Convert.ToDouble(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
                }
                if (tx == typeof(ulong) || ty == typeof(ulong))
                {
                    return Convert.ToDouble(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
                }
                return Convert.ToDecimal(x, CultureInfo.InvariantCulture).CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
            }
            IComparable gx = x as IComparable;
            if (gx != null)
            {
                try
                {
                    return gx.CompareTo(y);
                }
                catch (ArgumentException)
                {
                    // Different incomparable types: fall back to text.
                }
            }
            return _sortStrings.Compare(Convert.ToString(x, CultureInfo.CurrentCulture), Convert.ToString(y, CultureInfo.CurrentCulture));
        }

        public new bool Equals(object x, object y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }
            if (x == null || y == null)
            {
                return false;
            }
            string sx = x as string;
            string sy = y as string;
            if (sx != null && sy != null)
            {
                return _strings.Equals(sx, sy);
            }
            if (x.GetType() == y.GetType())
            {
                return x.Equals(y);
            }
            return Compare(x, y) == 0;
        }

        public int GetHashCode(object obj)
        {
            if (obj == null)
            {
                return 0;
            }
            string s = obj as string;
            if (s != null)
            {
                return _strings.GetHashCode(s);
            }
            if (CcConvert.IsNumeric(obj.GetType()))
            {
                return Convert.ToDouble(obj, CultureInfo.InvariantCulture).GetHashCode();
            }
            return obj.GetHashCode();
        }
    }
}
