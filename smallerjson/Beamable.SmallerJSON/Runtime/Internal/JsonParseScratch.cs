using System;
using System.Collections.Generic;
using System.Text;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// The working memory of one parse, kept for each thread and used again by the next parse on
	/// that thread:
	/// <list type="bullet">
	/// <item>a stack that the members of the objects and the elements of the arrays are collected
	/// on while their container is open. When the container closes, its arrays are made at the
	/// exact size, so nothing grows and nothing is left half empty;</item>
	/// <item>a table of the object keys seen lately. Documents repeat their keys, and so do the
	/// documents that follow, so most keys are found here and need no new string;</item>
	/// <item>the builder that strings with escapes are put together in.</item>
	/// </list>
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	internal sealed class JsonParseScratch
	{
		[ThreadStatic]
		private static JsonParseScratch _cached;

		private const int InitialStackSize = 64;

		// a parse that needed more than this gives its stack back to the garbage collector.
		private const int MaxRetainedStackSize = 16 * 1024;
		private const int MaxRetainedBuilderCapacity = 8 * 1024;

		// must be a power of two.
		private const int KeySlots = 256;
		private const int MaxCachedKeyLength = 32;

		private string[] _keys = new string[InitialStackSize];
		private object[] _values = new object[InitialStackSize];
		private int _count;
		private int _highWater;
		private StringBuilder _builder;
		private readonly string[] _keyTable = new string[KeySlots];

		/// <summary>
		/// Take the scratch of this thread. Give it back with <see cref="Return"/>. A parse that
		/// starts while another one on the same thread is still running gets a new one.
		/// </summary>
		public static JsonParseScratch Rent()
		{
			var scratch = _cached;
			if (scratch == null)
			{
				return new JsonParseScratch();
			}

			_cached = null;
			return scratch;
		}

		public static void Return(JsonParseScratch scratch)
		{
			if (scratch == null)
			{
				return;
			}

			scratch.Reset();
			_cached = scratch;
		}

		/// <summary>
		/// The number of entries on the stack. A container remembers it when it opens.
		/// </summary>
		public int Count => _count;

		/// <summary>
		/// The builder for a string with escapes. It may hold the text of an earlier string.
		/// </summary>
		public StringBuilder Builder => _builder ?? (_builder = new StringBuilder());

		public void Push(string key, object value)
		{
			if (_count == _values.Length)
			{
				Grow();
			}

			_keys[_count] = key;
			_values[_count] = value;
			++_count;
		}

		public void Push(object value)
		{
			if (_count == _values.Length)
			{
				Grow();
			}

			_values[_count] = value;
			++_count;
		}

		/// <summary>
		/// Forget the entries from <paramref name="start"/> on: the container that put them there
		/// could not be read.
		/// </summary>
		public void Drop(int start)
		{
			NoteHighWater();
			_count = start;
		}

		/// <summary>
		/// Take the entries from <paramref name="start"/> on off the stack, as an object.
		/// </summary>
		public ArrayDict PopObject(int start)
		{
			int size = _count - start;
			NoteHighWater();
			_count = start;
			if (size == 0)
			{
				return new ArrayDict(Array.Empty<string>(), Array.Empty<object>(), 0);
			}

			var keys = new string[size];
			var values = new object[size];
			Array.Copy(_keys, start, keys, 0, size);
			Array.Copy(_values, start, values, 0, size);
			return new ArrayDict(keys, values, size);
		}

		/// <summary>
		/// Take the entries from <paramref name="start"/> on off the stack, as an array.
		/// </summary>
		public List<object> PopArray(int start)
		{
			int size = _count - start;
			NoteHighWater();
			_count = start;
			var list = new List<object>(size);
			for (int i = start, end = start + size; i < end; ++i)
			{
				list.Add(_values[i]);
			}

			return list;
		}

		/// <summary>
		/// The value at <paramref name="index"/> of the stack.
		/// </summary>
		public object ValueAt(int index)
		{
			return _values[index];
		}

		/// <summary>
		/// Get the text of an object key as a string, from the table when it is there.
		/// </summary>
		public string GetKey(string chars, int start, int length)
		{
			if (length > MaxCachedKeyLength)
			{
				return chars.Substring(start, length);
			}

			uint hash = (uint)length;
			for (int i = start, end = start + length; i < end; ++i)
			{
				hash = (hash ^ chars[i]) * 16777619u;
			}

			int slot = (int)((hash ^ (hash >> 16)) & (KeySlots - 1));
			string cached = _keyTable[slot];
			if (cached != null && cached.Length == length && string.CompareOrdinal(cached, 0, chars, start, length) == 0)
			{
				return cached;
			}

			cached = chars.Substring(start, length);
			_keyTable[slot] = cached;
			return cached;
		}

		/// <summary>
		/// Get the text of an object key as a string, from the table when it is there. The bytes
		/// must all be ASCII.
		/// </summary>
		public string GetAsciiKey(byte[] bytes, int start, int length)
		{
			if (length > MaxCachedKeyLength)
			{
				return Encoding.ASCII.GetString(bytes, start, length);
			}

			uint hash = (uint)length;
			for (int i = start, end = start + length; i < end; ++i)
			{
				hash = (hash ^ bytes[i]) * 16777619u;
			}

			int slot = (int)((hash ^ (hash >> 16)) & (KeySlots - 1));
			string cached = _keyTable[slot];
			if (cached != null && cached.Length == length)
			{
				int i = 0;
				while (i < length && cached[i] == bytes[start + i])
				{
					++i;
				}

				if (i == length)
				{
					return cached;
				}
			}

			cached = Encoding.ASCII.GetString(bytes, start, length);
			_keyTable[slot] = cached;
			return cached;
		}

		private void NoteHighWater()
		{
			if (_count > _highWater)
			{
				_highWater = _count;
			}
		}

		private void Grow()
		{
			int capacity = _values.Length * 2;
			Array.Resize(ref _keys, capacity);
			Array.Resize(ref _values, capacity);
		}

		private void Reset()
		{
			NoteHighWater();
			if (_values.Length > MaxRetainedStackSize)
			{
				_keys = new string[InitialStackSize];
				_values = new object[InitialStackSize];
			}
			else
			{
				// the values belong to the caller now. Holding on to them here would keep the
				// last document alive for as long as the thread lives.
				Array.Clear(_keys, 0, _highWater);
				Array.Clear(_values, 0, _highWater);
			}

			_count = 0;
			_highWater = 0;
			if (_builder != null)
			{
				int used = _builder.Length;
				if (_builder.Capacity > MaxRetainedBuilderCapacity)
				{
					_builder = null;
				}
				else if (used > 0)
				{
					// the builder still holds the last string with an escape that was read, which
					// may be a password or a token. It is written over, so that it does not stay
					// in memory for as long as the thread lives.
					_builder.Length = 0;
					_builder.Append('\0', used);
					_builder.Length = 0;
				}
			}
		}
	}
}
