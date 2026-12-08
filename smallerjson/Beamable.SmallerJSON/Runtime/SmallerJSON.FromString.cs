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

// Controls whether to use alternate dictionary which trades off
// lower memory usage for a linear search for keys. May be not
// be compatible with users that expect an actual Dictionary.
#define USE_ARRAY_DICT

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.Serialization.SmallerJSON
{

	struct StringBasedParser : IDisposable
	{

		public static bool IsWhiteSpace(char c)
		{
			return JsonScan.IsWhiteSpace(c);
		}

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

		readonly string _chars;
		readonly int _length;
		int _pos;

		// the stack the open containers collect their content on, the table of keys and the
		// builder for strings with escapes. See JsonParseScratch.
		readonly JsonParseScratch _scratch;

		internal StringBasedParser(string jsonChars)
		{
			_chars = jsonChars;
			_pos = 0;
			_length = _chars.Length;
			_scratch = JsonParseScratch.Rent();
		}

		/// <summary>
		/// A parser that starts in the middle of the text, at a value that was found before.
		/// </summary>
		internal StringBasedParser(string jsonChars, int position)
		{
			_chars = jsonChars;
			_pos = position;
			_length = _chars.Length;
			_scratch = JsonParseScratch.Rent();
		}

		public void Dispose()
		{
			JsonParseScratch.Return(_scratch);
		}

		/// <summary>
		/// Read the string the parser stands at.
		/// </summary>
		internal string ReadString()
		{
			return ParseString(false);
		}

		/// <summary>
		/// Read the next value onto <paramref name="tape"/>. The methods below go through the text
		/// exactly as <see cref="ParseObject"/> and <see cref="ParseArray"/> do, and note where
		/// each value is where those two make it.
		/// </summary>
		internal void WriteTape(JsonTape tape)
		{
			TapeByToken(NextToken(), tape);
		}

		void TapeByToken(TOKEN token, JsonTape tape)
		{
			int start = _pos;
			switch (token)
			{
				case TOKEN.STRING:
					bool simple = SkipString();
					tape.Add((int)JsonTapeKind.String | (simple ? JsonTape.SimpleString : 0), start, _pos);
					break;
				case TOKEN.NUMBER:
					bool floatingPoint = false;
					if (PeekChar() == '-')
					{
						++_pos;
					}

					_pos = JsonScan.ScanNumber(_chars, _pos, _length, ref floatingPoint);
					tape.Add((int)JsonTapeKind.Number | (floatingPoint ? JsonTape.Fraction : 0), start, _pos);
					break;
				case TOKEN.CURLY_OPEN:
					TapeObject(tape);
					break;
				case TOKEN.SQUARED_OPEN:
					TapeArray(tape);
					break;
				case TOKEN.TRUE:
					tape.Add((int)JsonTapeKind.True, start, _pos);
					break;
				case TOKEN.FALSE:
					tape.Add((int)JsonTapeKind.False, start, _pos);
					break;
				default:
					tape.Add((int)JsonTapeKind.Null, start, _pos);
					break;
			}
		}

		void TapeObject(JsonTape tape)
		{
			int node = tape.Add((int)JsonTapeKind.Object, _pos, 0);
			int count = 0;

			// a name that is there twice has to be known, because a search finds the first one
			// only. Names are told apart roughly by a bit each; two names with the same bit are
			// compared.
			ulong namesSeen = 0;
			bool repeatedNames = false;

			// ditch opening brace
			_pos++;

			// {
			while (true)
			{
				switch (NextToken())
				{
					case TOKEN.NONE:
						tape.Fail(node);
						return;
					case TOKEN.COMMA:
						continue;
					case TOKEN.CURLY_CLOSE:
						tape.Close(node, count, repeatedNames);
						return;
					default:
						// name
						int nameStart = _pos;
						bool simple = SkipString();
						int nameLength = _pos - nameStart - 2;
						int nameNode = tape.Add((int)JsonTapeKind.String | (simple ? JsonTape.SimpleString : 0), nameStart, _pos);

						// :
						if (NextToken() != TOKEN.COLON)
						{
							tape.Fail(node);
							return;
						}
						// ditch the colon
						_pos++;

						if (!repeatedNames)
						{
							if (!simple)
							{
								repeatedNames = true;
							}
							else
							{
								int mix = nameLength;
								if (nameLength > 0)
								{
									mix += _chars[nameStart + 1] * 7 + _chars[nameStart + nameLength] * 13;
								}

								ulong bit = 1UL << (mix & 63);
								if ((namesSeen & bit) != 0)
								{
									repeatedNames = tape.HasNameBefore(node, nameNode);
								}

								namesSeen |= bit;
							}
						}

						// value
						TapeByToken(NextToken(), tape);
						count++;
						break;
				}
			}
		}

		void TapeArray(JsonTape tape)
		{
			int node = tape.Add((int)JsonTapeKind.Array, _pos, 0);
			int count = 0;

			// ditch opening bracket
			_pos++;

			// [
			while (true)
			{
				TOKEN nextToken = NextToken();

				switch (nextToken)
				{
					case TOKEN.NONE:
					case TOKEN.COLON:
						tape.Fail(node);
						return;
					case TOKEN.COMMA:
						continue;
					case TOKEN.SQUARED_CLOSE:
						tape.Close(node, count, false);
						return;
					default:
						TapeByToken(nextToken, tape);
						count++;
						break;
				}
			}
		}

		/// <summary>
		/// Go past a string as <see cref="ParseString"/> does, without making it.
		/// </summary>
		/// <returns>true when the string ends with its quote and has no escapes</returns>
		bool SkipString()
		{
			// ditch opening quote
			_pos++;

			bool hasEscapes = false;
			while (_pos < _length)
			{
				int runEnd = JsonScan.IndexOfQuoteOrBackslash(_chars, _pos, _length);
				if (runEnd > _pos)
				{
					_pos = runEnd;
					if (_pos >= _length)
					{
						break;
					}
				}

				char c = _chars[_pos++];
				if (c == '"')
				{
					return !hasEscapes;
				}

				// a backslash
				hasEscapes = true;
				if (_pos >= _length)
				{
					break;
				}

				if (_chars[_pos++] == 'u')
				{
					if (_pos + 3 >= _length)
					{
						break;
					}

					_pos += 4;
				}
			}

			return false;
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

		/// <summary>
		/// Read the next value as an instance of <paramref name="targetType"/>. The result is
		/// what <c>Json.ObjectMapper.ConvertToType(ParseValue(), targetType)</c> gives.
		///
		/// An object, a list, an array or a dictionary of the usual kind is filled while its
		/// text is read: the methods below go through the text exactly as
		/// <see cref="ParseObject"/> and <see cref="ParseArray"/> do, and hand each value to its
		/// place in the result where those two put it on the stack. Any other value is parsed
		/// into the tree and converted from there, as it always was.
		///
		/// What differs from converting a finished tree is the order of things, which only code
		/// that runs during the conversion can see: the values of an object are converted in the
		/// order of the text and not in the order of the fields, and when the text is broken, the
		/// values before the broken place have been converted (and then dropped) by the time it
		/// is found.
		/// </summary>
		public object ParseValueAs(Type targetType)
		{
			return ReadByTokenAs(NextToken(), targetType);
		}

		object ReadByTokenAs(TOKEN token, Type targetType)
		{
			if (token == TOKEN.CURLY_OPEN)
			{
				var shape = Json.ObjectMapper.GetReadShape(targetType);
				if (shape != null)
				{
					if (shape.ForObject == Json.ObjectMapper.ReadShape.PlainObject)
					{
						var model = Json.TypeModels.Get(shape.Type);
						if (model.CanBeReadInOnePass)
						{
							return ReadObjectAs(model, targetType);
						}
					}
					else if (shape.ForObject == Json.ObjectMapper.ReadShape.StringDictionary)
					{
						return ReadDictionaryAs(shape, targetType);
					}
				}
			}
			else if (token == TOKEN.SQUARED_OPEN)
			{
				var shape = Json.ObjectMapper.GetReadShape(targetType);
				if (shape != null)
				{
					if (shape.ForArray == Json.ObjectMapper.ReadShape.List)
					{
						return ReadListAs(shape, targetType);
					}

					if (shape.ForArray == Json.ObjectMapper.ReadShape.Array)
					{
						return ReadArrayAs(shape, targetType);
					}
				}
			}

			return Json.ObjectMapper.ConvertToType(ParseByToken(token), targetType);
		}

		/// <summary>
		/// What a container that could not be read turns into: the parser gives null for it,
		/// and null is converted to the default of the type.
		/// </summary>
		static object Unreadable(Type targetType)
		{
			return Json.ObjectMapper.ConvertToType(null, targetType);
		}

		object ReadObjectAs(TypeModel.SerializedTypeModel model, Type targetType)
		{
			object instance = Json.ObjectMapper.CreateInstance(model);
			var fields = model.FieldArray;

			// one bit for each field that has been given a value.
			ulong seen = 0;

			// the members of a document are most often in the order of the fields.
			int expected = 0;

			// ditch opening brace
			_pos++;

			// {
			while (true)
			{
				switch (NextToken())
				{
					case TOKEN.NONE:
						return Unreadable(targetType);
					case TOKEN.COMMA:
						continue;
					case TOKEN.CURLY_CLOSE:
						for (int i = 0; i < fields.Length; i++)
						{
							if ((seen & (1UL << i)) == 0)
							{
								// Field omitted from JSON: default to a JsonUtility-parity non-null value
								// so downstream code keeps its historical non-nullable guarantees.
								fields[i].SetValue(instance, Json.ObjectMapper.CreateJsonUtilityDefault(fields[i].FieldType, 0));
							}
						}

						if (instance is ISerializationCallbackReceiver receiver)
						{
							receiver.OnAfterDeserialize();
						}

						return instance;
					default:
						// name
						string name = ParseString(true);
						if (name == null)
						{
							return Unreadable(targetType);
						}

						// :
						if (NextToken() != TOKEN.COLON)
						{
							return Unreadable(targetType);
						}
						// ditch the colon
						_pos++;

						int index = -1;
						if (expected < fields.Length && string.Equals(name, fields[expected].ReadName, StringComparison.Ordinal))
						{
							index = expected;
						}
						else
						{
							for (int i = 0; i < fields.Length; i++)
							{
								if (string.Equals(name, fields[i].ReadName, StringComparison.Ordinal))
								{
									index = i;
									break;
								}
							}
						}

						// a name no field is read from, or a name that is there for the second
						// time: the value is read and dropped. A lookup finds the first one only.
						if (index < 0 || (seen & (1UL << index)) != 0)
						{
							ParseValue();
							break;
						}

						seen |= 1UL << index;
						expected = index + 1;
						var field = fields[index];
						field.SetValue(instance, ReadByTokenAs(NextToken(), field.FieldType));
						break;
				}
			}
		}

		object ReadDictionaryAs(Json.ObjectMapper.ReadShape shape, Type targetType)
		{
			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(shape.Type);

			// ditch opening brace
			_pos++;

			// {
			while (true)
			{
				switch (NextToken())
				{
					case TOKEN.NONE:
						return Unreadable(targetType);
					case TOKEN.COMMA:
						continue;
					case TOKEN.CURLY_CLOSE:
						return dictionary;
					default:
						// name
						string name = ParseString(true);
						if (name == null)
						{
							return Unreadable(targetType);
						}

						// :
						if (NextToken() != TOKEN.COLON)
						{
							return Unreadable(targetType);
						}
						// ditch the colon
						_pos++;

						dictionary[name] = ReadByTokenAs(NextToken(), shape.ValueType);
						break;
				}
			}
		}

		object ReadListAs(Json.ObjectMapper.ReadShape shape, Type targetType)
		{
			var list = (System.Collections.IList)Activator.CreateInstance(shape.Type);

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
						return Unreadable(targetType);
					case TOKEN.COMMA:
						continue;
					case TOKEN.SQUARED_CLOSE:
						return list;
					default:
						list.Add(ReadByTokenAs(nextToken, shape.ElementType));
						break;
				}
			}
		}

		object ReadArrayAs(Json.ObjectMapper.ReadShape shape, Type targetType)
		{
			// the length of an array is not known before its end, so the elements wait on the stack.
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
						return Unreadable(targetType);
					case TOKEN.COMMA:
						continue;
					case TOKEN.SQUARED_CLOSE:
						int length = _scratch.Count - stackStart;
						var array = Array.CreateInstance(shape.ElementType, length);
						for (int i = 0; i < length; i++)
						{
							array.SetValue(_scratch.ValueAt(stackStart + i), i);
						}

						_scratch.Drop(stackStart);
						return array;
					default:
						_scratch.Push(ReadByTokenAs(nextToken, shape.ElementType));
						break;
				}
			}
		}

		public object ParseValue()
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
					return ParseObject();
				case TOKEN.SQUARED_OPEN:
					return ParseArray();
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

			bool parsing = true;
			bool hasEscapes = false;
			StringBuilder builder = null;
			while (parsing)
			{

				if (_pos >= _length)
				{
					break;
				}

				// a run of plain characters, up to the next quote or backslash. Until the first
				// escape the result is a slice of the input, so there is nothing to copy.
				int runEnd = JsonScan.IndexOfQuoteOrBackslash(_chars, _pos, _length);
				if (runEnd > _pos)
				{
					if (hasEscapes)
					{
						builder.Append(_chars, _pos, runEnd - _pos);
					}

					_pos = runEnd;
					if (_pos >= _length)
					{
						break;
					}
				}

				// a quote or a backslash
				char c = _chars[_pos++];
				switch (c)
				{
					case '"':
						parsing = false;
						break;
					case '\\':
						if (_pos >= _length)
						{
							parsing = false;
							break;
						}

						if (!hasEscapes)
						{
							builder = _scratch.Builder;
							builder.Length = 0;
							builder.Append(_chars, stringStartPos, _pos - stringStartPos - 1);
							hasEscapes = true;
						}

						char escaped = _chars[_pos++];
						switch (escaped)
						{
							case '"':
							case '\\':
							case '/':
								builder.Append(escaped);
								break;
							case 'b':
								builder.Append('\b');
								break;
							case 'f':
								builder.Append('\f');
								break;
							case 'n':
								builder.Append('\n');
								break;
							case 'r':
								builder.Append('\r');
								break;
							case 't':
								builder.Append('\t');
								break;
							case 'u':
								if (_pos + 3 >= _length)
								{
									parsing = false;
									break;
								}

								uint accum = 0;
								for (int i = 0; i < 4; i++)
								{
									var hexByte = _chars[_pos++];
									uint hexDigit = (uint)ParseHexByte(hexByte);
									if (i > 0)
									{
										accum *= 16;
									}
									accum += hexDigit;
								}
								builder.Append((char)accum); // TODO: surrogate pairs
								break;
						}
						break;
				}
			}

			int length = _pos - stringStartPos - 1;
			if (length <= 0)
			{
				return string.Empty;
			}

			if (hasEscapes)
			{
				return builder.ToString();
			}

			return useCache
				? _scratch.GetKey(_chars, stringStartPos, length)
				: _chars.Substring(stringStartPos, length);
		}

		static int ParseHexByte(char hexByte)
		{
			if (hexByte >= '0' && hexByte <= '9')
			{
				return hexByte - (int)'0';
			}
			if (hexByte >= 'a' && hexByte <= 'f')
			{
				return 10 + hexByte - (int)'a';
			}
			if (hexByte >= 'A' && hexByte <= 'F')
			{
				return 10 + hexByte - (int)'A';
			}
			return 0;
		}

		object ParseNumber()
		{
			bool negative = false;
			bool floatingPoint = false;
			if (PeekChar() == '-')
			{
				negative = true;
				++_pos;
			}

			int numberStart = _pos;
			_pos = JsonScan.ScanNumber(_chars, _pos, _length, ref floatingPoint);

			// most numbers are read straight from the input. The rest, and everything that is
			// not quite a number, is read from its text as before.
			if (JsonNumber.TryRead(_chars, numberStart, _pos, negative, out var simple))
			{
				return simple;
			}

			return JsonNumber.ReadSlow(_chars, numberStart, _pos, negative, floatingPoint);
		}

		void EatWhitespace()
		{
			_pos = JsonScan.SkipWhiteSpace(_chars, _pos, _length);
		}

		char PeekChar()
		{
			return _chars[_pos];
		}

		char NextByte()
		{
			return _chars[_pos++];
		}

		bool ReadFalse()
		{
			if (_length - _pos < 5)
			{
				return false;
			}

			if ((_chars[_pos + 0] == 'f') &&
			   (_chars[_pos + 1] == 'a') &&
			   (_chars[_pos + 2] == 'l') &&
			   (_chars[_pos + 3] == 's') &&
			   (_chars[_pos + 4] == 'e'))
			{
				_pos += 5;
				return true;
			}
			return false;
		}

		bool ReadTrue()
		{
			if (_length - _pos < 4)
			{
				return false;
			}

			if ((_chars[_pos + 0] == 't') &&
			   (_chars[_pos + 1] == 'r') &&
			   (_chars[_pos + 2] == 'u') &&
			   (_chars[_pos + 3] == 'e'))
			{
				_pos += 4;
				return true;
			}
			return false;
		}

		bool ReadNull()
		{
			if (_length - _pos < 4)
			{
				return false;
			}

			if ((_chars[_pos + 0] == 'n') &&
			   (_chars[_pos + 1] == 'u') &&
			   (_chars[_pos + 2] == 'l') &&
			   (_chars[_pos + 3] == 'l'))
			{
				_pos += 4;
				return true;
			}
			return false;
		}

		TOKEN NextToken()
		{
			EatWhitespace();

			if (_pos >= _length)
			{
				return TOKEN.NONE;
			}

			switch (PeekChar())
			{
				case '{':
					return TOKEN.CURLY_OPEN;
				case '}':
					_pos++;
					return TOKEN.CURLY_CLOSE;
				case '[':
					return TOKEN.SQUARED_OPEN;
				case ']':
					_pos++;
					return TOKEN.SQUARED_CLOSE;
				case ',':
					_pos++;
					return TOKEN.COMMA;
				case '"':
					return TOKEN.STRING;
				case ':':
					return TOKEN.COLON;
				case '0':
				case '1':
				case '2':
				case '3':
				case '4':
				case '5':
				case '6':
				case '7':
				case '8':
				case '9':
				case '-':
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
}
