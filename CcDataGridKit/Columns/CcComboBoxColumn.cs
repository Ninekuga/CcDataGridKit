using System;
using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace CcDataGridKit
{
    /// <summary>
    /// Drop-down column. Items come from <see cref="ItemsSource"/> (shared by the whole column),
    /// <see cref="ItemsSourceSelector"/> (computed per row when the drop-down opens) or, for enum fields, the enum values.
    /// Cells show plain text until edited.
    /// </summary>
    public class CcComboBoxColumn : CcColumn
    {
        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
            nameof(ItemsSource), typeof(IEnumerable), typeof(CcComboBoxColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty ItemsSourceSelectorProperty = DependencyProperty.Register(
            nameof(ItemsSourceSelector), typeof(Func<object, IEnumerable>), typeof(CcComboBoxColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty DisplayMemberPathProperty = DependencyProperty.Register(
            nameof(DisplayMemberPath), typeof(string), typeof(CcComboBoxColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty SelectedValuePathProperty = DependencyProperty.Register(
            nameof(SelectedValuePath), typeof(string), typeof(CcComboBoxColumn), new FrameworkPropertyMetadata(null, OnFormatAffectingChanged));

        public static readonly DependencyProperty IsEditableProperty = DependencyProperty.Register(
            nameof(IsEditable), typeof(bool), typeof(CcComboBoxColumn), new FrameworkPropertyMetadata(false, OnFormatAffectingChanged));

        /// <summary>Items shared by every row.</summary>
        public IEnumerable ItemsSource
        {
            get { return (IEnumerable)GetValue(ItemsSourceProperty); }
            set { SetValue(ItemsSourceProperty, value); }
        }

        /// <summary>Per-row items, for example cascading drop-downs. Must be thread-safe (filters call it in the background).</summary>
        public Func<object, IEnumerable> ItemsSourceSelector
        {
            get { return (Func<object, IEnumerable>)GetValue(ItemsSourceSelectorProperty); }
            set { SetValue(ItemsSourceSelectorProperty, value); }
        }

        public string DisplayMemberPath
        {
            get { return (string)GetValue(DisplayMemberPathProperty); }
            set { SetValue(DisplayMemberPathProperty, value); }
        }

        public string SelectedValuePath
        {
            get { return (string)GetValue(SelectedValuePathProperty); }
            set { SetValue(SelectedValuePathProperty, value); }
        }

        /// <summary>When true, values outside the item list may be typed or pasted.</summary>
        public bool IsEditable
        {
            get { return (bool)GetValue(IsEditableProperty); }
            set { SetValue(IsEditableProperty, value); }
        }

        internal bool OpenDropDownOnEdit { get; set; }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcComboFormat(valueType, ItemsSource, ItemsSourceSelector, DisplayMemberPath, SelectedValuePath, IsEditable);
        }

        protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
        {
            return CreateTextDisplay();
        }

        protected override void BindDisplay(FrameworkElement element, DependencyProperty property)
        {
            if (ItemsSourceSelector == null)
            {
                base.BindDisplay(element, property);
                return;
            }
            IColumnAccessor a = Accessor;
            if (a == null)
            {
                BindingOperations.ClearBinding(element, property);
                return;
            }
            // Per-row items: the display text depends on the row as well as the value.
            MultiBinding mb = new MultiBinding { Mode = BindingMode.OneWay, Converter = new RowFormatConverter(this) };
            mb.Bindings.Add(new Binding());
            mb.Bindings.Add(new Binding(a.BindingPath));
            element.SetBinding(property, mb);
        }

        internal override void RefreshDisplay(FrameworkElement element)
        {
            if (element != null)
            {
                BindingExpressionBase be = BindingOperations.GetBindingExpressionBase(element, TextBlock.TextProperty);
                if (be != null)
                {
                    be.UpdateTarget();
                }
            }
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
        {
            ComboBox combo = new ComboBox
            {
                IsEditable = IsEditable,
                IsTextSearchEnabled = true,
                MinHeight = 0,
                Padding = new Thickness(4, 0, 4, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            IEnumerable items = GetItems(dataItem);
            combo.ItemsSource = items;
            string displayPath = DisplayMemberPath;
            string valuePath = SelectedValuePath;
            if (string.IsNullOrEmpty(displayPath) && string.IsNullOrEmpty(valuePath) && ContainsComboItems(items))
            {
                displayPath = "Display";
                valuePath = "Value";
            }
            combo.DisplayMemberPath = displayPath;
            combo.SelectedValuePath = valuePath;
            combo.DropDownClosed += OnDropDownClosed;
            return combo;
        }

        protected override object PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
        {
            ComboBox combo = editingElement as ComboBox;
            if (combo == null)
            {
                return null;
            }
            object row = combo.DataContext;
            IColumnAccessor a = Accessor;
            object value = a == null ? null : a.Get(row);
            if (!string.IsNullOrEmpty(combo.SelectedValuePath))
            {
                combo.SelectedValue = value;
            }
            else
            {
                combo.SelectedItem = value;
            }
            if (combo.IsEditable)
            {
                TextCompositionEventArgs text = editingEventArgs as TextCompositionEventArgs;
                combo.Text = text != null ? text.Text : GetDisplayText(row);
            }
            combo.Tag = value;
            combo.Focus();
            if (OpenDropDownOnEdit)
            {
                OpenDropDownOnEdit = false;
                combo.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { combo.IsDropDownOpen = true; }));
            }
            return value;
        }

        protected override bool CommitCellEdit(FrameworkElement editingElement)
        {
            ComboBox combo = editingElement as ComboBox;
            if (combo == null || OwnerGrid == null)
            {
                return true;
            }
            object row = combo.DataContext;
            if (combo.SelectedItem != null)
            {
                object value = string.IsNullOrEmpty(combo.SelectedValuePath) ? combo.SelectedItem : combo.SelectedValue;
                if (Equals(value, combo.Tag))
                {
                    return true;
                }
                return OwnerGrid.CommitCellValue(row, this, value, combo);
            }
            if (combo.IsEditable)
            {
                if (string.Equals(combo.Text, GetDisplayText(row), StringComparison.Ordinal))
                {
                    return true;
                }
                return OwnerGrid.CommitCellText(row, this, combo.Text, combo);
            }
            return true;
        }

        protected override void CancelCellEdit(FrameworkElement editingElement, object uneditedValue)
        {
        }

        private IEnumerable GetItems(object row)
        {
            Func<object, IEnumerable> selector = ItemsSourceSelector;
            if (selector != null)
            {
                IEnumerable items = selector(row);
                if (items != null)
                {
                    return items;
                }
            }
            if (ItemsSource != null)
            {
                return ItemsSource;
            }
            Type t = CcConvert.Underlying(ValueType);
            return t.IsEnum ? (IEnumerable)CcComboFormat.GetEnumItems(t) : null;
        }

        private static bool ContainsComboItems(IEnumerable items)
        {
            if (items == null)
            {
                return false;
            }
            foreach (object o in items)
            {
                return o is CcComboItem;
            }
            return false;
        }

        private void OnDropDownClosed(object sender, EventArgs e)
        {
            ComboBox combo = (ComboBox)sender;
            if (OwnerGrid != null && combo.SelectedItem != null)
            {
                CcDataGrid grid = OwnerGrid;
                combo.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { grid.CommitEdit(DataGridEditingUnit.Cell, true); }));
            }
        }

        private sealed class RowFormatConverter : IMultiValueConverter
        {
            private readonly CcComboBoxColumn _column;

            public RowFormatConverter(CcComboBoxColumn column)
            {
                _column = column;
            }

            public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            {
                if (values.Length < 2 || values[1] == DependencyProperty.UnsetValue)
                {
                    return string.Empty;
                }
                return _column.GetFormat().Format(values[0], values[1]);
            }

            public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            {
                return null;
            }
        }
    }
}
