using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace CcDataGridKit
{
    /// <summary>Excel-style column filter: a condition (operator + values) and a checked list of distinct values.</summary>
    internal sealed class CcColumnFilterPopup
    {
        private const int MaxValues = 1000;

        private readonly CcDataGrid _grid;
        private readonly CcColumn _column;
        private readonly Popup _popup;
        private readonly ComboBox _operator;
        private readonly TextBox _value1;
        private readonly TextBox _value2;
        private readonly TextBlock _andText;
        private readonly TextBox _search;
        private readonly CheckBox _selectAll;
        private readonly ListBox _list;
        private readonly TextBlock _info;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly List<ValueItem> _items = new List<ValueItem>();
        private readonly HashSet<object> _initiallyChecked;
        private bool _updatingSelectAll;

        private CcColumnFilterPopup(CcDataGrid grid, CcColumn column, FrameworkElement target)
        {
            _grid = grid;
            _column = column;

            CcFilterDescriptor condition = null;
            CcFilterDescriptor valueFilter = null;
            foreach (CcFilterDescriptor d in grid.Filters)
            {
                if (!ReferenceEquals(d.Column, column))
                {
                    continue;
                }
                if (d.Operator == CcFilterOperator.In)
                {
                    valueFilter = d;
                }
                else
                {
                    condition = d;
                }
            }
            _initiallyChecked = valueFilter == null ? null : new HashSet<object>(valueFilter.Values, CcValueComparer.Instance);

            StackPanel root = new StackPanel { Margin = new Thickness(10), Width = 280 };

            root.Children.Add(new TextBlock { Text = CcLocalization.Get("Filter_Operator"), Margin = new Thickness(0, 0, 0, 4) });
            _operator = new ComboBox { Margin = new Thickness(0, 0, 0, 4) };
            _operator.Items.Add(new OperatorItem(null));
            foreach (CcFilterOperator op in Enum.GetValues(typeof(CcFilterOperator)))
            {
                if (op != CcFilterOperator.In)
                {
                    _operator.Items.Add(new OperatorItem(op));
                }
            }
            _operator.SelectedIndex = 0;
            root.Children.Add(_operator);

            _value1 = new TextBox { Margin = new Thickness(0, 0, 0, 4) };
            _andText = new TextBlock { Text = CcLocalization.Get("Filter_And"), Margin = new Thickness(0, 0, 0, 4) };
            _value2 = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
            root.Children.Add(_value1);
            root.Children.Add(_andText);
            root.Children.Add(_value2);

            root.Children.Add(new Separator { Margin = new Thickness(0, 4, 0, 8) });
            _search = new TextBox { Margin = new Thickness(0, 0, 0, 4), ToolTip = CcLocalization.Get("Filter_SearchValues") };
            root.Children.Add(new TextBlock { Text = CcLocalization.Get("Filter_SearchValues"), Margin = new Thickness(0, 0, 0, 4) });
            root.Children.Add(_search);
            _selectAll = new CheckBox { Content = CcLocalization.Get("Filter_SelectAll"), IsChecked = true, Margin = new Thickness(0, 4, 0, 4), IsThreeState = true };
            root.Children.Add(_selectAll);
            _list = new ListBox { Height = 220, Margin = new Thickness(0, 0, 0, 4) };
            VirtualizingPanel.SetIsVirtualizing(_list, true);
            VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
            _list.ItemTemplate = CreateItemTemplate();
            root.Children.Add(_list);
            _info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Text = CcLocalization.Get("Filter_Loading"), Opacity = 0.75 };
            root.Children.Add(_info);

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button apply = new Button { Content = CcLocalization.Get("Filter_Apply"), MinWidth = 70, Margin = new Thickness(0, 0, 6, 0), IsDefault = true };
            Button clear = new Button { Content = CcLocalization.Get("Filter_Clear"), MinWidth = 70, Margin = new Thickness(0, 0, 6, 0) };
            Button cancel = new Button { Content = CcLocalization.Get("Filter_Cancel"), MinWidth = 70, IsCancel = true };
            buttons.Children.Add(apply);
            buttons.Children.Add(clear);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);

            Border border = new Border
            {
                Child = root,
                BorderThickness = new Thickness(1),
                Background = grid.PopupBackground ?? SystemColors.WindowBrush,
                BorderBrush = grid.GridLineBrush ?? SystemColors.ActiveBorderBrush,
            };
            TextElement_SetForeground(border, grid.Foreground);

            _popup = new Popup
            {
                Child = border,
                PlacementTarget = target ?? grid,
                Placement = PlacementMode.Bottom,
                StaysOpen = false,
                AllowsTransparency = false,
            };

            if (condition != null)
            {
                foreach (object o in _operator.Items)
                {
                    OperatorItem oi = (OperatorItem)o;
                    if (oi.Operator == condition.Operator)
                    {
                        _operator.SelectedItem = oi;
                    }
                }
                _value1.Text = OperandText(condition.Value);
                _value2.Text = OperandText(condition.Value2);
            }

            _operator.SelectionChanged += (s, e) => UpdateValueBoxes();
            _search.TextChanged += (s, e) => ApplySearch();
            _selectAll.Click += (s, e) => OnSelectAllClicked();
            apply.Click += (s, e) => Apply();
            clear.Click += (s, e) =>
            {
                _grid.SetColumnFilter(_column, null);
                Close();
            };
            cancel.Click += (s, e) => Close();
            _popup.Closed += (s, e) => _cts.Cancel();
            _popup.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };
            UpdateValueBoxes();
        }

        public static void Show(CcDataGrid grid, CcColumn column, FrameworkElement target)
        {
            CcColumnFilterPopup popup = new CcColumnFilterPopup(grid, column, target);
            popup._popup.IsOpen = true;
            popup.LoadValuesAsync();
        }

        private async void LoadValuesAsync()
        {
            bool truncated = false;
            List<object> values;
            try
            {
                values = await _grid.GetDistinctValuesAsync(_column, MaxValues, _cts.Token, t => truncated = t);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            CcValueFormat format = _column.GetFormat();
            foreach (object v in values)
            {
                string display = v == null ? CcLocalization.Get("Filter_Empty") : format.Format(null, v);
                bool isChecked = _initiallyChecked == null || _initiallyChecked.Contains(v);
                _items.Add(new ValueItem(v, display, isChecked, OnItemCheckedChanged));
            }
            _info.Text = truncated ? CcLocalization.Format("Filter_TooManyValues", MaxValues) : string.Empty;
            _info.Visibility = truncated ? Visibility.Visible : Visibility.Collapsed;
            ApplySearch();
        }

        private void ApplySearch()
        {
            string text = _search.Text;
            if (string.IsNullOrEmpty(text))
            {
                _list.ItemsSource = _items;
            }
            else
            {
                List<ValueItem> filtered = new List<ValueItem>();
                foreach (ValueItem item in _items)
                {
                    if (item.Display.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    {
                        filtered.Add(item);
                    }
                }
                _list.ItemsSource = filtered;
            }
            UpdateSelectAllState();
        }

        private void OnSelectAllClicked()
        {
            // 不採用 CheckBox 自身切換後的值：IsThreeState 會讓點擊依 true → null → false 循環，
            // 全選時點一下只會變成 null。改依項目目前狀態決定：已全選則全部取消，否則全部勾選（同 Excel）。
            bool allChecked = true;
            foreach (object o in _list.Items)
            {
                if (!((ValueItem)o).IsChecked)
                {
                    allChecked = false;
                    break;
                }
            }
            bool check = !allChecked;
            _updatingSelectAll = true;
            foreach (object o in _list.Items)
            {
                ((ValueItem)o).IsChecked = check;
            }
            _updatingSelectAll = false;
            UpdateSelectAllState();
        }

        private void OnItemCheckedChanged()
        {
            if (!_updatingSelectAll)
            {
                UpdateSelectAllState();
            }
        }

        private void UpdateSelectAllState()
        {
            int total = 0;
            int on = 0;
            foreach (object o in _list.Items)
            {
                total++;
                if (((ValueItem)o).IsChecked)
                {
                    on++;
                }
            }
            _selectAll.IsChecked = on == total ? true : (on == 0 ? (bool?)false : null);
        }

        private void UpdateValueBoxes()
        {
            OperatorItem item = _operator.SelectedItem as OperatorItem;
            bool needs = item != null && item.Operator.HasValue && CcFilterDescriptor.NeedsValue(item.Operator.Value);
            bool between = item != null && item.Operator == CcFilterOperator.Between;
            _value1.Visibility = needs ? Visibility.Visible : Visibility.Collapsed;
            _andText.Visibility = between ? Visibility.Visible : Visibility.Collapsed;
            _value2.Visibility = between ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Apply()
        {
            List<CcFilterDescriptor> list = new List<CcFilterDescriptor>();
            OperatorItem item = _operator.SelectedItem as OperatorItem;
            if (item != null && item.Operator.HasValue)
            {
                CcFilterOperator op = item.Operator.Value;
                CcFilterDescriptor d = new CcFilterDescriptor(_column, op,
                    CcFilterDescriptor.NeedsValue(op) ? _value1.Text : null,
                    op == CcFilterOperator.Between ? _value2.Text : null);
                if (!CcFilterDescriptor.IsTextOperator(op) && CcFilterDescriptor.NeedsValue(op))
                {
                    // Validate the operand now so the user gets feedback in the popup.
                    try
                    {
                        CcFilterCompiler.Compile(_column.Accessor, _column.GetFormat(), op, d.Value, d.Value2, null);
                    }
                    catch (CcFilterException ex)
                    {
                        _info.Text = CcLocalization.Format("Status_FilterError", ex.Message);
                        _info.Visibility = Visibility.Visible;
                        return;
                    }
                }
                list.Add(d);
            }
            if (_items.Count > 0)
            {
                bool all = true;
                List<object> values = new List<object>();
                foreach (ValueItem v in _items)
                {
                    if (v.IsChecked)
                    {
                        values.Add(v.Value);
                    }
                    else
                    {
                        all = false;
                    }
                }
                if (!all)
                {
                    list.Add(new CcFilterDescriptor(_column, values));
                }
            }
            _grid.SetColumnFilter(_column, list);
            Close();
        }

        private void Close()
        {
            _popup.IsOpen = false;
        }

        private static string OperandText(object value)
        {
            return value == null ? string.Empty : Convert.ToString(value, System.Globalization.CultureInfo.CurrentCulture);
        }

        private static DataTemplate CreateItemTemplate()
        {
            FrameworkElementFactory cb = new FrameworkElementFactory(typeof(CheckBox));
            cb.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsChecked") { Mode = BindingMode.TwoWay });
            cb.SetBinding(ContentControl.ContentProperty, new Binding("Display"));
            return new DataTemplate { VisualTree = cb };
        }

        private static void TextElement_SetForeground(DependencyObject d, System.Windows.Media.Brush brush)
        {
            if (brush != null)
            {
                System.Windows.Documents.TextElement.SetForeground(d, brush);
            }
        }

        private sealed class OperatorItem
        {
            public OperatorItem(CcFilterOperator? op)
            {
                Operator = op;
            }

            public CcFilterOperator? Operator { get; }

            public override string ToString()
            {
                return Operator.HasValue ? CcLocalization.Get("Op_" + Operator.Value) : CcLocalization.Get("Filter_None");
            }
        }

        private sealed class ValueItem : INotifyPropertyChanged
        {
            private readonly Action _changed;
            private bool _isChecked;

            public ValueItem(object value, string display, bool isChecked, Action changed)
            {
                Value = value;
                Display = display;
                _isChecked = isChecked;
                _changed = changed;
            }

            public event PropertyChangedEventHandler PropertyChanged;

            public object Value { get; }

            public string Display { get; }

            public bool IsChecked
            {
                get
                {
                    return _isChecked;
                }
                set
                {
                    if (_isChecked != value)
                    {
                        _isChecked = value;
                        PropertyChangedEventHandler h = PropertyChanged;
                        if (h != null)
                        {
                            h(this, new PropertyChangedEventArgs(nameof(IsChecked)));
                        }
                        _changed();
                    }
                }
            }
        }
    }
}
