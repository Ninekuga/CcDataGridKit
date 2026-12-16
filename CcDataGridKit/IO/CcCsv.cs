using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CcDataGridKit.IO
{
    /// <summary>CSV export options.</summary>
    public sealed class CcCsvExportOptions
    {
        public CcCsvExportOptions()
        {
            Delimiter = ',';
            IncludeHeader = true;
            Encoding = new UTF8Encoding(true);
        }

        public char Delimiter { get; set; }

        public bool IncludeHeader { get; set; }

        /// <summary>Export only the visible (filtered and sorted) rows instead of all rows in source order.</summary>
        public bool VisibleRowsOnly { get; set; }

        /// <summary>UTF-8 with BOM by default so Excel detects the encoding.</summary>
        public Encoding Encoding { get; set; }
    }

    /// <summary>Result of a CSV import.</summary>
    public sealed class CcCsvImportResult
    {
        internal CcCsvImportResult(List<object> rows, List<string> errors)
        {
            Rows = rows;
            Errors = errors;
        }

        public List<object> Rows { get; }

        /// <summary>Cells that could not be parsed ("line N, column X: message").</summary>
        public List<string> Errors { get; }
    }

    /// <summary>CSV import / export through the grid's column definitions (formatters and parsers).</summary>
    public static class CcCsv
    {
        /// <summary>Exports the visible columns (buttons excluded) using their display formats.</summary>
        public static void Export(CcDataGrid grid, string path, CcCsvExportOptions options = null)
        {
            options = options ?? new CcCsvExportOptions();
            using (StreamWriter writer = new StreamWriter(path, false, options.Encoding))
            {
                Export(grid, writer, options);
            }
        }

        public static void Export(CcDataGrid grid, TextWriter writer, CcCsvExportOptions options = null)
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }
            options = options ?? new CcCsvExportOptions();
            List<CcColumn> columns = new List<CcColumn>();
            foreach (CcColumn c in grid.GetDisplayColumns())
            {
                if (!(c is CcButtonColumn) && c.Accessor != null)
                {
                    columns.Add(c);
                }
            }
            StringBuilder line = new StringBuilder();
            if (options.IncludeHeader)
            {
                for (int i = 0; i < columns.Count; i++)
                {
                    if (i > 0)
                    {
                        line.Append(options.Delimiter);
                    }
                    AppendField(line, columns[i].Header == null ? columns[i].Field : columns[i].Header.ToString(), options.Delimiter);
                }
                writer.Write(line.ToString());
                writer.Write("\r\n");
            }
            CcValueFormat[] formats = new CcValueFormat[columns.Count];
            for (int i = 0; i < columns.Count; i++)
            {
                formats[i] = columns[i].GetFormat();
            }
            IEnumerable<object> rows = options.VisibleRowsOnly ? grid.VisibleRows : grid.Rows;
            foreach (object row in rows)
            {
                line.Clear();
                for (int i = 0; i < columns.Count; i++)
                {
                    if (i > 0)
                    {
                        line.Append(options.Delimiter);
                    }
                    AppendField(line, formats[i].Format(row, columns[i].Accessor.Get(row)), options.Delimiter);
                }
                writer.Write(line.ToString());
                writer.Write("\r\n");
            }
        }

        /// <summary>
        /// Reads a CSV file into new rows created by the grid's row factory. Header names are matched against column
        /// headers, keys and fields (case-insensitive). The returned rows are not added to the grid: assign them to
        /// <see cref="CcDataGrid.Source"/> (which also clears the undo history).
        /// </summary>
        public static CcCsvImportResult Import(CcDataGrid grid, string path, char delimiter = ',')
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            return ImportText(grid, text, delimiter);
        }

        public static CcCsvImportResult ImportText(CcDataGrid grid, string text, char delimiter = ',')
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }
            List<string[]> lines = CcTsv.ParseDelimited(text ?? string.Empty, delimiter);
            List<object> rows = new List<object>();
            List<string> errors = new List<string>();
            if (lines.Count == 0)
            {
                return new CcCsvImportResult(rows, errors);
            }
            string[] header = lines[0];
            CcColumn[] map = new CcColumn[header.Length];
            for (int i = 0; i < header.Length; i++)
            {
                map[i] = MatchColumn(grid, header[i].Trim());
            }
            for (int l = 1; l < lines.Count; l++)
            {
                string[] fields = lines[l];
                if (fields.Length == 1 && fields[0].Length == 0)
                {
                    continue;
                }
                object row = grid.Engine.CreateRow();
                for (int i = 0; i < fields.Length && i < map.Length; i++)
                {
                    CcColumn column = map[i];
                    if (column == null)
                    {
                        continue;
                    }
                    IColumnAccessor accessor = column.Accessor ?? ResolveAccessor(row, column.Field);
                    if (accessor == null || !accessor.CanWrite)
                    {
                        continue;
                    }
                    object value;
                    string error;
                    if (column.GetFormat().TryParse(row, fields[i], out value, out error))
                    {
                        accessor.Set(row, value);
                    }
                    else if (errors.Count < 10000)
                    {
                        errors.Add("Line " + (l + 1) + ", column " + header[i] + ": " + error);
                    }
                }
                rows.Add(row);
            }
            return new CcCsvImportResult(rows, errors);
        }

        private static IColumnAccessor ResolveAccessor(object row, string field)
        {
            CcDynamicRow dynamicRow = row as CcDynamicRow;
            if (dynamicRow != null)
            {
                return dynamicRow.Schema.GetAccessor(field);
            }
            return row == null ? null : PocoAccessor.Get(row.GetType(), field);
        }

        private static CcColumn MatchColumn(CcDataGrid grid, string name)
        {
            CcColumn byField = null;
            foreach (System.Windows.Controls.DataGridColumn c in grid.Columns)
            {
                CcColumn cc = c as CcColumn;
                if (cc == null || cc is CcButtonColumn)
                {
                    continue;
                }
                if (cc.Header != null && string.Equals(cc.Header.ToString(), name, StringComparison.OrdinalIgnoreCase))
                {
                    return cc;
                }
                if (string.Equals(cc.EffectiveKey, name, StringComparison.OrdinalIgnoreCase))
                {
                    return cc;
                }
                if (byField == null && string.Equals(cc.Field, name, StringComparison.OrdinalIgnoreCase))
                {
                    byField = cc;
                }
            }
            return byField;
        }

        private static void AppendField(StringBuilder sb, string field, char delimiter)
        {
            if (string.IsNullOrEmpty(field))
            {
                return;
            }
            bool quote = field.IndexOf(delimiter) >= 0 || field.IndexOf('"') >= 0 || field.IndexOf('\n') >= 0 || field.IndexOf('\r') >= 0
                || field[0] == ' ' || field[field.Length - 1] == ' ';
            if (!quote)
            {
                sb.Append(field);
                return;
            }
            sb.Append('"').Append(field.Replace("\"", "\"\"")).Append('"');
        }
    }
}
