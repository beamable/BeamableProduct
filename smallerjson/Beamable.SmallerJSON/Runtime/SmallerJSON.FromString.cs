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

		public void Dispose()
		{
			JsonParseScratch.Return(_scratch);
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
