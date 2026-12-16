using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CcDataGridKit.Tests
{
    [TestClass]
    public class HexFormatTests
    {
        [TestMethod]
        public void Format_PadsToTypeWidthByDefault()
        {
            CcHexFormat f = new CcHexFormat(typeof(int), "0x", null, true, null, null);
            Assert.AreEqual("0x0000001F", f.Format(null, 31));
        }

        [TestMethod]
        public void Format_NoPadding()
        {
            CcHexFormat f = new CcHexFormat(typeof(int), "0x", 0, true, null, null);
            Assert.AreEqual("0x1F", f.Format(null, 31));
        }

        [TestMethod]
        public void Format_CustomPaddingNeverTruncates()
        {
            CcHexFormat f = new CcHexFormat(typeof(int), "", 2, false, null, null);
            Assert.AreEqual("1ff", f.Format(null, 511));
            Assert.AreEqual("0f", f.Format(null, 15));
        }

        [TestMethod]
        public void Format_NegativeIsTwosComplement()
        {
            CcHexFormat f = new CcHexFormat(typeof(short), "0x", null, true, null, null);
            Assert.AreEqual("0xFFFF", f.Format(null, (short)-1));
        }

        [DataTestMethod]
        [DataRow("0x1F")]
        [DataRow("0X1f")]
        [DataRow("1F")]
        [DataRow("1Fh")]
        [DataRow("  0x001f ")]
        public void Parse_AcceptedSyntaxes(string text)
        {
            CcHexFormat f = new CcHexFormat(typeof(int), "0x", null, true, null, null);
            object value;
            string error;
            Assert.IsTrue(f.TryParse(null, text, out value, out error), error);
            Assert.AreEqual(31, value);
        }

        [DataTestMethod]
        [DataRow("0x")]
        [DataRow("xyz")]
        [DataRow("0x12345678901234567")]
        public void Parse_RejectsInvalid(string text)
        {
            ulong bits;
            Assert.IsFalse(CcHexFormat.TryParseBits(text, out bits));
        }

        [TestMethod]
        public void Parse_TwosComplementRoundTrip()
        {
            CcHexFormat f = new CcHexFormat(typeof(sbyte), "0x", null, true, null, null);
            object value;
            string error;
            Assert.IsTrue(f.TryParse(null, "0xFF", out value, out error), error);
            Assert.AreEqual((sbyte)-1, value);
        }

        [TestMethod]
        public void Parse_OutOfRangeFails()
        {
            CcHexFormat f = new CcHexFormat(typeof(byte), "0x", null, true, null, null);
            object value;
            string error;
            Assert.IsFalse(f.TryParse(null, "0x100", out value, out error));
            Assert.IsNotNull(error);
        }
    }

    [TestClass]
    public class NumericFormatTests
    {
        [TestMethod]
        public void Percent_RoundTrips()
        {
            System.Globalization.CultureInfo saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                CcNumericFormat f = new CcNumericFormat(typeof(double), "P1", null, null);
                string text = f.Format(null, 0.869);
                object value;
                string error;
                Assert.IsTrue(f.TryParse(null, text, out value, out error), error);
                Assert.AreEqual(0.869, (double)value, 1e-9);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        [TestMethod]
        public void Integer_RejectsFraction()
        {
            CcNumericFormat f = new CcNumericFormat(typeof(int), null, null, null);
            object value;
            string error;
            Assert.IsFalse(f.TryParse(null, "1.5", out value, out error));
        }

        [TestMethod]
        public void Range_IsValidated()
        {
            CcNumericFormat f = new CcNumericFormat(typeof(int), null, 0, 10);
            Assert.IsNull(f.Validate(null, 5));
            Assert.IsNotNull(f.Validate(null, 11));
            Assert.IsNotNull(f.Validate(null, -1));
        }
    }

    [TestClass]
    public class TsvTests
    {
        [TestMethod]
        public void RoundTrip_QuotesSpecialCharacters()
        {
            List<IList<string>> rows = new List<IList<string>>
            {
                new[] { "a", "b\tc", "say \"hi\"" },
                new[] { "line1\nline2", "", "x" },
            };
            string text = CcTsv.Format(rows);
            List<string[]> parsed = CcTsv.Parse(text);
            Assert.AreEqual(2, parsed.Count);
            CollectionAssert.AreEqual(new[] { "a", "b\tc", "say \"hi\"" }, parsed[0]);
            CollectionAssert.AreEqual(new[] { "line1\nline2", "", "x" }, parsed[1]);
        }

        [TestMethod]
        public void Parse_IgnoresTrailingNewline()
        {
            List<string[]> parsed = CcTsv.Parse("1\t2\r\n3\t4\r\n");
            Assert.AreEqual(2, parsed.Count);
            CollectionAssert.AreEqual(new[] { "3", "4" }, parsed[1]);
        }
    }

    [TestClass]
    public class PastePlannerTests
    {
        private static readonly int[] Slots = { 0, 1, 2, 3, 4 };

        [TestMethod]
        public void SingleValue_FillsSelection()
        {
            CcPastePlan plan = CcPastePlanner.Plan(new List<string[]> { new[] { "v" } }, new CcCellRange(1, 1, 3, 2), 10, Slots);
            Assert.AreEqual(6, plan.Targets.Count);
        }

        [TestMethod]
        public void SingleCellSelection_ExpandsDownRight()
        {
            List<string[]> clip = new List<string[]> { new[] { "a", "b" }, new[] { "c", "d" } };
            CcPastePlan plan = CcPastePlanner.Plan(clip, new CcCellRange(0, 0, 0, 0), 10, Slots);
            Assert.AreEqual(4, plan.Targets.Count);
        }

        [TestMethod]
        public void ExactMultiple_IsTiled()
        {
            List<string[]> clip = new List<string[]> { new[] { "a" }, new[] { "b" } };
            CcPastePlan plan = CcPastePlanner.Plan(clip, new CcCellRange(0, 0, 3, 0), 10, Slots);
            Assert.AreEqual(4, plan.Targets.Count);
            Assert.AreEqual("b", plan.Targets.Find(t => t.Row == 3).Text);
        }

        [TestMethod]
        public void Overflow_IsTruncated()
        {
            List<string[]> clip = new List<string[]> { new[] { "a", "b", "c" }, new[] { "d", "e", "f" }, new[] { "g", "h", "i" } };
            CcPastePlan plan = CcPastePlanner.Plan(clip, new CcCellRange(8, 3, 8, 3), 10, Slots);
            Assert.AreEqual(4, plan.Targets.Count);
            Assert.AreEqual(1, plan.TruncatedRows);
            Assert.AreEqual(1, plan.TruncatedColumns);
        }
    }
}
