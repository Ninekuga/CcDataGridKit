using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>Filter operators. Text operators match display text; comparison operators match raw values.</summary>
    public enum CcFilterOperator
    {
        Contains,
        NotContains,
        StartsWith,
        EndsWith,
        Equals,
        NotEquals,
        GreaterThan,
        GreaterThanOrEqual,
        LessThan,
        LessThanOrEqual,
        Between,
        IsEmpty,
        IsNotEmpty,

        /// <summary>The raw value is one of <see cref="CcFilterDescriptor.Values"/> (the Excel-style value list).</summary>
        In,
    }

    /// <summary>One column condition. All descriptors of a grid are combined with AND.</summary>
    public sealed class CcFilterDescriptor
    {
        public CcFilterDescriptor(CcColumn column, CcFilterOperator op, object value = null, object value2 = null)
        {
            if (column == null)
            {
                throw new ArgumentNullException(nameof(column));
            }
            Column = column;
            Operator = op;
            Value = value;
            Value2 = value2;
        }

        public CcFilterDescriptor(CcColumn column, IEnumerable values)
            : this(column, CcFilterOperator.In)
        {
            List<object> list = new List<object>();
            if (values != null)
            {
                foreach (object v in values)
                {
                    list.Add(v);
                }
            }
            Values = list;
        }

        public CcColumn Column { get; }

        public CcFilterOperator Operator { get; }

        /// <summary>The operand. Strings are parsed with the column's parser for comparison operators.</summary>
        public object Value { get; }

        /// <summary>Upper bound for <see cref="CcFilterOperator.Between"/>.</summary>
        public object Value2 { get; }

        /// <summary>Raw values for <see cref="CcFilterOperator.In"/>.</summary>
        public IReadOnlyList<object> Values { get; }

        public static bool IsTextOperator(CcFilterOperator op)
        {
            return op == CcFilterOperator.Contains || op == CcFilterOperator.NotContains
                || op == CcFilterOperator.StartsWith || op == CcFilterOperator.EndsWith;
        }

        public static bool NeedsValue(CcFilterOperator op)
        {
            return op != CcFilterOperator.IsEmpty && op != CcFilterOperator.IsNotEmpty && op != CcFilterOperator.In;
        }
    }

    /// <summary>Thrown when a filter operand cannot be parsed by the column parser.</summary>
    public sealed class CcFilterException : Exception
    {
        public CcFilterException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Builds thread-safe row predicates from filter conditions.</summary>
    internal static class CcFilterCompiler
    {
        public static Func<object, bool> Compile(IColumnAccessor accessor, CcValueFormat format, CcFilterOperator op, object value, object value2, IEnumerable<object> values)
        {
            if (accessor == null)
            {
                return null;
            }
            CcValueComparer cmp = CcValueComparer.Instance;
            switch (op)
            {
                case CcFilterOperator.Contains:
                case CcFilterOperator.NotContains:
                case CcFilterOperator.StartsWith:
                case CcFilterOperator.EndsWith:
                    {
                        string needle = Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty;
                        Func<string, bool> test;
                        switch (op)
                        {
                            case CcFilterOperator.Contains:
                                test = s => s.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0;
                                break;
                            case CcFilterOperator.NotContains:
                                test = s => s.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0;
                                break;
                            case CcFilterOperator.StartsWith:
                                test = s => s.StartsWith(needle, StringComparison.CurrentCultureIgnoreCase);
                                break;
                            default:
                                test = s => s.EndsWith(needle, StringComparison.CurrentCultureIgnoreCase);
                                break;
                        }
                        return row => test(format.Format(row, accessor.Get(row)) ?? string.Empty);
                    }
                case CcFilterOperator.IsEmpty:
                    return row => IsEmpty(row, accessor, format);
                case CcFilterOperator.IsNotEmpty:
                    return row => !IsEmpty(row, accessor, format);
                case CcFilterOperator.In:
                    {
                        HashSet<object> set = new HashSet<object>(cmp);
                        foreach (object item in values ?? new object[0])
                        {
                            set.Add(item is string text && text.Length == 0 ? null : item);
                        }
                        return row =>
                        {
                            object v = accessor.Get(row);
                            if (v is string s && s.Length == 0)
                            {
                                v = null; // The value list shows null and empty text as one "(Empty)" entry.
                            }
                            return set.Contains(v);
                        };
                    }
            }

            object operand = ParseOperand(format, value);
            switch (op)
            {
                case CcFilterOperator.Equals:
                    return row => cmp.Equals(accessor.Get(row), operand);
                case CcFilterOperator.NotEquals:
                    return row => !cmp.Equals(accessor.Get(row), operand);
                case CcFilterOperator.GreaterThan:
                    return row => { object v = accessor.Get(row); return v != null && cmp.Compare(v, operand) > 0; };
                case CcFilterOperator.GreaterThanOrEqual:
                    return row => { object v = accessor.Get(row); return v != null && cmp.Compare(v, operand) >= 0; };
                case CcFilterOperator.LessThan:
                    return row => { object v = accessor.Get(row); return v != null && cmp.Compare(v, operand) < 0; };
                case CcFilterOperator.LessThanOrEqual:
                    return row => { object v = accessor.Get(row); return v != null && cmp.Compare(v, operand) <= 0; };
                case CcFilterOperator.Between:
                    {
                        object high = ParseOperand(format, value2);
                        if (operand != null && high != null && cmp.Compare(operand, high) > 0)
                        {
                            object t = operand;
                            operand = high;
                            high = t;
                        }
                        object low = operand;
                        return row =>
                        {
                            object v = accessor.Get(row);
                            return v != null && cmp.Compare(v, low) >= 0 && cmp.Compare(v, high) <= 0;
                        };
                    }
            }
            throw new NotSupportedException("Unsupported filter operator " + op + ".");
        }

        /// <summary>Builds the quick search predicate: any searchable column's display text contains the text.</summary>
        public static Func<object, bool> CompileQuickSearch(string text, IList<KeyValuePair<IColumnAccessor, CcValueFormat>> columns)
        {
            if (string.IsNullOrWhiteSpace(text) || columns.Count == 0)
            {
                return null;
            }
            string needle = text.Trim();
            KeyValuePair<IColumnAccessor, CcValueFormat>[] cols = new KeyValuePair<IColumnAccessor, CcValueFormat>[columns.Count];
            columns.CopyTo(cols, 0);
            return row =>
            {
                for (int i = 0; i < cols.Length; i++)
                {
                    string s = cols[i].Value.Format(row, cols[i].Key.Get(row));
                    if (s != null && s.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
                return false;
            };
        }

        private static bool IsEmpty(object row, IColumnAccessor accessor, CcValueFormat format)
        {
            object v = accessor.Get(row);
            if (v == null)
            {
                return true;
            }
            string s = v as string;
            if (s != null)
            {
                return s.Length == 0;
            }
            return string.IsNullOrEmpty(format.Format(row, v));
        }

        private static object ParseOperand(CcValueFormat format, object value)
        {
            string text = value as string;
            if (text == null)
            {
                if (value == null)
                {
                    return null;
                }
                object converted;
                string err;
                if (CcConvert.TryChangeType(value, format.ValueType, format.Culture, out converted, out err))
                {
                    return converted;
                }
                return value;
            }
            object parsed;
            string error;
            if (!format.TryParse(null, text, out parsed, out error))
            {
                throw new CcFilterException(error ?? text);
            }
            return parsed;
        }
    }
}
