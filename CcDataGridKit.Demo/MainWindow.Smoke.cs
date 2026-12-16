using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using CcDataGridKit.IO;

namespace CcDataGridKit.Demo
{
    /// <summary>
    /// Automated smoke / performance run, started with <c>CcDataGridKit.Demo.exe --smoke</c>.
    /// Results are appended to <see cref="App.LogPath"/>; the process exits with 0 on success, 1 when a step failed.
    /// </summary>
    public partial class MainWindow
    {
        private int _smokeFailures;

        private async void RunSmoke()
        {
            App.Log("=== smoke start (" + (_dynamicMode ? "dynamic" : "POCO") + ") ===");
            await Rendered();

            await Step("options", async () =>
            {
                Grid.ShowColumnFilter = true;
                Grid.ShowQuickSearch = true;
                Grid.AllowSorting = true;
                Grid.AllowDeleteRows = true;
                Grid.AllowAddRows = true;
                Grid.AllowClearCells = true;
                foreach (CcColumn c in Grid.Columns.OfType<CcColumn>().Where(c => !(c is CcButtonColumn)))
                {
                    c.CanSort = true;
                }
                await Rendered();
            });

            int rowCount = Grid.Rows.Count;
            int quantity = Grid.FindColumn("Quantity").DisplayIndex;
            int v01 = Grid.FindColumn("V01").DisplayIndex;

            await Step("scroll 200 pages", async () =>
            {
                ScrollViewer sv = (ScrollViewer)Grid.Template.FindName("DG_ScrollViewer", Grid);
                Stopwatch sw = Stopwatch.StartNew();
                int frames = 200;
                for (int i = 0; i < frames; i++)
                {
                    sv.ScrollToVerticalOffset(i * 997 % Math.Max(1, rowCount));
                    await NextFrame();
                }
                double avg = sw.Elapsed.TotalMilliseconds / frames;
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF scroll: {0:F1} ms/frame ({1:F0} fps) over {2} random jumps", avg, 1000 / avg, frames));
                sv.ScrollToHome();
                await Rendered();
                sw.Restart();
                for (int i = 0; i < frames; i++)
                {
                    sv.ScrollToVerticalOffset(i * 3);
                    await NextFrame();
                }
                avg = sw.Elapsed.TotalMilliseconds / frames;
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF scroll: {0:F1} ms/frame ({1:F0} fps) over {2} frames of 3-row steps", avg, 1000 / avg, frames));
                sv.ScrollToHome();
                await Rendered();
            });

            await Step("copy 10x2", async () =>
            {
                Grid.SelectRange(0, quantity, 9, quantity + 1);
                string text = Grid.GetSelectionText();
                Check(text.Split('\n').Length >= 10, "copy should produce 10 lines");
                await Rendered();
            });

            await Step("paste 10k cells", async () =>
            {
                StringBuilder sb = new StringBuilder();
                for (int r = 0; r < 1000; r++)
                {
                    for (int c = 0; c < 10; c++)
                    {
                        if (c > 0)
                        {
                            sb.Append('\t');
                        }
                        sb.Append(r * 10 + c);
                    }
                    sb.Append("\r\n");
                }
                Grid.SelectRange(0, v01, 0, v01);
                Stopwatch sw = Stopwatch.StartNew();
                CcPasteCompletedEventArgs result = Grid.PasteText(sb.ToString());
                TimeSpan sync = sw.Elapsed;
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF paste 10k: {0:F0} ms (render {1:F0} ms) pasted={2} skipped={3} failed={4}",
                    sync.TotalMilliseconds, sw.Elapsed.TotalMilliseconds, result.Pasted, result.Skipped, result.Failed));
                Check(result.Pasted == 10000, "pasted should be 10000 but was " + result.Pasted);
                Check(Equals(GetValue(Grid.VisibleRows[999], "V10"), 9999), "V10 of row 999 should be 9999");
            });

            await Step("paste invalid", async () =>
            {
                Grid.SelectRange(0, quantity, 0, quantity);
                CcPasteCompletedEventArgs result = Grid.PasteText("abc\r\n-5\r\n42");
                await Rendered();
                Check(result.Failed == 2 && result.Pasted == 1, "expected 1 pasted / 2 failed, got " + result.Pasted + " / " + result.Failed);
            });

            object firstRow = Grid.VisibleRows[0];
            object oldQuantity = GetValue(Grid.VisibleRows[rowCount - 1], "Quantity");

            await Step("fill down full column", async () =>
            {
                Grid.SelectRange(0, quantity, rowCount - 1, quantity);
                Stopwatch sw = Stopwatch.StartNew();
                Grid.FillDown();
                TimeSpan sync = sw.Elapsed;
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF fill down {0} cells: {1:F0} ms (render {2:F0} ms)", rowCount, sync.TotalMilliseconds, sw.Elapsed.TotalMilliseconds));
                Check(Equals(GetValue(Grid.VisibleRows[rowCount - 1], "Quantity"), GetValue(firstRow, "Quantity")), "fill down did not copy the first value");
            });

            await Step("undo / redo fill down", async () =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                Grid.Undo();
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF undo {0} cells: {1:F0} ms", rowCount, sw.Elapsed.TotalMilliseconds));
                Check(Equals(GetValue(Grid.VisibleRows[rowCount - 1], "Quantity"), oldQuantity), "undo did not restore the value");
                sw.Restart();
                Grid.Redo();
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF redo {0} cells: {1:F0} ms", rowCount, sw.Elapsed.TotalMilliseconds));
                Grid.Undo();
                await Rendered();
            });

            await Step("select all", async () =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                Grid.SelectAllVisible();
                TimeSpan sync = sw.Elapsed;
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF select all: {0:F0} ms (render {1:F0} ms)", sync.TotalMilliseconds, sw.Elapsed.TotalMilliseconds));
            });

            await Step("copy all", async () =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                string text = Grid.GetSelectionText();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF copy all: {0:F0} ms, {1:N0} chars", sw.Elapsed.TotalMilliseconds, text == null ? 0 : text.Length));
                await Rendered();
            });

            await Step("sort", async () =>
            {
                Task<CcViewChangedEventArgs> sorted = Once<CcViewChangedEventArgs>(h => Grid.SortApplied += h, h => Grid.SortApplied -= h);
                Grid.SortBy(Grid.FindColumn("Price"), ListSortDirection.Descending);
                CcViewChangedEventArgs e = await sorted;
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF sort Price: {0:F0} ms", e.Elapsed.TotalMilliseconds));
                decimal a = (decimal)GetValue(Grid.VisibleRows[0], "Price");
                decimal b = (decimal)GetValue(Grid.VisibleRows[1], "Price");
                Check(a >= b, "sort order is wrong");
                Grid.ClearSort();
                await Rendered();
            });

            await Step("column filter", async () =>
            {
                CcColumn column = Grid.FindColumn("Quantity");
                Task<CcViewChangedEventArgs> filtered = Once<CcViewChangedEventArgs>(h => Grid.FilterApplied += h, h => Grid.FilterApplied -= h);
                Grid.SetColumnFilter(column, new[] { new CcFilterDescriptor(column, CcFilterOperator.GreaterThan, 250) });
                CcViewChangedEventArgs e = await filtered;
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF filter Quantity>250: {0:F0} ms, {1} / {2} rows", e.Elapsed.TotalMilliseconds, e.VisibleRows, e.TotalRows));
                Check(Grid.VisibleRows.All(r => (int)GetValue(r, "Quantity") > 250), "filter let through a row <= 250");
                await Rendered();
            });

            await Step("quick search", async () =>
            {
                Task<CcViewChangedEventArgs> filtered = Once<CcViewChangedEventArgs>(h => Grid.FilterApplied += h, h => Grid.FilterApplied -= h);
                Grid.QuickSearchText = "device 0012";
                CcViewChangedEventArgs e = await filtered;
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF quick search: {0:F0} ms, {1} rows", e.Elapsed.TotalMilliseconds, e.VisibleRows));
                Task<CcViewChangedEventArgs> cleared = Once<CcViewChangedEventArgs>(h => Grid.FilterApplied += h, h => Grid.FilterApplied -= h);
                Grid.QuickSearchText = string.Empty;
                Grid.ClearFilters();
                await cleared;
                await Rendered();
                Check(Grid.VisibleRows.Count == rowCount, "clearing filters should show all rows");
            });

            await Step("distinct values", async () =>
            {
                Stopwatch sw = Stopwatch.StartNew();
                bool truncated = false;
                List<object> values = await Grid.GetDistinctValuesAsync(Grid.FindColumn("Status"), 1000, System.Threading.CancellationToken.None, t => truncated = t);
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF distinct Status: {0:F0} ms, {1} values", sw.Elapsed.TotalMilliseconds, values.Count));
                Check(values.Count == 4, "expected 4 distinct status values");
            });

            await Step("add / delete rows + undo", async () =>
            {
                Grid.SelectRange(0, 0, 0, 0);
                object added = Grid.AddRow();
                await Rendered();
                Check(Grid.Rows.Count == rowCount + 1, "add row failed");
                Grid.SelectRange(0, 0, 99, 0);
                Grid.RemoveRows(Grid.VisibleRows.Take(100).ToList());
                await Rendered();
                Check(Grid.Rows.Count == rowCount - 99, "delete rows failed");
                Grid.Undo();
                Grid.Undo();
                await Rendered();
                Check(Grid.Rows.Count == rowCount, "undo of add/delete failed");
            });

            await Step("ironpython script", async () =>
            {
                object before = GetValue(Grid.VisibleRows[5], "Quantity");
                Dictionary<string, object> variables = new Dictionary<string, object>
                {
                    { "grid", Grid },
                    { "rows", Grid.Rows },
                    { "visible", Grid.VisibleRows },
                };
                TimeSpan elapsed = await _scripts.RunAsync(ScriptRunner.SampleScript, variables, line => App.Log("  py: " + line));
                await Rendered();
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF script ({0} rows): {1:F0} ms", rowCount, elapsed.TotalMilliseconds));
                Check(Equals(GetValue(Grid.VisibleRows[5], "Quantity"), (int)before + 1), "script did not update Quantity");
                Grid.Undo();
                await Rendered();
                Check(Equals(GetValue(Grid.VisibleRows[5], "Quantity"), before), "undo of script failed");
            });

            await Step("ironpython rollback", async () =>
            {
                object before = GetValue(Grid.VisibleRows[0], "Name");
                string code = "with grid.BeginTransaction() as tx:\n    tx.Set(visible[0], 'Name', 'temp')\n    raise Exception('boom')\n";
                List<string> lines = new List<string>();
                await _scripts.RunAsync(code, new Dictionary<string, object> { { "grid", Grid }, { "visible", Grid.VisibleRows } }, line =>
                {
                    lines.Add(line);
                    App.Log("  py: " + line);
                });
                await Rendered();
                Check(lines.Any(l => l.Contains("boom")), "script should fail with 'boom'");
                Check(Equals(GetValue(Grid.VisibleRows[0], "Name"), before), "failed script was not rolled back");
                Check(!Grid.IsBusy, "grid should not be busy after the script");
            });

            await Step("csv round trip", async () =>
            {
                string path = Path.Combine(Path.GetTempPath(), "CcDataGridKit.smoke.csv");
                Stopwatch sw = Stopwatch.StartNew();
                CcCsv.Export(Grid, path);
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF csv export: {0:F0} ms, {1:N0} bytes", sw.Elapsed.TotalMilliseconds, new FileInfo(path).Length));
                sw.Restart();
                CcCsvImportResult result = CcCsv.Import(Grid, path);
                App.Log(string.Format(CultureInfo.InvariantCulture, "PERF csv import: {0:F0} ms, {1} rows, {2} errors", sw.Elapsed.TotalMilliseconds, result.Rows.Count, result.Errors.Count));
                foreach (string err in result.Errors.Take(5))
                {
                    App.Log("  csv error: " + err);
                }
                Check(result.Rows.Count == rowCount && result.Errors.Count == 0, "csv round trip mismatch");
                File.Delete(path);
                await Rendered();
            });

            await Step("layout", async () =>
            {
                string layout = Grid.GetLayout();
                CcColumn name = Grid.FindColumn("Name");
                name.IsVisible = false;
                Grid.ApplyLayout(layout);
                await Rendered();
                Check(name.IsVisible, "layout restore did not show the column");
            });

            await Step("template column edit + commit by clicking another cell", async () =>
            {
                CcColumn score = Grid.FindColumn("Score");
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    object row = Grid.VisibleRows[attempt];
                    Grid.ScrollIntoView(row, score);
                    await Rendered();
                    Grid.CurrentCell = new DataGridCellInfo(row, score);
                    DataGridCell cell = FindAll<DataGridCell>(Grid).FirstOrDefault(c => ReferenceEquals(c.DataContext, row) && c.Column == score);
                    Check(cell != null, "score cell not realized");
                    cell.Focus();
                    Grid.BeginEdit();
                    await Rendered();
                    Slider slider = FindAll<Slider>(cell).FirstOrDefault();
                    Check(slider != null, "slider editor not found (attempt " + attempt + ")");
                    double before = Convert.ToDouble(GetValue(row, "Score"), CultureInfo.InvariantCulture);
                    double target = Math.Round((before + 37) % 100);
                    slider.Value = target;
                    await Rendered();

                    // Same path as the crash: focusing another cell moves CurrentCell and commits the edit.
                    DataGridCell other = FindAll<DataGridCell>(Grid).FirstOrDefault(c => ReferenceEquals(c.DataContext, row) && c.Column != score && c.Column is CcTextColumn);
                    Check(other != null, "neighbour cell not realized");
                    other.Focus();
                    await Rendered();
                    double after = Convert.ToDouble(GetValue(row, "Score"), CultureInfo.InvariantCulture);
                    Check(Math.Abs(after - target) < 0.001, "score not committed: expected " + target + " got " + after);
                }
            });

            await Step("selection visible per theme", async () =>
            {
                for (int theme = 0; theme < 3; theme++)
                {
                    ThemeBox.SelectedIndex = theme;
                    Grid.SelectRange(0, 1, 2, 2);
                    Grid.ScrollIntoView(Grid.VisibleRows[0], Grid.Columns[0]);
                    await Rendered();
                    DiagnoseSelectedCell((DemoTheme)theme);
                }
                ThemeBox.SelectedIndex = 0;
                await Rendered();
            });

            await Step("themes and language", async () =>
            {
                ThemeBox.SelectedIndex = 2;
                LanguageBox.SelectedIndex = 1;
                await Rendered();
                ThemeBox.SelectedIndex = 1;
                await Rendered();
                ThemeBox.SelectedIndex = 0;
                LanguageBox.SelectedIndex = 0;
                await Rendered();
            });

            await Step("filter popup", async () =>
            {
                CcColumn column = Grid.FindColumn("Status");
                CcCommands.OpenColumnFilter.Execute(column, Grid);
                await Task.Delay(500);
                await Rendered();
            });

            GC.Collect();
            App.Log(string.Format(CultureInfo.InvariantCulture, "MEM managed {0} MB, working set {1} MB",
                GC.GetTotalMemory(true) / (1024 * 1024), Environment.WorkingSet / (1024 * 1024)));
            App.Log("=== smoke end: " + (_smokeFailures == 0 ? "PASS" : _smokeFailures + " FAILURE(S)") + " ===");
            Application.Current.Shutdown(_smokeFailures == 0 ? 0 : 1);
        }

        private async Task Step(string name, Func<Task> body)
        {
            try
            {
                await body();
                App.Log("ok   " + name);
            }
            catch (Exception ex)
            {
                _smokeFailures++;
                App.Log("FAIL " + name + ": " + ex);
            }
        }

        private void DiagnoseSelectedCell(DemoTheme theme)
        {
            foreach (DataGridCell cell in FindAll<DataGridCell>(Grid))
            {
                if (!Grid.IsCellSelected(cell.DataContext, cell.Column))
                {
                    continue;
                }
                DataGridRow row = FindAncestor<DataGridRow>(cell);
                Border border = VisualTreeHelper.GetChildrenCount(cell) > 0 ? VisualTreeHelper.GetChild(cell, 0) as Border : null;
                App.Log(string.Format(CultureInfo.InvariantCulture,
                    "DIAG {0}: grid.SelectionBackground={1} cell.Background={2} (source {3}) templateRoot={4} borderBg={5} cell.Opacity={6} row.Background={7} rowTemplate={8}",
                    theme, Grid.SelectionBackground, cell.Background,
                    DependencyPropertyHelper.GetValueSource(cell, Control.BackgroundProperty).BaseValueSource,
                    border == null ? "(not Border)" : "Border", border == null ? "-" : Convert.ToString(border.Background, CultureInfo.InvariantCulture),
                    cell.Opacity, row == null ? "-" : Convert.ToString(row.Background, CultureInfo.InvariantCulture),
                    row == null || row.Style == null ? "-" : row.Style.ToString()));
                App.Log("DIAG   grid.CellStyle=" + (Grid.CellStyle == null ? "null" : Grid.CellStyle.TargetType.Name)
                    + " (source " + DependencyPropertyHelper.GetValueSource(Grid, DataGrid.CellStyleProperty).BaseValueSource + ")"
                    + ", column.CellStyle=" + (cell.Column.CellStyle == null ? "null" : "set")
                    + ", cell.Style source=" + DependencyPropertyHelper.GetValueSource(cell, FrameworkElement.StyleProperty).BaseValueSource
                    + ", grid.Style=" + (Grid.Style == null ? "null" : "set") + ", grid.Template has toolbar=" + (Grid.Template != null && Grid.Template.FindName("PART_CcToolbar", Grid) != null));
                App.Log("DIAG   cell.Style is grid.CellStyle: " + ReferenceEquals(cell.Style, Grid.CellStyle)
                    + ", visual chain: " + DescribeChain(cell));
                Check(ReferenceEquals(cell.Background, Grid.SelectionBackground), theme + ": selected cell does not use SelectionBackground");
                DataGridColumnHeader header = FindAll<DataGridColumnHeader>(Grid).FirstOrDefault(h => h.Column != null);
                Check(header != null && ReferenceEquals(header.Style, Grid.ColumnHeaderStyle), theme + ": column header does not use ColumnHeaderStyle");
                return;
            }
            throw new InvalidOperationException(theme + ": no selected realized cell found");
        }

        private static string DescribeChain(DependencyObject root)
        {
            StringBuilder sb = new StringBuilder();
            DependencyObject d = root;
            for (int depth = 0; depth < 6 && d != null; depth++)
            {
                sb.Append(d.GetType().Name);
                Panel p = d as Panel;
                Border b = d as Border;
                if (b != null)
                {
                    sb.Append("[bg=").Append(b.Background).Append(']');
                }
                if (p != null)
                {
                    sb.Append("[bg=").Append(p.Background).Append(']');
                }
                sb.Append(" > ");
                d = VisualTreeHelper.GetChildrenCount(d) > 0 ? VisualTreeHelper.GetChild(d, 0) : null;
            }
            return sb.ToString();
        }

        private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                T match = child as T;
                if (match != null)
                {
                    yield return match;
                }
                foreach (T nested in FindAll<T>(child))
                {
                    yield return nested;
                }
            }
        }

        private static T FindAncestor<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && !(d is T))
            {
                d = VisualTreeHelper.GetParent(d);
            }
            return d as T;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private object GetValue(object row, string field)
        {
            SampleRow poco = row as SampleRow;
            if (poco != null)
            {
                return typeof(SampleRow).GetProperty(field).GetValue(poco);
            }
            return ((CcDynamicRow)row)[field];
        }

        private Task Rendered()
        {
            return Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle).Task;
        }

        private static Task NextFrame()
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
            EventHandler handler = null;
            handler = (s, e) =>
            {
                CompositionTarget.Rendering -= handler;
                tcs.TrySetResult(true);
            };
            CompositionTarget.Rendering += handler;
            return tcs.Task;
        }

        private static async Task<T> Once<T>(Action<EventHandler<T>> subscribe, Action<EventHandler<T>> unsubscribe)
        {
            TaskCompletionSource<T> tcs = new TaskCompletionSource<T>();
            EventHandler<T> handler = (s, e) => tcs.TrySetResult(e);
            subscribe(handler);
            try
            {
                Task done = await Task.WhenAny(tcs.Task, Task.Delay(30000));
                if (done != tcs.Task)
                {
                    throw new TimeoutException("Event did not fire within 30 s.");
                }
                return tcs.Task.Result;
            }
            finally
            {
                unsubscribe(handler);
            }
        }

        private static T FindDescendant<T>(DependencyObject root) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                T match = child as T ?? FindDescendant<T>(child);
                if (match != null)
                {
                    return match;
                }
            }
            return null;
        }
    }
}
