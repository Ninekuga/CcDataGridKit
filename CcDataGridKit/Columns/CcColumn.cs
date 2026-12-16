using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace CcDataGridKit
{
    /// <summary>How a column takes part in copy and paste.</summary>
    public enum CcClipboardMode
    {
        /// <summary>Copied and pasted (default).</summary>
        CopyAndPaste,

        /// <summary>Copied; on paste the column keeps its clipboard slot but is not written (counted as skipped).</summary>
        CopyOnly,

        /// <summary>Not copied and not pasted; the column does not occupy a clipboard slot (default for buttons).</summary>
        None,
    }

    /// <summary>What happens when a value fails the column validator.</summary>
    public enum CcValidationMode
    {
        /// <summary>The value is not written. Editing stays open; paste counts the cell as failed.</summary>
        Reject,

        /// <summary>The value is written and the cell is marked with an error until it becomes valid.</summary>
        Mark,
    }

    /// <summary>
    /// Base class of all CcDataGridKit columns. A column is a view of one data field: an accessor (which field),
    /// a formatter (value to text) and a parser (text to value). Several columns may point to the same field.
    /// </summary>
    public abstract class CcColumn : DataGridColumn
    {
        public static readonly DependencyProperty FieldProperty = DependencyProperty.Register(
            nameof(Field), typeof(string), typeof(CcColumn), new FrameworkPropertyMetadata(null, OnFieldChanged));

        public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
            nameof(Key), typeof(string), typeof(CcColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty ClipboardModeProperty = DependencyProperty.Register(
            nameof(ClipboardMode), typeof(CcClipboardMode), typeof(CcColumn), new FrameworkPropertyMetadata(CcClipboardMode.CopyAndPaste));

        public static readonly DependencyProperty CanFilterProperty = DependencyProperty.Register(
            nameof(CanFilter), typeof(bool), typeof(CcColumn), new FrameworkPropertyMetadata(true));

        public static readonly DependencyProperty CanSortProperty = DependencyProperty.Register(
            nameof(CanSort), typeof(bool), typeof(CcColumn), new FrameworkPropertyMetadata(false, OnCanSortChanged));

        public static readonly DependencyProperty ValidationModeProperty = DependencyProperty.Register(
            nameof(ValidationMode), typeof(CcValidationMode), typeof(CcColumn), new FrameworkPropertyMetadata(CcValidationMode.Reject));

        public static readonly DependencyProperty FormatterProperty = DependencyProperty.Register(
            nameof(Formatter), typeof(Func<object, string>), typeof(CcColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty ParserProperty = DependencyProperty.Register(
            nameof(Parser), typeof(Func<string, object>), typeof(CcColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty ValidatorProperty = DependencyProperty.Register(
            nameof(Validator), typeof(Func<object, object, string>), typeof(CcColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty CellTextAlignmentProperty = DependencyProperty.Register(
            nameof(CellTextAlignment), typeof(TextAlignment), typeof(CcColumn), new FrameworkPropertyMetadata(TextAlignment.Left));

        private static readonly DependencyPropertyKey IsFilteredPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(IsFiltered), typeof(bool), typeof(CcColumn), new FrameworkPropertyMetadata(false));

        public static readonly DependencyProperty IsFilteredProperty = IsFilteredPropertyKey.DependencyProperty;

        private CcValueFormat _format;
        private IColumnAccessor _accessor;

        protected CcColumn()
        {
            CanUserSort = false;
        }

        /// <summary>Name of the data field (POCO property name or dynamic schema field name).</summary>
        public string Field
        {
            get { return (string)GetValue(FieldProperty); }
            set { SetValue(FieldProperty, value); }
        }

        /// <summary>Identity used by layouts. Defaults to <see cref="Field"/>; set it when two columns share a field.</summary>
        public string Key
        {
            get { return (string)GetValue(KeyProperty); }
            set { SetValue(KeyProperty, value); }
        }

        public CcClipboardMode ClipboardMode
        {
            get { return (CcClipboardMode)GetValue(ClipboardModeProperty); }
            set { SetValue(ClipboardModeProperty, value); }
        }

        public bool CanFilter
        {
            get { return (bool)GetValue(CanFilterProperty); }
            set { SetValue(CanFilterProperty, value); }
        }

        /// <summary>Whether this column can be sorted. Effective only when the grid's AllowSorting is true.</summary>
        public bool CanSort
        {
            get { return (bool)GetValue(CanSortProperty); }
            set { SetValue(CanSortProperty, value); }
        }

        public CcValidationMode ValidationMode
        {
            get { return (CcValidationMode)GetValue(ValidationModeProperty); }
            set { SetValue(ValidationModeProperty, value); }
        }

        /// <summary>Optional custom value-to-text conversion.</summary>
        public Func<object, string> Formatter
        {
            get { return (Func<object, string>)GetValue(FormatterProperty); }
            set { SetValue(FormatterProperty, value); }
        }

        /// <summary>Optional custom text-to-value conversion. Throw an exception to reject the text.</summary>
        public Func<string, object> Parser
        {
            get { return (Func<string, object>)GetValue(ParserProperty); }
            set { SetValue(ParserProperty, value); }
        }

        /// <summary>Optional validator: (value, row) => error message, or null when valid.</summary>
        public Func<object, object, string> Validator
        {
            get { return (Func<object, object, string>)GetValue(ValidatorProperty); }
            set { SetValue(ValidatorProperty, value); }
        }

        public TextAlignment CellTextAlignment
        {
            get { return (TextAlignment)GetValue(CellTextAlignmentProperty); }
            set { SetValue(CellTextAlignmentProperty, value); }
        }

        /// <summary>True while a filter condition targets this column.</summary>
        public bool IsFiltered
        {
            get { return (bool)GetValue(IsFilteredProperty); }
            internal set { SetValue(IsFilteredPropertyKey, value); }
        }

        public bool IsVisible
        {
            get { return Visibility == Visibility.Visible; }
            set { Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
        }

        /// <summary>The grid that owns this column.</summary>
        public CcDataGrid OwnerGrid { get; internal set; }

        /// <summary>The resolved accessor of <see cref="Field"/> for the current row type (null when unresolved).</summary>
        public IColumnAccessor Accessor
        {
            get
            {
                if (_accessor == null && OwnerGrid != null)
                {
                    _accessor = OwnerGrid.Engine.GetAccessor(Field);
                }
                return _accessor;
            }
        }

        public Type ValueType
        {
            get
            {
                IColumnAccessor a = Accessor;
                return a != null ? a.ValueType : typeof(object);
            }
        }

        /// <summary>The identity used by layouts.</summary>
        public string EffectiveKey
        {
            get
            {
                if (!string.IsNullOrEmpty(Key))
                {
                    return Key;
                }
                if (!string.IsNullOrEmpty(Field))
                {
                    return Field;
                }
                return Header == null ? string.Empty : Header.ToString();
            }
        }

        /// <summary>True when the cells of this column cannot be written by the user.</summary>
        public virtual bool IsEffectivelyReadOnly
        {
            get
            {
                IColumnAccessor a = Accessor;
                return IsReadOnly || a == null || !a.CanWrite;
            }
        }

        /// <summary>True when paste writes into this column.</summary>
        public bool IsPasteTarget
        {
            get { return ClipboardMode == CcClipboardMode.CopyAndPaste && !IsEffectivelyReadOnly; }
        }

        /// <summary>
        /// Returns the immutable format snapshot of this column. Must be called on the UI thread; the result can be
        /// used on any thread.
        /// </summary>
        public CcValueFormat GetFormat()
        {
            CcValueFormat f = _format;
            if (f == null)
            {
                f = CreateFormat(ValueType);
                if (Formatter != null || Parser != null || Validator != null)
                {
                    f = new CcDelegatingFormat(f, Formatter, Parser, Validator);
                }
                _format = f;
            }
            return f;
        }

        /// <summary>Display text of a cell.</summary>
        public string GetDisplayText(object row)
        {
            IColumnAccessor a = Accessor;
            return a == null ? string.Empty : GetFormat().Format(row, a.Get(row));
        }

        /// <summary>Creates the format snapshot from the current column settings.</summary>
        protected abstract CcValueFormat CreateFormat(Type valueType);

        /// <summary>Invalidates the cached format and refreshes realized cells. Call when a format setting changes.</summary>
        protected void InvalidateFormat()
        {
            _format = null;
            if (OwnerGrid != null)
            {
                OwnerGrid.RefreshColumnCells(this);
            }
        }

        internal void ResetAccessor()
        {
            _accessor = null;
            _format = null;
        }

        protected static void OnFormatAffectingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((CcColumn)d).InvalidateFormat();
        }

        /// <summary>Creates the lightweight text display used by most columns.</summary>
        protected FrameworkElement CreateTextDisplay()
        {
            TextBlock tb = new TextBlock
            {
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = CellTextAlignment,
            };
            BindDisplay(tb, TextBlock.TextProperty);
            return tb;
        }

        /// <summary>Binds a target property to the formatted field value.</summary>
        protected virtual void BindDisplay(FrameworkElement element, DependencyProperty property)
        {
            IColumnAccessor a = Accessor;
            if (a == null)
            {
                BindingOperations.ClearBinding(element, property);
                return;
            }
            Binding b = new Binding(a.BindingPath)
            {
                Mode = BindingMode.OneWay,
                Converter = new CcFormatConverter(this),
            };
            element.SetBinding(property, b);
        }

        /// <summary>Re-evaluates the display binding of a realized cell element.</summary>
        internal virtual void RefreshDisplay(FrameworkElement element)
        {
            if (element == null)
            {
                return;
            }
            TextBlock tb = element as TextBlock;
            if (tb != null)
            {
                BindingExpressionBase be = BindingOperations.GetBindingExpressionBase(tb, TextBlock.TextProperty);
                if (be != null)
                {
                    be.UpdateTarget();
                }
            }
        }

        private static void OnFieldChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            CcColumn c = (CcColumn)d;
            c.ResetAccessor();
            if (c.Header == null && e.NewValue != null)
            {
                c.Header = e.NewValue;
            }
            if (c.OwnerGrid != null)
            {
                c.OwnerGrid.RefreshColumnCells(c);
            }
        }

        private static void OnCanSortChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            CcColumn c = (CcColumn)d;
            if (c.OwnerGrid != null)
            {
                c.OwnerGrid.UpdateColumnSortability(c);
            }
        }
    }

    /// <summary>Converts a raw value to display text through a column's format.</summary>
    internal sealed class CcFormatConverter : IValueConverter
    {
        private readonly CcColumn _column;

        public CcFormatConverter(CcColumn column)
        {
            _column = column;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == DependencyProperty.UnsetValue)
            {
                return string.Empty;
            }
            return _column.GetFormat().Format(null, value);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
