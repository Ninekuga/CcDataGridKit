using System;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>
    /// Immutable snapshot of how a column converts values to text and back, plus value validation.
    /// Instances are created on the UI thread from column properties and are safe to use from background
    /// threads (filtering, searching, sorting).
    /// </summary>
    public class CcValueFormat
    {
        public CcValueFormat(Type valueType)
        {
            ValueType = valueType ?? typeof(object);
            Culture = CultureInfo.CurrentCulture;
        }

        public Type ValueType { get; }

        public CultureInfo Culture { get; protected set; }

        /// <summary>Converts a value to its display text.</summary>
        public virtual string Format(object row, object value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            IFormattable f = value as IFormattable;
            return f != null ? f.ToString(null, Culture) : value.ToString();
        }

        /// <summary>Parses text into a value of <see cref="ValueType"/>.</summary>
        public virtual bool TryParse(object row, string text, out object value, out string error)
        {
            if (string.IsNullOrEmpty(text))
            {
                value = CcConvert.GetClearValue(ValueType);
                error = null;
                return true;
            }
            return CcConvert.TryChangeType(text, ValueType, Culture, out value, out error);
        }

        /// <summary>Validates a parsed value. Returns an error message, or null when valid.</summary>
        public virtual string Validate(object row, object value)
        {
            return null;
        }

        /// <summary>Parses then validates. Returns false with an error message on failure.</summary>
        public bool TryParseAndValidate(object row, string text, out object value, out string error)
        {
            if (!TryParse(row, text, out value, out error))
            {
                return false;
            }
            error = Validate(row, value);
            return error == null;
        }
    }

    /// <summary>Wraps a format and overrides parts of it with user supplied delegates.</summary>
    internal sealed class CcDelegatingFormat : CcValueFormat
    {
        private readonly CcValueFormat _inner;
        private readonly Func<object, string> _formatter;
        private readonly Func<string, object> _parser;
        private readonly Func<object, object, string> _validator;

        public CcDelegatingFormat(CcValueFormat inner, Func<object, string> formatter, Func<string, object> parser, Func<object, object, string> validator)
            : base(inner.ValueType)
        {
            _inner = inner;
            _formatter = formatter;
            _parser = parser;
            _validator = validator;
            Culture = inner.Culture;
        }

        public override string Format(object row, object value)
        {
            return _formatter != null ? (_formatter(value) ?? string.Empty) : _inner.Format(row, value);
        }

        public override bool TryParse(object row, string text, out object value, out string error)
        {
            if (_parser == null)
            {
                return _inner.TryParse(row, text, out value, out error);
            }
            try
            {
                value = CcConvert.ChangeType(_parser(text), ValueType, Culture);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                value = null;
                error = ex.Message;
                return false;
            }
        }

        public override string Validate(object row, object value)
        {
            string error = _inner.Validate(row, value);
            if (error == null && _validator != null)
            {
                error = _validator(value, row);
            }
            return error;
        }
    }
}
