using System;
using System.Collections.Generic;

namespace CcDataGridKit
{
    /// <summary>Reason the undo history was cleared.</summary>
    public enum CcUndoClearReason
    {
        SourceChanged,
        ExternalChange,
        LimitExceeded,
        Api,
    }

    /// <summary>
    /// Undo/redo stacks with step and cell limits plus IsDirty save-point tracking.
    /// Pure logic with no UI dependency, so it can be unit tested directly.
    /// </summary>
    internal sealed class CcUndoManager
    {
        private readonly LinkedList<CcChangeSet> _undo = new LinkedList<CcChangeSet>();
        private readonly Stack<CcChangeSet> _redo = new Stack<CcChangeSet>();
        private long _cells;

        // Save point: the change set on top of the undo stack when saved (null = empty stack); _saveLost means the saved state is unreachable.
        private CcChangeSet _saveState;
        private bool _saveLost;
        private bool _lastDirty;

        public CcUndoManager()
        {
            MaxSteps = 30;
            MaxCells = 5000000;
        }

        public event EventHandler StateChanged;

        public event EventHandler IsDirtyChanged;

        /// <summary>Maximum number of steps kept; 0 disables undo.</summary>
        public int MaxSteps { get; set; }

        /// <summary>Maximum total cells kept; 0 disables undo.</summary>
        public long MaxCells { get; set; }

        public bool IsEnabled
        {
            get { return MaxSteps > 0 && MaxCells > 0; }
        }

        public bool CanUndo
        {
            get { return _undo.Count > 0; }
        }

        public bool CanRedo
        {
            get { return _redo.Count > 0; }
        }

        public int UndoCount
        {
            get { return _undo.Count; }
        }

        public int RedoCount
        {
            get { return _redo.Count; }
        }

        public long TotalCells
        {
            get { return _cells; }
        }

        public bool IsDirty
        {
            get
            {
                if (_saveLost)
                {
                    return true;
                }
                CcChangeSet top = _undo.Count == 0 ? null : _undo.Last.Value;
                return !ReferenceEquals(top, _saveState);
            }
        }

        /// <summary>Whether a single change is too large to be recorded.</summary>
        public bool ExceedsLimit(long cellCount)
        {
            return !IsEnabled || cellCount > MaxCells;
        }

        public void Push(CcChangeSet set)
        {
            if (set == null || set.IsEmpty)
            {
                return;
            }
            ClearRedo();
            _undo.AddLast(set);
            _cells += set.CellCount;
            Trim();
            OnChanged();
        }

        /// <summary>Pops the change set to undo and moves it to the redo stack; the caller applies the inverse.</summary>
        public CcChangeSet PopUndo()
        {
            if (_undo.Count == 0)
            {
                return null;
            }
            CcChangeSet set = _undo.Last.Value;
            _undo.RemoveLast();
            _redo.Push(set);
            OnChanged();
            return set;
        }

        public CcChangeSet PopRedo()
        {
            if (_redo.Count == 0)
            {
                return null;
            }
            CcChangeSet set = _redo.Pop();
            _undo.AddLast(set);
            OnChanged();
            return set;
        }

        /// <summary>Clears the history. When the data changed in an untracked way (external change, limit exceeded) the save point becomes unreachable.</summary>
        public void Clear(bool dataMatchesSavedState)
        {
            _undo.Clear();
            _redo.Clear();
            _cells = 0;
            _saveState = null;
            _saveLost = !dataMatchesSavedState;
            OnChanged();
        }

        /// <summary>Marks the current state as saved.</summary>
        public void MarkSaved()
        {
            _saveState = _undo.Count == 0 ? null : _undo.Last.Value;
            _saveLost = false;
            OnChanged();
        }

        /// <summary>Marks the current state as unsaved (for example after the host changed data itself).</summary>
        public void MarkDirty()
        {
            _saveLost = true;
            OnChanged();
        }

        private void ClearRedo()
        {
            if (_redo.Count == 0)
            {
                return;
            }
            foreach (CcChangeSet r in _redo)
            {
                _cells -= r.CellCount;
                if (!_saveLost && ReferenceEquals(r, _saveState))
                {
                    _saveLost = true;
                }
            }
            _redo.Clear();
        }

        private void Trim()
        {
            while (_undo.Count > 0 && (_undo.Count > MaxSteps || _cells > MaxCells))
            {
                CcChangeSet oldest = _undo.First.Value;
                _undo.RemoveFirst();
                _cells -= oldest.CellCount;
                if (!_saveLost)
                {
                    if (_saveState == null)
                    {
                        // Saved with an empty stack (the state before oldest); once oldest is dropped that state is unreachable.
                        _saveLost = true;
                    }
                    else if (ReferenceEquals(_saveState, oldest))
                    {
                        // The state "after oldest" now corresponds to an empty stack.
                        _saveState = null;
                    }
                }
            }
        }

        private void OnChanged()
        {
            EventHandler h = StateChanged;
            if (h != null)
            {
                h(this, EventArgs.Empty);
            }
            bool dirty = IsDirty;
            if (dirty != _lastDirty)
            {
                _lastDirty = dirty;
                EventHandler d = IsDirtyChanged;
                if (d != null)
                {
                    d(this, EventArgs.Empty);
                }
            }
        }
    }
}
