using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CcDataGridKit
{
    /// <summary>One sort key: an accessor and a direction.</summary>
    public struct CcSortKey
    {
        public CcSortKey(IColumnAccessor accessor, bool descending)
        {
            Accessor = accessor;
            Descending = descending;
        }

        public IColumnAccessor Accessor { get; }

        public bool Descending { get; }
    }

    /// <summary>Computes the list of visible rows (filter then stable sort). Safe to run on a background thread.</summary>
    internal static class CcViewBuilder
    {
        private const int ParallelThreshold = 20000;

        public static List<object> Filter(IList source, Func<object, bool> predicate, CancellationToken token)
        {
            int n = source.Count;
            object[] rows = new object[n];
            source.CopyTo(rows, 0);
            if (predicate == null)
            {
                return new List<object>(rows);
            }
            bool[] keep = new bool[n];
            if (n < ParallelThreshold)
            {
                for (int i = 0; i < n; i++)
                {
                    if ((i & 4095) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }
                    keep[i] = predicate(rows[i]);
                }
            }
            else
            {
                ParallelOptions options = new ParallelOptions { CancellationToken = token };
                Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, n, 8192), options, range =>
                {
                    for (int i = range.Item1; i < range.Item2; i++)
                    {
                        keep[i] = predicate(rows[i]);
                    }
                    token.ThrowIfCancellationRequested();
                });
            }
            List<object> result = new List<object>();
            for (int i = 0; i < n; i++)
            {
                if (keep[i])
                {
                    result.Add(rows[i]);
                }
            }
            return result;
        }

        /// <summary>Stable multi-key sort.</summary>
        public static List<object> Sort(List<object> rows, IList<CcSortKey> keys, CancellationToken token)
        {
            if (keys == null || keys.Count == 0 || rows.Count < 2)
            {
                return rows;
            }
            int n = rows.Count;
            object[][] values = new object[keys.Count][];
            for (int k = 0; k < keys.Count; k++)
            {
                object[] column = new object[n];
                IColumnAccessor accessor = keys[k].Accessor;
                if (n < ParallelThreshold)
                {
                    for (int i = 0; i < n; i++)
                    {
                        column[i] = accessor.Get(rows[i]);
                    }
                }
                else
                {
                    Parallel.For(0, n, new ParallelOptions { CancellationToken = token }, i => column[i] = accessor.Get(rows[i]));
                }
                values[k] = column;
            }
            token.ThrowIfCancellationRequested();

            int[] index = new int[n];
            for (int i = 0; i < n; i++)
            {
                index[i] = i;
            }
            CcValueComparer cmp = CcValueComparer.Instance;
            bool[] desc = new bool[keys.Count];
            for (int k = 0; k < keys.Count; k++)
            {
                desc[k] = keys[k].Descending;
            }
            int calls = 0;
            try
            {
                Array.Sort(index, (a, b) =>
                {
                    if ((++calls & 65535) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }
                    for (int k = 0; k < values.Length; k++)
                    {
                        int c = cmp.Compare(values[k][a], values[k][b]);
                        if (c != 0)
                        {
                            return desc[k] ? -c : c;
                        }
                    }
                    return a.CompareTo(b);
                });
            }
            catch (InvalidOperationException ex) when (ex.InnerException is OperationCanceledException)
            {
                // Array.Sort wraps comparer exceptions.
                throw ex.InnerException;
            }
            List<object> sorted = new List<object>(n);
            for (int i = 0; i < n; i++)
            {
                sorted.Add(rows[index[i]]);
            }
            return sorted;
        }

        /// <summary>Distinct raw values of a column over the given rows, sorted, limited to maxCount.</summary>
        public static List<object> Distinct(IList<object> rows, IColumnAccessor accessor, int maxCount, out bool truncated, CancellationToken token)
        {
            HashSet<object> set = new HashSet<object>(CcValueComparer.Instance);
            bool hasNull = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if ((i & 8191) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }
                object v = accessor.Get(rows[i]);
                if (v == null || (v is string && ((string)v).Length == 0))
                {
                    hasNull = true;
                    continue;
                }
                set.Add(v);
            }
            List<object> list = new List<object>(set);
            list.Sort(CcValueComparer.Instance);
            truncated = list.Count > maxCount;
            if (truncated)
            {
                list.RemoveRange(maxCount, list.Count - maxCount);
            }
            if (hasNull)
            {
                list.Insert(0, null);
            }
            return list;
        }
    }
}
