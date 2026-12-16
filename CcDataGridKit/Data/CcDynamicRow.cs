using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;

namespace CcDataGridKit
{
    /// <summary>Field definition of a dynamic schema.</summary>
    public sealed class CcDynamicField
    {
        public CcDynamicField(string name, Type valueType, object defaultValue = null)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Field name is required.", nameof(name));
            }
            Name = name;
            ValueType = valueType ?? typeof(object);
            DefaultValue = defaultValue ?? CcConvert.GetClearValue(ValueType);
        }

        public string Name { get; }

        public Type ValueType { get; }

        public object DefaultValue { get; }

        public int Index { get; internal set; }
    }

    /// <summary>A schema whose fields are defined at run time. All <see cref="CcDynamicRow"/> instances share one schema.</summary>
    public sealed class CcDynamicSchema
    {
        private readonly Dictionary<string, CcDynamicField> _byName;
        private readonly Dictionary<string, DynamicAccessor> _accessors;

        public CcDynamicSchema(IEnumerable<CcDynamicField> fields)
        {
            if (fields == null)
            {
                throw new ArgumentNullException(nameof(fields));
            }
            List<CcDynamicField> list = new List<CcDynamicField>(fields);
            _byName = new Dictionary<string, CcDynamicField>(StringComparer.Ordinal);
            _accessors = new Dictionary<string, DynamicAccessor>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Index = i;
                _byName.Add(list[i].Name, list[i]);
                _accessors.Add(list[i].Name, new DynamicAccessor(this, list[i]));
            }
            Fields = new ReadOnlyCollection<CcDynamicField>(list);
        }

        public IReadOnlyList<CcDynamicField> Fields { get; }

        public CcDynamicField this[string name]
        {
            get
            {
                CcDynamicField f;
                return _byName.TryGetValue(name, out f) ? f : null;
            }
        }

        public int IndexOf(string name)
        {
            CcDynamicField f;
            return _byName.TryGetValue(name, out f) ? f.Index : -1;
        }

        /// <summary>Creates a row whose fields all hold their default values.</summary>
        public CcDynamicRow NewRow()
        {
            return new CcDynamicRow(this);
        }

        /// <summary>Creates a row from an array of values (in field order).</summary>
        public CcDynamicRow NewRow(params object[] values)
        {
            CcDynamicRow row = new CcDynamicRow(this);
            if (values != null)
            {
                for (int i = 0; i < values.Length && i < Fields.Count; i++)
                {
                    row.Values[i] = CcConvert.ChangeType(values[i], Fields[i].ValueType);
                }
            }
            return row;
        }

        public IColumnAccessor GetAccessor(string field)
        {
            DynamicAccessor a;
            return _accessors.TryGetValue(field ?? string.Empty, out a) ? a : null;
        }
    }

    /// <summary>
    /// A row of a dynamic schema. WPF binds through the indexer path <c>[FieldName]</c>; IronPython can use <c>row["Name"]</c>.
    /// </summary>
    public sealed class CcDynamicRow : INotifyPropertyChanged
    {
        private static readonly PropertyChangedEventArgs IndexerChanged = new PropertyChangedEventArgs(Binding.IndexerName);

        internal readonly object[] Values;

        internal CcDynamicRow(CcDynamicSchema schema)
        {
            Schema = schema;
            Values = new object[schema.Fields.Count];
            for (int i = 0; i < Values.Length; i++)
            {
                Values[i] = schema.Fields[i].DefaultValue;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public CcDynamicSchema Schema { get; }

        public object this[string field]
        {
            get
            {
                return GetValue(IndexOrThrow(field));
            }
            set
            {
                SetValue(IndexOrThrow(field), value);
            }
        }

        public object GetValue(int index)
        {
            return Values[index];
        }

        public void SetValue(int index, object value)
        {
            object converted = CcConvert.ChangeType(value, Schema.Fields[index].ValueType);
            if (Equals(Values[index], converted))
            {
                return;
            }
            Values[index] = converted;
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, IndexerChanged);
            }
        }

        private int IndexOrThrow(string field)
        {
            int index = Schema.IndexOf(field);
            if (index < 0)
            {
                throw new KeyNotFoundException("Field '" + field + "' does not exist in the schema.");
            }
            return index;
        }
    }

    internal sealed class DynamicAccessor : IColumnAccessor
    {
        private readonly int _index;

        public DynamicAccessor(CcDynamicSchema schema, CcDynamicField field)
        {
            Schema = schema;
            Field = field.Name;
            ValueType = field.ValueType;
            _index = field.Index;
        }

        public CcDynamicSchema Schema { get; }

        public string Field { get; }

        public Type ValueType { get; }

        public bool CanWrite
        {
            get { return true; }
        }

        public string BindingPath
        {
            get { return "[" + Field + "]"; }
        }

        public object Get(object row)
        {
            CcDynamicRow r = row as CcDynamicRow;
            return r == null ? null : r.Values[_index];
        }

        public void Set(object row, object value)
        {
            ((CcDynamicRow)row).SetValue(_index, value);
        }
    }
}
