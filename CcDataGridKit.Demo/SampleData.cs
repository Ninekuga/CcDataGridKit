using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using CcDataGridKit;

namespace CcDataGridKit.Demo
{
    public enum Category
    {
        [Description("Sensor")]
        Sensor,
        [Description("Actuator")]
        Actuator,
        [Description("Controller")]
        Controller,
        [Description("Network")]
        Network,
    }

    public enum Status
    {
        [Description("Idle")]
        Idle,
        [Description("Running")]
        Running,
        [Description("Warning")]
        Warning,
        [Description("Fault")]
        Fault,
    }

    public abstract class BindableBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }
            field = value;
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null)
            {
                h(this, new PropertyChangedEventArgs(name));
            }
        }
    }

    /// <summary>A 30-field POCO row used by the demo.</summary>
    public sealed class SampleRow : BindableBase
    {
        private int _id;
        private string _name;
        private Category _category;
        private Status _status;
        private string _owner;
        private bool _enabled;
        private bool? _verified;
        private uint _address;
        private int _register;
        private ushort _mask;
        private byte _flags;
        private long _counter;
        private decimal _price;
        private int _quantity;
        private double _ratio;
        private double _temperature;
        private float _score;
        private string _note;
        private string _tag;
        private int _v01, _v02, _v03, _v04, _v05, _v06, _v07, _v08, _v09, _v10, _v11;

        public int Id { get { return _id; } set { Set(ref _id, value); } }
        public string Name { get { return _name; } set { Set(ref _name, value); } }
        public Category Category { get { return _category; } set { Set(ref _category, value); } }
        public Status Status { get { return _status; } set { Set(ref _status, value); } }
        public string Owner { get { return _owner; } set { Set(ref _owner, value); } }
        public bool Enabled { get { return _enabled; } set { Set(ref _enabled, value); } }
        public bool? Verified { get { return _verified; } set { Set(ref _verified, value); } }
        public uint Address { get { return _address; } set { Set(ref _address, value); } }
        public int Register { get { return _register; } set { Set(ref _register, value); } }
        public ushort Mask { get { return _mask; } set { Set(ref _mask, value); } }
        public byte Flags { get { return _flags; } set { Set(ref _flags, value); } }
        public long Counter { get { return _counter; } set { Set(ref _counter, value); } }
        public decimal Price { get { return _price; } set { Set(ref _price, value); } }
        public int Quantity { get { return _quantity; } set { Set(ref _quantity, value); } }
        public double Ratio { get { return _ratio; } set { Set(ref _ratio, value); } }
        public double Temperature { get { return _temperature; } set { Set(ref _temperature, value); } }
        public float Score { get { return _score; } set { Set(ref _score, value); } }
        public string Note { get { return _note; } set { Set(ref _note, value); } }
        public string Tag { get { return _tag; } set { Set(ref _tag, value); } }
        public int V01 { get { return _v01; } set { Set(ref _v01, value); } }
        public int V02 { get { return _v02; } set { Set(ref _v02, value); } }
        public int V03 { get { return _v03; } set { Set(ref _v03, value); } }
        public int V04 { get { return _v04; } set { Set(ref _v04, value); } }
        public int V05 { get { return _v05; } set { Set(ref _v05, value); } }
        public int V06 { get { return _v06; } set { Set(ref _v06, value); } }
        public int V07 { get { return _v07; } set { Set(ref _v07, value); } }
        public int V08 { get { return _v08; } set { Set(ref _v08, value); } }
        public int V09 { get { return _v09; } set { Set(ref _v09, value); } }
        public int V10 { get { return _v10; } set { Set(ref _v10, value); } }
        public int V11 { get { return _v11; } set { Set(ref _v11, value); } }
    }

    public static class SampleData
    {
        public static readonly string[] SensorOwners = { "Alice", "Bob", "Carol" };
        public static readonly string[] OtherOwners = { "Dave", "Erin", "Frank", "Grace" };
        private static readonly string[] Tags = { "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "theta" };

        /// <summary>Owner choices depend on the row category (demonstrates ItemsSourceSelector).</summary>
        public static IEnumerable<string> OwnersFor(object row)
        {
            object category = row is SampleRow ? (object)((SampleRow)row).Category : ((CcDynamicRow)row)["Category"];
            return category is Category && (Category)category == Category.Sensor ? SensorOwners : OtherOwners;
        }

        private static readonly PropertyInfo[] Properties = typeof(SampleRow).GetProperties();

        public static ObservableCollection<SampleRow> CreatePoco(int count)
        {
            List<SampleRow> list = new List<SampleRow>(count);
            Random rnd = new Random(1234);
            for (int i = 0; i < count; i++)
            {
                list.Add(CreateRow(rnd, i + 1));
            }
            return new ObservableCollection<SampleRow>(list);
        }

        public static SampleRow CreateRow(Random rnd, int id)
        {
            Category category = (Category)(id % 4);
            return new SampleRow
            {
                Id = id,
                Name = "Device " + id.ToString("D6"),
                Category = category,
                Status = (Status)rnd.Next(4),
                Owner = category == Category.Sensor ? SensorOwners[rnd.Next(SensorOwners.Length)] : OtherOwners[rnd.Next(OtherOwners.Length)],
                Enabled = rnd.Next(2) == 0,
                Verified = rnd.Next(3) == 0 ? (bool?)null : rnd.Next(2) == 0,
                Address = (uint)(0x40000000 + id * 4),
                Register = rnd.Next(-1000, 100000),
                Mask = (ushort)rnd.Next(65536),
                Flags = (byte)rnd.Next(256),
                Counter = (long)rnd.Next() * 1000,
                Price = Math.Round((decimal)(rnd.NextDouble() * 1000), 2),
                Quantity = rnd.Next(0, 500),
                Ratio = Math.Round(rnd.NextDouble(), 4),
                Temperature = Math.Round(15 + rnd.NextDouble() * 70, 1),
                Score = (float)Math.Round(rnd.NextDouble() * 100, 2),
                Note = id % 7 == 0 ? "check calibration" : string.Empty,
                Tag = Tags[id % Tags.Length],
                V01 = rnd.Next(1000), V02 = rnd.Next(1000), V03 = rnd.Next(1000), V04 = rnd.Next(1000),
                V05 = rnd.Next(1000), V06 = rnd.Next(1000), V07 = rnd.Next(1000), V08 = rnd.Next(1000),
                V09 = rnd.Next(1000), V10 = rnd.Next(1000), V11 = rnd.Next(1000),
            };
        }

        /// <summary>Same fields as <see cref="SampleRow"/>, as a dynamic schema.</summary>
        public static CcDynamicSchema CreateSchema()
        {
            List<CcDynamicField> fields = new List<CcDynamicField>();
            foreach (PropertyInfo p in Properties)
            {
                fields.Add(new CcDynamicField(p.Name, p.PropertyType));
            }
            return new CcDynamicSchema(fields);
        }

        public static ObservableCollection<CcDynamicRow> CreateDynamic(CcDynamicSchema schema, int count)
        {
            List<CcDynamicRow> list = new List<CcDynamicRow>(count);
            Random rnd = new Random(1234);
            object[] values = new object[Properties.Length];
            for (int i = 0; i < count; i++)
            {
                SampleRow source = CreateRow(rnd, i + 1);
                for (int f = 0; f < Properties.Length; f++)
                {
                    values[f] = Properties[f].GetValue(source);
                }
                list.Add(schema.NewRow(values));
            }
            return new ObservableCollection<CcDynamicRow>(list);
        }
    }
}
