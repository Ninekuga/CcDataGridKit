using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CcDataGridKit
{
    /// <summary>Base of columns that display text and are edited with a TextBox.</summary>
    public abstract class CcTextColumnBase : CcColumn
    {
        protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
        {
            return CreateTextDisplay();
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
        {
            TextBox tb = new TextBox
            {
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2, 0, 2, 0),
                Margin = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center,
                TextAlignment = CellTextAlignment,
                MinHeight = 0,
            };
            return tb;
        }

        protected override object PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
        {
            TextBox tb = editingElement as TextBox;
            if (tb == null)
            {
                return null;
            }
            object row = tb.DataContext;
            string original = GetDisplayText(row);
            TextCompositionEventArgs textArgs = editingEventArgs as TextCompositionEventArgs;
            tb.Focus();
            if (textArgs != null)
            {
                // Typing starts editing and replaces the content (Excel behavior).
                tb.Text = textArgs.Text;
                tb.Select(tb.Text.Length, 0);
            }
            else
            {
                // F2 / double click keep the content with the caret at the end.
                tb.Text = original;
                tb.Select(original.Length, 0);
            }
            tb.Tag = original;
            ToolTipService.SetToolTip(tb, null);
            return original;
        }

        protected override bool CommitCellEdit(FrameworkElement editingElement)
        {
            TextBox tb = editingElement as TextBox;
            if (tb == null || OwnerGrid == null)
            {
                return true;
            }
            string original = tb.Tag as string;
            if (original != null && string.Equals(original, tb.Text, StringComparison.Ordinal))
            {
                return true;
            }
            return OwnerGrid.CommitCellText(tb.DataContext, this, tb.Text, tb);
        }

        protected override void CancelCellEdit(FrameworkElement editingElement, object uneditedValue)
        {
            // Nothing was written while editing, so there is nothing to revert.
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcValueFormat(valueType);
        }
    }

    /// <summary>Plain text column.</summary>
    public class CcTextColumn : CcTextColumnBase
    {
    }

    /// <summary>Decimal number column with an optional .NET format string and range validation.</summary>
    public class CcNumericColumn : CcTextColumnBase
    {
        public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
            nameof(Format), typeof(string), typeof(CcNumericColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty MinProperty = DependencyProperty.Register(
            nameof(Min), typeof(double?), typeof(CcNumericColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty MaxProperty = DependencyProperty.Register(
            nameof(Max), typeof(double?), typeof(CcNumericColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        static CcNumericColumn()
        {
            CellTextAlignmentProperty.OverrideMetadata(typeof(CcNumericColumn), new FrameworkPropertyMetadata(TextAlignment.Right));
        }

        /// <summary>.NET numeric format string, for example "N2".</summary>
        public string Format
        {
            get { return (string)GetValue(FormatProperty); }
            set { SetValue(FormatProperty, value); }
        }

        public double? Min
        {
            get { return (double?)GetValue(MinProperty); }
            set { SetValue(MinProperty, value); }
        }

        public double? Max
        {
            get { return (double?)GetValue(MaxProperty); }
            set { SetValue(MaxProperty, value); }
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcNumericFormat(valueType, Format, Min, Max);
        }
    }

    /// <summary>Hexadecimal integer column.</summary>
    public class CcHexColumn : CcNumericColumn
    {
        public static readonly DependencyProperty PrefixProperty = DependencyProperty.Register(
            nameof(Prefix), typeof(string), typeof(CcHexColumn), new FrameworkPropertyMetadata("0x", OnFormatAffectingChanged));

        public static readonly DependencyProperty PadWidthProperty = DependencyProperty.Register(
            nameof(PadWidth), typeof(int?), typeof(CcHexColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty UpperCaseProperty = DependencyProperty.Register(
            nameof(UpperCase), typeof(bool), typeof(CcHexColumn), new FrameworkPropertyMetadata(true, OnFormatAffectingChanged));

        static CcHexColumn()
        {
            CellTextAlignmentProperty.OverrideMetadata(typeof(CcHexColumn), new FrameworkPropertyMetadata(TextAlignment.Right));
        }

        public string Prefix
        {
            get { return (string)GetValue(PrefixProperty); }
            set { SetValue(PrefixProperty, value); }
        }

        /// <summary>null = pad to the type width, 0 = no padding, N = pad to N digits (longer values are never truncated).</summary>
        public int? PadWidth
        {
            get { return (int?)GetValue(PadWidthProperty); }
            set { SetValue(PadWidthProperty, value); }
        }

        public bool UpperCase
        {
            get { return (bool)GetValue(UpperCaseProperty); }
            set { SetValue(UpperCaseProperty, value); }
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            if (!CcConvert.IsInteger(valueType))
            {
                // Unresolved or non-integer field: fall back to plain text so the grid still renders.
                return new CcValueFormat(valueType);
            }
            return new CcHexFormat(valueType, Prefix, PadWidth, UpperCase, Min, Max);
        }
    }
}
