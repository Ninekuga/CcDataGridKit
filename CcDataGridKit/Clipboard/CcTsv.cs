using System.Collections.Generic;
using System.Text;

namespace CcDataGridKit
{
    /// <summary>Excel compatible tab-separated text formatting and parsing.</summary>
    public static class CcTsv
    {
        /// <summary>Appends one field, quoting it when it contains a tab, line break or quote.</summary>
        public static void AppendField(StringBuilder sb, string field)
        {
            if (string.IsNullOrEmpty(field))
            {
                return;
            }
            bool quote = false;
            for (int i = 0; i < field.Length; i++)
            {
                char c = field[i];
                if (c == '\t' || c == '\n' || c == '\r' || c == '"')
                {
                    quote = true;
                    break;
                }
            }
            if (!quote)
            {
                sb.Append(field);
                return;
            }
            sb.Append('"');
            for (int i = 0; i < field.Length; i++)
            {
                char c = field[i];
                if (c == '"')
                {
                    sb.Append('"');
                }
                sb.Append(c);
            }
            sb.Append('"');
        }

        public static string Format(IEnumerable<IList<string>> rows)
        {
            StringBuilder sb = new StringBuilder();
            foreach (IList<string> row in rows)
            {
                for (int c = 0; c < row.Count; c++)
                {
                    if (c > 0)
                    {
                        sb.Append('\t');
                    }
                    AppendField(sb, row[c]);
                }
                sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Parses tab-separated text into rows. A trailing line break is ignored. Quoted fields may contain tabs,
        /// line breaks and doubled quotes. Rows may have different lengths.
        /// </summary>
        public static List<string[]> Parse(string text)
        {
            return ParseDelimited(text, '\t');
        }

        internal static List<string[]> ParseDelimited(string text, char delimiter)
        {
            List<string[]> rows = new List<string[]>();
            if (string.IsNullOrEmpty(text))
            {
                return rows;
            }
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            int i = 0;
            int n = text.Length;
            bool fieldStart = true;
            while (i < n)
            {
                char c = text[i];
                if (fieldStart && c == '"')
                {
                    // Quoted field.
                    i++;
                    while (i < n)
                    {
                        char q = text[i];
                        if (q == '"')
                        {
                            if (i + 1 < n && text[i + 1] == '"')
                            {
                                field.Append('"');
                                i += 2;
                                continue;
                            }
                            i++;
                            break;
                        }
                        field.Append(q);
                        i++;
                    }
                    fieldStart = false;
                    continue;
                }
                if (c == delimiter)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    fieldStart = true;
                    i++;
                    continue;
                }
                if (c == '\r' || c == '\n')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    rows.Add(fields.ToArray());
                    fields.Clear();
                    fieldStart = true;
                    if (c == '\r' && i + 1 < n && text[i + 1] == '\n')
                    {
                        i++;
                    }
                    i++;
                    continue;
                }
                field.Append(c);
                fieldStart = false;
                i++;
            }
            if (!fieldStart || field.Length > 0 || fields.Count > 0)
            {
                fields.Add(field.ToString());
                rows.Add(fields.ToArray());
            }
            return rows;
        }
    }
}
