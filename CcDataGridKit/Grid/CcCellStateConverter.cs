using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace CcDataGridKit
{
    /// <summary>
    /// Multi-value converter used by the cell style. Bindings: [0] row (DataContext), [1] column, [2] version number,
    /// [3] the owning grid. The version binding only triggers re-evaluation.
    /// </summary>
    public sealed class CcCellStateConverter : IMultiValueConverter
    {
        public static readonly CcCellStateConverter IsSelected = new CcCellStateConverter(0);
        public static readonly CcCellStateConverter HasError = new CcCellStateConverter(1);
        public static readonly CcCellStateConverter ErrorText = new CcCellStateConverter(2);

        private readonly int _mode;

        private CcCellStateConverter(int mode)
        {
            _mode = mode;
        }

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length < 4)
            {
                return _mode == 2 ? null : (object)false;
            }
            object row = values[0];
            CcColumn column = values[1] as CcColumn;
            CcDataGrid grid = values[3] as CcDataGrid;
            if (grid == null || column == null || row == null || row == DependencyProperty.UnsetValue)
            {
                return _mode == 2 ? null : (object)false;
            }
            switch (_mode)
            {
                case 0:
                    return grid.IsCellSelected(row, column);
                case 1:
                    return grid.GetCellError(row, column.Field) != null;
                default:
                    return grid.GetCellError(row, column.Field);
            }
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            return null;
        }
    }

    /// <summary>True when all bound booleans are true (used for header filter button visibility).</summary>
    public sealed class CcAllTrueToVisibilityConverter : IMultiValueConverter
    {
        public static readonly CcAllTrueToVisibilityConverter Instance = new CcAllTrueToVisibilityConverter();

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            foreach (object v in values)
            {
                if (!(v is bool) || !(bool)v)
                {
                    return Visibility.Collapsed;
                }
            }
            return Visibility.Visible;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            return null;
        }
    }

    /// <summary>Visible when the value is non-null (and, for collections, non-empty).</summary>
    public sealed class CcNotNullToVisibilityConverter : IValueConverter
    {
        public static readonly CcNotNullToVisibilityConverter Instance = new CcNotNullToVisibilityConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null)
            {
                return Visibility.Collapsed;
            }
            System.Collections.ICollection c = value as System.Collections.ICollection;
            if (c != null && c.Count == 0)
            {
                return Visibility.Collapsed;
            }
            string s = value as string;
            if (s != null && s.Length == 0)
            {
                return Visibility.Collapsed;
            }
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    /// <summary>Localized UI text for template bindings: <c>{Binding Source={x:Static cc:CcText.Instance}, Path=[Key]}</c>.</summary>
    public sealed class CcText : System.ComponentModel.INotifyPropertyChanged
    {
        public static readonly CcText Instance = new CcText();

        private CcText()
        {
            CcLocalization.Changed += (s, e) =>
            {
                System.ComponentModel.PropertyChangedEventHandler h = PropertyChanged;
                if (h != null)
                {
                    h(this, new System.ComponentModel.PropertyChangedEventArgs(Binding.IndexerName));
                }
            };
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        public string this[string key]
        {
            get { return CcLocalization.Get(key); }
        }
    }

    /// <summary>Resource keys of the default theme brushes and styles (override them in application resources).</summary>
    public static class CcResourceKeys
    {
        public static readonly ComponentResourceKey CellStyleKey = new ComponentResourceKey(typeof(CcDataGrid), "CellStyle");
        public static readonly ComponentResourceKey ColumnHeaderStyleKey = new ComponentResourceKey(typeof(CcDataGrid), "ColumnHeaderStyle");
        public static readonly ComponentResourceKey ColumnHeaderContentTemplateKey = new ComponentResourceKey(typeof(CcDataGrid), "ColumnHeaderContentTemplate");
        public static readonly ComponentResourceKey RowHeaderStyleKey = new ComponentResourceKey(typeof(CcDataGrid), "RowHeaderStyle");

        public static readonly ComponentResourceKey BackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "BackgroundBrush");
        public static readonly ComponentResourceKey ForegroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "ForegroundBrush");
        public static readonly ComponentResourceKey BorderBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "BorderBrush");
        public static readonly ComponentResourceKey SelectionBackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "SelectionBackgroundBrush");
        public static readonly ComponentResourceKey SelectionForegroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "SelectionForegroundBrush");
        public static readonly ComponentResourceKey CurrentCellBorderBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "CurrentCellBorderBrush");
        public static readonly ComponentResourceKey ErrorBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "ErrorBrush");
        public static readonly ComponentResourceKey HeaderBackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "HeaderBackgroundBrush");
        public static readonly ComponentResourceKey HeaderForegroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "HeaderForegroundBrush");
        public static readonly ComponentResourceKey GridLineBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "GridLineBrush");
        public static readonly ComponentResourceKey AlternatingRowBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "AlternatingRowBrush");
        public static readonly ComponentResourceKey ToolbarBackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "ToolbarBackgroundBrush");
        public static readonly ComponentResourceKey OverlayBackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "OverlayBackgroundBrush");
        public static readonly ComponentResourceKey AccentBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "AccentBrush");
        public static readonly ComponentResourceKey PopupBackgroundBrushKey = new ComponentResourceKey(typeof(CcDataGrid), "PopupBackgroundBrush");
    }
}
