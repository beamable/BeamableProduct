/*
 * Simplified fork of MiniJSON optimized to minimize heap allocations
 *
 * Zach Kamsler
 *
 * Permission is hereby granted, free of charge, to any person obtaining
 * a copy of this software and associated documentation files (the
 * "Software"), to deal in the Software without restriction, including
 * without limitation the rights to use, copy, modify, merge, publish,
 * distribute, sublicense, and/or sell copies of the Software, and to
 * permit persons to whom the Software is furnished to do so, subject to
 * the following conditions:
 *
 * The above copyright notice and this permission notice shall be
 * included in all copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
 * EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
 * MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.
 * IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY
 * CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT,
 * TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE
 * SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
 */

using Beamable.Serialization.SmallerJSON.TypeModel;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// An exception that is thrown an object cannot be serialized for some reason.
	/// </summary>
	public class CannotSerializeException : Exception
	{
		public CannotSerializeException(string message) : base(message)
		{

		}
	}

	public static partial class Json
	{
		/// <summary>
		/// The models of the types that have been written or read as plain objects: which fields
		/// each type has, in which order, and how to reach them. A model is built the first time
		/// its type is seen, with the rules of <see cref="UnityFieldConvention"/>.
		///
		/// Call <see cref="TypeModelCache.Prewarm(Type)"/> to pay for that reflection up front, or
		/// <see cref="TypeModelCache.Register"/> to give a type a model of your own.
		/// </summary>
		public static TypeModelCache TypeModels { get; } = new TypeModelCache(UnityFieldConvention.Instance);

		/// <summary>
		/// The converters and instance factories that <see cref="Serialize"/>, <see cref="Deserialize{T}"/>,
		/// <see cref="ConvertToType(object, Type)"/> and <see cref="Populate(string, object)"/> use.
		/// A converter reads and writes a type in a way of its own; an instance factory makes the
		/// objects for a type that has no constructor without parameters.
		/// </summary>
		public static JsonConverterRegistry Converters { get; } = new JsonConverterRegistry();

		/// <summary>
		/// Parses the string json into a value.
		///
		/// The array is used to work in: a string with escapes is decoded where it stands, so
		/// the bytes of the array are not the same document afterwards. Give a copy when the
		/// array is needed again.
		/// </summary>
		/// <param name="json">a utf8 byte array containing json, with or without a byte order mark</param>
		/// <returns>A List&lt;object&gt;, an <see cref="ArrayDict"/>, a double, a long, a string, null, true, or false</returns>
		public static object Deserialize(byte[] json)
		{
			if (json == null)
			{
				return null;
			}

			var obj = Parser.Parse(json);
			return obj;
		}

		public static object Deserialize(string json)
		{
			if (json == null)
			{
				return null;
			}

			using (var parser = new StringBasedParser(json))
			{
				var obj = parser.ParseValue();
				return obj;
			}
		}
		
		/// <summary>
		/// Deserialize JSON into a concrete type. Unlike Unity JsonUtility, this supports
		/// custom semantic wrapper types (ex: types implementing IBeamSemanticType&lt;T&gt;)
		/// even when JSON contains only the primitive token (string/number).
		/// </summary>
		public static T Deserialize<T>(string json)
		{
			return (T)Deserialize(json, typeof(T));
		}

		/// <summary>
		/// Deserialize JSON into a concrete type (runtime type overload).
		/// </summary>
		public static object Deserialize(string json, Type targetType)
		{
			if (json == null) return null;
			if (targetType == null) throw new ArgumentNullException(nameof(targetType));

			// the type is filled from a tape: the tree of dictionaries and lists is not made.
			// ConvertToType(Deserialize(json), targetType) gives the same result by way of the tree.
			using (var tape = JsonTape.Parse(json))
			{
				return ObjectMapper.ConvertFromTape(tape, JsonTape.Root, targetType);
			}
		}

		/// <summary>
		/// Turn a JSON tree, such as the one <see cref="Deserialize(string)"/> returns, into an
		/// instance of a type. This is the second half of <see cref="Deserialize{T}"/>; use it when
		/// the JSON is parsed already, in place of writing the tree to text and reading it again.
		/// </summary>
		/// <param name="tree">an <see cref="ArrayDict"/>, a list, a string, a number, a bool or null</param>
		/// <typeparam name="T">the type to make</typeparam>
		public static T ConvertToType<T>(object tree)
		{
			return (T)ObjectMapper.ConvertToType(tree, typeof(T));
		}

		/// <summary>
		/// Turn a JSON tree, such as the one <see cref="Deserialize(string)"/> returns, into an
		/// instance of a type. See <see cref="ConvertToType{T}"/>.
		/// </summary>
		/// <param name="tree">an <see cref="ArrayDict"/>, a list, a string, a number, a bool or null</param>
		/// <param name="targetType">the type to make</param>
		public static object ConvertToType(object tree, Type targetType)
		{
			return ObjectMapper.ConvertToType(tree, targetType);
		}

		/// <summary>
		/// Read a JSON object into an instance that exists already. A field that the JSON has is
		/// set; a field that the JSON does not have keeps its value.
		///
		/// A field that holds an object or a struct is filled in the same way, at every depth,
		/// so what the JSON does not mention survives there too. What counts is the object the
		/// field holds, not the type the field is declared with. A field that holds null gets
		/// a new instance. Lists, arrays and dictionaries are replaced as a whole.
		///
		/// A null in the JSON sets the field to the value <see cref="Deserialize{T}"/> gives for
		/// a null: an empty string, an empty list, a new instance of a class, zero for a number.
		/// It does not set the field to null.
		/// </summary>
		/// <param name="json">a JSON document that is an object</param>
		/// <param name="target">
		/// the instance to fill: an instance of a class that is read field by field. Not a
		/// struct, a list, a dictionary, a string, or a type that a converter reads.
		/// </param>
		/// <exception cref="ArgumentException">when the JSON is not an object, or the target cannot be filled</exception>
		public static void Populate(string json, object target)
		{
			if (json == null)
			{
				throw new ArgumentNullException(nameof(json));
			}

			object root;
			using (var parser = new StringBasedParser(json))
			{
				root = parser.ParseValue();
			}

			if (!(root is IDictionary<string, object> node))
			{
				throw new ArgumentException("Only a JSON object can be read into an existing instance.", nameof(json));
			}

			Populate(node, target);
		}

		/// <summary>
		/// Read a JSON object that is parsed already into an instance that exists already.
		/// See <see cref="Populate(string, object)"/>.
		/// </summary>
		/// <param name="tree">the JSON object: what the parser returns, or any other dictionary of such values</param>
		/// <param name="target">the instance to fill. See <see cref="Populate(string, object)"/>.</param>
		public static void Populate(IDictionary<string, object> tree, object target)
		{
			if (tree == null)
			{
				throw new ArgumentNullException(nameof(tree));
			}

			if (target == null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (target.GetType().IsValueType)
			{
				throw new ArgumentException("A struct cannot be filled in place, because the caller would keep its own copy. Use ConvertToType.", nameof(target));
			}

			if (!ObjectMapper.IsPlainClass(target.GetType()))
			{
				throw new ArgumentException(
					$"An instance of [{target.GetType().FullName}] cannot be filled in place: only a class that is read field by field can. Use ConvertToType.",
					nameof(target));
			}

			ObjectMapper.Populate(tree, target, 0);
		}

		/// <summary>
		/// Escape a text so that it can stand between two quotes in a JSON document.
		/// The quotes are not added.
		///
		/// <code>
		/// string json = "{\"name\":\"" + Json.EscapeString(name) + "\"}";
		/// </code>
		/// </summary>
		/// <param name="value">the text. A null gives an empty string.</param>
		/// <param name="escapeNonAscii">
		/// When true, which is the default, every character outside printable ASCII is written as
		/// <c>\uXXXX</c>, as <see cref="Serialize"/> does. When false, only the quote, the backslash and
		/// the control characters are escaped, which is all that JSON requires.
		/// </param>
		public static string EscapeString(string value, bool escapeNonAscii = true)
		{
			if (string.IsNullOrEmpty(value))
			{
				return "";
			}

			int firstEscaped = escapeNonAscii
				? JsonScan.IndexOfEscapedInString(value, 0)
				: JsonScan.IndexOfQuoteBackslashOrControl(value, 0);
			if (firstEscaped >= value.Length)
			{
				// nothing to escape: the text is its own escaped form.
				return value;
			}

			var builder = new StringBuilder(value.Length + 8);
			AppendEscaped(builder, value, escapeNonAscii);
			return builder.ToString();
		}

		/// <summary>
		/// Append a text to a builder as a JSON string: in quotes, and escaped. A null is appended as <c>null</c>.
		/// </summary>
		/// <param name="builder">the builder to append to</param>
		/// <param name="value">the text</param>
		/// <param name="escapeNonAscii">see <see cref="EscapeString"/></param>
		public static void AppendString(StringBuilder builder, string value, bool escapeNonAscii = true)
		{
			if (builder == null)
			{
				throw new ArgumentNullException(nameof(builder));
			}

			if (value == null)
			{
				builder.Append("null");
				return;
			}

			builder.Append('"');
			AppendEscaped(builder, value, escapeNonAscii);
			builder.Append('"');
		}

		/// <summary>
		/// Append a whole number to a builder, the way JSON writes it. Nothing is allocated, and the
		/// culture of the thread has no part in it.
		/// </summary>
		public static void AppendNumber(StringBuilder builder, long value)
		{
			if (builder == null)
			{
				throw new ArgumentNullException(nameof(builder));
			}

			JsonNumberFormat.Append(builder, value);
		}

		/// <inheritdoc cref="AppendNumber(StringBuilder, long)"/>
		public static void AppendNumber(StringBuilder builder, ulong value)
		{
			if (builder == null)
			{
				throw new ArgumentNullException(nameof(builder));
			}

			JsonNumberFormat.Append(builder, value);
		}

		/// <summary>
		/// Append a number to a builder, in the round-trip format ("R") of the invariant culture.
		/// NaN and the infinities are appended as that format writes them, which is not JSON; the
		/// caller decides what to do about those.
		/// </summary>
		public static void AppendNumber(StringBuilder builder, double value)
		{
			if (builder == null)
			{
				throw new ArgumentNullException(nameof(builder));
			}

			JsonNumberFormat.Append(builder, value);
		}

		/// <inheritdoc cref="AppendNumber(StringBuilder, double)"/>
		public static void AppendNumber(StringBuilder builder, float value)
		{
			if (builder == null)
			{
				throw new ArgumentNullException(nameof(builder));
			}

			JsonNumberFormat.Append(builder, value);
		}

		/// <summary>
		/// Append <paramref name="value"/> as JSON to a builder, keeping what the builder holds.
		/// <see cref="Serialize"/> empties the builder first; this does not.
		/// </summary>
		internal static void AppendValue(StringBuilder builder, object value)
		{
			Serializer.AppendValue(value, builder);
		}

		/// <summary>
		/// The one place where the characters of a string are escaped. Runs of characters that need
		/// no escape are appended in one go.
		/// </summary>
		private static void AppendEscaped(StringBuilder builder, string str, bool escapeNonAscii)
		{
			int length = str.Length;
			int pos = 0;
			while (pos < length)
			{
				int next = escapeNonAscii
					? JsonScan.IndexOfEscapedInString(str, pos)
					: JsonScan.IndexOfQuoteBackslashOrControl(str, pos);
				if (next > pos)
				{
					builder.Append(str, pos, next - pos);
				}

				if (next >= length)
				{
					break;
				}

				char c = str[next];
				pos = next + 1;
				switch (c)
				{
					case '"':
						builder.Append("\\\"");
						break;
					case '\\':
						builder.Append("\\\\");
						break;
					case '\b':
						builder.Append("\\b");
						break;
					case '\f':
						builder.Append("\\f");
						break;
					case '\n':
						builder.Append("\\n");
						break;
					case '\r':
						builder.Append("\\r");
						break;
					case '\t':
						builder.Append("\\t");
						break;
					default:
						JsonNumberFormat.AppendUnicodeEscape(builder, c);
						break;
				}
			}
		}
		

		public static bool IsValidJson(string strInput)
		{
			if (string.IsNullOrWhiteSpace(strInput))
			{
				return false;
			}

			strInput = strInput.Trim();
			if ((strInput.StartsWith("{") && strInput.EndsWith("}")) ||
				(strInput.StartsWith("[") && strInput.EndsWith("]")))
			{
				try
				{
					var obj = Json.Deserialize(strInput);
					return true;
				}
				catch (Exception)
				{
					return false;
				}
			}
			else
			{
				return false;
			}
		}

		/// <summary>
		/// Put a compact JSON document on several lines, one entry or element on each, indented.
		///
		/// The text is not parsed. Numbers, strings and anything else between the brackets and
		/// commas are kept as they are written, and so is white space that is there already; the
		/// method is meant for documents without white space, such as <see cref="Serialize"/> writes.
		/// </summary>
		/// <param name="json">the document</param>
		/// <param name="indent">the character to indent with</param>
		/// <param name="times">how many of them make one level</param>
		public static string FormatJson(string json, char indent = ' ', int times = 2)
		{
			var indentation = 0;
			var inString = false;
			var escaped = false;
			var newLine = Environment.NewLine;
			var result = new StringBuilder(json.Length * 2);
			foreach (var ch in json)
			{
				if (inString)
				{
					// inside a string nothing has a meaning, apart from the quote that ends it.
					// A backslash takes the meaning away from the character after it.
					result.Append(ch);
					if (escaped)
					{
						escaped = false;
					}
					else if (ch == '\\')
					{
						escaped = true;
					}
					else if (ch == '"')
					{
						inString = false;
					}

					continue;
				}

				switch (ch)
				{
					case '"':
						inString = true;
						result.Append(ch);
						break;
					case ',':
						result.Append(ch).Append(newLine);
						AppendIndent(result, indent, times * indentation);
						break;
					case '{':
					case '[':
						++indentation;
						result.Append(ch).Append(newLine);
						AppendIndent(result, indent, times * indentation);
						break;
					case '}':
					case ']':
						--indentation;
						if (indentation < 0)
						{
							throw new ArgumentOutOfRangeException(nameof(json), "The document closes an object or array that it did not open.");
						}

						result.Append(newLine);
						AppendIndent(result, indent, times * indentation);
						result.Append(ch);
						break;
					default:
						result.Append(ch);
						break;
				}
			}

			return result.ToString();
		}

		private static void AppendIndent(StringBuilder builder, char indent, int count)
		{
			if (count > 0)
			{
				builder.Append(indent, count);
			}
		}

		sealed class Parser : IDisposable
		{
			enum TOKEN
			{
				NONE,
				CURLY_OPEN,
				CURLY_CLOSE,
				SQUARED_OPEN,
				SQUARED_CLOSE,
				COLON,
				COMMA,
				STRING,
				NUMBER,
				TRUE,
				FALSE,
				NULL
			};

			byte[] _bytes;
			int _pos;

			// how many arrays and objects are open. See JsonDepth.
			int _depth;

			// the stack the open containers collect their content on, and the table of keys.
			// See JsonParseScratch.
			JsonParseScratch _scratch;

			Parser(byte[] jsonBytes)
			{
				_bytes = jsonBytes;
				_scratch = JsonParseScratch.Rent();

				// a byte order mark is not part of the document.
				if (jsonBytes.Length >= 3 && jsonBytes[0] == 0xEF && jsonBytes[1] == 0xBB && jsonBytes[2] == 0xBF)
				{
					_pos = 3;
				}
			}

			public static object Parse(byte[] jsonBytes)
			{
				using (var instance = new Parser(jsonBytes))
				{
					return instance.ParseValue();
				}
			}

			public void Dispose()
			{
				_bytes = null;
				_pos = 0;
				JsonParseScratch.Return(_scratch);
				_scratch = null;
			}

			IDictionary<string, object> ParseObject()
			{
				// the members are collected on the stack, and the object is made when it closes.
				int stackStart = _scratch.Count;

				// ditch opening brace
				_pos++;

				// {
				while (true)
				{
					switch (NextToken())
					{
						case TOKEN.NONE:
							_scratch.Drop(stackStart);
							return null;
						case TOKEN.COMMA:
							continue;
						case TOKEN.CURLY_CLOSE:
							return _scratch.PopObject(stackStart);
						default:
							// name
							string name = ParseString(true);
							if (name == null)
							{
								_scratch.Drop(stackStart);
								return null;
							}

							// :
							if (NextToken() != TOKEN.COLON)
							{
								_scratch.Drop(stackStart);
								return null;
							}

							// ditch the colon
							_pos++;

							// value
							_scratch.Push(name, ParseValue());
							break;
					}
				}
			}

			List<object> ParseArray()
			{
				// the elements are collected on the stack, and the list is made when the array closes.
				int stackStart = _scratch.Count;

				// ditch opening bracket
				_pos++;

				// [
				while (true)
				{
					TOKEN nextToken = NextToken();

					switch (nextToken)
					{
						case TOKEN.NONE:
						// a colon is not consumed by NextToken, so as a value it would be read forever.
						case TOKEN.COLON:
							_scratch.Drop(stackStart);
							return null;
						case TOKEN.COMMA:
							continue;
						case TOKEN.SQUARED_CLOSE:
							return _scratch.PopArray(stackStart);
						default:
							_scratch.Push(ParseByToken(nextToken));
							break;
					}
				}
			}

			object ParseValue()
			{
				TOKEN nextToken = NextToken();
				return ParseByToken(nextToken);
			}

			object ParseByToken(TOKEN token)
			{
				switch (token)
				{
					case TOKEN.STRING:
						return ParseString(false);
					case TOKEN.NUMBER:
						return ParseNumber();
					case TOKEN.CURLY_OPEN:
					{
						if (++_depth > JsonDepth.Max)
						{
							JsonDepth.ThrowTooDeepToRead();
						}

						var parsedObject = ParseObject();
						--_depth;
						return parsedObject;
					}
					case TOKEN.SQUARED_OPEN:
					{
						if (++_depth > JsonDepth.Max)
						{
							JsonDepth.ThrowTooDeepToRead();
						}

						var parsedArray = ParseArray();
						--_depth;
						return parsedArray;
					}
					case TOKEN.TRUE:
						return JsonNumber.True;
					case TOKEN.FALSE:
						return JsonNumber.False;
					case TOKEN.NULL:
						return null;
					default:
						return null;
				}
			}

			string ParseString(bool useCache)
			{
				// ditch opening quote
				_pos++;

				int stringStartPos = _pos;
				int currentInPos = _pos;

				bool ascii = true;
				bool parsing = true;
				while (parsing)
				{
					if (_pos >= _bytes.Length)
					{
						parsing = false;
						break;
					}

					// a run of plain bytes, up to the next quote or backslash. The string is
					// unescaped in place, so once an escape has made the text shorter, the run is
					// moved down to where the text has got to.
					int runEnd = JsonScan.IndexOfQuoteOrBackslash(_bytes, _pos, _bytes.Length, ref ascii);
					if (runEnd > _pos)
					{
						int runLength = runEnd - _pos;
						if (currentInPos != _pos)
						{
							Buffer.BlockCopy(_bytes, _pos, _bytes, currentInPos, runLength);
						}

						currentInPos += runLength;
						_pos = runEnd;
						if (_pos >= _bytes.Length)
						{
							parsing = false;
							break;
						}
					}

					// a quote or a backslash
					byte c = _bytes[_pos++];
					switch (c)
					{
						case (byte)'"':
							parsing = false;
							break;
						case (byte)'\\':
							if (_pos >= _bytes.Length)
							{
								parsing = false;
								break;
							}

							byte escaped = _bytes[_pos++];
							switch (escaped)
							{
								case (byte)'"':
								case (byte)'\\':
								case (byte)'/':
									_bytes[currentInPos++] = escaped;
									break;
								case (byte)'b':
									_bytes[currentInPos++] = (byte)'\b';
									break;
								case (byte)'f':
									_bytes[currentInPos++] = (byte)'\f';
									break;
								case (byte)'n':
									_bytes[currentInPos++] = (byte)'\n';
									break;
								case (byte)'r':
									_bytes[currentInPos++] = (byte)'\r';
									break;
								case (byte)'t':
									_bytes[currentInPos++] = (byte)'\t';
									break;
								case (byte)'u':
									ascii = false;
									if (_pos + 3 >= _bytes.Length)
									{
										parsing = false;
										break;
									}

									uint accum = 0;
									for (int i = 0; i < 4; i++)
									{
										var hexByte = _bytes[_pos++];
										uint hexDigit = (uint)ParseHexByte(hexByte);
										if (i > 0)
										{
											accum *= 16;
										}

										accum += hexDigit;
									}

									// a character outside the first 65536 is written as two escapes,
									// the two halves of a surrogate pair. They are one character,
									// and UTF-8 has no way to write a half.
									if (accum >= 0xD800 && accum <= 0xDBFF
									    && _pos + 5 < _bytes.Length
									    && _bytes[_pos] == (byte)'\\'
									    && _bytes[_pos + 1] == (byte)'u')
									{
										uint low = 0;
										for (int i = 2; i < 6; i++)
										{
											low = low * 16 + (uint)ParseHexByte(_bytes[_pos + i]);
										}

										if (low >= 0xDC00 && low <= 0xDFFF)
										{
											accum = 0x10000 + ((accum - 0xD800) << 10) + (low - 0xDC00);
											_pos += 6;
										}
									}

									currentInPos = WriteUtf8(accum, currentInPos);
									break;
							}

							break;
					}
				}

				if (currentInPos == stringStartPos)
				{
					return string.Empty;
				}

				int length = currentInPos - stringStartPos;
				if (!ascii)
				{
					return Encoding.UTF8.GetString(_bytes, stringStartPos, length);
				}

				return useCache
					? _scratch.GetAsciiKey(_bytes, stringStartPos, length)
					: Encoding.ASCII.GetString(_bytes, stringStartPos, length);
			}

			// writes a utf8 code point returns the index after the end
			int WriteUtf8(uint codePoint, int startIndex)
			{
				int outPos = startIndex;
				if (codePoint < 0x80)
				{
					_bytes[outPos++] = (byte)codePoint;
				}
				else if (codePoint <= 0x7FF)
				{
					_bytes[outPos++] = (byte)((codePoint >> 6) + 0xC0);
					_bytes[outPos++] = (byte)((codePoint & 0x3F) + 0x80);
				}
				else if (codePoint <= 0xFFFF)
				{
					_bytes[outPos++] = (byte)((codePoint >> 12) + 0xE0);
					_bytes[outPos++] = (byte)(((codePoint >> 6) & 0x3F) + 0x80);
					_bytes[outPos++] = (byte)((codePoint & 0x3F) + 0x80);
				}
				else if (codePoint <= 0x10FFFF)
				{
					_bytes[outPos++] = (byte)((codePoint >> 18) + 0xF0);
					_bytes[outPos++] = (byte)(((codePoint >> 12) & 0x3F) + 0x80);
					_bytes[outPos++] = (byte)(((codePoint >> 6) & 0x3F) + 0x80);
					_bytes[outPos++] = (byte)((codePoint & 0x3F) + 0x80);
				}

				return outPos;
			}

			static int ParseHexByte(byte hexByte)
			{
				if (hexByte >= (byte)'0' && hexByte <= (byte)'9')
				{
					return hexByte - (byte)'0';
				}

				if (hexByte >= (byte)'a' && hexByte <= (byte)'f')
				{
					return 10 + hexByte - (byte)'a';
				}

				if (hexByte >= (byte)'A' && hexByte <= (byte)'F')
				{
					return 10 + hexByte - (byte)'A';
				}

				return 0;
			}

			object ParseNumber()
			{
				bool negative = false;
				bool floatingPoint = false;
				if (PeekByte() == (byte)'-')
				{
					negative = true;
					++_pos;
				}

				int numberStart = _pos;
				_pos = JsonScan.ScanNumber(_bytes, _pos, _bytes.Length, ref floatingPoint);

				// most numbers are read straight from the input. The rest, and everything that is
				// not quite a number, is read from its text as before.
				if (JsonNumber.TryRead(_bytes, numberStart, _pos, negative, out var simple))
				{
					return simple;
				}

				return JsonNumber.ReadSlow(_bytes, numberStart, _pos, negative, floatingPoint);
			}

			void EatWhitespace()
			{
				_pos = JsonScan.SkipWhiteSpace(_bytes, _pos, _bytes.Length);
			}

			byte PeekByte()
			{
				return _bytes[_pos];
			}

			bool ReadFalse()
			{
				if (_bytes.Length - _pos < 5)
				{
					return false;
				}

				if ((_bytes[_pos + 0] == (byte)'f') &&
					(_bytes[_pos + 1] == (byte)'a') &&
					(_bytes[_pos + 2] == (byte)'l') &&
					(_bytes[_pos + 3] == (byte)'s') &&
					(_bytes[_pos + 4] == (byte)'e'))
				{
					_pos += 5;
					return true;
				}

				return false;
			}

			bool ReadTrue()
			{
				if (_bytes.Length - _pos < 4)
				{
					return false;
				}

				if ((_bytes[_pos + 0] == (byte)'t') &&
					(_bytes[_pos + 1] == (byte)'r') &&
					(_bytes[_pos + 2] == (byte)'u') &&
					(_bytes[_pos + 3] == (byte)'e'))
				{
					_pos += 4;
					return true;
				}

				return false;
			}

			bool ReadNull()
			{
				if (_bytes.Length - _pos < 4)
				{
					return false;
				}

				if ((_bytes[_pos + 0] == (byte)'n') &&
					(_bytes[_pos + 1] == (byte)'u') &&
					(_bytes[_pos + 2] == (byte)'l') &&
					(_bytes[_pos + 3] == (byte)'l'))
				{
					_pos += 4;
					return true;
				}

				return false;
			}

			TOKEN NextToken()
			{
				EatWhitespace();

				if (_pos >= _bytes.Length)
				{
					return TOKEN.NONE;
				}

				switch (PeekByte())
				{
					case (byte)'{':
						return TOKEN.CURLY_OPEN;
					case (byte)'}':
						_pos++;
						return TOKEN.CURLY_CLOSE;
					case (byte)'[':
						return TOKEN.SQUARED_OPEN;
					case (byte)']':
						_pos++;
						return TOKEN.SQUARED_CLOSE;
					case (byte)',':
						_pos++;
						return TOKEN.COMMA;
					case (byte)'"':
						return TOKEN.STRING;
					case (byte)':':
						return TOKEN.COLON;
					case (byte)'0':
					case (byte)'1':
					case (byte)'2':
					case (byte)'3':
					case (byte)'4':
					case (byte)'5':
					case (byte)'6':
					case (byte)'7':
					case (byte)'8':
					case (byte)'9':
					case (byte)'-':
						return TOKEN.NUMBER;
				}

				if (ReadFalse())
					return TOKEN.FALSE;
				if (ReadTrue())
					return TOKEN.TRUE;
				if (ReadNull())
					return TOKEN.NULL;

				return TOKEN.NONE;
			}
		}

		/// <summary>
		/// Converts a value into a JSON string: a dictionary, a list, a string, a number, a bool,
		/// null, or an object, which is written field by field.
		/// </summary>
		/// <param name="obj">the value to write</param>
		/// <param name="builder">the builder the text is made in. What it holds is removed first.</param>
		/// <returns>the JSON</returns>
		/// <exception cref="CannotSerializeException">
		/// for a NaN or an infinite number, and for a value that is nested deeper than 256
		/// levels, which a value that contains itself is
		/// </exception>
		public static string Serialize(object obj, StringBuilder builder)
		{
			return Serializer.Serialize(obj, builder);
		}

		sealed class Serializer
		{
			public static string Serialize(object obj, StringBuilder builder)
			{
				if (builder == null)
					builder = new StringBuilder(512);
				else
					builder.Length = 0;
				SerializeValue(obj, builder, 0);
				return builder.ToString();
			}

			public static void AppendValue(object value, StringBuilder builder)
			{
				SerializeValue(value, builder, 0);
			}

			private static void SerializeValue(object value, StringBuilder builder, int depth, bool skipConverters = false)
			{
				IList asList;
				IDictionary asDict;
				string asStr;
				IEnumerable asEnumerable;

				if (value == null)
				{
					builder.Append("null");
				}
				else if (!skipConverters && Converters.ConverterCount > 0 && Converters.TryGetConverter(value.GetType(), out var converter))
				{
					// the converter gives a value of the tree, which is written in place of the instance.
					// When it gives back a value of the type it was asked about, that value is written
					// the usual way; asking the converter again would never end.
					// a converter that gives a value for which another converter gives a value of the first
					// type would go on forever. Each step counts as a level, so that it ends.
					if (depth >= JsonDepth.Max)
					{
						JsonDepth.ThrowTooDeepToWrite();
					}

					var node = converter.ToJson(value);
					SerializeValue(node, builder, depth + 1, node != null && node.GetType() == value.GetType());
				}
				else if ((asStr = value as string) != null)
				{
					SerializeString(asStr, builder);
				}
				else if (value is bool)
				{
					builder.Append((bool)value ? "true" : "false");
				}
				else if (TrySerializeNumber(value, builder))
				{
					// written.
				}
				else if ((asList = value as IList) != null)
				{
					if (value is ISerializationCallbackReceiver receiver)
					{
						receiver.OnBeforeSerialize();
					}

					SerializeArray(asList, builder, depth);
				}

				else if ((asDict = value as IDictionary) != null)
				{
					if (value is ISerializationCallbackReceiver receiver)
					{
						receiver.OnBeforeSerialize();
					}

					SerializeObject(asDict, builder, depth);
				}
				else if (value is char)
				{
					char c = (char)value;
					if (JsonScan.IsPlainInString(c))
					{
						builder.Append('\"').Append(c).Append('\"');
					}
					else
					{
						SerializeString(new string(c, 1), builder);
					}
				}
				else if ((asEnumerable = value as IEnumerable) != null)
				{
					if (value is ISerializationCallbackReceiver receiver)
					{
						receiver.OnBeforeSerialize();
					}

					SerializeEnumerable(asEnumerable, builder, depth);
				}
				else
				{
					if (value is ISerializationCallbackReceiver receiver)
					{
						receiver.OnBeforeSerialize();
					}

					SerializeOther(value, builder, depth);
				}
			}

			/// <summary>
			/// Write a boxed number of one of the built-in types. An enum is not one of them, although
			/// it has the type code of its underlying type; it is written further down.
			/// </summary>
			/// <returns>false when <paramref name="value"/> is something else, and nothing was written</returns>
			private static bool TrySerializeNumber(object value, StringBuilder builder)
			{
				switch (Type.GetTypeCode(value.GetType()))
				{
					case TypeCode.Int32:
						if (value is int int32)
						{
							JsonNumberFormat.Append(builder, (long)int32);
							return true;
						}

						return false;
					case TypeCode.Int64:
						if (value is long int64)
						{
							JsonNumberFormat.Append(builder, int64);
							return true;
						}

						return false;
					case TypeCode.Double:
						if (value is double float64)
						{
#if !BEAMABLE_JSON_ALLOW_NAN
							if (double.IsNaN(float64) || double.IsInfinity(float64))
							{
								throw new CannotSerializeException("Beamable cannot serialize values that are NaN.");
							}
#endif
							JsonNumberFormat.Append(builder, float64);
							return true;
						}

						return false;
					case TypeCode.Single:
						if (value is float float32)
						{
							JsonNumberFormat.Append(builder, float32);
							return true;
						}

						return false;
					case TypeCode.UInt64:
						if (value is ulong uint64)
						{
							JsonNumberFormat.Append(builder, uint64);
							return true;
						}

						return false;
					case TypeCode.UInt32:
						if (value is uint uint32)
						{
							JsonNumberFormat.Append(builder, (ulong)uint32);
							return true;
						}

						return false;
					case TypeCode.Int16:
						if (value is short int16)
						{
							JsonNumberFormat.Append(builder, (long)int16);
							return true;
						}

						return false;
					case TypeCode.UInt16:
						if (value is ushort uint16)
						{
							JsonNumberFormat.Append(builder, (ulong)uint16);
							return true;
						}

						return false;
					case TypeCode.Byte:
						if (value is byte uint8)
						{
							JsonNumberFormat.Append(builder, (ulong)uint8);
							return true;
						}

						return false;
					case TypeCode.SByte:
						if (value is sbyte int8)
						{
							JsonNumberFormat.Append(builder, (long)int8);
							return true;
						}

						return false;
					default:
						return false;
				}
			}

			private static void SerializeObject(IDictionary obj, StringBuilder builder, int depth)
			{
				if (depth >= JsonDepth.Max)
				{
					JsonDepth.ThrowTooDeepToWrite();
				}

				bool first = true;

				builder.Append('{');

				// the two kinds of dictionary that fill the trees are walked directly. Going through
				// IDictionary costs a copy of the keys and a search for the value of each key.
				// An ArrayDict that holds a key twice is left to the loop below, which writes the
				// value of the first of the entries for each of them, as it always has.
				if (obj is ArrayDict arrayDict && !arrayDict.HasRepeatedKeys())
				{
					for (int i = 0, count = arrayDict.Count; i < count; i++)
					{
						if (i > 0)
						{
							builder.Append(',');
						}

						SerializeString(arrayDict.KeyAt(i), builder);
						builder.Append(':');
						SerializeValue(arrayDict.ValueAt(i), builder, depth + 1);
					}

					builder.Append('}');
					return;
				}

				if (obj is Dictionary<string, object> objectDict)
				{
					foreach (var entry in objectDict)
					{
						if (!first)
						{
							builder.Append(',');
						}

						SerializeString(entry.Key, builder);
						builder.Append(':');
						SerializeValue(entry.Value, builder, depth + 1);
						first = false;
					}

					builder.Append('}');
					return;
				}

				if (obj is Dictionary<string, string> stringDict)
				{
					foreach (var entry in stringDict)
					{
						if (!first)
						{
							builder.Append(',');
						}

						SerializeString(entry.Key, builder);
						builder.Append(':');
						SerializeValue(entry.Value, builder, depth + 1);
						first = false;
					}

					builder.Append('}');
					return;
				}

				foreach (object e in obj.Keys)
				{
					if (!first)
					{
						builder.Append(',');
					}

					SerializeString(e.ToString(), builder);
					builder.Append(':');

					SerializeValue(obj[e], builder, depth + 1);

					first = false;
				}

				builder.Append('}');
			}

			private static void SerializeEnumerable(IEnumerable enumerable, StringBuilder builder, int depth)
			{
				if (depth >= JsonDepth.Max)
				{
					JsonDepth.ThrowTooDeepToWrite();
				}

				builder.Append('[');

				bool first = true;

				foreach (var value in enumerable)
				{
					object obj = value;
					if (!first)
					{
						builder.Append(',');
					}

					SerializeValue(obj, builder, depth + 1);

					first = false;
				}

				builder.Append(']');
			}

			private static void SerializeArray(IList anArray, StringBuilder builder, int depth)
			{
				if (depth >= JsonDepth.Max)
				{
					JsonDepth.ThrowTooDeepToWrite();
				}

				builder.Append('[');

				bool first = true;

				for (int i = 0; i < anArray.Count; i++)
				{
					object obj = anArray[i];
					if (!first)
					{
						builder.Append(',');
					}

					SerializeValue(obj, builder, depth + 1);

					first = false;
				}

				builder.Append(']');
			}

			private static void SerializeRaw(IRawJsonProvider provider, StringBuilder builder)
			{
				// the text is written as it is, apart from characters outside printable ASCII,
				// which are written as \uXXXX. Runs of plain characters are appended in one go.
				var str = provider.ToJson();
				int length = str.Length;
				int pos = 0;
				while (pos < length)
				{
					int next = JsonScan.IndexOfNonPrintableAscii(str, pos);
					if (next > pos)
					{
						builder.Append(str, pos, next - pos);
					}

					if (next >= length)
					{
						break;
					}

					JsonNumberFormat.AppendUnicodeEscape(builder, str[next]);
					pos = next + 1;
				}
			}

			private static void SerializeString(string str, StringBuilder builder)
			{
				builder.Append('\"');
				AppendEscaped(builder, str, true);
				builder.Append('\"');
			}

			private static void SerializeClass(object obj, StringBuilder builder, int depth)
			{
				if (depth >= JsonDepth.Max)
				{
					JsonDepth.ThrowTooDeepToWrite();
				}

				// which fields are written, and in which order, is decided once for each type.
				// See UnityFieldConvention for the rules.
				SerializedFieldModel[] fields = TypeModels.Get(obj.GetType()).FieldArray;

				// a converter may claim any type, a number included, so a field may only write
				// itself while there is none.
				bool fieldsMayWrite = Converters.ConverterCount == 0;
				builder.Append('{');
				for (int i = 0; i < fields.Length; i++)
				{
					SerializedFieldModel field = fields[i];
					if (i > 0)
					{
						builder.Append(',');
					}

					builder.Append(field.JsonNamePrefix);
					if (fieldsMayWrite && field.TryAppend(obj, builder))
					{
						continue;
					}

					SerializeValue(field.GetValue(obj), builder, depth + 1);
				}

				builder.Append('}');
			}

			private static void SerializeOther(object value, StringBuilder builder, int depth)
			{
				// the numbers, but for decimal, were written by TrySerializeNumber.
				if (value is decimal exact)
				{
					// A decimal is written as the double nearest to it, as it always was, when
					// that double is the same number. One that has more digits than a double
					// holds used to lose them here; it is written digit by digit.
					double nearest = Convert.ToDouble(exact);
					if (Math.Abs(nearest) < 7.9e28 && (decimal)nearest == exact)
					{
						builder.Append(nearest.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
					}
					else
					{
						builder.Append(exact.ToString(System.Globalization.CultureInfo.InvariantCulture));
					}
				}
				else if (value is IRawJsonProvider provider)
				{
					SerializeRaw(provider, builder);
				}
				else if (value is Enum)
				{
					// an enum is written as an int. A value that does not fit one throws, as it always has.
					JsonNumberFormat.Append(builder, (long)((IConvertible)value).ToInt32(System.Globalization.CultureInfo.CurrentCulture));
				}
				else
				{
					SerializeClass(value, builder, depth);
				}
			}
		}
		
		internal static class ObjectMapper
		{
			// NOTE: We cannot reference Beamable.Common.Semantics directly from this folder.
			// We detect semantic types via reflection by interface full name instead
			private const string BeamSemanticInterfaceFullName = "Beamable.Common.Semantics.IBeamSemanticType`1";

			// The tape establishes the structure before any constructor or callback runs.
			// Visit fields in model order, just as when converting a parsed tree.
			public static object ConvertFromTape(JsonTape tape, int node, Type targetType)
			{
				var kind = tape.KindOf(node);
				if (kind == JsonTapeKind.Object || kind == JsonTapeKind.Array)
				{
					var shape = GetReadShape(targetType);
					if (shape != null)
					{
						if (kind == JsonTapeKind.Object)
						{
							if (shape.ForObject == ReadShape.PlainObject)
							{
								var model = TypeModels.Get(shape.Type);
								var instance = CreateInstance(model);
								int hint = 0;
								foreach (var field in model.FieldArray)
								{
									int member = field.FindOnTape(tape, node, ref hint);
									if (member < 0)
									{
										field.SetValue(instance, CreateJsonUtilityDefault(field.FieldType, 0));
										continue;
									}

									field.SetValue(instance, ConvertFromTape(tape, member, field.FieldType));
								}

								if (instance is ISerializationCallbackReceiver receiver)
								{
									receiver.OnAfterDeserialize();
								}

								return instance;
							}

							if (shape.ForObject == ReadShape.StringDictionary)
							{
								var dictionary = (IDictionary)Activator.CreateInstance(shape.Type);
								int name = tape.FirstChild(node);
								for (int i = 0, count = tape.CountOf(node); i < count; i++)
								{
									int value = name + 1;
									dictionary[tape.GetString(name)] = ConvertFromTape(tape, value, shape.ValueType);
									name = tape.Next(value);
								}

								return dictionary;
							}
						}
						else if (shape.ForArray == ReadShape.Array || shape.ForArray == ReadShape.List)
						{
							int count = tape.CountOf(node);
							int child = tape.FirstChild(node);
							if (shape.ForArray == ReadShape.Array)
							{
								var array = Array.CreateInstance(shape.ElementType, count);
								for (int i = 0; i < count; i++)
								{
									array.SetValue(ConvertFromTape(tape, child, shape.ElementType), i);
									child = tape.Next(child);
								}

								return array;
							}

							var list = (IList)Activator.CreateInstance(shape.Type);
							for (int i = 0; i < count; i++)
							{
								list.Add(ConvertFromTape(tape, child, shape.ElementType));
								child = tape.Next(child);
							}

							return list;
						}
					}
				}

				if (kind == JsonTapeKind.Number && IsDecimal(targetType) && tape.TryGetDecimal(node, out decimal exact))
				{
					// the zeros at the end of the text are not kept, as they are not through a double.
					return exact / 1.0000000000000000000000000000m;
				}

				return ConvertToType(tape.ToObject(node), targetType, 0);
			}

			/// <summary>
			/// Whether a number is read into <paramref name="targetType"/> as a decimal, and by
			/// this class: a converter that is registered for decimal reads it its own way.
			/// </summary>
			private static bool IsDecimal(Type targetType)
			{
				if (targetType != typeof(decimal) && targetType != typeof(decimal?))
				{
					return false;
				}

				return Converters.ConverterCount == 0 || !Converters.TryGetConverter(typeof(decimal), out _);
			}

			public static object ConvertToType(object node, Type targetType)
			{
				return ConvertToType(node, targetType, 0);
			}

			// depth is how many dictionaries and lists of the tree this node is inside. The tree
			// of a parser is never deeper than JsonDepth.Max, but a tree that was put together by
			// hand can be, and one that contains itself never ends.
			private static object ConvertToType(object node, Type targetType, int depth)
			{
				if (targetType == null) throw new ArgumentNullException(nameof(targetType));

				// Null handling — mirror Unity JsonUtility, which never leaves reference fields null
				// (missing string => "", missing array/list => empty, missing [Serializable] class => instance).
				if (node == null)
				{
					return CreateJsonUtilityDefault(targetType, 0);
				}

				// Unwrap nullable
				targetType = Nullable.GetUnderlyingType(targetType) ?? targetType;

				// A registered converter reads the type its own way.
				if (Converters.ConverterCount > 0 && Converters.TryGetConverter(targetType, out var converter))
				{
					return converter.FromJson(node, targetType);
				}

				// Semantic types: construct from primitive JSON tokens
				if (TryGetSemanticPrimitiveType(targetType, out var primitiveType))
				{
					return ConstructSemantic(targetType, primitiveType, node);
				}

				// Direct assign
				if (targetType.IsInstanceOfType(node))
				{
					return node;
				}

				// Enums
				if (targetType.IsEnum)
				{
					if (node is string s) return Enum.Parse(targetType, s, ignoreCase: true);
					// the number is taken as the type under the enum has it, so an enum of longs keeps a large value.
					if (node is long l) return Enum.ToObject(targetType, l);
					if (node is ulong ul) return Enum.ToObject(targetType, ul);
				}

				// Common scalars
				if (targetType == typeof(string)) return node.ToString();
				if (targetType == typeof(bool)) return Convert.ToBoolean(node);
				if (targetType == typeof(long)) return Convert.ToInt64(node);
				if (targetType == typeof(int)) return Convert.ToInt32(node);
				if (targetType == typeof(double)) return Convert.ToDouble(node);
				if (targetType == typeof(float)) return Convert.ToSingle(node);
				if (targetType == typeof(decimal)) return Convert.ToDecimal(node);

				// the other numbers that the writer writes, and a char, which it writes as a string.
				if (targetType.IsPrimitive)
				{
					switch (Type.GetTypeCode(targetType))
					{
						case TypeCode.Int16: return Convert.ToInt16(node);
						case TypeCode.UInt16: return Convert.ToUInt16(node);
						case TypeCode.Byte: return Convert.ToByte(node);
						case TypeCode.SByte: return Convert.ToSByte(node);
						case TypeCode.UInt32: return Convert.ToUInt32(node);
						case TypeCode.UInt64: return Convert.ToUInt64(node);
						case TypeCode.Char: return Convert.ToChar(node);
					}
				}

				// The containers are read by methods of their own. This method calls itself through
				// them once for each level of the tree, and what it needs of the stack for a level
				// is what decides how deep a tree can be read on a small stack.
				if (node is IDictionary<string, object> objectNode)
				{
					// Dictionaries. The names of a JSON object are strings; a key that is a number
					// or an enum is read from its name.
					if (typeof(IDictionary).IsAssignableFrom(targetType))
					{
						var keyAndValue = GetDictionaryTypes(targetType);
						if (keyAndValue != null && IsDictionaryKey(keyAndValue[0]))
						{
							return ConvertToDictionary(objectNode, targetType, keyAndValue[0], keyAndValue[1], depth);
						}
					}
				}
				else if (node is IList listNode)
				{
					if (targetType.IsArray)
					{
						return ConvertToArray(listNode, targetType.GetElementType(), depth);
					}

					if (typeof(IList).IsAssignableFrom(targetType))
					{
						return ConvertToList(listNode, targetType, depth);
					}
				}

				// POCO object
				if (node is IDictionary<string, object> objNode)
				{
					return ConvertToObject(objNode, targetType, depth);
				}

				throw new InvalidOperationException(
					$"SmallerJSON cannot convert node type [{node.GetType().FullName}] to [{targetType.FullName}].");
			}

			private static object ConvertToDictionary(IDictionary<string, object> node, Type targetType, Type keyType, Type valueType, int depth)
			{
				CheckDepth(depth);
				var dict = (IDictionary)Activator.CreateInstance(targetType);
				foreach (var kvp in node)
				{
					object key = keyType == typeof(string) ? kvp.Key : ConvertToType(kvp.Key, keyType, depth + 1);
					dict[key] = ConvertToType(kvp.Value, valueType, depth + 1);
				}

				return dict;
			}

			private static object ConvertToArray(IList node, Type elemType, int depth)
			{
				CheckDepth(depth);
				var arr = Array.CreateInstance(elemType, node.Count);
				for (int i = 0; i < node.Count; i++)
				{
					arr.SetValue(ConvertToType(node[i], elemType, depth + 1), i);
				}

				return arr;
			}

			private static object ConvertToList(IList node, Type targetType, int depth)
			{
				CheckDepth(depth);
				var elemType = GetListElementType(targetType);
				var list = (IList)Activator.CreateInstance(targetType);
				for (int i = 0; i < node.Count; i++)
				{
					list.Add(ConvertToType(node[i], elemType, depth + 1));
				}

				return list;
			}

			private static object ConvertToObject(IDictionary<string, object> node, Type targetType, int depth)
			{
				CheckDepth(depth);

				// The same fields the Serializer writes. See UnityFieldConvention for the rules.
				var model = TypeModels.Get(targetType);
				var instance = CreateInstance(model);
				var fields = model.FieldArray;
				for (int i = 0; i < fields.Length; i++)
				{
					var field = fields[i];

					if (!field.TryRead(node, out var rawValue))
					{
						// Field omitted from JSON: default to a JsonUtility-parity non-null value
						// so downstream code keeps its historical non-nullable guarantees.
						field.SetValue(instance, CreateJsonUtilityDefault(field.FieldType, 0));
						continue;
					}

					field.SetValue(instance, ConvertToType(rawValue, field.FieldType, depth + 1));
				}

				// If the target uses Unity callbacks, respect them (parity with existing Serializer behavior)
				if (instance is ISerializationCallbackReceiver receiver)
				{
					receiver.OnAfterDeserialize();
				}

				return instance;
			}

			private static void CheckDepth(int depth)
			{
				if (depth >= JsonDepth.Max)
				{
					JsonDepth.ThrowTooDeepToConvert();
				}
			}

			// Guards against StackOverflow on self-referential [Serializable] graphs. Unity's own
			// serializer stops nesting custom classes at a similar depth.
			private const int MaxDefaultDepth = 10;

			// A type with several fields of its own type, such as a tree node with three children,
			// gets an instance for each of them at each of the levels above: tens of thousands of
			// objects for one missing field, and a million with four such fields. This is the most
			// instances that are made for one missing field. Every chain of objects and every tree
			// of two children fits; past it, the fields that are left get null.
			private const int MaxDefaultInstances = 4096;

			/// <summary>
			/// Produces the same non-null default Unity's JsonUtility.FromJson would materialize for a
			/// field that is absent (or explicitly null) in the JSON:
			/// string => "", array => empty array, List/Dictionary => empty collection,
			/// nested [Serializable] class => default-constructed instance with its own fields defaulted,
			/// value types => their zero value. Anything without a usable parameterless ctor => null.
			/// </summary>
			internal static object CreateJsonUtilityDefault(Type type, int depth)
			{
				int budget = MaxDefaultInstances;
				return CreateJsonUtilityDefault(type, depth, ref budget);
			}

			private static object CreateJsonUtilityDefault(Type type, int depth, ref int budget)
			{
				if (type == null) return null;
				type = Nullable.GetUnderlyingType(type) ?? type;

				if (type == typeof(string)) return "";
				if (type.IsValueType) return Activator.CreateInstance(type);
				if (type.IsArray) return Array.CreateInstance(type.GetElementType()!, 0);

				// Concrete generic List<T> / Dictionary<,> => empty collection.
				if (type.IsGenericType && !type.IsInterface && !type.IsAbstract &&
				    (typeof(IList).IsAssignableFrom(type) || typeof(IDictionary).IsAssignableFrom(type)))
				{
					return Activator.CreateInstance(type);
				}

				// Nested serializable class: instantiate and recursively default its serializable fields.
				if (type.IsClass && !type.IsAbstract && depth < MaxDefaultDepth && budget > 0 &&
				    HasDefaultConstructor(type))
				{
					--budget;
					var model = TypeModels.Get(type);
					var instance = CreateInstance(model);
					var fields = model.FieldArray;
					for (int i = 0; i < fields.Length; i++)
					{
						var field = fields[i];
						field.SetValue(instance, CreateJsonUtilityDefault(field.FieldType, depth + 1, ref budget));
					}
					return instance;
				}

				return null;
			}

			/// <summary>
			/// Make the instance that an object in the JSON is read into: with a registered
			/// <see cref="IJsonInstanceFactory"/> when there is one for the type, and with the
			/// constructor without parameters otherwise.
			/// </summary>
			internal static object CreateInstance(SerializedTypeModel model)
			{
				if (Converters.InstanceFactoryCount > 0 && Converters.TryCreateInstance(model.Type, out var made))
				{
					return made;
				}

				return model.CreateInstance();
			}

			/// <summary>
			/// Fill an instance that exists already. Fields that the JSON does not have are left alone.
			/// </summary>
			public static void Populate(IDictionary<string, object> node, object target, int depth)
			{
				CheckDepth(depth);
				var model = TypeModels.Get(target.GetType());
				var fields = model.FieldArray;
				for (int i = 0; i < fields.Length; i++)
				{
					var field = fields[i];
					if (!field.TryRead(node, out var rawValue))
					{
						continue;
					}

					// No try and catch here, or in any method that calls itself for each level of
					// the tree: an exception that is thrown on at every level takes more of the
					// stack than the levels themselves, and a deep tree then ends the process.
					PopulateField(field, target, rawValue, depth);
				}

				if (target is ISerializationCallbackReceiver receiver)
				{
					receiver.OnAfterDeserialize();
				}
			}

			private static void PopulateField(SerializedFieldModel field, object target, object rawValue, int depth)
			{
				// an object that is there already is filled, not replaced, so that what the
				// JSON does not mention survives at every level. What the field holds
				// decides, not what it is declared as: a field of a base type holds an
				// instance of some other type.
				if (rawValue is IDictionary<string, object> childNode)
				{
					var current = field.GetValue(target);
					if (current != null && IsFilledInPlace(current.GetType(), field.FieldType))
					{
						Populate(childNode, current, depth + 1);
						if (current.GetType().IsValueType)
						{
							// a struct was filled in its box, which is a copy of the field.
							field.SetValue(target, current);
						}

						return;
					}
				}

				field.SetValue(target, ConvertToType(rawValue, field.FieldType, depth + 1));
			}

			/// <summary>
			/// Check if a type is read field by field: a class that is not a string, a collection,
			/// a semantic type, or a type with a converter.
			/// </summary>
			internal static bool IsPlainClass(Type type)
			{
				if (!type.IsClass || type == typeof(string) || type == typeof(object))
				{
					return false;
				}

				if (typeof(IDictionary).IsAssignableFrom(type) || typeof(IEnumerable).IsAssignableFrom(type))
				{
					return false;
				}

				if (Converters.ConverterCount > 0 && Converters.TryGetConverter(type, out _))
				{
					return false;
				}

				return !TryGetSemanticPrimitiveType(type, out _);
			}

			/// <summary>
			/// Check if <see cref="Populate"/> fills the value a field holds, and does not make
			/// a new one: an instance of a plain class, or a struct that is read field by field.
			/// </summary>
			private static bool IsFilledInPlace(Type valueType, Type fieldType)
			{
				// a converter for the type of the field reads the field its own way.
				var declared = Nullable.GetUnderlyingType(fieldType) ?? fieldType;
				if (declared != valueType && Converters.ConverterCount > 0 && Converters.TryGetConverter(declared, out _))
				{
					return false;
				}

				if (!valueType.IsValueType)
				{
					return IsPlainClass(valueType);
				}

				if (valueType.IsPrimitive || valueType.IsEnum || valueType == typeof(decimal) || typeof(IEnumerable).IsAssignableFrom(valueType))
				{
					return false;
				}

				if (Converters.ConverterCount > 0 && Converters.TryGetConverter(valueType, out _))
				{
					return false;
				}

				return !TryGetSemanticPrimitiveType(valueType, out _);
			}

			/// <summary>
			/// How a JSON object and a JSON array are read into a type, worked out once for the
			/// type. It answers what <see cref="ConvertToType"/> would do with an
			/// <see cref="ArrayDict"/> or a list for that type, so that the parser can do the
			/// same without making the ArrayDict or the list first.
			/// </summary>
			internal sealed class ReadShape
			{
				public const byte ParseFirst = 0;
				public const byte PlainObject = 1;
				public const byte StringDictionary = 2;
				public const byte List = 3;
				public const byte Array = 4;

				/// <summary>The type, or the inner type of a nullable.</summary>
				public Type Type;

				/// <summary>What to do with a JSON object: <see cref="PlainObject"/>, <see cref="StringDictionary"/> or <see cref="ParseFirst"/>.</summary>
				public byte ForObject;

				/// <summary>What to do with a JSON array: <see cref="List"/>, <see cref="Array"/> or <see cref="ParseFirst"/>.</summary>
				public byte ForArray;

				/// <summary>The type of the values of the dictionary.</summary>
				public Type ValueType;

				/// <summary>The type of the elements of the list or the array.</summary>
				public Type ElementType;
			}

			private static readonly ConcurrentDictionary<Type, ReadShape> ReadShapes = new ConcurrentDictionary<Type, ReadShape>();
			private static readonly ArrayDict SampleObjectNode = new ArrayDict();
			private static readonly List<object> SampleArrayNode = new List<object>();

			/// <summary>
			/// Get the <see cref="ReadShape"/> of a type, or null when a converter reads the type.
			/// </summary>
			internal static ReadShape GetReadShape(Type targetType)
			{
				if (!ReadShapes.TryGetValue(targetType, out var shape))
				{
					shape = BuildReadShape(targetType);
					ReadShapes[targetType] = shape;
				}

				// converters come and go, so this is asked every time.
				if (Converters.ConverterCount > 0 && Converters.TryGetConverter(shape.Type, out _))
				{
					return null;
				}

				return shape;
			}

			// each test here stands for one branch of ConvertToType, in the order of that
			// method. A type that takes one of the less common branches is left to that method.
			private static ReadShape BuildReadShape(Type targetType)
			{
				var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
				var shape = new ReadShape { Type = type };
				if (TryGetSemanticPrimitiveType(type, out _)
				    || type.IsEnum
				    || type.IsAbstract
				    || type.IsInterface
				    || type.IsPointer
				    || type.IsGenericTypeDefinition
				    || type.IsPrimitive
				    || type == typeof(string)
				    || type == typeof(decimal))
				{
					return shape;
				}

				bool isDictionary = typeof(IDictionary).IsAssignableFrom(type);
				bool isList = typeof(IList).IsAssignableFrom(type);

				if (!type.IsInstanceOfType(SampleObjectNode))
				{
					if (isDictionary)
					{
						var arguments = GetDictionaryTypes(type);
						if (!isList && !type.IsArray && arguments != null && arguments[0] == typeof(string))
						{
							shape.ForObject = ReadShape.StringDictionary;
							shape.ValueType = arguments[1];
						}
					}
					else if (!isList && !type.IsArray)
					{
						shape.ForObject = ReadShape.PlainObject;
					}
				}

				if (!type.IsInstanceOfType(SampleArrayNode) && !isDictionary)
				{
					if (type.IsArray)
					{
						if (type.GetArrayRank() == 1 && !type.GetElementType().IsPointer)
						{
							shape.ForArray = ReadShape.Array;
							shape.ElementType = type.GetElementType();
						}
					}
					else if (isList)
					{
						shape.ForArray = ReadShape.List;
						shape.ElementType = GetListElementType(type);
					}
				}

				return shape;
			}

			// what reflection said about a type the last time it was asked. These used to be
			// asked again for every list, every dictionary, every missing field and every
			// semantic value that was read.
			private static readonly ConcurrentDictionary<Type, bool> TypesWithDefaultConstructor = new ConcurrentDictionary<Type, bool>();
			private static readonly ConcurrentDictionary<Type, System.Reflection.ConstructorInfo> SemanticStringConstructors = new ConcurrentDictionary<Type, System.Reflection.ConstructorInfo>();
			private static readonly ConcurrentDictionary<Type, System.Reflection.ConstructorInfo> SemanticLongConstructors = new ConcurrentDictionary<Type, System.Reflection.ConstructorInfo>();

			private static readonly ConcurrentDictionary<Type, Type> ListElementTypes = new ConcurrentDictionary<Type, Type>();
			private static readonly ConcurrentDictionary<Type, Type[]> DictionaryTypes = new ConcurrentDictionary<Type, Type[]>();
			private static readonly Type[] NotADictionary = new Type[0];

			/// <summary>
			/// The type of the elements of a list type. A class that is derived from a list has
			/// no type arguments of its own, or has other ones: the list it implements says it.
			/// </summary>
			private static Type GetListElementType(Type listType)
			{
				if (!ListElementTypes.TryGetValue(listType, out var elementType))
				{
					var arguments = FindInterfaceArguments(listType, typeof(IList<>));
					elementType = arguments != null
						? arguments[0]
						: listType.IsGenericType ? listType.GetGenericArguments()[0] : typeof(object);
					ListElementTypes[listType] = elementType;
				}

				return elementType;
			}

			/// <summary>
			/// The types of the keys and the values of a dictionary type, or null for a
			/// dictionary that does not say them.
			/// </summary>
			private static Type[] GetDictionaryTypes(Type dictionaryType)
			{
				if (!DictionaryTypes.TryGetValue(dictionaryType, out var types))
				{
					types = FindInterfaceArguments(dictionaryType, typeof(IDictionary<,>));
					if (types == null && dictionaryType.IsGenericType)
					{
						var arguments = dictionaryType.GetGenericArguments();
						types = arguments.Length == 2 ? arguments : null;
					}

					DictionaryTypes[dictionaryType] = types ?? NotADictionary;
				}

				return types != null && types.Length == 2 ? types : null;
			}

			private static Type[] FindInterfaceArguments(Type type, Type genericInterface)
			{
				if (type.IsInterface && type.IsGenericType && type.GetGenericTypeDefinition() == genericInterface)
				{
					return type.GetGenericArguments();
				}

				var interfaces = type.GetInterfaces();
				for (int i = 0; i < interfaces.Length; i++)
				{
					if (interfaces[i].IsGenericType && interfaces[i].GetGenericTypeDefinition() == genericInterface)
					{
						return interfaces[i].GetGenericArguments();
					}
				}

				return null;
			}

			/// <summary>
			/// Check if a key of this type can be read from the name of a member: a string, an
			/// enum or a whole number. A dictionary with other keys is not filled, as before.
			/// </summary>
			private static bool IsDictionaryKey(Type keyType)
			{
				if (keyType == typeof(string) || keyType.IsEnum)
				{
					return true;
				}

				switch (Type.GetTypeCode(keyType))
				{
					case TypeCode.SByte:
					case TypeCode.Byte:
					case TypeCode.Int16:
					case TypeCode.UInt16:
					case TypeCode.Int32:
					case TypeCode.UInt32:
					case TypeCode.Int64:
					case TypeCode.UInt64:
						return true;
					default:
						return false;
				}
			}

			private static bool HasDefaultConstructor(Type type)
			{
				if (!TypesWithDefaultConstructor.TryGetValue(type, out var has))
				{
					has = type.GetConstructor(Type.EmptyTypes) != null;
					TypesWithDefaultConstructor[type] = has;
				}

				return has;
			}

			/// <summary>
			/// Get the public constructor of a semantic type that takes one string, or one long.
			/// </summary>
			/// <returns>null when the type has no such constructor</returns>
			private static System.Reflection.ConstructorInfo GetSemanticConstructor(Type semanticType, Type parameterType)
			{
				var cache = parameterType == typeof(string) ? SemanticStringConstructors : SemanticLongConstructors;
				if (!cache.TryGetValue(semanticType, out var constructor))
				{
					constructor = semanticType.GetConstructor(new[] { parameterType });
					cache[semanticType] = constructor;
				}

				return constructor;
			}

			// what was worked out for each type: the primitive type of a semantic type, or null
			// for a type that is not one. Looking through the interfaces of a type is slow, and it
			// used to happen for every value that was read.
			private static readonly ConcurrentDictionary<Type, Type> SemanticPrimitiveTypes = new ConcurrentDictionary<Type, Type>();

			private static bool TryGetSemanticPrimitiveType(Type semanticType, out Type primitiveType)
			{
				if (!SemanticPrimitiveTypes.TryGetValue(semanticType, out primitiveType))
				{
					primitiveType = null;
					var interfaces = semanticType.GetInterfaces();
					for (int i = 0; i < interfaces.Length; i++)
					{
						var candidate = interfaces[i];
						if (candidate.IsGenericType && candidate.GetGenericTypeDefinition().FullName == BeamSemanticInterfaceFullName)
						{
							primitiveType = candidate.GetGenericArguments()[0];
							break;
						}
					}

					SemanticPrimitiveTypes[semanticType] = primitiveType;
				}

				return primitiveType != null;
			}

			private static object ConstructSemantic(Type semanticType, Type primitiveType, object node)
			{
				// Prefer ctor(string) when JSON is a string. Many long-backed semantic types accept string too
				// and preserve formatting (leading zeros etc) or validate (ServiceName).
				if (node is string s)
				{
					var stringCtor = GetSemanticConstructor(semanticType, typeof(string));
					if (stringCtor != null) return stringCtor.Invoke(new object[] { s });

					if (primitiveType == typeof(long))
					{
						if (!long.TryParse(s, System.Globalization.NumberStyles.Integer,
								System.Globalization.CultureInfo.InvariantCulture, out var parsed))
						{
							throw new FormatException($"Cannot parse '{s}' as long for semantic type [{semanticType.FullName}].");
						}

						var longCtor = GetSemanticConstructor(semanticType, typeof(long));
						if (longCtor != null) return longCtor.Invoke(new object[] { parsed });
					}

					throw new MissingMethodException(
						$"Semantic type [{semanticType.FullName}] has no public ctor(string) and cannot be built from JSON string.");
				}

				// If JSON is numeric and semantic primitive is long
				if (primitiveType == typeof(long))
				{
					var l = Convert.ToInt64(node, System.Globalization.CultureInfo.InvariantCulture);
					var longCtor = GetSemanticConstructor(semanticType, typeof(long));
					if (longCtor != null) return longCtor.Invoke(new object[] { l });

					// Some semantic types might only expose ctor(string); allow numeric -> string as fallback.
					var stringCtor = GetSemanticConstructor(semanticType, typeof(string));
					if (stringCtor != null) return stringCtor.Invoke(new object[] { l.ToString(System.Globalization.CultureInfo.InvariantCulture) });

					throw new MissingMethodException($"Semantic type [{semanticType.FullName}] must have ctor(long) or ctor(string).");
				}

				// If semantic primitive is string, coerce to string
				if (primitiveType == typeof(string))
				{
					var stringCtor = GetSemanticConstructor(semanticType, typeof(string));
					if (stringCtor == null)
						throw new MissingMethodException($"Semantic type [{semanticType.FullName}] must have ctor(string).");

					return stringCtor.Invoke(new object[] { node.ToString() });
				}

				throw new NotSupportedException(
					$"Semantic type [{semanticType.FullName}] uses unsupported primitive [{primitiveType.FullName}].");
			}
		}
		
	}
}
