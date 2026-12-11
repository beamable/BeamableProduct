using Beamable.Serialization.SmallerJSON;
using Beamable.Serialization.SmallerJSON.TypeModel;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.TypeModel;

/// <summary>
/// On modern .NET a field that is used often gets a compiled delegate. These tests use each
/// field often enough for that to happen, and check that nothing changes when it does: the same
/// values, the same text, and the same exceptions as reflection gives. On the portable build
/// they pass with reflection alone.
/// </summary>
[SetCulture("")]
public class TieredAccessorTests
{
	private const int ManyTimes = 300;

	public enum Small : byte { A, B, C = 200 }
	public enum Wide : long { A, Big = 5 }

	[Serializable]
	public class Everything
	{
		public int int32 = -5;
		public long int64 = long.MinValue;
		public short int16 = -3;
		public sbyte int8 = -2;
		public uint uint32 = uint.MaxValue;
		public ulong uint64 = ulong.MaxValue;
		public ushort uint16 = 65535;
		public byte uint8 = 255;
		public float single = 1.5f;
		public double float64 = -0.25;
		public double whole = 12;
		public bool flag = true;
		public Small small = Small.C;
		public Wide wide = Wide.Big;
		public string text = "say \"hi\"";
		public string none;
		public int? maybe = 4;
		public Inner inner = new Inner();
		public Point point = new Point { x = 1, y = 2 };
		public List<int> list = new List<int> { 1, 2 };
		[SerializeField] private int hidden = 7;
		public readonly int fixedValue = 9;

		public int Hidden => hidden;
	}

	[Serializable]
	public class Inner
	{
		public string name = "inner";
		public double value = 3.5;
	}

	[Serializable]
	public struct Point
	{
		public int x;
		public int y;
	}

	[Test]
	public void Writing_gives_the_same_text_every_time()
	{
		var value = new Everything();
		var builder = new StringBuilder();
		string first = Json.Serialize(value, builder);
		Assert.That(first, Does.Contain("\"int64\":-9223372036854775808"));
		Assert.That(first, Does.Contain("\"uint64\":18446744073709551615"));
		Assert.That(first, Does.Contain("\"small\":200"));
		Assert.That(first, Does.Contain("\"wide\":5"));
		Assert.That(first, Does.Contain("\"whole\":12,"));
		Assert.That(first, Does.Contain("\"flag\":true"));
		for (int i = 0; i < ManyTimes; i++)
		{
			Assert.That(Json.Serialize(value, builder), Is.EqualTo(first));
		}
	}

	// the types the reader knows. It has never read a short, a byte or an unsigned number.
	[Serializable]
	public class Readable
	{
		public int int32;
		public long int64;
		public float single;
		public double float64;
		public bool flag;
		public Small small;
		public string text;
		public Inner inner;
		public Point point;
		public List<int> list;
		public Inner[] array;
		public Dictionary<string, double> map;
		[SerializeField] private int hidden;

		public int Hidden => hidden;
	}

	[Test]
	public void Reading_gives_the_same_object_every_time()
	{
		const string json = "{\"int32\":11,\"int64\":-9223372036854775808,\"single\":1.5,\"float64\":-0.25,\"flag\":true,\"small\":200,"
		                    + "\"text\":\"other\",\"inner\":{\"name\":\"inner\",\"value\":3.5},\"point\":{\"x\":8,\"y\":9},\"list\":[1,2],"
		                    + "\"array\":[{\"name\":\"a\",\"value\":1}],\"map\":{\"k\":2.5},\"hidden\":7}";
		for (int i = 0; i < ManyTimes; i++)
		{
			var read = Json.Deserialize<Readable>(json);
			Assert.That(read.int32, Is.EqualTo(11));
			Assert.That(read.int64, Is.EqualTo(long.MinValue));
			Assert.That(read.single, Is.EqualTo(1.5f));
			Assert.That(read.float64, Is.EqualTo(-0.25));
			Assert.That(read.flag, Is.True);
			Assert.That(read.small, Is.EqualTo(Small.C));
			Assert.That(read.text, Is.EqualTo("other"));
			Assert.That(read.inner.name, Is.EqualTo("inner"));
			Assert.That(read.point.y, Is.EqualTo(9));
			Assert.That(read.list, Is.EqualTo(new[] { 1, 2 }));
			Assert.That(read.array[0].name, Is.EqualTo("a"));
			Assert.That(read.map["k"], Is.EqualTo(2.5));
			Assert.That(read.Hidden, Is.EqualTo(7));
			Assert.That(Json.Serialize(read, new StringBuilder()), Is.EqualTo(json));
		}
	}

	[Test]
	public void A_struct_is_changed_inside_its_box()
	{
		var model = Json.TypeModels.Get(typeof(Point));
		var x = FieldNamed(model, "x");
		for (int i = 0; i < ManyTimes; i++)
		{
			object boxed = new Point { x = 1, y = 2 };
			x.SetValue(boxed, i);
			Assert.That(((Point)boxed).x, Is.EqualTo(i));
			Assert.That(x.GetValue(boxed), Is.EqualTo(i));
		}
	}

	[Test]
	public void Values_that_do_not_fit_behave_as_with_reflection()
	{
		var model = Json.TypeModels.Get(typeof(Everything));
		var int64 = FieldNamed(model, "int64");
		var text = FieldNamed(model, "text");
		var maybe = FieldNamed(model, "maybe");
		var fixedValue = FieldNamed(model, "fixedValue");
		var target = new Everything();
		for (int i = 0; i < ManyTimes; i++)
		{
			// reflection widens an int to a long, and takes a null for a number as zero.
			int64.SetValue(target, 5);
			Assert.That(target.int64, Is.EqualTo(5L));
			int64.SetValue(target, null);
			Assert.That(target.int64, Is.EqualTo(0L));
			int64.SetValue(target, 6L);
			Assert.That(target.int64, Is.EqualTo(6L));

			text.SetValue(target, "x" + i);
			Assert.That(target.text, Is.EqualTo("x" + i));
			text.SetValue(target, null);
			Assert.That(target.text, Is.Null);

			maybe.SetValue(target, null);
			Assert.That(target.maybe, Is.Null);
			maybe.SetValue(target, 3);
			Assert.That(target.maybe, Is.EqualTo(3));

			fixedValue.SetValue(target, i);
			Assert.That(target.fixedValue, Is.EqualTo(i));

			Assert.Throws<ArgumentException>(() => text.SetValue(target, 5));
			Assert.Throws<ArgumentException>(() => int64.SetValue(target, "five"));
			Assert.Throws<ArgumentException>(() => int64.SetValue(new Inner(), 5L));
			Assert.Throws<ArgumentException>(() => int64.GetValue(new Inner()));
			Assert.Throws<TargetException>(() => int64.GetValue(null));
		}
	}

	[Test]
	public void A_converter_still_gets_the_numbers_of_a_field()
	{
		var value = new Inner();
		var builder = new StringBuilder();
		for (int i = 0; i < ManyTimes; i++)
		{
			Json.Serialize(value, builder);
		}

		var converter = new DoubleAsText();
		Json.Converters.Add(converter);
		try
		{
			Assert.That(Json.Serialize(value, builder), Is.EqualTo("{\"name\":\"inner\",\"value\":\"3.5!\"}"));
		}
		finally
		{
			Json.Converters.Remove(converter);
		}

		Assert.That(Json.Serialize(value, builder), Is.EqualTo("{\"name\":\"inner\",\"value\":3.5}"));
	}

	[Test]
	public void A_field_that_is_not_a_number_is_refused_after_many_writes_as_well()
	{
		var value = new Inner { value = double.NaN };
		var builder = new StringBuilder();
		for (int i = 0; i < ManyTimes; i++)
		{
			Assert.Throws<CannotSerializeException>(() => Json.Serialize(value, builder));
		}
	}

	private sealed class DoubleAsText : IJsonTypeConverter
	{
		public bool CanConvert(Type type) => type == typeof(double);
		public object ToJson(object value) => ((double)value).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "!";
		public object FromJson(object node, Type targetType) => throw new NotSupportedException();
	}

	private static SerializedFieldModel FieldNamed(SerializedTypeModel model, string name)
	{
		foreach (var field in model.AllFields)
		{
			if (field.RawField.Name == name)
			{
				return field;
			}
		}

		throw new InvalidOperationException("no field " + name);
	}
}
