// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System;
using System.Collections;
using System.Collections.Generic;
using TKey = System.String;
using TValue = System.Object;

namespace Beamable.Serialization.SmallerJSON
{
	public class ArrayDict : IDictionary<TKey, TValue>, IDictionary
	{
		TKey[] _keys;
		TValue[] _values;
		int _size;
		// The tape that handed this dictionary out, while the members are still to be read from
		// the text of its document. See JsonTape.GetDeferredObject. It is written last, and read
		// first, so that a thread that finds it null finds the members too.
		volatile JsonTape _deferred;

		// where the object starts in the text. It stays after the members were read: the tape
		// finds the dictionary by it.
		int _deferredStart;

		internal ArrayDict(JsonTape source, int start)
		{
			_deferred = source;
			_deferredStart = start;
		}

		internal int DeferredStart
		{
			get { return _deferredStart; }
			set { _deferredStart = value; }
		}

		internal bool IsDeferred
		{
			get { return _deferred != null; }
		}

		internal bool IsDeferredObject(JsonTape source, int start)
		{
			return ReferenceEquals(_deferred, source) && _deferredStart == start;
		}

		void EnsureMaterialized()
		{
			var source = _deferred;
			if (source != null)
			{
				source.Materialize(this);
			}
		}

		/// <summary>
		/// Take the members of <paramref name="parsed"/>, which was read from the text for this
		/// dictionary. The tape calls this, one dictionary at a time.
		/// </summary>
		internal void Fill(ArrayDict parsed)
		{
			if (parsed == null)
			{
				_keys = new TKey[DefaultCapacity];
				_values = new TValue[DefaultCapacity];
				_size = 0;
			}
			else
			{
				_keys = parsed._keys;
				_values = parsed._values;
				_size = parsed._size;
				_keyState = parsed._keyState;
			}

			_deferred = null;
		}

		// what is known about the keys: see HasRepeatedKeys.
		byte _keyState;
		const byte KeysNotChecked = 0;
		const byte KeysAllDifferent = 1;
		const byte KeysRepeat = 2;

		const int DefaultCapacity = 4;

		public ArrayDict()
		{
			_keys = new TKey[DefaultCapacity];
			_values = new TValue[DefaultCapacity];
		}

		/// <summary>
		/// Make an ArrayDict of arrays that are already filled. The arrays belong to the ArrayDict
		/// from here on. The parsers use this: they know the members of an object before they make it.
		/// </summary>
		internal ArrayDict(TKey[] keys, TValue[] values, int size)
		{
			_keys = keys;
			_values = values;
			_size = size;
		}

		/// <summary>
		/// Construct an ArrayDict from a regular Dictionary, or any other class
		/// that conforms to the IDictionary interface. This produces a shallow
		/// copy of the original dictionary.
		/// </summary>
		/// <param name="dictionary">Source dictionary to copy.</param>
		public ArrayDict(IDictionary<TKey, TValue> dictionary) : this()
		{
			if (dictionary == null) return;
			foreach (var kvp in dictionary)
			{
				this[kvp.Key] = kvp.Value;
			}
		}

		/// <summary>
		/// TODO: The jsonpath won't accept fields with JSON protected characters, like dots, or array brackets.
		/// </summary>
		/// <param name="jsonPath"></param>
		/// <returns></returns>
		/// <exception cref="Exception"></exception>
		public object JsonPath(string jsonPath)
		{
			object Resolve(string key)
			{
				return this[key];
			}

			var buffer = "";
			for (var i = 0; i < jsonPath.Length; i++)
			{
				var c = jsonPath[i];

				switch (c)
				{
					case '.': // object access
						var currentObject = Resolve(buffer);
						switch (currentObject)
						{
							case ArrayDict subDict:
								try
								{
									var subValue = subDict.JsonPath(jsonPath.Substring(i + 1)); // advance past dot.
									if (subValue == null)
									{
										buffer += c;
									}
									else
									{
										return subValue;
									}
								}
								catch
								{
									// it failed, so try and recover...
									buffer += c;
								}
								break;
							case null: // its possible that the field itself includes a . character.
								buffer += c;
								break;
							default:
								throw new Exception("Invalid json path. No object found.");
						}
						break;
					case '[': // array access
							  // consume index.
						var closeIndex = jsonPath.IndexOf("]", i);
						var intStr = jsonPath.Substring(i + 1, closeIndex - (i + 1));
						if (!int.TryParse(intStr, out var index))
						{
							throw new Exception("Invalid json path. Invalid index string.");
						}

						i += intStr.Length + 1;

						var currentArray = Resolve(buffer);
						switch (currentArray)
						{
							case IList list:
								var elem = list[index];
								// at the end of the buffer, just return it, other wise, it must be an arraydict...
								if (i == jsonPath.Length - 1)
								{
									return elem;
								}
								else if (jsonPath[i + 1] == '.')
								{
									return ((ArrayDict)elem).JsonPath(jsonPath.Substring(i + 2));
								}
								else
								{
									throw new Exception("Invalid json path. No array found.");
								}

							default:
								throw new Exception("Invalid json path. No array found.");
						}

					default:  // buffer buildout
						buffer += c;
						break;
				}
			}

			return Resolve(buffer);

		}

		public void Add(TKey key, TValue value)
		{
			EnsureMaterialized();
			for (int i = 0; i < _size; ++i)
			{
				if (string.Equals(key, _keys[i], StringComparison.Ordinal))
				{
					_values[i] = value;
					return;
				}
			}

			GrowIfNeeded(1);
			_keys[_size] = key;
			_values[_size] = value;
			++_size;
		}

		/// <summary>
		/// Check if a key is there more than once. <see cref="AddUnchecked"/> and the parsers can
		/// make such an ArrayDict; a lookup then gives the value of the first of the entries.
		/// The answer is kept until the entries change.
		/// </summary>
		internal bool HasRepeatedKeys()
		{
			EnsureMaterialized();
			if (_keyState == KeysNotChecked)
			{
				_keyState = FindRepeatedKey() ? KeysRepeat : KeysAllDifferent;
			}

			return _keyState == KeysRepeat;
		}

		// up to this many keys each one is compared with the ones before it. Past it that takes
		// too long: a thousand keys are half a million comparisons, and an object can have more.
		const int LinearKeyCheckLimit = 16;

		bool FindRepeatedKey()
		{
			if (_size > LinearKeyCheckLimit)
			{
				var seen = new HashSet<TKey>(StringComparer.Ordinal);
				for (int i = 0; i < _size; ++i)
				{
					if (!seen.Add(_keys[i]))
					{
						return true;
					}
				}

				return false;
			}

			for (int i = 1; i < _size; ++i)
			{
				TKey key = _keys[i];
				for (int j = 0; j < i; ++j)
				{
					TKey other = _keys[j];
					if ((object)key == other)
					{
						return true;
					}

					if (key != null && other != null && key.Length == other.Length && string.Equals(key, other, StringComparison.Ordinal))
					{
						return true;
					}
				}
			}

			return false;
		}

		/// <summary>
		/// The keys are known to be all different: whoever made the entries checked.
		/// </summary>
		internal void MarkKeysAllDifferent()
		{
			_keyState = KeysAllDifferent;
		}

		public void AddUnchecked(TKey key, TValue value)
		{
			EnsureMaterialized();
			_keyState = KeysNotChecked;
			GrowIfNeeded(1);
			_keys[_size] = key;
			_values[_size] = value;
			++_size;
		}

		void GrowIfNeeded(int newCount)
		{
			int minimumSize = _size + newCount;
			if (minimumSize > _keys.Length)
			{
				int capacity = System.Math.Max(System.Math.Max(_keys.Length * 2, DefaultCapacity), minimumSize);
				var newKeys = new TKey[capacity];
				Array.Copy(_keys, newKeys, _size);
				_keys = newKeys;

				var newValues = new TValue[capacity];
				Array.Copy(_values, newValues, _size);
				_values = newValues;
			}
		}

		#region IDictionary implementation
		public bool ContainsKey(TKey key)
		{
			EnsureMaterialized();
			for (int i = 0; i < _size; ++i)
			{
				if (string.Equals(key, _keys[i], StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}
		public bool Remove(TKey key)
		{
			EnsureMaterialized();
			for (int i = 0; i < _size; ++i)
			{
				if (string.Equals(key, _keys[i], StringComparison.Ordinal))
				{
					--_size;

					// keys that were all different still are. Keys of which one was there twice
					// may be all different now.
					if (_keyState == KeysRepeat)
					{
						_keyState = KeysNotChecked;
					}

					_keys[i] = _keys[_size];
					_values[i] = _values[_size];
					return true;
				}
			}

			return false;
		}
		public bool TryGetValue(TKey key, out TValue value)
		{
			EnsureMaterialized();
			for (int i = 0; i < _size; ++i)
			{
				if (string.Equals(key, _keys[i], StringComparison.Ordinal))
				{
					value = _values[i];
					return true;
				}
			}

			value = default(TValue);
			return false;
		}
		/// <summary>
		/// Get the value of a key as text. A string is given as it is. A number or a bool is given
		/// as its text, written the invariant way. Anything else, and null, is not text.
		/// </summary>
		/// <returns>true when the key is there and its value is a string, a number or a bool</returns>
		public bool TryGetString(TKey key, out string value)
		{
			if (TryGetValue(key, out var raw))
			{
				switch (raw)
				{
					case string text:
						value = text;
						return true;
					case bool flag:
						value = flag ? "true" : "false";
						return true;
					case long whole:
						value = whole.ToString(System.Globalization.CultureInfo.InvariantCulture);
						return true;
					case double fraction:
						value = fraction.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
						return true;
					case int _:
					case uint _:
					case ulong _:
					case short _:
					case ushort _:
					case byte _:
					case sbyte _:
					case float _:
					case decimal _:
						value = Convert.ToString(raw, System.Globalization.CultureInfo.InvariantCulture);
						return true;
				}
			}

			value = null;
			return false;
		}

		/// <summary>
		/// Get the value of a key as a whole number. A number without a fraction is given as it
		/// is, and a string is read as a number, the invariant way.
		/// </summary>
		/// <returns>true when the key is there and its value is a whole number that fits a long</returns>
		public bool TryGetLong(TKey key, out long value)
		{
			if (TryGetValue(key, out var raw))
			{
				switch (raw)
				{
					case long whole:
						value = whole;
						return true;
					case int small:
						value = small;
						return true;
					case ulong large:
						// the parser gives a ulong only for a number that does not fit. A caller can add any.
						if (large <= long.MaxValue)
						{
							value = (long)large;
							return true;
						}

						break;
					case double fraction:
						// 2^63 itself does not fit, and as a double it is the first value that does not.
						if (fraction >= -9223372036854775808d && fraction < 9223372036854775808d && Math.Floor(fraction) == fraction)
						{
							value = (long)fraction;
							return true;
						}

						break;
					case string text:
						return long.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value);
				}
			}

			value = 0;
			return false;
		}

		/// <summary>
		/// Get the value of a key as a number. A string is read as a number, the invariant way.
		/// </summary>
		/// <returns>true when the key is there and its value is a number</returns>
		public bool TryGetDouble(TKey key, out double value)
		{
			if (TryGetValue(key, out var raw))
			{
				switch (raw)
				{
					case double fraction:
						value = fraction;
						return true;
					case long whole:
						value = whole;
						return true;
					case ulong large:
						// a whole number above long.MaxValue. It was a double here before the parser kept it whole.
						value = large;
						return true;
					case int small:
						value = small;
						return true;
					case float single:
						value = single;
						return true;
					case string text:
						return double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
				}
			}

			value = 0;
			return false;
		}

		/// <summary>
		/// Get the value of a key as a bool.
		/// </summary>
		/// <returns>true when the key is there and its value is <c>true</c> or <c>false</c></returns>
		public bool TryGetBool(TKey key, out bool value)
		{
			if (TryGetValue(key, out var raw) && raw is bool flag)
			{
				value = flag;
				return true;
			}

			value = false;
			return false;
		}

		/// <summary>
		/// Get the value of a key as a JSON object.
		/// </summary>
		/// <returns>true when the key is there and its value is an object</returns>
		public bool TryGetObject(TKey key, out ArrayDict value)
		{
			if (TryGetValue(key, out var raw) && raw is ArrayDict dict)
			{
				value = dict;
				return true;
			}

			value = null;
			return false;
		}

		/// <summary>
		/// Get the value of a key as a JSON array.
		/// </summary>
		/// <returns>true when the key is there and its value is an array</returns>
		public bool TryGetList(TKey key, out IList value)
		{
			if (TryGetValue(key, out var raw) && raw is IList list && !(raw is string))
			{
				value = list;
				return true;
			}

			value = null;
			return false;
		}

		public TValue this[TKey key]
		{
			get
			{
				TryGetValue(key, out var value);
				return value;
			}
			set
			{
				Add(key, value);
			}
		}
		public ICollection<TKey> Keys
		{
			get
			{
				EnsureMaterialized();
				var result = new TKey[_size];
				Array.Copy(_keys, result, _size);
				return result;
			}
		}
		public ICollection<TValue> Values
		{
			get
			{
				EnsureMaterialized();
				var result = new TValue[_size];
				Array.Copy(_values, result, _size);
				return result;
			}
		}
		#endregion
		#region ICollection implementation
		public void Add(KeyValuePair<TKey, TValue> item)
		{
			Add(item.Key, item.Value);
		}
		public void Clear()
		{
			EnsureMaterialized();
			_keyState = KeysNotChecked;
			_size = 0;
		}
		public bool Contains(KeyValuePair<TKey, TValue> item)
		{
			throw new NotImplementedException();
		}
		public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
		{
			throw new NotImplementedException();
		}
		public bool Remove(KeyValuePair<TKey, TValue> item)
		{
			throw new NotImplementedException();
		}
		public int Count
		{
			get
			{
				EnsureMaterialized();
				return _size;
			}
		}
		public bool IsReadOnly
		{
			get
			{
				return false;
			}
		}
		#endregion

		/// <summary>
		/// The key of the entry at <paramref name="index"/>, in the order the entries were added.
		/// With <see cref="ValueAt"/> and <see cref="Count"/> this walks the entries without an
		/// enumerator and without a search for each key.
		/// </summary>
		public TKey KeyAt(int index)
		{
			EnsureMaterialized();
			if ((uint)index >= (uint)_size)
			{
				throw new ArgumentOutOfRangeException(nameof(index));
			}

			return _keys[index];
		}

		/// <summary>
		/// The value of the entry at <paramref name="index"/>. See <see cref="KeyAt"/>.
		/// </summary>
		public TValue ValueAt(int index)
		{
			EnsureMaterialized();
			if ((uint)index >= (uint)_size)
			{
				throw new ArgumentOutOfRangeException(nameof(index));
			}

			return _values[index];
		}

		#region IEnumerable implementation
		public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator()
		{
			return new Enumerator(this);
		}
		#endregion
		#region IEnumerable implementation
		IEnumerator IEnumerable.GetEnumerator()
		{
			return new Enumerator(this);
		}
		#endregion

		#region IDictionary implementation

		bool IDictionary.IsFixedSize { get { return false; } }
		bool IDictionary.IsReadOnly { get { return false; } }
		int ICollection.Count { get { return Count; } }
		bool ICollection.IsSynchronized { get { return false; } }
		object ICollection.SyncRoot { get { return this; } }

		ICollection IDictionary.Keys
		{
			get
			{
				EnsureMaterialized();
				var result = new TKey[_size];
				Array.Copy(_keys, result, _size);
				return result;
			}
		}

		ICollection IDictionary.Values
		{
			get
			{
				EnsureMaterialized();
				var result = new TValue[_size];
				Array.Copy(_values, result, _size);
				return result;
			}
		}

		object IDictionary.this[object key]
		{
			get
			{
				var typedKey = key as TKey;
				return typedKey != null ? this[typedKey] : null;
			}
			set
			{
				Add((TKey)key, value);
			}
		}

		void IDictionary.Add(object key, object value)
		{
			Add((TKey)key, value);
		}

		void IDictionary.Clear()
		{
			Clear();
		}

		IDictionaryEnumerator IDictionary.GetEnumerator()
		{
			return new Enumerator(this);
		}

		bool IDictionary.Contains(object key)
		{
			var typedKey = key as TKey;
			return typedKey != null && ContainsKey(typedKey);
		}

		void IDictionary.Remove(object key)
		{
			var typedKey = key as TKey;
			if (typedKey != null)
			{
				Remove(typedKey);
			}
		}

		void ICollection.CopyTo(Array array, int index)
		{
			throw new NotImplementedException();
		}
		#endregion

		public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>, IDictionaryEnumerator
		{
			readonly ArrayDict _dict;
			int _index;

			internal Enumerator(ArrayDict dict)
			{
				dict.EnsureMaterialized();
				_dict = dict;
				_index = -1;
			}

			#region IEnumerator implementation
			public bool MoveNext()
			{
				if (_index + 1 < _dict._size)
				{
					++_index;
					return true;
				}

				return false;
			}
			public void Reset()
			{
				_index = -1;
			}
			object IEnumerator.Current
			{
				get
				{
					return new KeyValuePair<TKey, TValue>(_dict._keys[_index], _dict._values[_index]);
				}
			}
			#endregion
			#region IDisposable implementation
			public void Dispose()
			{
			}
			#endregion
			#region IEnumerator implementation
			public KeyValuePair<TKey, TValue> Current
			{
				get
				{
					return new KeyValuePair<TKey, TValue>(_dict._keys[_index], _dict._values[_index]);
				}
			}
			#endregion

			#region IDictionaryEnumerator implementation
			object IDictionaryEnumerator.Key
			{
				get
				{
					return _dict._keys[_index];
				}
			}

			object IDictionaryEnumerator.Value
			{
				get
				{
					return _dict._values[_index];
				}
			}

			DictionaryEntry IDictionaryEnumerator.Entry
			{
				get
				{
					return new DictionaryEntry(_dict._keys[_index], _dict._values[_index]);
				}
			}
			#endregion
		}
	}
}

