using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CcDataGridKit
{
    /// <summary>Row header numbering.</summary>
    public enum CcRowHeaderMode
    {
        /// <summary>1, 2, 3... in the current (filtered / sorted) order.</summary>
        ViewIndex,

        /// <summary>Position in the source collection.</summary>
        SourceIndex,

        None,
    }

    /// <summary>
    /// High performance general purpose DataGrid. Set <see cref="Source"/> (not ItemsSource) to an IList of rows
    /// (POCOs or <see cref="CcDynamicRow"/>), define <see cref="CcColumn"/> columns and enable the features you need.
    /// </summary>
    public partial class CcDataGrid : DataGrid
    {
        #region Dependency properties

        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            nameof(Source), typeof(IList), typeof(CcDataGrid), new FrameworkPropertyMetadata(null, (d, e) => ((CcDataGrid)d).OnSourceChanged()));

        public static readonly DependencyProperty SchemaProperty = DependencyProperty.Register(
            nameof(Schema), typeof(CcDynamicSchema), typeof(CcDataGrid), new FrameworkPropertyMetadata(null, (d, e) => ((CcDataGrid)d).OnSourceChanged()));

        public static readonly DependencyProperty GenerateColumnsFromAttributesProperty = DependencyProperty.Register(
            nameof(GenerateColumnsFromAttributes), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).GenerateColumnsIfNeeded()));

        public static readonly DependencyProperty AllowClearCellsProperty = RegisterBool(nameof(AllowClearCells), false);
        public static readonly DependencyProperty AllowDeleteRowsProperty = RegisterBool(nameof(AllowDeleteRows), false);
        public static readonly DependencyProperty AllowAddRowsProperty = RegisterBool(nameof(AllowAddRows), false);
        public static readonly DependencyProperty AllowRowReorderProperty = RegisterBool(nameof(AllowRowReorder), false);
        public static readonly DependencyProperty ShowContextMenuProperty = RegisterBool(nameof(ShowContextMenu), true);
        public static readonly DependencyProperty ShowColumnChooserProperty = RegisterBool(nameof(ShowColumnChooser), false);
        public static readonly DependencyProperty ShowStatusBarProperty = RegisterBool(nameof(ShowStatusBar), true);

        public static readonly DependencyProperty AllowSortingProperty = DependencyProperty.Register(
            nameof(AllowSorting), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).OnAllowSortingChanged()));

        public static readonly DependencyProperty AllowColumnResizeProperty = DependencyProperty.Register(
            nameof(AllowColumnResize), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).CanUserResizeColumns = (bool)e.NewValue));

        public static readonly DependencyProperty AllowColumnReorderProperty = DependencyProperty.Register(
            nameof(AllowColumnReorder), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).CanUserReorderColumns = (bool)e.NewValue));

        public static readonly DependencyProperty ShowColumnFilterProperty = DependencyProperty.Register(
            nameof(ShowColumnFilter), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).UpdateToolbar()));

        public static readonly DependencyProperty ShowQuickSearchProperty = DependencyProperty.Register(
            nameof(ShowQuickSearch), typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(false, (d, e) => ((CcDataGrid)d).UpdateToolbar()));

        public static readonly DependencyProperty QuickSearchTextProperty = DependencyProperty.Register(
            nameof(QuickSearchText), typeof(string), typeof(CcDataGrid),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((CcDataGrid)d).OnQuickSearchTextChanged()));

        public static readonly DependencyProperty QuickSearchDelayProperty = DependencyProperty.Register(
            nameof(QuickSearchDelay), typeof(TimeSpan), typeof(CcDataGrid), new FrameworkPropertyMetadata(TimeSpan.FromMilliseconds(300)));

        public static readonly DependencyProperty RowHeaderModeProperty = DependencyProperty.Register(
            nameof(RowHeaderMode), typeof(CcRowHeaderMode), typeof(CcDataGrid), new FrameworkPropertyMetadata(CcRowHeaderMode.ViewIndex, (d, e) => ((CcDataGrid)d).RefreshRowHeaders()));

        public static readonly DependencyProperty MaxUndoStepsProperty = DependencyProperty.Register(
            nameof(MaxUndoSteps), typeof(int), typeof(CcDataGrid), new FrameworkPropertyMetadata(30, (d, e) => ((CcDataGrid)d).Engine.Undo.MaxSteps = (int)e.NewValue));

        public static readonly DependencyProperty MaxUndoCellsProperty = DependencyProperty.Register(
            nameof(MaxUndoCells), typeof(long), typeof(CcDataGrid), new FrameworkPropertyMetadata(5000000L, (d, e) => ((CcDataGrid)d).Engine.Undo.MaxCells = (long)e.NewValue));

        public static readonly DependencyProperty CopyCellLimitProperty = DependencyProperty.Register(
            nameof(CopyCellLimit), typeof(long), typeof(CcDataGrid), new FrameworkPropertyMetadata(1000000L));

        // Theme brushes. Defaults come from the CcResourceKeys resources in Generic.xaml; theme adapters set them in a style.
        public static readonly DependencyProperty SelectionBackgroundProperty = RegisterBrush(nameof(SelectionBackground));
        public static readonly DependencyProperty SelectionForegroundProperty = RegisterBrush(nameof(SelectionForeground));
        public static readonly DependencyProperty CurrentCellBorderBrushProperty = RegisterBrush(nameof(CurrentCellBorderBrush));
        public static readonly DependencyProperty ErrorBrushProperty = RegisterBrush(nameof(ErrorBrush));
        public static readonly DependencyProperty HeaderBackgroundProperty = RegisterBrush(nameof(HeaderBackground));
        public static readonly DependencyProperty HeaderForegroundProperty = RegisterBrush(nameof(HeaderForeground));
        public static readonly DependencyProperty GridLineBrushProperty = RegisterBrush(nameof(GridLineBrush));
        public static readonly DependencyProperty ToolbarBackgroundProperty = RegisterBrush(nameof(ToolbarBackground));
        public static readonly DependencyProperty OverlayBackgroundProperty = RegisterBrush(nameof(OverlayBackground));
        public static readonly DependencyProperty AccentBrushProperty = RegisterBrush(nameof(AccentBrush));
        public static readonly DependencyProperty PopupBackgroundProperty = RegisterBrush(nameof(PopupBackground));

        private static readonly DependencyPropertyKey IsBusyPropertyKey = RegisterReadOnly(nameof(IsBusy), typeof(bool), false);
        public static readonly DependencyProperty IsBusyProperty = IsBusyPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey BusyTextPropertyKey = RegisterReadOnly(nameof(BusyText), typeof(string), string.Empty);
        public static readonly DependencyProperty BusyTextProperty = BusyTextPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey BusyProgressPropertyKey = RegisterReadOnly(nameof(BusyProgress), typeof(double), 0d);
        public static readonly DependencyProperty BusyProgressProperty = BusyProgressPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey BusyIsIndeterminatePropertyKey = RegisterReadOnly(nameof(BusyIsIndeterminate), typeof(bool), true);
        public static readonly DependencyProperty BusyIsIndeterminateProperty = BusyIsIndeterminatePropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey BusyCanCancelPropertyKey = RegisterReadOnly(nameof(BusyCanCancel), typeof(bool), false);
        public static readonly DependencyProperty BusyCanCancelProperty = BusyCanCancelPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey StatusMessagePropertyKey = RegisterReadOnly(nameof(StatusMessage), typeof(string), null);
        public static readonly DependencyProperty StatusMessageProperty = StatusMessagePropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey StatusDetailsPropertyKey = RegisterReadOnly(nameof(StatusDetails), typeof(IList<CcCellIssue>), null);
        public static readonly DependencyProperty StatusDetailsProperty = StatusDetailsPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey IsStatusVisiblePropertyKey = RegisterReadOnly(nameof(IsStatusVisible), typeof(bool), false);
        public static readonly DependencyProperty IsStatusVisibleProperty = IsStatusVisiblePropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey SelectionVersionPropertyKey = RegisterReadOnly(nameof(SelectionVersion), typeof(int), 0);
        public static readonly DependencyProperty SelectionVersionProperty = SelectionVersionPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey ErrorVersionPropertyKey = RegisterReadOnly(nameof(ErrorVersion), typeof(int), 0);
        public static readonly DependencyProperty ErrorVersionProperty = ErrorVersionPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey CanUndoPropertyKey = RegisterReadOnly(nameof(CanUndo), typeof(bool), false);
        public static readonly DependencyProperty CanUndoProperty = CanUndoPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey CanRedoPropertyKey = RegisterReadOnly(nameof(CanRedo), typeof(bool), false);
        public static readonly DependencyProperty CanRedoProperty = CanRedoPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey IsDirtyPropertyKey = RegisterReadOnly(nameof(IsDirty), typeof(bool), false);
        public static readonly DependencyProperty IsDirtyProperty = IsDirtyPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey IsToolbarVisiblePropertyKey = RegisterReadOnly(nameof(IsToolbarVisible), typeof(bool), false);
        public static readonly DependencyProperty IsToolbarVisibleProperty = IsToolbarVisiblePropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey RowCountTextPropertyKey = RegisterReadOnly(nameof(RowCountText), typeof(string), string.Empty);
        public static readonly DependencyProperty RowCountTextProperty = RowCountTextPropertyKey.DependencyProperty;

        private static readonly DependencyPropertyKey HasActiveFilterPropertyKey = RegisterReadOnly(nameof(HasActiveFilter), typeof(bool), false);
        public static readonly DependencyProperty HasActiveFilterProperty = HasActiveFilterPropertyKey.DependencyProperty;

        /// <summary>Inherited attached property that lets cells find their grid cheaply.</summary>
        public static readonly DependencyProperty OwnerProperty = DependencyProperty.RegisterAttached(
            "Owner", typeof(CcDataGrid), typeof(CcDataGrid), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

        #endregion

        private readonly CcRowView _view = new CcRowView();
        private readonly CcSelectionModel _selection = new CcSelectionModel();
        private readonly ObservableCollection<CcFilterDescriptor> _filters = new ObservableCollection<CcFilterDescriptor>();
        private readonly List<KeyValuePair<CcColumn, ListSortDirection>> _sortColumns = new List<KeyValuePair<CcColumn, ListSortDirection>>();
        private readonly DispatcherTimer _searchTimer;
        private bool _settingItemsSource;
        private Predicate<object> _customFilter;

        static CcDataGrid()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(CcDataGrid), new FrameworkPropertyMetadata(typeof(CcDataGrid)));

            // DataGrid transfers CellStyle / ColumnHeaderStyle / RowHeaderStyle to its children only when the grid value
            // has a higher value source than the child's own value. An application-wide implicit style (for example
            // MaterialDesign's DataGridCell style) is an ImplicitStyleReference and outranks a grid style that comes
            // from a theme or a Style setter, which would silently drop the selection / error triggers.
            // Mirroring the effective grid styles as implicit styles in the grid's own resources makes the nearest
            // implicit lookup resolve to the grid's styles again.
            DataGrid.CellStyleProperty.OverrideMetadata(typeof(CcDataGrid),
                new FrameworkPropertyMetadata(null, (d, e) => ((CcDataGrid)d).MirrorImplicitStyle(typeof(DataGridCell), e.NewValue as Style)));
            DataGrid.ColumnHeaderStyleProperty.OverrideMetadata(typeof(CcDataGrid),
                new FrameworkPropertyMetadata(null, (d, e) => ((CcDataGrid)d).MirrorImplicitStyle(typeof(DataGridColumnHeader), e.NewValue as Style)));
            DataGrid.RowHeaderStyleProperty.OverrideMetadata(typeof(CcDataGrid),
                new FrameworkPropertyMetadata(null, (d, e) => ((CcDataGrid)d).MirrorImplicitStyle(typeof(DataGridRowHeader), e.NewValue as Style)));
        }

        private void MirrorImplicitStyle(Type targetType, Style style)
        {
            if (style == null)
            {
                Resources.Remove(targetType);
            }
            else
            {
                Resources[targetType] = style;
            }
        }

        public CcDataGrid()
        {
            Engine = new CcDataEngine(new DispatcherUiThread(Dispatcher));
            Engine.Applied += OnEngineApplied;
            Engine.HistoryCleared += OnEngineHistoryCleared;
            Engine.ExternalCollectionChanged += OnEngineExternalCollectionChanged;
            Engine.TransactionStarted += OnTransactionStarted;
            Engine.TransactionEnded += OnTransactionEnded;
            Engine.TransactionProgress += OnTransactionProgress;
            Engine.LimitExceeding = OnEngineLimitExceeding;
            Engine.RejectValidator = ValidateReject;
            Engine.Undo.StateChanged += (s, e) => UpdateUndoState();
            Engine.Undo.IsDirtyChanged += OnUndoIsDirtyChanged;

            SetValue(OwnerProperty, this);
            AutoGenerateColumns = false;
            CanUserAddRows = false;
            CanUserDeleteRows = false;
            CanUserSortColumns = true; // Per column CanUserSort decides; the Sorting event is handled by the grid.
            CanUserResizeColumns = false;
            CanUserReorderColumns = false;
            SelectionMode = DataGridSelectionMode.Single;
            SelectionUnit = DataGridSelectionUnit.Cell;
            ClipboardCopyMode = DataGridClipboardCopyMode.None;
            EnableRowVirtualization = true;
            EnableColumnVirtualization = true;
            VirtualizingPanel.SetIsVirtualizing(this, true);
            VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
            VirtualizingPanel.SetScrollUnit(this, ScrollUnit.Item);
            ScrollViewer.SetCanContentScroll(this, true);

            _filters.CollectionChanged += OnFiltersChanged;
            Columns.CollectionChanged += OnColumnsChanged;
            _searchTimer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher);
            _searchTimer.Tick += OnSearchTimerTick;

            _settingItemsSource = true;
            ItemsSource = _view;
            _settingItemsSource = false;

            InitializeCommands();
            CcLocalization.Changed += OnLocalizationChanged;
            Unloaded += (s, e) => CancelViewBuild();
        }

        #region Events

        public event EventHandler<CcDataChangedEventArgs> DataChanged;

        public event EventHandler<CcRowsEventArgs> RowsAdded;

        public event EventHandler<CcRowsEventArgs> RowsRemoved;

        public event EventHandler<CcPasteCompletedEventArgs> PasteCompleted;

        public event EventHandler<CcUndoHistoryClearedEventArgs> UndoHistoryCleared;

        public event EventHandler<CcLimitExceedingEventArgs> UndoLimitExceeding;

        public event EventHandler<CcLimitExceedingEventArgs> CopyLimitExceeding;

        public event EventHandler IsDirtyChanged;

        public event EventHandler<CcViewChangedEventArgs> FilterApplied;

        public event EventHandler<CcViewChangedEventArgs> SortApplied;

        public event EventHandler<CcSelectionChangedEventArgs> CcSelectionChanged;

        public event EventHandler<CcTransactionEventArgs> TransactionStarted;

        public event EventHandler<CcTransactionEventArgs> TransactionEnded;

        public event EventHandler<CcContextMenuBuildingEventArgs> ContextMenuBuilding;

        #endregion

        #region Properties

        internal CcDataEngine Engine { get; }

        /// <summary>The rows. Use this instead of ItemsSource.</summary>
        public IList Source
        {
            get { return (IList)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        /// <summary>Schema for <see cref="CcDynamicRow"/> rows (optional when the source already contains rows).</summary>
        public CcDynamicSchema Schema
        {
            get { return (CcDynamicSchema)GetValue(SchemaProperty); }
            set { SetValue(SchemaProperty, value); }
        }

        /// <summary>Creates rows for AddRow / InsertRow / transactions. Defaults to Schema.NewRow() or new T().</summary>
        public Func<object> RowFactory
        {
            get { return Engine.RowFactory; }
            set { Engine.RowFactory = value; }
        }

        /// <summary>Generate columns from POCO properties and CcDataGridKit attributes when Columns is empty.</summary>
        public bool GenerateColumnsFromAttributes
        {
            get { return (bool)GetValue(GenerateColumnsFromAttributesProperty); }
            set { SetValue(GenerateColumnsFromAttributesProperty, value); }
        }

        public bool AllowClearCells
        {
            get { return (bool)GetValue(AllowClearCellsProperty); }
            set { SetValue(AllowClearCellsProperty, value); }
        }

        public bool AllowDeleteRows
        {
            get { return (bool)GetValue(AllowDeleteRowsProperty); }
            set { SetValue(AllowDeleteRowsProperty, value); }
        }

        public bool AllowAddRows
        {
            get { return (bool)GetValue(AllowAddRowsProperty); }
            set { SetValue(AllowAddRowsProperty, value); }
        }

        /// <summary>Drag selected row headers to move rows (undoable). Disabled while sorted.</summary>
        public bool AllowRowReorder
        {
            get { return (bool)GetValue(AllowRowReorderProperty); }
            set { SetValue(AllowRowReorderProperty, value); }
        }

        public bool AllowSorting
        {
            get { return (bool)GetValue(AllowSortingProperty); }
            set { SetValue(AllowSortingProperty, value); }
        }

        public bool AllowColumnResize
        {
            get { return (bool)GetValue(AllowColumnResizeProperty); }
            set { SetValue(AllowColumnResizeProperty, value); }
        }

        public bool AllowColumnReorder
        {
            get { return (bool)GetValue(AllowColumnReorderProperty); }
            set { SetValue(AllowColumnReorderProperty, value); }
        }

        /// <summary>Excel-style filter buttons in column headers.</summary>
        public bool ShowColumnFilter
        {
            get { return (bool)GetValue(ShowColumnFilterProperty); }
            set { SetValue(ShowColumnFilterProperty, value); }
        }

        /// <summary>Search box above the grid matching the display text of all filterable columns.</summary>
        public bool ShowQuickSearch
        {
            get { return (bool)GetValue(ShowQuickSearchProperty); }
            set { SetValue(ShowQuickSearchProperty, value); }
        }

        public bool ShowContextMenu
        {
            get { return (bool)GetValue(ShowContextMenuProperty); }
            set { SetValue(ShowContextMenuProperty, value); }
        }

        /// <summary>Show / hide columns from the column header context menu.</summary>
        public bool ShowColumnChooser
        {
            get { return (bool)GetValue(ShowColumnChooserProperty); }
            set { SetValue(ShowColumnChooserProperty, value); }
        }

        public bool ShowStatusBar
        {
            get { return (bool)GetValue(ShowStatusBarProperty); }
            set { SetValue(ShowStatusBarProperty, value); }
        }

        public string QuickSearchText
        {
            get { return (string)GetValue(QuickSearchTextProperty); }
            set { SetValue(QuickSearchTextProperty, value); }
        }

        public TimeSpan QuickSearchDelay
        {
            get { return (TimeSpan)GetValue(QuickSearchDelayProperty); }
            set { SetValue(QuickSearchDelayProperty, value); }
        }

        public CcRowHeaderMode RowHeaderMode
        {
            get { return (CcRowHeaderMode)GetValue(RowHeaderModeProperty); }
            set { SetValue(RowHeaderModeProperty, value); }
        }

        public int MaxUndoSteps
        {
            get { return (int)GetValue(MaxUndoStepsProperty); }
            set { SetValue(MaxUndoStepsProperty, value); }
        }

        public long MaxUndoCells
        {
            get { return (long)GetValue(MaxUndoCellsProperty); }
            set { SetValue(MaxUndoCellsProperty, value); }
        }

        /// <summary>Copying more cells raises <see cref="CopyLimitExceeding"/> first.</summary>
        public long CopyCellLimit
        {
            get { return (long)GetValue(CopyCellLimitProperty); }
            set { SetValue(CopyCellLimitProperty, value); }
        }

        public Brush SelectionBackground
        {
            get { return (Brush)GetValue(SelectionBackgroundProperty); }
            set { SetValue(SelectionBackgroundProperty, value); }
        }

        public Brush SelectionForeground
        {
            get { return (Brush)GetValue(SelectionForegroundProperty); }
            set { SetValue(SelectionForegroundProperty, value); }
        }

        public Brush CurrentCellBorderBrush
        {
            get { return (Brush)GetValue(CurrentCellBorderBrushProperty); }
            set { SetValue(CurrentCellBorderBrushProperty, value); }
        }

        public Brush ErrorBrush
        {
            get { return (Brush)GetValue(ErrorBrushProperty); }
            set { SetValue(ErrorBrushProperty, value); }
        }

        public Brush HeaderBackground
        {
            get { return (Brush)GetValue(HeaderBackgroundProperty); }
            set { SetValue(HeaderBackgroundProperty, value); }
        }

        public Brush HeaderForeground
        {
            get { return (Brush)GetValue(HeaderForegroundProperty); }
            set { SetValue(HeaderForegroundProperty, value); }
        }

        public Brush GridLineBrush
        {
            get { return (Brush)GetValue(GridLineBrushProperty); }
            set { SetValue(GridLineBrushProperty, value); }
        }

        public Brush ToolbarBackground
        {
            get { return (Brush)GetValue(ToolbarBackgroundProperty); }
            set { SetValue(ToolbarBackgroundProperty, value); }
        }

        public Brush OverlayBackground
        {
            get { return (Brush)GetValue(OverlayBackgroundProperty); }
            set { SetValue(OverlayBackgroundProperty, value); }
        }

        public Brush AccentBrush
        {
            get { return (Brush)GetValue(AccentBrushProperty); }
            set { SetValue(AccentBrushProperty, value); }
        }

        public Brush PopupBackground
        {
            get { return (Brush)GetValue(PopupBackgroundProperty); }
            set { SetValue(PopupBackgroundProperty, value); }
        }

        public bool IsBusy
        {
            get { return (bool)GetValue(IsBusyProperty); }
            private set { SetValue(IsBusyPropertyKey, value); }
        }

        public string BusyText
        {
            get { return (string)GetValue(BusyTextProperty); }
            private set { SetValue(BusyTextPropertyKey, value); }
        }

        public double BusyProgress
        {
            get { return (double)GetValue(BusyProgressProperty); }
            private set { SetValue(BusyProgressPropertyKey, value); }
        }

        public bool BusyIsIndeterminate
        {
            get { return (bool)GetValue(BusyIsIndeterminateProperty); }
            private set { SetValue(BusyIsIndeterminatePropertyKey, value); }
        }

        public bool BusyCanCancel
        {
            get { return (bool)GetValue(BusyCanCancelProperty); }
            private set { SetValue(BusyCanCancelPropertyKey, value); }
        }

        public string StatusMessage
        {
            get { return (string)GetValue(StatusMessageProperty); }
            private set { SetValue(StatusMessagePropertyKey, value); }
        }

        public IList<CcCellIssue> StatusDetails
        {
            get { return (IList<CcCellIssue>)GetValue(StatusDetailsProperty); }
            private set { SetValue(StatusDetailsPropertyKey, value); }
        }

        public bool IsStatusVisible
        {
            get { return (bool)GetValue(IsStatusVisibleProperty); }
            private set { SetValue(IsStatusVisiblePropertyKey, value); }
        }

        /// <summary>Incremented whenever the selection changes; cell styles bind to it.</summary>
        public int SelectionVersion
        {
            get { return (int)GetValue(SelectionVersionProperty); }
            private set { SetValue(SelectionVersionPropertyKey, value); }
        }

        /// <summary>Incremented whenever marked validation errors change; cell styles bind to it.</summary>
        public int ErrorVersion
        {
            get { return (int)GetValue(ErrorVersionProperty); }
            private set { SetValue(ErrorVersionPropertyKey, value); }
        }

        public bool CanUndo
        {
            get { return (bool)GetValue(CanUndoProperty); }
            private set { SetValue(CanUndoPropertyKey, value); }
        }

        public bool CanRedo
        {
            get { return (bool)GetValue(CanRedoProperty); }
            private set { SetValue(CanRedoPropertyKey, value); }
        }

        /// <summary>True when the data differs from the last <see cref="MarkSaved"/> point.</summary>
        public bool IsDirty
        {
            get { return (bool)GetValue(IsDirtyProperty); }
            private set { SetValue(IsDirtyPropertyKey, value); }
        }

        public bool IsToolbarVisible
        {
            get { return (bool)GetValue(IsToolbarVisibleProperty); }
            private set { SetValue(IsToolbarVisiblePropertyKey, value); }
        }

        public string RowCountText
        {
            get { return (string)GetValue(RowCountTextProperty); }
            private set { SetValue(RowCountTextPropertyKey, value); }
        }

        public bool HasActiveFilter
        {
            get { return (bool)GetValue(HasActiveFilterProperty); }
            private set { SetValue(HasActiveFilterPropertyKey, value); }
        }

        /// <summary>Filter conditions (combined with AND). Changing the collection re-applies the view.</summary>
        public ObservableCollection<CcFilterDescriptor> Filters
        {
            get { return _filters; }
        }

        /// <summary>Additional predicate combined with the filters. Must be thread-safe.</summary>
        public Predicate<object> CustomFilter
        {
            get
            {
                return _customFilter;
            }
            set
            {
                _customFilter = value;
                ReapplyFilter();
            }
        }

        /// <summary>All rows in source order.</summary>
        public IReadOnlyList<object> Rows
        {
            get { return new CcListAdapter(Engine.Source); }
        }

        /// <summary>The visible rows in display order.</summary>
        public IReadOnlyList<object> VisibleRows
        {
            get { return _view.Rows; }
        }

        public IReadOnlyList<CcCellRange> SelectedRanges
        {
            get { return _selection.Ranges; }
        }

        /// <summary>Columns currently sorted, in priority order.</summary>
        public IReadOnlyList<KeyValuePair<CcColumn, ListSortDirection>> SortColumns
        {
            get { return _sortColumns; }
        }

        public bool IsSorted
        {
            get { return _sortColumns.Count > 0; }
        }

        public int UndoCount
        {
            get { return Engine.Undo.UndoCount; }
        }

        public int RedoCount
        {
            get { return Engine.Undo.RedoCount; }
        }

        #endregion

        public static CcDataGrid GetOwner(DependencyObject d)
        {
            return (CcDataGrid)d.GetValue(OwnerProperty);
        }

        /// <summary>Starts an edit transaction (one undo step). Only one transaction can be active.</summary>
        public CcEditTransaction BeginTransaction()
        {
            // Columns and their dependency properties belong to the UI thread: capture the Reject validators now so a
            // transaction running on a background thread can validate without touching them.
            Dictionary<string, List<CcValueFormat>> snapshot = null;
            if (Dispatcher.CheckAccess())
            {
                snapshot = BuildRejectSnapshot();
            }
            else
            {
                Dispatcher.Invoke(new Action(() => snapshot = BuildRejectSnapshot()));
            }
            _rejectSnapshot = snapshot;
            return Engine.BeginTransaction();
        }

        /// <summary>Marks the current state as saved (IsDirty becomes false).</summary>
        public void MarkSaved()
        {
            Engine.Undo.MarkSaved();
        }

        /// <summary>Clears the undo / redo history.</summary>
        public void ClearUndoHistory()
        {
            Engine.ClearHistory(CcUndoClearReason.Api, !Engine.Undo.IsDirty);
        }

        /// <summary>Finds a column by key (or field).</summary>
        public CcColumn FindColumn(string key)
        {
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null && (string.Equals(cc.EffectiveKey, key, StringComparison.Ordinal) || string.Equals(cc.Field, key, StringComparison.Ordinal)))
                {
                    return cc;
                }
            }
            return null;
        }

        /// <summary>Visible CcColumns in display order.</summary>
        public List<CcColumn> GetDisplayColumns()
        {
            List<CcColumn> list = new List<CcColumn>();
            for (int i = 0; i < Columns.Count; i++)
            {
                DataGridColumn c = ColumnFromDisplayIndex(i);
                CcColumn cc = c as CcColumn;
                if (cc != null && cc.Visibility == Visibility.Visible)
                {
                    list.Add(cc);
                }
            }
            return list;
        }

        #region Overrides

        protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
        {
            if (!_settingItemsSource && !ReferenceEquals(newValue, _view))
            {
                throw new InvalidOperationException("Set CcDataGrid.Source instead of ItemsSource.");
            }
            base.OnItemsSourceChanged(oldValue, newValue);
        }

        protected override void OnLoadingRow(DataGridRowEventArgs e)
        {
            base.OnLoadingRow(e);
            e.Row.Header = GetRowHeaderText(e.Row.Item);
        }

        protected override void OnBeginningEdit(DataGridBeginningEditEventArgs e)
        {
            CcColumn column = e.Column as CcColumn;
            if (IsBusy || column == null || column is CcCheckBoxColumn || column is CcButtonColumn || column.IsEffectivelyReadOnly)
            {
                e.Cancel = true;
                return;
            }
            base.OnBeginningEdit(e);
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _rowsPresenter = null;
            UpdateToolbar();
        }

        #endregion

        #region Source and view

        private void OnSourceChanged()
        {
            CancelViewBuild();
            CommitPendingEdit();
            IList source = Source;
            Engine.SetSource(source, Schema, null);
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null)
                {
                    cc.ResetAccessor();
                }
            }
            _errors.Clear();
            _selection.Clear();
            GenerateColumnsIfNeeded();
            bool needsBuild = _filters.Count > 0 || _sortColumns.Count > 0 || !string.IsNullOrWhiteSpace(QuickSearchText) || _customFilter != null;
            List<object> rows = new List<object>(Engine.Source.Count);
            foreach (object r in Engine.Source)
            {
                rows.Add(r);
            }
            SetView(rows);
            if (needsBuild)
            {
                ReapplyFilter();
            }
            BumpErrors();
        }

        private void GenerateColumnsIfNeeded()
        {
            if (!GenerateColumnsFromAttributes || Columns.Count > 0 || Engine.RowType == null || Engine.RowType == typeof(CcDynamicRow))
            {
                return;
            }
            foreach (CcColumn c in CcColumnGenerator.Generate(Engine.RowType))
            {
                Columns.Add(c);
            }
        }

        private void SetView(List<object> rows)
        {
            _view.Reset(rows);
            _selection.Clamp(_view.Count, Columns.Count);
            UpdateRowHeaderWidth();
            UpdateRowCount();
            BumpSelection();
        }

        private void UpdateRowCount()
        {
            RowCountText = CcLocalization.Format("Toolbar_RowCount", _view.Count, Engine.Source.Count);
        }

        private void UpdateRowHeaderWidth()
        {
            if (RowHeaderMode == CcRowHeaderMode.None)
            {
                RowHeaderWidth = 16;
                return;
            }
            int digits = Math.Max(1, Engine.Source.Count.ToString(System.Globalization.CultureInfo.InvariantCulture).Length);
            RowHeaderWidth = 14 + digits * 8;
        }

        private object GetRowHeaderText(object item)
        {
            switch (RowHeaderMode)
            {
                case CcRowHeaderMode.ViewIndex:
                    return (_view.IndexOf(item) + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
                case CcRowHeaderMode.SourceIndex:
                    return (Engine.IndexOfSource(item) + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
                default:
                    return null;
            }
        }

        private void RefreshRowHeaders()
        {
            UpdateRowHeaderWidth();
            ForEachRealizedRow(r => r.Header = GetRowHeaderText(r.Item));
        }

        private void OnColumnsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (object o in e.OldItems)
                {
                    CcColumn c = o as CcColumn;
                    if (c != null)
                    {
                        c.OwnerGrid = null;
                        c.ResetAccessor();
                    }
                }
            }
            foreach (DataGridColumn dc in Columns)
            {
                CcColumn c = dc as CcColumn;
                if (c != null && c.OwnerGrid != this)
                {
                    c.OwnerGrid = this;
                    c.ResetAccessor();
                    UpdateColumnSortability(c);
                }
            }
            _selection.Clamp(_view.Count, Columns.Count);
            BumpSelection();
        }

        internal void UpdateColumnSortability(CcColumn column)
        {
            column.CanUserSort = AllowSorting && column.CanSort;
        }

        private void OnAllowSortingChanged()
        {
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null)
                {
                    UpdateColumnSortability(cc);
                }
            }
        }

        #endregion

        #region Realized cells

        private Panel _rowsPresenter;

        internal void ForEachRealizedRow(Action<DataGridRow> action)
        {
            Panel presenter = _rowsPresenter;
            if (presenter == null)
            {
                presenter = FindChild<DataGridRowsPresenter>(this);
                _rowsPresenter = presenter;
            }
            if (presenter == null)
            {
                return;
            }
            int count = VisualTreeHelper.GetChildrenCount(presenter);
            for (int i = 0; i < count; i++)
            {
                DataGridRow row = VisualTreeHelper.GetChild(presenter, i) as DataGridRow;
                if (row != null && row.Item != null && row.Visibility == Visibility.Visible)
                {
                    action(row);
                }
            }
        }

        /// <summary>Re-evaluates the display of the realized cells of a column (after a format setting changed).</summary>
        internal void RefreshColumnCells(CcColumn column)
        {
            ForEachRealizedRow(row =>
            {
                FrameworkElement element = column.GetCellContent(row);
                column.RefreshDisplay(element);
            });
        }

        /// <summary>Re-evaluates every realized cell. Needed for rows that do not implement INotifyPropertyChanged.</summary>
        public void RefreshRealizedCells()
        {
            List<CcColumn> columns = new List<CcColumn>();
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null)
                {
                    columns.Add(cc);
                }
            }
            ForEachRealizedRow(row =>
            {
                foreach (CcColumn c in columns)
                {
                    c.RefreshDisplay(c.GetCellContent(row));
                }
                row.Header = GetRowHeaderText(row.Item);
            });
        }

        internal static T FindChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null)
            {
                return null;
            }
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                T t = child as T;
                if (t != null)
                {
                    return t;
                }
                T found = FindChild<T>(child);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        internal static T FindAncestor<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null)
            {
                T t = d as T;
                if (t != null)
                {
                    return t;
                }
                if (d is Visual || d is System.Windows.Media.Media3D.Visual3D)
                {
                    d = VisualTreeHelper.GetParent(d);
                }
                else
                {
                    d = LogicalTreeHelper.GetParent(d);
                }
            }
            return null;
        }

        #endregion

        #region Status and busy state

        /// <summary>Shows a message in the status bar (null hides it).</summary>
        public void ShowStatus(string message, IList<CcCellIssue> details = null)
        {
            StatusMessage = message;
            StatusDetails = details != null && details.Count > 0 ? details : null;
            IsStatusVisible = ShowStatusBar && !string.IsNullOrEmpty(message);
        }

        private void SetBusy(bool busy, string text, bool canCancel)
        {
            IsBusy = busy;
            BusyText = text ?? string.Empty;
            BusyCanCancel = canCancel;
            BusyIsIndeterminate = true;
            BusyProgress = 0;
            CommandManager.InvalidateRequerySuggested();
        }

        private void UpdateToolbar()
        {
            IsToolbarVisible = ShowQuickSearch || ShowColumnFilter;
            UpdateRowCount();
        }

        private void UpdateUndoState()
        {
            CanUndo = Engine.Undo.CanUndo;
            CanRedo = Engine.Undo.CanRedo;
        }

        private void OnUndoIsDirtyChanged(object sender, EventArgs e)
        {
            Action update = delegate
            {
                IsDirty = Engine.Undo.IsDirty;
                EventHandler h = IsDirtyChanged;
                if (h != null)
                {
                    h(this, EventArgs.Empty);
                }
            };
            if (Dispatcher.CheckAccess())
            {
                update();
            }
            else
            {
                Dispatcher.BeginInvoke(update);
            }
        }

        private void OnLocalizationChanged(object sender, EventArgs e)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => OnLocalizationChanged(sender, e)));
                return;
            }
            UpdateRowCount();
            foreach (DataGridColumn c in Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc != null)
                {
                    cc.ResetAccessor();
                }
            }
            RefreshRealizedCells();
        }

        #endregion

        #region Helpers

        private static DependencyProperty RegisterBool(string name, bool defaultValue)
        {
            return DependencyProperty.Register(name, typeof(bool), typeof(CcDataGrid), new FrameworkPropertyMetadata(defaultValue, (d, e) => CommandManager.InvalidateRequerySuggested()));
        }

        private static DependencyProperty RegisterBrush(string name)
        {
            return DependencyProperty.Register(name, typeof(Brush), typeof(CcDataGrid), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        }

        private static DependencyPropertyKey RegisterReadOnly(string name, Type type, object defaultValue)
        {
            return DependencyProperty.RegisterReadOnly(name, type, typeof(CcDataGrid), new FrameworkPropertyMetadata(defaultValue));
        }

        private sealed class DispatcherUiThread : ICcUiThread
        {
            private readonly Dispatcher _dispatcher;

            public DispatcherUiThread(Dispatcher dispatcher)
            {
                _dispatcher = dispatcher;
            }

            public bool CheckAccess()
            {
                return _dispatcher.CheckAccess();
            }

            public void Invoke(Action action)
            {
                _dispatcher.Invoke(action);
            }

            public void BeginInvoke(Action action)
            {
                _dispatcher.BeginInvoke(action);
            }
        }

        /// <summary>Read-only IReadOnlyList view over a non-generic IList.</summary>
        private sealed class CcListAdapter : IReadOnlyList<object>
        {
            private readonly IList _list;

            public CcListAdapter(IList list)
            {
                _list = list;
            }

            public int Count
            {
                get { return _list.Count; }
            }

            public object this[int index]
            {
                get { return _list[index]; }
            }

            public IEnumerator<object> GetEnumerator()
            {
                foreach (object o in _list)
                {
                    yield return o;
                }
            }

            IEnumerator IEnumerable.GetEnumerator()
            {
                return _list.GetEnumerator();
            }
        }

        #endregion
    }
}
