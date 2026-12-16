using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace CcDataGridKit
{
    /// <summary>
    /// POCO field accessor with expression-compiled getter/setter, cached per (Type, Field).
    /// </summary>
    public sealed class PocoAccessor : IColumnAccessor
    {
        private static readonly ConcurrentDictionary<Tuple<Type, string>, PocoAccessor> Cache =
            new ConcurrentDictionary<Tuple<Type, string>, PocoAccessor>();

        private readonly Func<object, object> _getter;
        private readonly Action<object, object> _setter;

        private PocoAccessor(Type rowType, PropertyInfo property)
        {
            RowType = rowType;
            Field = property.Name;
            ValueType = property.PropertyType;
            _getter = BuildGetter(rowType, property);
            if (property.CanWrite && property.GetSetMethod() != null)
            {
                _setter = BuildSetter(rowType, property);
            }
        }

        public Type RowType { get; }

        public string Field { get; }

        public Type ValueType { get; }

        public bool CanWrite
        {
            get { return _setter != null; }
        }

        public string BindingPath
        {
            get { return Field; }
        }

        /// <summary>Gets (or creates) the accessor for a type and property name; returns null when the property does not exist.</summary>
        public static PocoAccessor Get(Type rowType, string field)
        {
            if (rowType == null || string.IsNullOrEmpty(field))
            {
                return null;
            }
            Tuple<Type, string> key = Tuple.Create(rowType, field);
            PocoAccessor accessor;
            if (Cache.TryGetValue(key, out accessor))
            {
                return accessor;
            }
            PropertyInfo property = rowType.GetProperty(field, BindingFlags.Public | BindingFlags.Instance);
            if (property == null || property.GetIndexParameters().Length > 0 || property.GetGetMethod() == null)
            {
                return null;
            }
            accessor = new PocoAccessor(rowType, property);
            return Cache.GetOrAdd(key, accessor);
        }

        public object Get(object row)
        {
            return row == null ? null : _getter(row);
        }

        public void Set(object row, object value)
        {
            if (_setter == null)
            {
                throw new InvalidOperationException("Field '" + Field + "' is read-only.");
            }
            if (row == null)
            {
                throw new ArgumentNullException(nameof(row), "Cannot set '" + Field + "' on a null row.");
            }
            _setter(row, CcConvert.ChangeType(value, ValueType));
        }

        private static Func<object, object> BuildGetter(Type rowType, PropertyInfo property)
        {
            ParameterExpression row = Expression.Parameter(typeof(object), "row");
            Expression body = Expression.Property(Expression.Convert(row, rowType), property);
            body = Expression.Convert(body, typeof(object));
            return Expression.Lambda<Func<object, object>>(body, row).Compile();
        }

        private static Action<object, object> BuildSetter(Type rowType, PropertyInfo property)
        {
            ParameterExpression row = Expression.Parameter(typeof(object), "row");
            ParameterExpression value = Expression.Parameter(typeof(object), "value");
            Expression typedValue = property.PropertyType.IsValueType
                ? Expression.Unbox(value, property.PropertyType)
                : (Expression)Expression.Convert(value, property.PropertyType);
            if (property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) != null)
            {
                // Nullable<T>: null needs special handling because Unbox rejects null.
                typedValue = Expression.Condition(
                    Expression.Equal(value, Expression.Constant(null)),
                    Expression.Default(property.PropertyType),
                    Expression.Convert(value, property.PropertyType));
            }
            Expression body = Expression.Assign(Expression.Property(Expression.Convert(row, rowType), property), typedValue);
            return Expression.Lambda<Action<object, object>>(body, row, value).Compile();
        }
    }
}
