using System;
using System.Collections.Generic;
using System.Globalization;

namespace CcDataGridKit
{
    /// <summary>
    /// UI strings of CcDataGridKit. English is the default; built-in cultures are "en" and "zh-TW".
    /// The culture never follows the system automatically: set <see cref="Culture"/> explicitly.
    /// Individual strings can be replaced with <see cref="Override"/>.
    /// Strings are embedded in code so the library ships as a single DLL without satellite assemblies.
    /// </summary>
    public static class CcLocalization
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, string> En = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Menu_Cut", "Cu_t" },
            { "Menu_Copy", "_Copy" },
            { "Menu_Paste", "_Paste" },
            { "Menu_Clear", "Clear Co_ntents" },
            { "Menu_FillDown", "Fill _Down" },
            { "Menu_Undo", "_Undo" },
            { "Menu_Redo", "_Redo" },
            { "Menu_InsertRow", "_Insert Row" },
            { "Menu_AddRow", "_Add Row" },
            { "Menu_DeleteRows", "_Delete Rows" },
            { "Menu_Filter", "_Filter..." },
            { "Menu_ClearColumnFilter", "Clear Filter on This Column" },
            { "Menu_ClearAllFilters", "Clear All Filters" },
            { "Menu_ReapplyFilter", "Reapply Filter / Sort" },
            { "Menu_SortAscending", "Sort _Ascending" },
            { "Menu_SortDescending", "Sort D_escending" },
            { "Menu_ClearSort", "Clear Sort" },
            { "Menu_Columns", "Columns" },
            { "Menu_SelectAll", "Select _All" },

            { "Filter_Operator", "Condition" },
            { "Filter_Value", "Value" },
            { "Filter_And", "and" },
            { "Filter_SearchValues", "Search values" },
            { "Filter_SelectAll", "(Select All)" },
            { "Filter_Empty", "(Empty)" },
            { "Filter_TooManyValues", "Showing the first {0:N0} values. Use the search box to narrow the list." },
            { "Filter_Apply", "Apply" },
            { "Filter_Clear", "Clear" },
            { "Filter_Cancel", "Cancel" },
            { "Filter_Loading", "Loading values..." },
            { "Filter_None", "(No condition)" },
            { "Op_Contains", "Contains" },
            { "Op_NotContains", "Does not contain" },
            { "Op_StartsWith", "Begins with" },
            { "Op_EndsWith", "Ends with" },
            { "Op_Equals", "Equals" },
            { "Op_NotEquals", "Does not equal" },
            { "Op_GreaterThan", "Greater than" },
            { "Op_GreaterThanOrEqual", "Greater than or equal to" },
            { "Op_LessThan", "Less than" },
            { "Op_LessThanOrEqual", "Less than or equal to" },
            { "Op_Between", "Between" },
            { "Op_IsEmpty", "Is empty" },
            { "Op_IsNotEmpty", "Is not empty" },
            { "Op_In", "In list" },

            { "Toolbar_Search", "Search" },
            { "Toolbar_Reapply", "Reapply" },
            { "Toolbar_ClearFilters", "Clear filters" },
            { "Toolbar_RowCount", "{0:N0} of {1:N0} rows" },

            { "Status_Details", "Details" },
            { "Status_Close", "Close" },
            { "Status_PasteSummary", "Pasted {0:N0} cells. Failed: {1:N0}, skipped: {2:N0}, truncated rows: {3:N0}, truncated columns: {4:N0}." },
            { "Status_UndoHidden", "{0:N0} changed rows are hidden by the current filter." },
            { "Status_MultiSelectionNotSupported", "This action cannot be performed on multiple selections." },
            { "Status_ClipboardEmpty", "The clipboard does not contain text." },
            { "Status_ClipboardUnavailable", "The clipboard is currently unavailable. Please try again." },
            { "Status_CopyCancelled", "Copy was cancelled." },
            { "Status_ValidationFailed", "{0:N0} cells were rejected by validation." },
            { "Status_HistoryCleared", "Undo history was cleared because the data was changed outside the grid." },
            { "Status_LimitExceeded", "The operation was too large to be undone. Undo history was cleared." },
            { "Status_FilterError", "Invalid filter value: {0}" },

            { "Busy_Working", "Working..." },
            { "Busy_Filtering", "Filtering..." },
            { "Busy_Sorting", "Sorting..." },
            { "Busy_Cancel", "Cancel" },

            { "Error_InvalidNumber", "'{0}' is not a valid number." },
            { "Error_NotInteger", "'{0}' is not an integer." },
            { "Error_OutOfRange", "'{0}' is out of range for {1}." },
            { "Error_InvalidHex", "'{0}' is not a valid hexadecimal value." },
            { "Error_InvalidBool", "'{0}' is not a valid boolean value." },
            { "Error_NotInList", "'{0}' is not in the list." },
            { "Error_BelowMin", "The value must be greater than or equal to {0}." },
            { "Error_AboveMax", "The value must be less than or equal to {0}." },
            { "Error_ReadOnly", "The cell is read-only." },
        };

        private static readonly Dictionary<string, string> ZhTw = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Menu_Cut", "剪下(_T)" },
            { "Menu_Copy", "複製(_C)" },
            { "Menu_Paste", "貼上(_P)" },
            { "Menu_Clear", "清除內容(_N)" },
            { "Menu_FillDown", "向下填滿(_D)" },
            { "Menu_Undo", "復原(_U)" },
            { "Menu_Redo", "重做(_R)" },
            { "Menu_InsertRow", "插入列(_I)" },
            { "Menu_AddRow", "新增列(_A)" },
            { "Menu_DeleteRows", "刪除列(_D)" },
            { "Menu_Filter", "篩選(_F)..." },
            { "Menu_ClearColumnFilter", "清除此欄篩選" },
            { "Menu_ClearAllFilters", "清除所有篩選" },
            { "Menu_ReapplyFilter", "重新套用篩選／排序" },
            { "Menu_SortAscending", "遞增排序(_A)" },
            { "Menu_SortDescending", "遞減排序(_E)" },
            { "Menu_ClearSort", "清除排序" },
            { "Menu_Columns", "欄位" },
            { "Menu_SelectAll", "全選(_A)" },

            { "Filter_Operator", "條件" },
            { "Filter_Value", "值" },
            { "Filter_And", "且" },
            { "Filter_SearchValues", "搜尋值" },
            { "Filter_SelectAll", "(全選)" },
            { "Filter_Empty", "(空白)" },
            { "Filter_TooManyValues", "僅顯示前 {0:N0} 個值，請使用搜尋縮小範圍。" },
            { "Filter_Apply", "套用" },
            { "Filter_Clear", "清除" },
            { "Filter_Cancel", "取消" },
            { "Filter_Loading", "正在載入值..." },
            { "Filter_None", "(無條件)" },
            { "Op_Contains", "包含" },
            { "Op_NotContains", "不包含" },
            { "Op_StartsWith", "開頭是" },
            { "Op_EndsWith", "結尾是" },
            { "Op_Equals", "等於" },
            { "Op_NotEquals", "不等於" },
            { "Op_GreaterThan", "大於" },
            { "Op_GreaterThanOrEqual", "大於或等於" },
            { "Op_LessThan", "小於" },
            { "Op_LessThanOrEqual", "小於或等於" },
            { "Op_Between", "介於" },
            { "Op_IsEmpty", "是空白" },
            { "Op_IsNotEmpty", "不是空白" },
            { "Op_In", "在清單中" },

            { "Toolbar_Search", "搜尋" },
            { "Toolbar_Reapply", "重新套用" },
            { "Toolbar_ClearFilters", "清除篩選" },
            { "Toolbar_RowCount", "{0:N0} / {1:N0} 列" },

            { "Status_Details", "明細" },
            { "Status_Close", "關閉" },
            { "Status_PasteSummary", "已貼上 {0:N0} 格。失敗：{1:N0}，略過：{2:N0}，截斷列：{3:N0}，截斷欄：{4:N0}。" },
            { "Status_UndoHidden", "有 {0:N0} 筆變更的列被目前的篩選隱藏。" },
            { "Status_MultiSelectionNotSupported", "無法對多重選取範圍執行此動作。" },
            { "Status_ClipboardEmpty", "剪貼簿中沒有文字。" },
            { "Status_ClipboardUnavailable", "剪貼簿目前無法使用，請再試一次。" },
            { "Status_CopyCancelled", "已取消複製。" },
            { "Status_ValidationFailed", "有 {0:N0} 格未通過驗證。" },
            { "Status_HistoryCleared", "資料已在表格外被修改，復原記錄已清除。" },
            { "Status_LimitExceeded", "此操作過大，無法復原；復原記錄已清除。" },
            { "Status_FilterError", "篩選值無效：{0}" },

            { "Busy_Working", "處理中..." },
            { "Busy_Filtering", "篩選中..." },
            { "Busy_Sorting", "排序中..." },
            { "Busy_Cancel", "取消" },

            { "Error_InvalidNumber", "'{0}' 不是有效的數值。" },
            { "Error_NotInteger", "'{0}' 不是整數。" },
            { "Error_OutOfRange", "'{0}' 超出 {1} 的範圍。" },
            { "Error_InvalidHex", "'{0}' 不是有效的十六進位值。" },
            { "Error_InvalidBool", "'{0}' 不是有效的布林值。" },
            { "Error_NotInList", "'{0}' 不在清單中。" },
            { "Error_BelowMin", "值必須大於或等於 {0}。" },
            { "Error_AboveMax", "值必須小於或等於 {0}。" },
            { "Error_ReadOnly", "此儲存格為唯讀。" },
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Overrides =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static CultureInfo _culture = CultureInfo.GetCultureInfo("en");

        /// <summary>Raised after <see cref="Culture"/> or an override changed.</summary>
        public static event EventHandler Changed;

        /// <summary>The UI culture of the grid strings. Defaults to English.</summary>
        public static CultureInfo Culture
        {
            get
            {
                return _culture;
            }
            set
            {
                _culture = value ?? CultureInfo.GetCultureInfo("en");
                RaiseChanged();
            }
        }

        /// <summary>All string keys known to the library.</summary>
        public static IEnumerable<string> Keys
        {
            get { return En.Keys; }
        }

        /// <summary>Overrides one string for a culture (null culture = the current <see cref="Culture"/>).</summary>
        public static void Override(string key, string text, CultureInfo culture = null)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }
            string name = (culture ?? _culture).Name;
            lock (Sync)
            {
                Dictionary<string, string> map;
                if (!Overrides.TryGetValue(name, out map))
                {
                    map = new Dictionary<string, string>(StringComparer.Ordinal);
                    Overrides.Add(name, map);
                }
                if (text == null)
                {
                    map.Remove(key);
                }
                else
                {
                    map[key] = text;
                }
            }
            RaiseChanged();
        }

        public static string Get(string key)
        {
            CultureInfo culture = _culture;
            string text;
            lock (Sync)
            {
                Dictionary<string, string> map;
                if (Overrides.TryGetValue(culture.Name, out map) && map.TryGetValue(key, out text))
                {
                    return text;
                }
            }
            if (IsTraditionalChinese(culture) && ZhTw.TryGetValue(key, out text))
            {
                return text;
            }
            return En.TryGetValue(key, out text) ? text : key;
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(_culture, Get(key), args);
        }

        private static bool IsTraditionalChinese(CultureInfo culture)
        {
            string name = culture.Name;
            return name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
                || name.Equals("zh-HK", StringComparison.OrdinalIgnoreCase)
                || name.Equals("zh-MO", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase);
        }

        private static void RaiseChanged()
        {
            EventHandler h = Changed;
            if (h != null)
            {
                h(null, EventArgs.Empty);
            }
        }
    }
}
