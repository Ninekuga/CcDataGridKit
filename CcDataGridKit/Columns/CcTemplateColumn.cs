using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace CcDataGridKit
{
    /// <summary>
    /// DataContext of the editing template of a <see cref="CcTemplateColumn"/>. Bind editors to <see cref="Value"/>;
    /// the value is written through the grid (undoable, validated) when the edit is committed.
    /// </summary>
    public sealed class CcCellEditContext : INotifyPropertyChanged
    {
        private object _value;

        internal CcCellEditContext(object row, object value)
        {
            Row = row;
            _value = value;
            OriginalValue = value;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public object Row { get; }

        public object OriginalValue { get; }

        public object Value
        {
            get
            {
                return _value;
            }
            set
            {
                if (!Equals(_value, value))
                {
                    _value = value;
                    PropertyChangedEventHandler h = PropertyChanged;
                    if (h != null)
                    {
                        h(this, new PropertyChangedEventArgs(nameof(Value)));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Column with custom templates. The display template's DataContext is the row. The editing template's DataContext
    /// is a <see cref="CcCellEditContext"/>. Without a <see cref="CellTemplate"/> the column renders formatted text.
    /// </summary>
    public class CcTemplateColumn : CcColumn
    {
        public static readonly DependencyProperty CellTemplateProperty = DependencyProperty.Register(
            nameof(CellTemplate), typeof(DataTemplate), typeof(CcTemplateColumn), new FrameworkPropertyMetadata(null));

        public static readonly DependencyProperty CellEditingTemplateProperty = DependencyProperty.Register(
            nameof(CellEditingTemplate), typeof(DataTemplate), typeof(CcTemplateColumn), new FrameworkPropertyMetadata(null));

        /// <summary>The row an editing element was generated for (its DataContext is not reliable at PrepareCellForEdit time).</summary>
        private static readonly DependencyProperty EditRowProperty = DependencyProperty.RegisterAttached(
            "EditRow", typeof(object), typeof(CcTemplateColumn), new PropertyMetadata(null));

        public DataTemplate CellTemplate
        {
            get { return (DataTemplate)GetValue(CellTemplateProperty); }
            set { SetValue(CellTemplateProperty, value); }
        }

        public DataTemplate CellEditingTemplate
        {
            get { return (DataTemplate)GetValue(CellEditingTemplateProperty); }
            set { SetValue(CellEditingTemplateProperty, value); }
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcValueFormat(valueType);
        }

        protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
        {
            if (CellTemplate == null)
            {
                return CreateTextDisplay();
            }
            ContentPresenter presenter = new ContentPresenter { ContentTemplate = CellTemplate };
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding());
            return presenter;
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
        {
            DataTemplate template = CellEditingTemplate;
            FrameworkElement element;
            if (template == null)
            {
                element = new TextBox { BorderThickness = new Thickness(0), VerticalContentAlignment = VerticalAlignment.Center };
            }
            else
            {
                element = new ContentPresenter { ContentTemplate = template };
            }
            element.SetValue(EditRowProperty, dataItem ?? (cell == null ? null : cell.DataContext));
            return element;
        }

        protected override object PrepareCellForEdit(FrameworkElement editingElement, RoutedEventArgs editingEventArgs)
        {
            object row = editingElement.GetValue(EditRowProperty) ?? editingElement.DataContext;
            IColumnAccessor a = Accessor;
            object value = a == null ? null : a.Get(row);
            TextBox tb = editingElement as TextBox;
            if (tb != null)
            {
                tb.Text = GetDisplayText(row);
                tb.SelectAll();
                tb.Focus();
                return value;
            }
            ContentPresenter presenter = editingElement as ContentPresenter;
            if (presenter != null)
            {
                presenter.Content = new CcCellEditContext(row, value);
                presenter.Focus();
            }
            return value;
        }

        protected override bool CommitCellEdit(FrameworkElement editingElement)
        {
            if (OwnerGrid == null)
            {
                return true;
            }
            TextBox tb = editingElement as TextBox;
            if (tb != null)
            {
                return OwnerGrid.CommitCellText(tb.GetValue(EditRowProperty) ?? tb.DataContext, this, tb.Text, tb);
            }
            ContentPresenter presenter = editingElement as ContentPresenter;
            CcCellEditContext ctx = presenter == null ? null : presenter.Content as CcCellEditContext;
            if (ctx == null || Equals(ctx.Value, ctx.OriginalValue))
            {
                return true;
            }
            return OwnerGrid.CommitCellValue(ctx.Row, this, ctx.Value, editingElement);
        }

        protected override void CancelCellEdit(FrameworkElement editingElement, object uneditedValue)
        {
        }

        internal override void RefreshDisplay(FrameworkElement element)
        {
            if (CellTemplate == null)
            {
                base.RefreshDisplay(element);
            }
        }
    }
}
