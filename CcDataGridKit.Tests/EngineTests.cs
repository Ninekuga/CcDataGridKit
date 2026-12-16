using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CcDataGridKit.Tests
{
    public class TestRow : INotifyPropertyChanged
    {
        private int _value;
        private string _name;

        public event PropertyChangedEventHandler PropertyChanged;

        public int Value
        {
            get { return _value; }
            set { _value = value; Raise(nameof(Value)); }
        }

        public string Name
        {
            get { return _name; }
            set { _name = value; Raise(nameof(Name)); }
        }

        private void Raise(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null)
            {
                h(this, new PropertyChangedEventArgs(name));
            }
        }
    }

    /// <summary>Runs everything inline: the test thread acts as the UI thread.</summary>
    internal sealed class InlineUiThread : ICcUiThread
    {
        public bool CheckAccess()
        {
            return true;
        }

        public void Invoke(Action action)
        {
            action();
        }

        public void BeginInvoke(Action action)
        {
            action();
        }
    }

    [TestClass]
    public class EngineTests
    {
        private static CcDataEngine CreateEngine(out ObservableCollection<TestRow> rows, int count = 5)
        {
            rows = new ObservableCollection<TestRow>();
            for (int i = 0; i < count; i++)
            {
                rows.Add(new TestRow { Value = i, Name = "r" + i });
            }
            CcDataEngine engine = new CcDataEngine(new InlineUiThread());
            engine.SetSource(rows, null, typeof(TestRow));
            return engine;
        }

        private static CcChangeSet SetValue(CcDataEngine engine, object row, string field, object value)
        {
            IColumnAccessor a = engine.GetAccessor(field);
            CcChangeSet set = new CcChangeSet(CcChangeSource.User);
            set.Ops.Add(CcOp.Set(row, a, a.Get(row), value));
            return set;
        }

        [TestMethod]
        public void Execute_UndoRedo_RestoresValues()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            CcChangeSet set = new CcChangeSet(CcChangeSource.Paste);
            IColumnAccessor a = engine.GetAccessor("Value");
            foreach (TestRow r in rows)
            {
                set.Ops.Add(CcOp.Set(r, a, r.Value, r.Value + 100));
            }
            Assert.IsTrue(engine.Execute(set));
            Assert.AreEqual(104, rows[4].Value);

            Assert.IsTrue(engine.UndoStep());
            Assert.AreEqual(4, rows[4].Value);
            Assert.IsTrue(engine.RedoStep());
            Assert.AreEqual(104, rows[4].Value);
            Assert.AreEqual(1, engine.Undo.UndoCount);
        }

        [TestMethod]
        public void RemoveAndInsertRows_AreUndoable()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            TestRow r1 = rows[1];
            TestRow r3 = rows[3];
            Assert.IsTrue(engine.Execute(engine.BuildRemoveRows(new object[] { r1, r3 }, CcChangeSource.DeleteRows)));
            Assert.AreEqual(3, rows.Count);
            Assert.IsFalse(rows.Contains(r1));

            engine.UndoStep();
            Assert.AreEqual(5, rows.Count);
            Assert.AreSame(r1, rows[1]);
            Assert.AreSame(r3, rows[3]);

            TestRow added = new TestRow { Value = 99 };
            engine.Execute(engine.BuildInsertRows(new object[] { added }, 2, CcChangeSource.AddRows));
            Assert.AreSame(added, rows[2]);
            engine.UndoStep();
            Assert.IsFalse(rows.Contains(added));
        }

        [TestMethod]
        public void ExternalChange_ClearsHistory()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            engine.Execute(SetValue(engine, rows[0], "Value", 42));
            Assert.IsTrue(engine.Undo.CanUndo);

            bool cleared = false;
            engine.HistoryCleared += (s, e) => cleared = true;
            rows[1].Value = 7;
            Assert.IsTrue(cleared);
            Assert.IsFalse(engine.Undo.CanUndo);
        }

        [TestMethod]
        public void Transaction_CommitIsOneUndoStep()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            using (CcEditTransaction tx = engine.BeginTransaction())
            {
                foreach (TestRow r in rows)
                {
                    tx.Set(r, "Value", r.Value * 10);
                }
                tx.AddRow(new TestRow { Value = 500 });
                Assert.IsTrue(tx.Commit());
            }
            Assert.AreEqual(6, rows.Count);
            Assert.AreEqual(40, rows[4].Value);
            Assert.AreEqual(1, engine.Undo.UndoCount);

            engine.UndoStep();
            Assert.AreEqual(5, rows.Count);
            Assert.AreEqual(4, rows[4].Value);
        }

        [TestMethod]
        public void Transaction_DisposeWithoutCommit_RollsBack()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            CcEditTransaction tx = engine.BeginTransaction();
            tx.Set(rows[0], "Name", "changed");
            tx.Set(rows[0], "Name", "changed twice");
            tx.Dispose();
            Assert.AreEqual("r0", rows[0].Name);
            Assert.AreEqual(CcTransactionResult.RolledBack, tx.Result);
            Assert.IsFalse(engine.Undo.CanUndo);
            Assert.IsFalse(engine.IsTransactionActive);
        }

        [TestMethod]
        public void Transaction_SecondOneThrows()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            using (engine.BeginTransaction())
            {
                Assert.ThrowsException<InvalidOperationException>(() => engine.BeginTransaction());
            }
        }

        [TestMethod]
        public void Transaction_OnBackgroundThread()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows, 1000);
            Task.Run(() =>
            {
                using (CcEditTransaction tx = engine.BeginTransaction())
                {
                    foreach (TestRow r in rows)
                    {
                        tx.Set(r, "Value", -r.Value);
                    }
                    tx.Commit();
                }
            }).Wait();
            Assert.AreEqual(-999, rows[999].Value);
            Assert.IsTrue(engine.Undo.CanUndo);
        }

        [TestMethod]
        public void Transaction_RejectValidatorThrows()
        {
            ObservableCollection<TestRow> rows;
            CcDataEngine engine = CreateEngine(out rows);
            engine.RejectValidator = (row, accessor, value) => (int)value < 0 ? "negative" : null;
            using (CcEditTransaction tx = engine.BeginTransaction())
            {
                Assert.ThrowsException<CcValidationException>(() => tx.Set(rows[0], "Value", -1));
            }
            Assert.AreEqual(0, rows[0].Value);
        }

        [TestMethod]
        public void DynamicRows_UndoRedo()
        {
            CcDynamicSchema schema = new CcDynamicSchema(new[]
            {
                new CcDynamicField("A", typeof(int)),
                new CcDynamicField("B", typeof(string)),
            });
            List<CcDynamicRow> list = new List<CcDynamicRow> { schema.NewRow(1, "x"), schema.NewRow(2, "y") };
            CcDataEngine engine = new CcDataEngine(new InlineUiThread());
            engine.SetSource(list, schema, typeof(CcDynamicRow));
            engine.Execute(SetValue(engine, list[1], "B", "z"));
            Assert.AreEqual("z", list[1]["B"]);
            engine.UndoStep();
            Assert.AreEqual("y", list[1]["B"]);
        }
    }

    [TestClass]
    public class UndoManagerTests
    {
        private static CcChangeSet Step(int cells = 1)
        {
            CcChangeSet set = new CcChangeSet(CcChangeSource.User);
            for (int i = 0; i < cells; i++)
            {
                set.Ops.Add(CcOp.Set(new object(), null, 0, 1));
            }
            return set;
        }

        [TestMethod]
        public void IsDirty_FollowsSavePoint()
        {
            CcUndoManager m = new CcUndoManager();
            Assert.IsFalse(m.IsDirty);
            m.Push(Step());
            Assert.IsTrue(m.IsDirty);
            m.MarkSaved();
            Assert.IsFalse(m.IsDirty);
            m.Push(Step());
            Assert.IsTrue(m.IsDirty);
            CcChangeSet s = m.PopUndo();
            Assert.IsFalse(m.IsDirty);
            m.PopRedo();
            Assert.IsTrue(m.IsDirty);
        }

        [TestMethod]
        public void UndoBeyondSavePoint_IsDirty_ThenBackIsClean()
        {
            CcUndoManager m = new CcUndoManager();
            m.Push(Step());
            m.MarkSaved();
            m.PopUndo();
            Assert.IsTrue(m.IsDirty);
            m.PopRedo();
            Assert.IsFalse(m.IsDirty);
        }

        [TestMethod]
        public void Push_ClearsRedo()
        {
            CcUndoManager m = new CcUndoManager();
            m.Push(Step());
            m.PopUndo();
            Assert.IsTrue(m.CanRedo);
            m.Push(Step());
            Assert.IsFalse(m.CanRedo);
        }

        [TestMethod]
        public void MaxSteps_TrimsOldest()
        {
            CcUndoManager m = new CcUndoManager { MaxSteps = 3 };
            for (int i = 0; i < 5; i++)
            {
                m.Push(Step());
            }
            Assert.AreEqual(3, m.UndoCount);
        }

        [TestMethod]
        public void MaxCells_TrimsOldestAndDetectsOversize()
        {
            CcUndoManager m = new CcUndoManager { MaxCells = 10 };
            m.Push(Step(6));
            m.Push(Step(6));
            Assert.AreEqual(1, m.UndoCount);
            Assert.IsTrue(m.ExceedsLimit(11));
            Assert.IsFalse(m.ExceedsLimit(10));
        }

        [TestMethod]
        public void TrimmedSavePoint_StaysDirty()
        {
            CcUndoManager m = new CcUndoManager { MaxSteps = 2 };
            m.Push(Step());
            m.MarkSaved();
            m.Push(Step());
            m.Push(Step());
            m.Push(Step());
            m.PopUndo();
            m.PopUndo();
            Assert.IsTrue(m.IsDirty);
        }
    }

    [TestClass]
    public class FilterCompilerTests
    {
        private static readonly TestRow[] Rows =
        {
            new TestRow { Value = 1, Name = "Apple" },
            new TestRow { Value = 5, Name = "banana" },
            new TestRow { Value = 10, Name = null },
        };

        private static int Count(Func<object, bool> predicate)
        {
            int n = 0;
            foreach (TestRow r in Rows)
            {
                if (predicate(r))
                {
                    n++;
                }
            }
            return n;
        }

        [TestMethod]
        public void TextContains_IsCaseInsensitive()
        {
            IColumnAccessor a = PocoAccessor.Get(typeof(TestRow), "Name");
            Func<object, bool> p = CcFilterCompiler.Compile(a, new CcValueFormat(typeof(string)), CcFilterOperator.Contains, "AN", null, null);
            Assert.AreEqual(1, Count(p));
        }

        [TestMethod]
        public void Between_UsesRawValues()
        {
            IColumnAccessor a = PocoAccessor.Get(typeof(TestRow), "Value");
            Func<object, bool> p = CcFilterCompiler.Compile(a, new CcNumericFormat(typeof(int), null, null, null), CcFilterOperator.Between, "2", "10", null);
            Assert.AreEqual(2, Count(p));
        }

        [TestMethod]
        public void In_TreatsEmptyAsNull()
        {
            IColumnAccessor a = PocoAccessor.Get(typeof(TestRow), "Name");
            Func<object, bool> p = CcFilterCompiler.Compile(a, new CcValueFormat(typeof(string)), CcFilterOperator.In, null, null, new object[] { "", "Apple" });
            Assert.AreEqual(2, Count(p));
        }

        [TestMethod]
        public void InvalidOperand_Throws()
        {
            IColumnAccessor a = PocoAccessor.Get(typeof(TestRow), "Value");
            Assert.ThrowsException<CcFilterException>(() =>
                CcFilterCompiler.Compile(a, new CcNumericFormat(typeof(int), null, null, null), CcFilterOperator.GreaterThan, "abc", null, null));
        }
    }
}
