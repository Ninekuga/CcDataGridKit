using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;

namespace CcDataGridKit
{
    /// <summary>
    /// The visible (filtered and sorted) rows handed to the DataGrid. Batch changes raise Reset because
    /// ListCollectionView does not support range notifications. IndexOf is O(1) through a lazily rebuilt map.
    /// </summary>
    internal sealed class CcRowView : IList, INotifyCollectionChanged, INotifyPropertyChanged
    {
        private static readonly NotifyCollectionChangedEventArgs ResetArgs = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset);

        private List<object> _rows = new List<object>();
        private Dictionary<object, int> _index;

        public event NotifyCollectionChangedEventHandler CollectionChanged;

        public event PropertyChangedEventHandler PropertyChanged;

        public int Count
        {
            get { return _rows.Count; }
        }

        public bool IsReadOnly
        {
            get { return false; }
        }

        public bool IsFixedSize
        {
            get { return true; }
        }

        public object SyncRoot
        {
            get { return this; }
        }

        public bool IsSynchronized
        {
            get { return false; }
        }

        public IReadOnlyList<object> Rows
        {
            get { return _rows; }
        }

        public object this[int index]
        {
            get { return _rows[index]; }
            set { throw new NotSupportedException(); }
        }

        public void Reset(List<object> rows)
        {
            _rows = rows ?? new List<object>();
            _index = null;
            RaiseReset();
        }

        public void InsertSingle(int index, object row)
        {
            _rows.Insert(index, row);
            _index = null;
            Raise(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, row, index));
        }

        public void RemoveSingle(int index)
        {
            object row = _rows[index];
            _rows.RemoveAt(index);
            _index = null;
            Raise(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, row, index));
        }

        public void RaiseReset()
        {
            Raise(ResetArgs);
        }

        public int IndexOf(object value)
        {
            if (value == null)
            {
                return -1;
            }
            Dictionary<object, int> map = _index;
            if (map == null)
            {
                map = new Dictionary<object, int>(_rows.Count, CcReferenceComparer.Instance);
                for (int i = 0; i < _rows.Count; i++)
                {
                    object r = _rows[i];
                    if (r != null && !map.ContainsKey(r))
                    {
                        map.Add(r, i);
                    }
                }
                _index = map;
            }
            int index;
            return map.TryGetValue(value, out index) ? index : -1;
        }

        public bool Contains(object value)
        {
            return IndexOf(value) >= 0;
        }

        public IEnumerator GetEnumerator()
        {
            return _rows.GetEnumerator();
        }

        public void CopyTo(Array array, int index)
        {
            ((ICollection)_rows).CopyTo(array, index);
        }

        public int Add(object value)
        {
            throw new NotSupportedException();
        }

        public void Clear()
        {
            throw new NotSupportedException();
        }

        public void Insert(int index, object value)
        {
            throw new NotSupportedException();
        }

        public void Remove(object value)
        {
            throw new NotSupportedException();
        }

        public void RemoveAt(int index)
        {
            throw new NotSupportedException();
        }

        private void Raise(NotifyCollectionChangedEventArgs e)
        {
            NotifyCollectionChangedEventHandler h = CollectionChanged;
            if (h != null)
            {
                h(this, e);
            }
            PropertyChangedEventHandler p = PropertyChanged;
            if (p != null)
            {
                p(this, new PropertyChangedEventArgs("Count"));
                p(this, new PropertyChangedEventArgs(Binding_IndexerName));
            }
        }

        private const string Binding_IndexerName = "Item[]";
    }
}
