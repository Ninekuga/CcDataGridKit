using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace CcDataGridKit
{
    /// <summary>
    /// Button column. The button invokes <see cref="Command"/> with the row as parameter. Buttons never take part in
    /// undo/redo, copy, paste, filtering or sorting. Changes the command makes directly to the row are not recorded;
    /// use <see cref="CcDataGrid.BeginTransaction"/> inside the command to make them undoable.
    /// </summary>
    public class CcButtonColumn : CcColumn
    {
        public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
            nameof(Command), typeof(ICommand), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty ContentProperty = DependencyProperty.Register(
            nameof(Content), typeof(object), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty ContentPathProperty = DependencyProperty.Register(
            nameof(ContentPath), typeof(string), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty ContentSelectorProperty = DependencyProperty.Register(
            nameof(ContentSelector), typeof(Func<object, object>), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty IsEnabledPathProperty = DependencyProperty.Register(
            nameof(IsEnabledPath), typeof(string), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty IsEnabledSelectorProperty = DependencyProperty.Register(
            nameof(IsEnabledSelector), typeof(Func<object, bool>), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty ButtonStyleProperty = DependencyProperty.Register(
            nameof(ButtonStyle), typeof(Style), typeof(CcButtonColumn), new FrameworkPropertyMetadata(null));

        static CcButtonColumn()
        {
            ClipboardModeProperty.OverrideMetadata(typeof(CcButtonColumn), new FrameworkPropertyMetadata(CcClipboardMode.None));
            CanFilterProperty.OverrideMetadata(typeof(CcButtonColumn), new FrameworkPropertyMetadata(false));
            IsReadOnlyProperty.OverrideMetadata(typeof(CcButtonColumn), new FrameworkPropertyMetadata(true));
        }

        public ICommand Command
        {
            get { return (ICommand)GetValue(CommandProperty); }
            set { SetValue(CommandProperty, value); }
        }

        /// <summary>Static button content used when neither ContentPath nor ContentSelector is set.</summary>
        public object Content
        {
            get { return GetValue(ContentProperty); }
            set { SetValue(ContentProperty, value); }
        }

        /// <summary>Row property path that supplies the button content.</summary>
        public string ContentPath
        {
            get { return (string)GetValue(ContentPathProperty); }
            set { SetValue(ContentPathProperty, value); }
        }

        /// <summary>Computes the content from the row.</summary>
        public Func<object, object> ContentSelector
        {
            get { return (Func<object, object>)GetValue(ContentSelectorProperty); }
            set { SetValue(ContentSelectorProperty, value); }
        }

        /// <summary>Row property path (bool) that enables the button.</summary>
        public string IsEnabledPath
        {
            get { return (string)GetValue(IsEnabledPathProperty); }
            set { SetValue(IsEnabledPathProperty, value); }
        }

        /// <summary>Computes whether the button is enabled from the row.</summary>
        public Func<object, bool> IsEnabledSelector
        {
            get { return (Func<object, bool>)GetValue(IsEnabledSelectorProperty); }
            set { SetValue(IsEnabledSelectorProperty, value); }
        }

        /// <summary>Optional style for the buttons; by default the application's implicit Button style is used.</summary>
        public Style ButtonStyle
        {
            get { return (Style)GetValue(ButtonStyleProperty); }
            set { SetValue(ButtonStyleProperty, value); }
        }

        public override bool IsEffectivelyReadOnly
        {
            get { return true; }
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcValueFormat(valueType);
        }

        protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
        {
            Button button = new Button
            {
                Focusable = false,
                Margin = new Thickness(2, 1, 2, 1),
                Padding = new Thickness(8, 0, 8, 0),
                MinHeight = 0,
                Height = double.NaN,
                VerticalAlignment = VerticalAlignment.Stretch,
                Command = Command,
            };
            if (ButtonStyle != null)
            {
                button.Style = ButtonStyle;
            }
            button.SetBinding(ButtonBase_CommandParameterProperty, new Binding());
            if (!string.IsNullOrEmpty(ContentPath))
            {
                button.SetBinding(ContentControl.ContentProperty, new Binding(ContentPath) { Mode = BindingMode.OneWay });
            }
            else if (ContentSelector != null)
            {
                button.SetBinding(ContentControl.ContentProperty, new Binding { Mode = BindingMode.OneWay, Converter = new SelectorConverter(ContentSelector) });
            }
            else
            {
                button.Content = Content;
            }
            if (!string.IsNullOrEmpty(IsEnabledPath))
            {
                button.SetBinding(UIElement.IsEnabledProperty, new Binding(IsEnabledPath) { Mode = BindingMode.OneWay });
            }
            else if (IsEnabledSelector != null)
            {
                Func<object, bool> sel = IsEnabledSelector;
                button.SetBinding(UIElement.IsEnabledProperty, new Binding { Mode = BindingMode.OneWay, Converter = new SelectorConverter(r => sel(r)) });
            }
            return button;
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
        {
            return GenerateElement(cell, dataItem);
        }

        protected override bool CommitCellEdit(FrameworkElement editingElement)
        {
            return true;
        }

        private static readonly DependencyProperty ButtonBase_CommandParameterProperty = System.Windows.Controls.Primitives.ButtonBase.CommandParameterProperty;

        private sealed class SelectorConverter : IValueConverter
        {
            private readonly Func<object, object> _selector;

            public SelectorConverter(Func<object, object> selector)
            {
                _selector = selector;
            }

            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                return value == null ? null : _selector(value);
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            {
                return Binding.DoNothing;
            }
        }
    }
}
