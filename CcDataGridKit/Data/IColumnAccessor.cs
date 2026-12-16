using System;

namespace CcDataGridKit
{
    /// <summary>
    /// Reads and writes one data field. Undo, paste, filter, sort and CSV always access data through this interface,
    /// so they never depend on the concrete row type (a strongly typed POCO or <see cref="CcDynamicRow"/>).
    /// Implementations must allow <see cref="Get"/> to be called from a background thread.
    /// </summary>
    public interface IColumnAccessor
    {
        string Field { get; }

        Type ValueType { get; }

        bool CanWrite { get; }

        object Get(object row);

        /// <summary>Writes a value; it is first converted to <see cref="ValueType"/> with <see cref="CcConvert.ChangeType"/>.</summary>
        void Set(object row, object value);

        /// <summary>The property path used for WPF bindings.</summary>
        string BindingPath { get; }
    }
}
