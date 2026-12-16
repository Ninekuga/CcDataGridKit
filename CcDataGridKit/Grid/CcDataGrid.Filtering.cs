using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace CcDataGridKit
{
    public partial class CcDataGrid
    {
        private CancellationTokenSource _viewCts;
        private int _viewBuildId;
        private bool _suppressFilterRebuild;
        private DispatcherTimer _busyDelayTimer;

        /// <summary>Re-applies filters, quick search and sorting (the view is not refreshed automatically after edits).</summary>
        public void ReapplyFilter()
        {
            RebuildView(false);
        }

        /// <summary>Removes every filter condition and the quick search text.</summary>
        public void ClearFilters()
        {
            _suppressFilterRebuild = true;
            try
            {
                _filters.Clear();
                QuickSearchText = string.Empty;
            }
            finally
            {
                _suppressFilterRebuild = false;
            }
            RebuildView(false);
        }

        /// <summary>Replaces the conditions of one column (null or empty removes them).</summary>
        public void SetColumnFilter(CcColumn column, IEnumerable<CcFilterDescriptor> descriptors)
        {
            _suppressFilterRebuild = true;
            try
            {
                for (int i = _filters.Count - 1; i >= 0; i--)
                {
                    if (ReferenceEquals(_filters[i].Column, column))
                    {
                        _filters.RemoveAt(i);
                    }
                }
                if (descriptors != null)
                {
                    foreach (CcFilterDescriptor d in descriptors)
                    {
                        _filters.Add(d);
                    }
                }
            }
            finally
            {
                _suppressFilterRebuild = false;
            }
            RebuildView(false);
        }

        /// <summary>Sorts by one column (replacing other sort keys) or clears sorting when direction is null.</summary>
        public void SortBy(CcColumn column, ListSortDirection? direction, bool addToExisting = false)
        {
            if (!addToExisting)
            {
                _sortColumns.Clear();
            }
            else
            {
                _sortColumns.RemoveAll(kv => ReferenceEquals(kv.Key, column));
            }
            if (column != null && direction.HasValue)
            {
                _sortColumns.Add(new KeyValuePair<CcColumn, ListSortDirection>(column, direction.Value));
            }
            UpdateSortGlyphs();
            RebuildView(true);
        }

        public void ClearSort()
        {
            _sortColumns.Clear();
            UpdateSortGlyphs();
            RebuildView(true);
        }

        protected override void OnSorting(DataGridSortingEventArgs eventArgs)
        {
            eventArgs.Handled = true;
            CcColumn column = eventArgs.Column as CcColumn;
            if (column == null || !AllowSorting || !column.CanSort || IsBusy)
            {
                return;
            }
            bool multi = (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
            int existing = _sortColumns.FindIndex(kv => ReferenceEquals(kv.Key, column));
            ListSortDirection? next;
            if (existing < 0)
            {
                next = ListSortDirection.Ascending;
            }
            else if (_sortColumns[existing].Value == ListSortDirection.Ascending)
            {
                next = ListSortDirection.Descending;
            }
            else
            {
                next = null;
            }
            if (multi)
            {
                if (existing >= 0)
                {
                    if (next.HasValue)
                    {
                        _sortColumns[existing] = new KeyValuePair<CcColumn, ListSortDirection>(column, next.Value);
                    }
                    else
                    {
                        _sortColumns.RemoveAt(existing);
                    }
                }
                else
                {
                    _sortColumns.Add(new KeyValuePair<CcColumn, ListSortDirection>(column, next.Value));
                }
            }
            else
            {
                if (existing >= 0 && _sortColumns.Count > 1)
                {
                    next = _sortColumns[existing].Value == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending;
                }
                _sortColumns.Clear();
                if (next.HasValue)
                {
                    _sortColumns.Add(new KeyValuePair<CcColumn, ListSortDirection>(column, next.Value));
                }
            }
            UpdateSortGlyphs();
            RebuildView(true);
        }

        private void UpdateSortGlyphs()
        {
            foreach (DataGridColumn c in Columns)
            {
                c.SortDirection = null;
            }
            foreach (KeyValuePair<CcColumn, ListSortDirection> kv in _sortColumns)
            {
                kv.Key.SortDirection = kv.Value;
            }
        }

        private void OnFiltersChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateFilterFlags();
            if (!_suppressFilterRebuild)
            {
                RebuildView(false);
            }
        }

        private void UpdateFilterFlags()
        {
            HashSet<CcColumn> filtered = new HashSet<CcColumn>();
            foreach (CcFilterDescriptor d in _filters)
            {
                filtered.Add(d.Column);
            }
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null)
                {
                    cc.IsFiltered = filtered.Contains(cc);
                }
            }
            HasActiveFilter = _filters.Count > 0 || !string.IsNullOrWhiteSpace(QuickSearchText) || _customFilter != null;
        }

        private void OnQuickSearchTextChanged()
        {
            UpdateFilterFlags();
            if (_suppressFilterRebuild)
            {
                return;
            }
            _searchTimer.Stop();
            _searchTimer.Interval = QuickSearchDelay;
            _searchTimer.Start();
        }

        private void OnSearchTimerTick(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            RebuildView(false);
        }

        private void CancelViewBuild()
        {
            CancellationTokenSource cts = _viewCts;
            _viewCts = null;
            if (cts != null)
            {
                cts.Cancel();
            }
            StopBusyDelay();
        }

        /// <summary>Builds the combined row predicate on the UI thread (snapshotting column formats).</summary>
        private Func<object, bool> BuildPredicate(CcColumn excludeColumn, out string error)
        {
            error = null;
            List<Func<object, bool>> parts = new List<Func<object, bool>>();
            foreach (CcFilterDescriptor d in _filters)
            {
                if (ReferenceEquals(d.Column, excludeColumn) || d.Column.Accessor == null)
                {
                    continue;
                }
                try
                {
                    Func<object, bool> p = CcFilterCompiler.Compile(d.Column.Accessor, d.Column.GetFormat(), d.Operator, d.Value, d.Value2, d.Values);
                    if (p != null)
                    {
                        parts.Add(p);
                    }
                }
                catch (CcFilterException ex)
                {
                    error = ex.Message;
                }
            }
            string search = QuickSearchText;
            if (!string.IsNullOrWhiteSpace(search))
            {
                List<KeyValuePair<IColumnAccessor, CcValueFormat>> cols = new List<KeyValuePair<IColumnAccessor, CcValueFormat>>();
                foreach (DataGridColumn c in Columns)
                {
                    CcColumn cc = c as CcColumn;
                    if (cc != null && cc.CanFilter && cc.Accessor != null && cc.Visibility == Visibility.Visible)
                    {
                        cols.Add(new KeyValuePair<IColumnAccessor, CcValueFormat>(cc.Accessor, cc.GetFormat()));
                    }
                }
                Func<object, bool> q = CcFilterCompiler.CompileQuickSearch(search, cols);
                if (q != null)
                {
                    parts.Add(q);
                }
            }
            Predicate<object> custom = _customFilter;
            if (custom != null)
            {
                parts.Add(r => custom(r));
            }
            if (parts.Count == 0)
            {
                return null;
            }
            if (parts.Count == 1)
            {
                return parts[0];
            }
            Func<object, bool>[] array = parts.ToArray();
            return row =>
            {
                for (int i = 0; i < array.Length; i++)
                {
                    if (!array[i](row))
                    {
                        return false;
                    }
                }
                return true;
            };
        }

        private async void RebuildView(bool sortOnly)
        {
            CommitPendingEdit();
            CancelViewBuild();
            UpdateFilterFlags();
            CancellationTokenSource cts = new CancellationTokenSource();
            _viewCts = cts;
            int id = ++_viewBuildId;

            string filterError;
            Func<object, bool> predicate = BuildPredicate(null, out filterError);
            if (filterError != null)
            {
                ShowStatus(CcLocalization.Format("Status_FilterError", filterError));
            }
            List<CcSortKey> keys = new List<CcSortKey>();
            foreach (KeyValuePair<CcColumn, ListSortDirection> kv in _sortColumns)
            {
                if (kv.Key.Accessor != null)
                {
                    keys.Add(new CcSortKey(kv.Key.Accessor, kv.Value == ListSortDirection.Descending));
                }
            }
            IList source = Engine.Source;
            object[] snapshot = new object[source.Count];
            source.CopyTo(snapshot, 0);
            int total = snapshot.Length;
            Stopwatch sw = Stopwatch.StartNew();
            StartBusyDelay(sortOnly ? CcLocalization.Get("Busy_Sorting") : CcLocalization.Get("Busy_Filtering"));

            List<object> result;
            try
            {
                CancellationToken token = cts.Token;
                result = await Task.Run(() =>
                {
                    List<object> filtered = CcViewBuilder.Filter(snapshot, predicate, token);
                    return CcViewBuilder.Sort(filtered, keys, token);
                }, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                if (id == _viewBuildId)
                {
                    StopBusyDelay();
                    ShowStatus(ex.Message);
                }
                return;
            }
            if (id != _viewBuildId || cts.IsCancellationRequested)
            {
                return;
            }
            StopBusyDelay();
            _viewCts = null;
            sw.Stop();
            CommitPendingEdit();
            _selection.Clear();
            SetView(result);
            CcViewChangedEventArgs args = new CcViewChangedEventArgs(result.Count, total, sw.Elapsed);
            EventHandler<CcViewChangedEventArgs> h = sortOnly ? SortApplied : FilterApplied;
            if (h != null)
            {
                h(this, args);
            }
        }

        private void StartBusyDelay(string text)
        {
            if (_busyDelayTimer == null)
            {
                _busyDelayTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = TimeSpan.FromMilliseconds(400) };
                _busyDelayTimer.Tick += (s, e) =>
                {
                    _busyDelayTimer.Stop();
                    if (_viewCts != null && !IsBusy)
                    {
                        SetBusy(true, (string)_busyDelayTimer.Tag, true);
                        _viewBusy = true;
                    }
                };
            }
            _busyDelayTimer.Tag = text;
            _busyDelayTimer.Stop();
            _busyDelayTimer.Start();
        }

        private bool _viewBusy;

        private void StopBusyDelay()
        {
            if (_busyDelayTimer != null)
            {
                _busyDelayTimer.Stop();
            }
            if (_viewBusy)
            {
                _viewBusy = false;
                SetBusy(false, null, false);
            }
        }

        /// <summary>Computes the distinct values of a column over the rows that pass all other conditions.</summary>
        /// <summary>Distinct raw values of a column among the rows that pass all other filters (background thread).</summary>
        public Task<List<object>> GetDistinctValuesAsync(CcColumn column, int maxCount, CancellationToken token, Action<bool> truncatedCallback)
        {
            string error;
            Func<object, bool> predicate = BuildPredicate(column, out error);
            IList source = Engine.Source;
            object[] snapshot = new object[source.Count];
            source.CopyTo(snapshot, 0);
            IColumnAccessor accessor = column.Accessor;
            return Task.Run(() =>
            {
                List<object> rows = CcViewBuilder.Filter(snapshot, predicate, token);
                bool truncated;
                List<object> values = CcViewBuilder.Distinct(rows, accessor, maxCount, out truncated, token);
                truncatedCallback(truncated);
                return values;
            }, token);
        }

        internal void OpenColumnFilter(CcColumn column, FrameworkElement placementTarget)
        {
            if (column == null || !column.CanFilter || column.Accessor == null || IsBusy)
            {
                return;
            }
            CommitPendingEdit();
            CcColumnFilterPopup.Show(this, column, placementTarget);
        }
    }
}
