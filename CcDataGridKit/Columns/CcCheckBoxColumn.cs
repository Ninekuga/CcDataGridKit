using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace CcDataGridKit
{
    /// <summary>
    /// Boolean column. Clicking the box or pressing Space toggles the value (all selected boxes toggle together as one
    /// undo step). Supports <c>bool</c> and <c>bool?</c>.
    /// </summary>
    public class CcCheckBoxColumn : CcColumn
    {
        public static readonly DependencyProperty TrueStringsProperty = DependencyProperty.Register(
            nameof(TrueStrings), typeof(string), typeof(CcCheckBoxColumn), new FrameworkPropertyMetadata("True,1,Yes,Y", OnFormatAffectingChanged));

        public static readonly DependencyProperty FalseStringsProperty = DependencyProperty.Register(
            nameof(FalseStrings), typeof(string), typeof(CcCheckBoxColumn), new FrameworkPropertyMetadata("False,0,No,N", OnFormatAffectingChanged));

        /// <summary>Comma separated texts accepted as true when pasting (case-insensitive).</summary>
        public string TrueStrings
        {
            get { return (string)GetValue(TrueStringsProperty); }
            set { SetValue(TrueStringsProperty, value); }
        }

        /// <summary>Comma separated texts accepted as false when pasting (case-insensitive).</summary>
        public string FalseStrings
        {
            get { return (string)GetValue(FalseStringsProperty); }
            set { SetValue(FalseStringsProperty, value); }
        }

        protected override CcValueFormat CreateFormat(Type valueType)
        {
            return new CcBoolFormat(valueType, Split(TrueStrings), Split(FalseStrings));
        }

        protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
        {
            CheckBox box = new CheckBox
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
                IsThreeState = CcConvert.IsNullable(ValueType) && ValueType != typeof(object),
            };
            IColumnAccessor a = Accessor;
            if (a != null)
            {
                box.SetBinding(ToggleButton_IsCheckedProperty, new Binding(a.BindingPath) { Mode = BindingMode.OneWay });
            }
            box.PreviewMouseLeftButtonDown += OnBoxMouseDown;
            return box;
        }

        protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem)
        {
            // Check boxes never enter edit mode (the grid cancels BeginEdit); this is only a fallback.
            return GenerateElement(cell, dataItem);
        }

        protected override bool CommitCellEdit(FrameworkElement editingElement)
        {
            return true;
        }

        internal override void RefreshDisplay(FrameworkElement element)
        {
            if (element != null)
            {
                BindingExpressionBase be = BindingOperations.GetBindingExpressionBase(element, ToggleButton_IsCheckedProperty);
                if (be != null)
                {
                    be.UpdateTarget();
                }
            }
        }

        private void OnBoxMouseDown(object sender, MouseButtonEventArgs e)
        {
            // The grid writes the value through the edit engine so the change is undoable; the box itself never toggles.
            e.Handled = true;
            FrameworkElement box = (FrameworkElement)sender;
            if (OwnerGrid != null)
            {
                OwnerGrid.ToggleCheckBoxFromClick(box.DataContext, this);
            }
        }

        private static string[] Split(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return new string[0];
            }
            string[] parts = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = parts[i].Trim();
            }
            return parts;
        }

        private static readonly DependencyProperty ToggleButton_IsCheckedProperty = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty;
    }
}
