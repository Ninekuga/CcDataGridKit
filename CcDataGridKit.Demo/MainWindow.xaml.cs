using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CcDataGridKit.IO;
using Microsoft.Win32;

namespace CcDataGridKit.Demo
{
    public partial class MainWindow : Window
    {
        private readonly ScriptRunner _scripts;
        private readonly DispatcherTimer _statsTimer;
        private CcDynamicSchema _schema;
        private bool _dynamicMode;
        private int _nextId;
        private int _frames;
        private string _savedLayout;

        public MainWindow()
        {
            InitializeComponent();
            _scripts = new ScriptRunner(Dispatcher);
            ScriptBox.Text = ScriptRunner.SampleScript;

            Grid.RowFactory = CreateNewRow;
            Grid.DataChanged += (s, e) => LogEvent("DataChanged: " + e.Source + ", " + e.Changes.Count + " cell(s), +" + e.AddedRows.Count + " / -" + e.RemovedRows.Count + " row(s)");
            Grid.PasteCompleted += (s, e) => LogEvent("PasteCompleted: pasted " + e.Pasted + ", skipped " + e.Skipped + ", failed " + e.Failed);
            Grid.UndoHistoryCleared += (s, e) => LogEvent("UndoHistoryCleared: " + e.Reason);
            Grid.FilterApplied += (s, e) => LogPerf("Filter", e.Elapsed, e.VisibleRows + " / " + e.TotalRows);
            Grid.SortApplied += (s, e) => LogPerf("Sort", e.Elapsed, e.VisibleRows + " rows");
            Grid.IsDirtyChanged += (s, e) => UpdateDirty();
            Grid.TransactionEnded += (s, e) => LogEvent("TransactionEnded: " + e.Transaction.Result);
            Grid.UndoLimitExceeding += OnUndoLimitExceeding;
            Grid.CopyLimitExceeding += OnCopyLimitExceeding;
            Grid.ContextMenuBuilding += OnContextMenuBuilding;

            CompositionTarget.Rendering += (s, e) => _frames++;
            _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _statsTimer.Tick += (s, e) =>
            {
                FpsText.Text = "FPS: " + _frames;
                _frames = 0;
                MemoryText.Text = "Managed memory: " + (GC.GetTotalMemory(false) / (1024 * 1024)) + " MB, working set: "
                    + (Environment.WorkingSet / (1024 * 1024)) + " MB";
            };
            _statsTimer.Start();
            Loaded += (s, e) =>
            {
                if (App.StartDynamic)
                {
                    ModeBox.SelectedIndex = 1;
                }
                LoadData();
                if (App.SmokeMode)
                {
                    RunSmoke();
                }
            };
            UpdateDirty();
        }

        // ----- Data -----

        private void OnLoadClick(object sender, RoutedEventArgs e)
        {
            LoadData();
        }

        private void LoadData()
        {
            int count;
            if (!int.TryParse(RowCountBox.Text, out count) || count < 0)
            {
                count = 500000;
            }
            _dynamicMode = ModeBox.SelectedIndex == 1;
            Stopwatch sw = Stopwatch.StartNew();
            IList source;
            if (_dynamicMode)
            {
                _schema = SampleData.CreateSchema();
                source = SampleData.CreateDynamic(_schema, count);
            }
            else
            {
                _schema = null;
                source = SampleData.CreatePoco(count);
            }
            TimeSpan generated = sw.Elapsed;
            _nextId = count + 1;
            sw.Restart();
            Grid.Columns.Clear();
            Grid.Schema = _schema;
            Grid.Source = source;
            BuildColumns();
            MeasureUntilRendered("Load " + count.ToString("N0", CultureInfo.InvariantCulture) + " rows (" + (_dynamicMode ? "dynamic" : "POCO")
                + ", generate " + generated.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture) + " ms)", sw);
        }

        private object CreateNewRow()
        {
            SampleRow row = SampleData.CreateRow(new Random(), _nextId++);
            if (!_dynamicMode)
            {
                return row;
            }
            CcDynamicRow d = _schema.NewRow();
            foreach (CcDynamicField f in _schema.Fields)
            {
                d[f.Name] = typeof(SampleRow).GetProperty(f.Name).GetValue(row);
            }
            return d;
        }

        private void BuildColumns()
        {
            ObservableCollectionAdd(new CcTextColumn { Field = "Id", Header = "Id", IsReadOnly = true, Width = 70 });
            ObservableCollectionAdd(new CcTextColumn
            {
                Field = "Name",
                Header = "Name",
                Width = 120,
                Validator = (value, row) => string.IsNullOrWhiteSpace(value as string) ? "Name must not be empty." : null,
            });
            ObservableCollectionAdd(new CcComboBoxColumn { Field = "Category", Header = "Category", Width = 100 });
            ObservableCollectionAdd(new CcComboBoxColumn { Field = "Status", Header = "Status", Width = 90 });
            ObservableCollectionAdd(new CcComboBoxColumn
            {
                Field = "Owner",
                Header = "Owner (per row)",
                Width = 110,
                ItemsSourceSelector = SampleData.OwnersFor,
            });
            ObservableCollectionAdd(new CcCheckBoxColumn { Field = "Enabled", Header = "Enabled", Width = 70 });
            ObservableCollectionAdd(new CcCheckBoxColumn { Field = "Verified", Header = "Verified?", Width = 70 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Address", Header = "Address (dec)", Width = 110 });
            ObservableCollectionAdd(new CcHexColumn { Field = "Address", Key = "Address.Hex", Header = "Address (hex)", Width = 110 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Register", Header = "Register", Width = 90 });
            ObservableCollectionAdd(new CcHexColumn { Field = "Register", Key = "Register.Hex", Header = "Register (hex)", Width = 110 });
            ObservableCollectionAdd(new CcHexColumn { Field = "Mask", Header = "Mask", Width = 80 });
            ObservableCollectionAdd(new CcHexColumn { Field = "Flags", Header = "Flags", PadWidth = 0, Prefix = "", UpperCase = false, Width = 60 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Counter", Header = "Counter", Format = "N0", Width = 120 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Price", Header = "Price", Format = "N2", Min = 0, Width = 90 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Quantity", Header = "Quantity (0-10000)", Min = 0, Max = 10000, Width = 120 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Ratio", Header = "Ratio", Format = "P1", Width = 80 });
            ObservableCollectionAdd(new CcNumericColumn { Field = "Temperature", Header = "Temp (°C)", Format = "F1", Width = 80 });
            ObservableCollectionAdd(CreateScoreColumn());
            ObservableCollectionAdd(new CcButtonColumn
            {
                Header = "Action",
                Content = "Details",
                Width = 80,
                IsEnabledPath = _dynamicMode ? "[Enabled]" : "Enabled",
                Command = new DelegateCommand(ShowDetails),
            });
            ObservableCollectionAdd(new CcTextColumn { Field = "Note", Header = "Note", Width = 140 });
            ObservableCollectionAdd(new CcTextColumn { Field = "Tag", Header = "Tag", Width = 80 });
            for (int i = 1; i <= 11; i++)
            {
                string field = "V" + i.ToString("D2", CultureInfo.InvariantCulture);
                ObservableCollectionAdd(new CcNumericColumn { Field = field, Header = field, Width = 60 });
            }
            ApplyValidationMode();
        }

        private void ObservableCollectionAdd(CcColumn column)
        {
            Grid.Columns.Add(column);
        }

        /// <summary>Template column: a bar in display mode, a slider in edit mode.</summary>
        private CcTemplateColumn CreateScoreColumn()
        {
            string path = _dynamicMode ? "[Score]" : "Score";
            FrameworkElementFactory bar = new FrameworkElementFactory(typeof(ProgressBar));
            bar.SetValue(RangeBase.MinimumProperty, 0.0);
            bar.SetValue(RangeBase.MaximumProperty, 100.0);
            bar.SetValue(FrameworkElement.HeightProperty, 8.0);
            bar.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0));
            bar.SetBinding(RangeBase.ValueProperty, new Binding(path) { Mode = BindingMode.OneWay });

            FrameworkElementFactory slider = new FrameworkElementFactory(typeof(Slider));
            slider.SetValue(RangeBase.MinimumProperty, 0.0);
            slider.SetValue(RangeBase.MaximumProperty, 100.0);
            slider.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            slider.SetBinding(RangeBase.ValueProperty, new Binding("Value") { Mode = BindingMode.TwoWay });

            return new CcTemplateColumn
            {
                Field = "Score",
                Header = "Score (template)",
                Width = 120,
                CellTemplate = new DataTemplate { VisualTree = bar },
                CellEditingTemplate = new DataTemplate { VisualTree = slider },
                Formatter = v => v == null ? string.Empty : Convert.ToDouble(v, CultureInfo.CurrentCulture).ToString("F2", CultureInfo.CurrentCulture),
            };
        }

        private void ShowDetails(object row)
        {
            CcColumn name = Grid.FindColumn("Name");
            CcColumn id = Grid.FindColumn("Id");
            MessageBox.Show(this, "Row " + id.GetDisplayText(row) + ": " + name.GetDisplayText(row), "Details");
        }

        // ----- Theme / language -----

        private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsInitialized)
            {
                return;
            }
            DemoTheme theme = (DemoTheme)ThemeBox.SelectedIndex;
            ((App)Application.Current).ApplyTheme(theme);
            if (theme == DemoTheme.Default)
            {
                ClearValue(BackgroundProperty);
                ClearValue(ForegroundProperty);
            }
            else
            {
                SetResourceReference(BackgroundProperty, "MaterialDesign.Brush.Background");
                SetResourceReference(ForegroundProperty, "MaterialDesign.Brush.Foreground");
            }
        }

        private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBoxItem item = LanguageBox.SelectedItem as ComboBoxItem;
            if (item != null)
            {
                CcLocalization.Culture = CultureInfo.GetCultureInfo((string)item.Tag);
            }
        }

        // ----- Options -----

        private void OnValidationModeChanged(object sender, RoutedEventArgs e)
        {
            ApplyValidationMode();
        }

        private void ApplyValidationMode()
        {
            if (MarkValidationBox == null)
            {
                return;
            }
            CcValidationMode mode = MarkValidationBox.IsChecked == true ? CcValidationMode.Mark : CcValidationMode.Reject;
            foreach (CcColumn c in Grid.Columns.OfType<CcColumn>())
            {
                c.ValidationMode = mode;
            }
        }

        private void OnCanSortChanged(object sender, RoutedEventArgs e)
        {
            bool on = ((CheckBox)sender).IsChecked == true;
            foreach (CcColumn c in Grid.Columns.OfType<CcColumn>())
            {
                if (!(c is CcButtonColumn))
                {
                    c.CanSort = on;
                }
            }
        }

        private void OnFrozenChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Grid != null)
            {
                Grid.FrozenColumnCount = ((ComboBox)sender).SelectedIndex;
            }
        }

        private void OnRowHeaderModeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Grid != null)
            {
                Grid.RowHeaderMode = (CcRowHeaderMode)RowHeaderBox.SelectedIndex;
            }
        }

        private void OnSaveLayoutClick(object sender, RoutedEventArgs e)
        {
            _savedLayout = Grid.GetLayout();
            LogEvent("Layout saved (" + _savedLayout.Length + " chars)");
        }

        private void OnRestoreLayoutClick(object sender, RoutedEventArgs e)
        {
            if (_savedLayout != null)
            {
                Grid.ApplyLayout(_savedLayout);
                LogEvent("Layout restored");
            }
        }

        private void OnExternalChangeClick(object sender, RoutedEventArgs e)
        {
            if (Grid.Rows.Count == 0)
            {
                return;
            }
            // Bypasses the grid API on purpose: the grid detects it and clears the undo history.
            object row = Grid.Rows[0];
            if (row is SampleRow)
            {
                ((SampleRow)row).Note = "changed outside " + DateTime.Now.ToLongTimeString();
            }
            else
            {
                ((CcDynamicRow)row)["Note"] = "changed outside " + DateTime.Now.ToLongTimeString();
            }
        }

        private void OnFilterApiClick(object sender, RoutedEventArgs e)
        {
            CcColumn column = Grid.FindColumn("Quantity");
            Grid.SetColumnFilter(column, new[] { new CcFilterDescriptor(column, CcFilterOperator.GreaterThan, 250) });
        }

        private void OnClearFiltersClick(object sender, RoutedEventArgs e)
        {
            Grid.ClearFilters();
        }

        private void OnMarkSavedClick(object sender, RoutedEventArgs e)
        {
            Grid.MarkSaved();
        }

        private void UpdateDirty()
        {
            DirtyText.Text = Grid.IsDirty ? "● Modified" : "Saved";
            Title = "CcDataGridKit Demo" + (Grid.IsDirty ? " *" : string.Empty);
        }

        private void OnUndoLimitExceeding(object sender, CcLimitExceedingEventArgs e)
        {
            if (App.SmokeMode)
            {
                return;
            }
            MessageBoxResult r = MessageBox.Show(this,
                "This change affects " + e.CellCount.ToString("N0", CultureInfo.CurrentCulture) + " cells, more than the undo limit ("
                + e.Limit.ToString("N0", CultureInfo.CurrentCulture) + ").\nContinue without undo? (the undo history will be cleared)",
                "Undo limit", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            e.Cancel = r != MessageBoxResult.Yes;
        }

        private void OnCopyLimitExceeding(object sender, CcLimitExceedingEventArgs e)
        {
            if (App.SmokeMode)
            {
                return;
            }
            MessageBoxResult r = MessageBox.Show(this,
                "Copy " + e.CellCount.ToString("N0", CultureInfo.CurrentCulture) + " cells? This may take a while.",
                "Copy", MessageBoxButton.YesNo, MessageBoxImage.Question);
            e.Cancel = r != MessageBoxResult.Yes;
        }

        private void OnContextMenuBuilding(object sender, CcContextMenuBuildingEventArgs e)
        {
            if (e.Area == CcContextMenuArea.Cell && e.Row != null)
            {
                object row = e.Row;
                MenuItem item = new MenuItem { Header = "Demo: show details" };
                item.Click += (s, a) => ShowDetails(row);
                e.Items.Add(new Separator());
                e.Items.Add(item);
            }
        }

        // ----- CSV -----

        private void OnSaveCsvClick(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "data.csv" };
            if (dlg.ShowDialog(this) != true)
            {
                return;
            }
            Stopwatch sw = Stopwatch.StartNew();
            CcCsv.Export(Grid, dlg.FileName);
            Grid.MarkSaved();
            LogPerf("Export CSV", sw.Elapsed, Grid.Rows.Count + " rows");
        }

        private void OnOpenCsvClick(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
            if (dlg.ShowDialog(this) != true)
            {
                return;
            }
            Stopwatch sw = Stopwatch.StartNew();
            CcCsvImportResult result = CcCsv.Import(Grid, dlg.FileName);
            IList source;
            if (_dynamicMode)
            {
                source = new System.Collections.ObjectModel.ObservableCollection<CcDynamicRow>(result.Rows.Cast<CcDynamicRow>());
            }
            else
            {
                source = new System.Collections.ObjectModel.ObservableCollection<SampleRow>(result.Rows.Cast<SampleRow>());
            }
            Grid.Source = source;
            Grid.MarkSaved();
            LogPerf("Import CSV", sw.Elapsed, result.Rows.Count + " rows, " + result.Errors.Count + " error(s)");
            if (result.Errors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, result.Errors.Take(20)), "Import errors");
            }
        }

        // ----- Performance -----

        private void OnPerfSelectAll(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Grid.SelectAllVisible();
            MeasureUntilRendered("Select all", sw);
        }

        private void OnPerfCopy(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            bool ok = Grid.CopySelection();
            LogPerf("Copy", sw.Elapsed, ok ? "ok" : "cancelled / nothing");
        }

        private void OnPerfPaste(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Grid.PasteFromClipboard();
            MeasureUntilRendered("Paste", sw);
        }

        private void OnPerfFillDown(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Grid.FillDown();
            MeasureUntilRendered("Fill down", sw);
        }

        private void OnPerfUndo(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Grid.Undo();
            MeasureUntilRendered("Undo", sw);
        }

        private void OnPerfRedo(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Grid.Redo();
            MeasureUntilRendered("Redo", sw);
        }

        private void OnPerfSort(object sender, RoutedEventArgs e)
        {
            Grid.SortBy(Grid.FindColumn("Price"), ListSortDirection.Descending);
        }

        private void OnPerfClearSort(object sender, RoutedEventArgs e)
        {
            Grid.ClearSort();
        }

        private void OnPerfGc(object sender, RoutedEventArgs e)
        {
            Stopwatch sw = Stopwatch.StartNew();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            LogPerf("GC", sw.Elapsed, (GC.GetTotalMemory(false) / (1024 * 1024)) + " MB");
        }

        private void OnClearPerfLog(object sender, RoutedEventArgs e)
        {
            PerfLog.Items.Clear();
        }

        /// <summary>Logs the synchronous time and the time until the next render pass completed.</summary>
        private void MeasureUntilRendered(string operation, Stopwatch sw)
        {
            TimeSpan sync = sw.Elapsed;
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
                LogPerf(operation, sync, "with render " + sw.Elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture) + " ms")));
        }

        private void LogPerf(string operation, TimeSpan elapsed, string detail)
        {
            if (App.SmokeMode)
            {
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF {0}: {1:F0} ms {2}", operation, elapsed.TotalMilliseconds, detail));
            }
            PerfLog.Items.Insert(0, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss} {1,-14} {2,8:F0} ms  {3}", DateTime.Now, operation, elapsed.TotalMilliseconds, detail));
        }

        private void LogEvent(string text)
        {
            EventText.Text = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + text;
        }

        // ----- IronPython -----

        private async void OnRunScriptClick(object sender, RoutedEventArgs e)
        {
            if (_scripts.IsRunning)
            {
                return;
            }
            RunButton.IsEnabled = false;
            AppendOutput("--- run ---");
            Dictionary<string, object> variables = new Dictionary<string, object>
            {
                { "grid", Grid },
                { "rows", Grid.Rows },
                { "visible", Grid.VisibleRows },
            };
            try
            {
                TimeSpan elapsed = await _scripts.RunAsync(ScriptBox.Text, variables, AppendOutput);
                LogPerf("Script", elapsed, string.Empty);
                AppendOutput("--- finished in " + elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture) + " ms ---");
            }
            finally
            {
                RunButton.IsEnabled = true;
            }
        }

        private void OnSampleScriptClick(object sender, RoutedEventArgs e)
        {
            ScriptBox.Text = ScriptRunner.SampleScript;
        }

        private void OnClearOutputClick(object sender, RoutedEventArgs e)
        {
            OutputBox.Clear();
        }

        private void AppendOutput(string text)
        {
            OutputBox.AppendText(text + Environment.NewLine);
            OutputBox.ScrollToEnd();
        }
    }

    /// <summary>Minimal ICommand used by the button column.</summary>
    public sealed class DelegateCommand : ICommand
    {
        private readonly Action<object> _execute;

        public DelegateCommand(Action<object> execute)
        {
            _execute = execute;
        }

        public event EventHandler CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object parameter)
        {
            return true;
        }

        public void Execute(object parameter)
        {
            _execute(parameter);
        }
    }
}
