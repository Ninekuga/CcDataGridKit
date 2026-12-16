using System.Windows.Input;

namespace CcDataGridKit
{
    /// <summary>
    /// Routed commands of the grid. Default key gestures are added to each grid's instance InputBindings
    /// (see <see cref="CcDataGrid.DefaultInputBindings"/>), so hosts can remove or rebind them per grid.
    /// </summary>
    public static class CcCommands
    {
        public static readonly RoutedUICommand Copy = new RoutedUICommand("Copy", "Copy", typeof(CcCommands));
        public static readonly RoutedUICommand Cut = new RoutedUICommand("Cut", "Cut", typeof(CcCommands));
        public static readonly RoutedUICommand Paste = new RoutedUICommand("Paste", "Paste", typeof(CcCommands));
        public static readonly RoutedUICommand Undo = new RoutedUICommand("Undo", "Undo", typeof(CcCommands));
        public static readonly RoutedUICommand Redo = new RoutedUICommand("Redo", "Redo", typeof(CcCommands));
        public static readonly RoutedUICommand FillDown = new RoutedUICommand("Fill Down", "FillDown", typeof(CcCommands));

        /// <summary>Delete key: deletes rows when whole rows are selected (AllowDeleteRows), otherwise clears cells (AllowClearCells).</summary>
        public static readonly RoutedUICommand Delete = new RoutedUICommand("Delete", "Delete", typeof(CcCommands));
        public static readonly RoutedUICommand ClearCells = new RoutedUICommand("Clear Contents", "ClearCells", typeof(CcCommands));
        public static readonly RoutedUICommand DeleteRows = new RoutedUICommand("Delete Rows", "DeleteRows", typeof(CcCommands));
        public static readonly RoutedUICommand InsertRow = new RoutedUICommand("Insert Row", "InsertRow", typeof(CcCommands));
        public static readonly RoutedUICommand AddRow = new RoutedUICommand("Add Row", "AddRow", typeof(CcCommands));
        public static readonly RoutedUICommand SelectAll = new RoutedUICommand("Select All", "SelectAll", typeof(CcCommands));

        public static readonly RoutedUICommand ReapplyFilter = new RoutedUICommand("Reapply Filter", "ReapplyFilter", typeof(CcCommands));
        public static readonly RoutedUICommand ClearAllFilters = new RoutedUICommand("Clear All Filters", "ClearAllFilters", typeof(CcCommands));

        /// <summary>Parameter: the CcColumn.</summary>
        public static readonly RoutedUICommand ClearColumnFilter = new RoutedUICommand("Clear Column Filter", "ClearColumnFilter", typeof(CcCommands));

        /// <summary>Parameter: the CcColumn.</summary>
        public static readonly RoutedUICommand OpenColumnFilter = new RoutedUICommand("Filter", "OpenColumnFilter", typeof(CcCommands));

        /// <summary>Parameter: the CcColumn.</summary>
        public static readonly RoutedUICommand SortAscending = new RoutedUICommand("Sort Ascending", "SortAscending", typeof(CcCommands));

        /// <summary>Parameter: the CcColumn.</summary>
        public static readonly RoutedUICommand SortDescending = new RoutedUICommand("Sort Descending", "SortDescending", typeof(CcCommands));
        public static readonly RoutedUICommand ClearSort = new RoutedUICommand("Clear Sort", "ClearSort", typeof(CcCommands));

        /// <summary>Parameter: the CcColumn whose visibility is toggled.</summary>
        public static readonly RoutedUICommand ToggleColumnVisibility = new RoutedUICommand("Toggle Column", "ToggleColumnVisibility", typeof(CcCommands));

        public static readonly RoutedUICommand CancelBusy = new RoutedUICommand("Cancel", "CancelBusy", typeof(CcCommands));
        public static readonly RoutedUICommand CloseStatus = new RoutedUICommand("Close", "CloseStatus", typeof(CcCommands));

        /// <summary>Parameter: a CcCellIssue.</summary>
        public static readonly RoutedUICommand GoToCell = new RoutedUICommand("Go To Cell", "GoToCell", typeof(CcCommands));
    }
}
