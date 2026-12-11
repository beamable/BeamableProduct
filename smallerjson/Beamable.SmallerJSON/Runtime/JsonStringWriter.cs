using System;
using System.Globalization;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Writes a JSON document from start to end into a <see cref="StringBuilder"/>, without building
	/// a tree first. It puts the commas and the colons in the right places, and escapes every key
	/// and string.
	///
	/// <code>
	/// var writer = new JsonStringWriter();
	/// writer.BeginObject()
	///       .Key("id").Value("sword")
	///       .Key("tags").BeginArray().Value("a").Value("b").EndArray()
	///       .EndObject();
	/// string json = writer.ToString();   // {"id":"sword","tags":["a","b"]}
	/// </code>
	///
	/// The writer does not check that the document is complete. It throws when an object or array is
	/// closed that was not opened, and when a key is written where no key can be.
	/// </summary>
	public sealed class JsonStringWriter
	{
		private const byte KIND_ARRAY = 1;
		private const byte KIND_OBJECT = 2;

		private readonly StringBuilder _builder;

		// one entry for each open object or array: what it is, and if it has an entry already.
		private byte[] _kinds = new byte[8];
		private bool[] _hasEntries = new bool[8];
		private int _depth;
		private bool _afterKey;
		private bool _hasRootValue;

		/// <summary>
		/// The builder the document is written into.
		/// </summary>
		public StringBuilder Builder => _builder;

		/// <summary>
		/// When true, which is the default, every character outside printable ASCII is written as
		/// <c>\uXXXX</c>, as <see cref="Json.Serialize"/> does. When false, only the characters that
		/// JSON requires to be escaped are: the quote, the backslash and the control characters.
		/// </summary>
		public bool EscapeNonAscii { get; set; } = true;

		/// <summary>
		/// How many objects and arrays are open.
		/// </summary>
		public int Depth => _depth;

		/// <summary>
		/// Make a writer with a builder of its own.
		/// </summary>
		public JsonStringWriter() : this(new StringBuilder(256))
		{
		}

		/// <summary>
		/// Make a writer that appends to <paramref name="builder"/>. What the builder holds already is kept.
		/// </summary>
		public JsonStringWriter(StringBuilder builder)
		{
			_builder = builder ?? throw new ArgumentNullException(nameof(builder));
		}

		/// <summary>
		/// Empty the builder and forget every open object and array, so the writer can write another document.
		/// </summary>
		public JsonStringWriter Reset()
		{
			_builder.Length = 0;
			_depth = 0;
			_afterKey = false;
			_hasRootValue = false;
			return this;
		}

		/// <summary>
		/// Start an object. Write its entries with <see cref="Key"/> followed by a value, then call <see cref="EndObject"/>.
		/// </summary>
		public JsonStringWriter BeginObject()
		{
			BeforeValue();
			Push(KIND_OBJECT);
			_builder.Append('{');
			return this;
		}

		/// <summary>
		/// Close the object that was opened last.
		/// </summary>
		public JsonStringWriter EndObject()
		{
			Pop(KIND_OBJECT, "EndObject was called, but no object is open.");
			_builder.Append('}');
			return this;
		}

		/// <summary>
		/// Start an array. Write its elements as values, then call <see cref="EndArray"/>.
		/// </summary>
		public JsonStringWriter BeginArray()
		{
			BeforeValue();
			Push(KIND_ARRAY);
			_builder.Append('[');
			return this;
		}

		/// <summary>
		/// Close the array that was opened last.
		/// </summary>
		public JsonStringWriter EndArray()
		{
			Pop(KIND_ARRAY, "EndArray was called, but no array is open.");
			_builder.Append(']');
			return this;
		}

		/// <summary>
		/// Write the key of the next entry of the open object. The key is escaped.
		/// </summary>
		public JsonStringWriter Key(string name)
		{
			if (name == null)
			{
				throw new ArgumentNullException(nameof(name));
			}

			if (_depth == 0 || _kinds[_depth - 1] != KIND_OBJECT || _afterKey)
			{
				throw new InvalidOperationException("A key can only be written inside an object, where the next entry starts.");
			}

			if (_hasEntries[_depth - 1])
			{
				_builder.Append(',');
			}

			_hasEntries[_depth - 1] = true;
			Json.AppendString(_builder, name, EscapeNonAscii);
			_builder.Append(':');
			_afterKey = true;
			return this;
		}

		/// <summary>
		/// Write a string. A null is written as <c>null</c>.
		/// </summary>
		public JsonStringWriter Value(string value)
		{
			BeforeValue();
			Json.AppendString(_builder, value, EscapeNonAscii);
			return this;
		}

		/// <summary>
		/// Write <c>true</c> or <c>false</c>.
		/// </summary>
		public JsonStringWriter Value(bool value)
		{
			BeforeValue();
			_builder.Append(value ? "true" : "false");
			return this;
		}

		/// <summary>
		/// Write a whole number.
		/// </summary>
		public JsonStringWriter Value(int value)
		{
			BeforeValue();
			JsonNumberFormat.Append(_builder, value);
			return this;
		}

		/// <summary>
		/// Write a whole number.
		/// </summary>
		public JsonStringWriter Value(long value)
		{
			BeforeValue();
			JsonNumberFormat.Append(_builder, value);
			return this;
		}

		/// <summary>
		/// Write a whole number.
		/// </summary>
		public JsonStringWriter Value(ulong value)
		{
			BeforeValue();
			JsonNumberFormat.Append(_builder, value);
			return this;
		}

		/// <summary>
		/// Write a number. NaN and the infinities are not JSON, and throw <see cref="CannotSerializeException"/>.
		/// </summary>
		public JsonStringWriter Value(float value)
		{
			if (float.IsNaN(value) || float.IsInfinity(value))
			{
				throw new CannotSerializeException("JSON has no way to write NaN or an infinity.");
			}

			BeforeValue();
			JsonNumberFormat.Append(_builder, value);
			return this;
		}

		/// <summary>
		/// Write a number. NaN and the infinities are not JSON, and throw <see cref="CannotSerializeException"/>.
		/// </summary>
		public JsonStringWriter Value(double value)
		{
			if (double.IsNaN(value) || double.IsInfinity(value))
			{
				throw new CannotSerializeException("JSON has no way to write NaN or an infinity.");
			}

			BeforeValue();
			JsonNumberFormat.Append(_builder, value);
			return this;
		}

		/// <summary>
		/// Write <c>null</c>.
		/// </summary>
		public JsonStringWriter Null()
		{
			BeforeValue();
			_builder.Append("null");
			return this;
		}

		/// <summary>
		/// Write text that is JSON already, as it is. Nothing is checked or escaped.
		/// </summary>
		public JsonStringWriter Raw(string json)
		{
			if (json == null)
			{
				return Null();
			}

			BeforeValue();
			_builder.Append(json);
			return this;
		}

		/// <summary>
		/// Write any value that <see cref="Json.Serialize"/> can write: a dictionary, a list, a plain
		/// object, a number, and so on. The value is written by the rules of <see cref="Json.Serialize"/>,
		/// whatever <see cref="EscapeNonAscii"/> says.
		/// </summary>
		public JsonStringWriter Value(object value)
		{
			BeforeValue();
			Json.AppendValue(_builder, value);
			return this;
		}

		/// <summary>
		/// The document that was written so far.
		/// </summary>
		public override string ToString()
		{
			return _builder.ToString();
		}

		private void BeforeValue()
		{
			if (_afterKey)
			{
				_afterKey = false;
				return;
			}

			if (_depth == 0)
			{
				if (_hasRootValue)
				{
					throw new InvalidOperationException("The document has a value already. A second one can only go inside an array or an object.");
				}

				_hasRootValue = true;
				return;
			}

			if (_kinds[_depth - 1] == KIND_OBJECT)
			{
				throw new InvalidOperationException("Inside an object, a value must come after a key.");
			}

			if (_hasEntries[_depth - 1])
			{
				_builder.Append(',');
			}

			_hasEntries[_depth - 1] = true;
		}

		private void Push(byte kind)
		{
			if (_depth == _kinds.Length)
			{
				Array.Resize(ref _kinds, _depth * 2);
				Array.Resize(ref _hasEntries, _depth * 2);
			}

			_kinds[_depth] = kind;
			_hasEntries[_depth] = false;
			_depth++;
		}

		private void Pop(byte kind, string message)
		{
			if (_depth == 0 || _kinds[_depth - 1] != kind || _afterKey)
			{
				throw new InvalidOperationException(message);
			}

			_depth--;
		}
	}
}
