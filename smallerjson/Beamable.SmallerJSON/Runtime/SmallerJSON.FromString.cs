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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Beamable.Serialization.SmallerJSON
{

	struct StringBasedParser : IDisposable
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

		readonly string _chars;
		readonly int _length;
		int _pos;

		// how many arrays and objects are open. See JsonDepth.
		int _depth;

		// the stack the open containers collect their content on, the table of keys and the
		// builder for strings with escapes. See JsonParseScratch.
		// null once the parser was disposed, so that disposing it twice does not give the scratch
		// back a second time, when another parser may have it.
		JsonParseScratch _scratch;

		// the tape whose dictionary is being read, or null. An object inside it that has a
		// dictionary already is not read a second time. See JsonTape.GetDeferredObject.
		readonly JsonTape _handedOut;

		internal StringBasedParser(string jsonChars)
		{
			_chars = jsonChars;
			_depth = 0;
			_length = _chars.Length;

			// a byte order mark is not part of the document.
			_pos = _length > 0 && jsonChars[0] == '\uFEFF' ? 1 : 0;
			_scratch = JsonParseScratch.Rent();
			_handedOut = null;
		}

		/// <summary>
		/// A parser for the object at <paramref name="position"/>, for the dictionary that
		/// <paramref name="handedOut"/> gave for it.
		/// </summary>
		internal StringBasedParser(string jsonChars, int position, JsonTape handedOut)
		{
			_chars = jsonChars;
			_pos = position;
			_depth = 0;
			_length = _chars.Length;
			_scratch = JsonParseScratch.Rent();
			_handedOut = handedOut;
		}

		/// <summary>
		/// A parser that starts in the middle of the text, at a value that was found before.
		/// </summary>
		internal StringBasedParser(string jsonChars, int position)
		{
			_chars = jsonChars;
			_pos = position;
			_depth = 0;
			_length = _chars.Length;
			_scratch = JsonParseScratch.Rent();
			_handedOut = null;
		}

		/// <summary>
		/// A parser that starts in the middle of the text and works with a scratch that its
		/// caller rented. It must not be disposed: the scratch stays with the caller.
		/// </summary>
		internal StringBasedParser(string jsonChars, int position, JsonParseScratch borrowed)
		{
			_chars = jsonChars;
			_pos = position;
			_depth = 0;
			_length = _chars.Length;
			_scratch = borrowed;
			_handedOut = null;
		}

		/// <summary>
		/// An array or an object opens.
		/// </summary>
		void Enter()
		{
			if (++_depth > JsonDepth.Max)
			{
				JsonDepth.ThrowTooDeepToRead();
			}
		}

		public void Dispose()
		{
			JsonParseScratch.Return(_scratch);
			_scratch = null;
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
					Enter();
					TapeObject(tape);
					--_depth;
					break;
				case TOKEN.SQUARED_OPEN:
					Enter();
					TapeArray(tape);
					--_depth;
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
			int node = tape.AddObject(_pos);
			int count = 0;

			// a name that is there twice has to be known, because a search finds the first one
			// only. Names are told apart roughly by a bit each; two names with the same bit are
			// compared.
			const int LinearNameCheckLimit = 16;
			ulong namesSeen = 0;
			HashSet<string> wideNames = null;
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
							else if (count >= LinearNameCheckLimit)
							{
								if (wideNames == null)
								{
									wideNames = new HashSet<string>(StringComparer.Ordinal);
									for (int previous = tape.FirstChild(node); previous < nameNode; previous = tape.Next(previous + 1))
									{
										wideNames.Add(tape.GetString(previous));
									}
								}

								repeatedNames = !wideNames.Add(tape.GetString(nameNode));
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

		/// <summary>
		/// Read the object the parser stands at, for the dictionary that was handed out for it.
		/// The object itself is read; the objects inside it that have a dictionary are not.
		/// </summary>
		/// <summary>
		/// Where in the text the parser stands.
		/// </summary>
		internal int Position => _pos;

		internal IDictionary<string, object> ParseHandedOutObject()
		{
			Enter();
			var parsedObject = ParseObject();
			--_depth;
			return parsedObject;
		}

		/// <summary>
		/// Read an object inside the one a dictionary was handed out for. An object that has
		/// a dictionary already is not read: that dictionary takes its place. An object that has
		/// none gets the one that is made here.
		/// </summary>
		object ParseObjectOfHandedOut()
		{
			int start = _pos;
			var known = _handedOut.FindHandedOut(start);
			if (known != null)
			{
				SkipByToken(TOKEN.CURLY_OPEN);
				return known;
			}

			Enter();
			var parsedObject = ParseObject() as ArrayDict;
			--_depth;
			if (parsedObject != null)
			{
				_handedOut.RememberParsed(parsedObject, start);
			}

			return parsedObject;
		}

		/// <summary>
		/// Go past the value the parser stands at, with the same steps as <see cref="ParseByToken"/>.
		/// </summary>
		void SkipByToken(TOKEN token)
		{
			switch (token)
			{
				case TOKEN.STRING:
					SkipString();
					break;
				case TOKEN.NUMBER:
					bool floatingPoint = false;
					if (PeekChar() == '-')
					{
						++_pos;
					}

					_pos = JsonScan.ScanNumber(_chars, _pos, _length, ref floatingPoint);
					break;
				case TOKEN.CURLY_OPEN:
					Enter();
					SkipObject();
					--_depth;
					break;
				case TOKEN.SQUARED_OPEN:
					Enter();
					SkipArray();
					--_depth;
					break;
			}
		}

		void SkipObject()
		{
			// ditch opening brace
			_pos++;

			while (true)
			{
				switch (NextToken())
				{
					case TOKEN.NONE:
						return;
					case TOKEN.COMMA:
						continue;
					case TOKEN.CURLY_CLOSE:
						return;
					default:
						SkipString();
						if (NextToken() != TOKEN.COLON)
						{
							return;
						}

						// ditch the colon
						_pos++;
						SkipByToken(NextToken());
						break;
				}
			}
		}

		void SkipArray()
		{
			// ditch opening bracket
			_pos++;

			while (true)
			{
				TOKEN nextToken = NextToken();
				switch (nextToken)
				{
					case TOKEN.NONE:
					case TOKEN.COLON:
						return;
					case TOKEN.COMMA:
						continue;
					case TOKEN.SQUARED_CLOSE:
						return;
					default:
						SkipByToken(nextToken);
						break;
				}
			}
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
				{
					if (_handedOut != null)
					{
						return ParseObjectOfHandedOut();
					}

					Enter();
					var parsedObject = ParseObject();
					--_depth;
					return parsedObject;
				}
				case TOKEN.SQUARED_OPEN:
				{
					Enter();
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
								// the two halves of a surrogate pair are two escapes, and two chars.
								builder.Append((char)accum);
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
