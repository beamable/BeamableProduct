using Beamable.Common.Pooling;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Beamable.SmallerJSON.Tests.Streams;

/// <summary>
/// One call on a stream, for one value. Every case of the stream tests is one of these.
/// </summary>
public delegate bool StreamStep<T>(JsonSerializable.IStreamSerializer s, ref T value);

/// <summary>
/// A serializable object that holds one value and makes one call on the stream it is given.
/// </summary>
public class Holder<T> : JsonSerializable.ISerializable
{
	private readonly StreamStep<T> _step;

	public T value;

	/// <summary>what the call on the stream returned the last time, or null when it was never made</summary>
	public bool? returned;

	public Holder(T value, StreamStep<T> step)
	{
		this.value = value;
		_step = step;
	}

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		returned = _step(s, ref value);
	}
}

public class Child : JsonSerializable.ISerializable
{
	public string name;
	public int count;

	public Child() { }

	public Child(string name, int count)
	{
		this.name = name;
		this.count = count;
	}

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.Serialize("name", ref name);
		s.Serialize("count", ref count);
	}
}

public class Parent : JsonSerializable.ISerializable
{
	public string title;
	public Child child;
	public List<Child> children;
	public Dictionary<string, int> scores;

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.Serialize("title", ref title);
		s.Serialize("child", ref child);
		s.SerializeList("children", ref children);
		s.SerializeDictionary("scores", ref scores);
	}
}

/// <summary>
/// An element that list merging matches by its id.
/// </summary>
public class Entry : JsonSerializable.ISerializeIdentifiable
{
	public long id;
	public string label;
	public int amount;

	public long SerializationID => id;

	public Entry() { }

	public Entry(long id, string label, int amount)
	{
		this.id = id;
		this.label = label;
		this.amount = amount;
	}

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.Serialize("id", ref id);
		s.Serialize("label", ref label);
		s.Serialize("amount", ref amount);
	}
}

public class EntryList : JsonSerializable.ISerializable
{
	public List<Entry> entries = new List<Entry>();

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.SerializeList("entries", ref entries);
	}
}

/// <summary>
/// An element for the linked lists that <c>SerializeILL</c> reads and writes.
/// </summary>
public class PooledEntry : ClassPool<PooledEntry>, JsonSerializable.ISerializeIdentifiable
{
	public long id;
	public string label;

	public long SerializationID => id;

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.Serialize("id", ref id);
		s.Serialize("label", ref label);
	}
}

public class Shape : JsonSerializable.ISerializable
{
	public string type;

	public virtual void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.Serialize("type", ref type);
	}
}

public class Circle : Shape
{
	public int radius;

	public override void Serialize(JsonSerializable.IStreamSerializer s)
	{
		base.Serialize(s);
		s.Serialize("radius", ref radius);
	}
}

public class Square : Shape
{
	public int side;

	public override void Serialize(JsonSerializable.IStreamSerializer s)
	{
		base.Serialize(s);
		s.Serialize("side", ref side);
	}
}

public class Drawing : JsonSerializable.ISerializable
{
	public Shape[] shapes;
	public Shape main;

	public void Serialize(JsonSerializable.IStreamSerializer s)
	{
		s.SerializeArray("shapes", ref shapes);
		s.Serialize("main", ref main);
	}
}

public enum Suit
{
	Clubs = 0,
	Hearts = 1,
	Spades = 2
}

[Flags]
public enum Access
{
	None = 0,
	Read = 1,
	Write = 2,
	Admin = 4
}

/// <summary>
/// Collects what the library reports through <see cref="JsonLog"/> while it is in scope.
/// </summary>
public sealed class LogCapture : IDisposable
{
	private readonly Action<string> _warning = JsonLog.WarningHandler;
	private readonly Action<string> _error = JsonLog.ErrorHandler;
	private readonly Action<Exception> _exception = JsonLog.ExceptionHandler;

	public readonly List<string> messages = new List<string>();

	public LogCapture()
	{
		JsonLog.WarningHandler = message => messages.Add("warning: " + FirstLine(message));
		JsonLog.ErrorHandler = message => messages.Add("error: " + FirstLine(message));
		JsonLog.ExceptionHandler = exception => messages.Add("exception: " + exception.GetType().Name + ": " + FirstLine(exception.Message));
	}

	// some messages end with a stack trace, which is different on every machine.
	private static string FirstLine(string message)
	{
		if (message == null)
		{
			return "<null>";
		}

		var end = message.IndexOf('\n');
		return end < 0 ? message : message.Substring(0, end);
	}

	public string Suffix()
	{
		if (messages.Count == 0)
		{
			return "";
		}

		var sb = new StringBuilder();
		foreach (var message in messages)
		{
			sb.Append("\n  LOG ").Append(message);
		}

		return sb.ToString();
	}

	public void Dispose()
	{
		JsonLog.WarningHandler = _warning;
		JsonLog.ErrorHandler = _error;
		JsonLog.ExceptionHandler = _exception;
	}
}

/// <summary>
/// Writes the values that go in and out of the streams as text, on one ASCII line.
/// It names the type of every number and collection, because the streams are loose about them:
/// what was saved as an int can come back as a long.
/// </summary>
public static class Describe
{
	public static string Value(object value)
	{
		var sb = new StringBuilder();
		Value(value, sb, 0);
		return sb.ToString();
	}

	private static void Value(object value, StringBuilder sb, int depth)
	{
		if (depth > 12)
		{
			sb.Append("<too deep>");
			return;
		}

		switch (value)
		{
			case null:
				sb.Append("null");
				return;
			case string s:
				sb.Append(Golden.Dump.Quote(s));
				return;
			case bool b:
				sb.Append(b ? "true" : "false");
				return;
			case float f:
				sb.Append("float(").Append(f.ToString("R", CultureInfo.InvariantCulture)).Append(')');
				return;
			case double d:
				sb.Append("double(").Append(d.ToString("R", CultureInfo.InvariantCulture)).Append(')');
				return;
			case Guid guid:
				sb.Append("Guid(").Append(guid.ToString("D")).Append(')');
				return;
			case DateTime date:
				// a local time is written as the moment it stands for, so that the text does not
				// depend on the time zone of the machine.
				var moment = date.Kind == DateTimeKind.Local ? date.ToUniversalTime() : date;
				sb.Append("DateTime(").Append(moment.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture))
				  .Append(date.Kind == DateTimeKind.Local ? " utc, kind=" : " kind=").Append(date.Kind).Append(')');
				return;
			case StringBuilder builder:
				sb.Append("StringBuilder(").Append(Golden.Dump.Quote(builder.ToString())).Append(')');
				return;
			case JsonString json:
				sb.Append("JsonString(").Append(Golden.Dump.Quote(json.Json)).Append(')');
				return;
			case Vector2 v:
				sb.Append("Vector2(").Append(Number(v.x)).Append(',').Append(Number(v.y)).Append(')');
				return;
			case Vector3 v:
				sb.Append("Vector3(").Append(Number(v.x)).Append(',').Append(Number(v.y)).Append(',').Append(Number(v.z)).Append(')');
				return;
			case Vector4 v:
				sb.Append("Vector4(").Append(Number(v.x)).Append(',').Append(Number(v.y)).Append(',').Append(Number(v.z)).Append(',').Append(Number(v.w)).Append(')');
				return;
			case Quaternion q:
				sb.Append("Quaternion(").Append(Number(q.x)).Append(',').Append(Number(q.y)).Append(',').Append(Number(q.z)).Append(',').Append(Number(q.w)).Append(')');
				return;
			case Color c:
				sb.Append("Color(").Append(Number(c.r)).Append(',').Append(Number(c.g)).Append(',').Append(Number(c.b)).Append(',').Append(Number(c.a)).Append(')');
				return;
			case Rect r:
				sb.Append("Rect(").Append(Number(r.xMin)).Append(',').Append(Number(r.yMin)).Append(',').Append(Number(r.width)).Append(',').Append(Number(r.height)).Append(')');
				return;
			case Gradient gradient:
				sb.Append("Gradient(alpha=");
				if (gradient.alphaKeys == null)
				{
					sb.Append("null");
				}
				else
				{
					sb.Append('[');
					for (var i = 0; i < gradient.alphaKeys.Length; i++)
					{
						if (i > 0) sb.Append(' ');
						sb.Append(Number(gradient.alphaKeys[i].time)).Append('@').Append(Number(gradient.alphaKeys[i].alpha));
					}

					sb.Append(']');
				}

				sb.Append(",color=");
				if (gradient.colorKeys == null)
				{
					sb.Append("null");
				}
				else
				{
					sb.Append('[');
					for (var i = 0; i < gradient.colorKeys.Length; i++)
					{
						if (i > 0) sb.Append(' ');
						sb.Append(Number(gradient.colorKeys[i].time)).Append('@');
						Value(gradient.colorKeys[i].color, sb, depth + 1);
					}

					sb.Append(']');
				}

				sb.Append(')');
				return;
		}

		var type = value.GetType();
		if (type.IsEnum)
		{
			sb.Append(type.Name).Append('.').Append(value);
			return;
		}

		if (type.IsPrimitive)
		{
			sb.Append(Golden.Dump.Name(type)).Append('(').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(')');
			return;
		}

		if (value is IDictionary dictionary)
		{
			sb.Append(Golden.Dump.Name(type)).Append('{');
			var first = true;
			var entries = dictionary.GetEnumerator();
			while (entries.MoveNext())
			{
				if (!first) sb.Append(',');
				first = false;
				Value(entries.Key, sb, depth + 1);
				sb.Append(':');
				Value(entries.Value, sb, depth + 1);
			}

			sb.Append('}');
			return;
		}

		if (value is IEnumerable enumerable)
		{
			sb.Append(Golden.Dump.Name(type)).Append('[');
			var first = true;
			foreach (var element in enumerable)
			{
				if (!first) sb.Append(',');
				first = false;
				Value(element, sb, depth + 1);
			}

			sb.Append(']');
			return;
		}

		switch (value)
		{
			case Child child:
				sb.Append("Child(").Append(Golden.Dump.Quote(child.name)).Append(',').Append(child.count).Append(')');
				return;
			case Entry entry:
				sb.Append("Entry(").Append(entry.id).Append(',').Append(Golden.Dump.Quote(entry.label)).Append(',').Append(entry.amount).Append(')');
				return;
			case PooledEntry pooled:
				sb.Append("PooledEntry(").Append(pooled.id).Append(',').Append(Golden.Dump.Quote(pooled.label)).Append(')');
				return;
			case Circle circle:
				sb.Append("Circle(").Append(Golden.Dump.Quote(circle.type)).Append(',').Append(circle.radius).Append(')');
				return;
			case Square square:
				sb.Append("Square(").Append(Golden.Dump.Quote(square.type)).Append(',').Append(square.side).Append(')');
				return;
			case Shape shape:
				sb.Append("Shape(").Append(Golden.Dump.Quote(shape.type)).Append(')');
				return;
			case Parent parent:
				sb.Append("Parent(").Append(Golden.Dump.Quote(parent.title)).Append(',');
				Value(parent.child, sb, depth + 1);
				sb.Append(',');
				Value(parent.children, sb, depth + 1);
				sb.Append(',');
				Value(parent.scores, sb, depth + 1);
				sb.Append(')');
				return;
		}

		sb.Append('<').Append(Golden.Dump.Name(type)).Append('>');
	}

	private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

	/// <summary>
	/// Keep printable ASCII as it is, and write every other character as &lt;U+XXXX&gt;, so that the
	/// golden files are plain text and a raw control character in the output is visible.
	/// </summary>
	public static string Ascii(string value)
	{
		if (value == null)
		{
			return "<null string>";
		}

		var sb = new StringBuilder(value.Length);
		foreach (var c in value)
		{
			if (c >= 32 && c <= 126)
			{
				sb.Append(c);
			}
			else
			{
				sb.Append("<U+").Append(((int)c).ToString("X4")).Append('>');
			}
		}

		return sb.ToString();
	}
}
