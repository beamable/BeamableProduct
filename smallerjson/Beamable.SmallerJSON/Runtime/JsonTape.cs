using System;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// What a place on a <see cref="JsonTape"/> holds.
	/// </summary>
	public enum JsonTapeKind
	{
		Null = 0,
		True = 1,
		False = 2,
		Number = 3,
		String = 4,
		Array = 5,
		Object = 6
	}

	/// <summary>
	/// A JSON document as a flat list of its values, for reading a document without building the
	/// tree of dictionaries and lists that <see cref="Json.Deserialize(string)"/> gives.
	///
	/// Each value of the document has a number, its node. The document itself is
	/// <see cref="Root"/>. The tape only remembers where each value is in the text: a number is
	/// read, and a string is made, when it is asked for, so a value nobody asks for costs nothing
	/// more. An object keeps its members as pairs of nodes, the name (a string) and then the
	/// value; <see cref="FindMember"/> finds a value by its name.
	///
	/// The tape reads the same text the same way as <see cref="Json.Deserialize(string)"/>, broken
	/// text included: <see cref="ToObject"/> gives for every node the value the tree has in that
	/// place.
	///
	/// A tape is taken with <see cref="Parse"/> and given back with <see cref="Dispose"/>, after
	/// which it must not be used: every method then throws. The memory that holds the nodes is
	/// used again by the next tape on the same thread, but the tape object is not, so a tape that
	/// was given back can never be mistaken for a later one.
	/// It is not safe to use from more than one thread at a time.
	/// </summary>
	public sealed class JsonTape : IDisposable
	{
		/// <summary>
		/// The node of the document itself.
		/// </summary>
		public const int Root = 0;

		internal const int KindMask = 7;

		// one more thing that is known about a node, kept beside its kind:
		// a string that ends with its quote and has no escapes, so its text is its value;
		internal const int SimpleString = 8;
		// a number with a character that is not a digit;
		internal const int Fraction = 8;
		// an object that has, or may have, the same name twice.
		internal const int RepeatedNames = 8;

		// for each node: kind and flag, where it starts in the text, where it ends (for an object
		// or an array: how many members or elements it has), and the node after it.
		private const int Slots = 4;
		private const int InitialNodes = 64;

		// a tape that grew larger than this gives its memory back to the garbage collector.
		private const int MaxRetainedSlots = 256 * 1024;

		// the array of the last tape that was given back on this thread. Only the array is kept:
		// a tape that is given back twice, or used after it was given back, would otherwise be
		// the same object as the tape of the next document.
		[ThreadStatic]
		private static int[] _cachedSlots;

		private string _json;
		private int[] _slots;
		private int _count;

		private JsonTape() { }

		/// <summary>
		/// Read <paramref name="json"/>. Text that is null, empty or not JSON gives a tape whose
		/// root is <see cref="JsonTapeKind.Null"/>.
		/// </summary>
		public static JsonTape Parse(string json)
		{
			var tape = new JsonTape();
			var slots = _cachedSlots;
			if (slots == null)
			{
				slots = new int[InitialNodes * Slots];
			}
			else
			{
				_cachedSlots = null;
			}

			tape._slots = slots;
			tape._json = json;
			if (json == null)
			{
				tape.Add((int)JsonTapeKind.Null, 0, 0);
				return tape;
			}

			try
			{
				using (var parser = new StringBasedParser(json))
				{
					parser.WriteTape(tape);
				}
			}
			catch
			{
				// the text is nested too deep. The array still goes back for the next tape.
				tape.Dispose();
				throw;
			}

			return tape;
		}

		/// <summary>
		/// Give the tape back. It must not be used after this: every method then throws a
		/// <see cref="NullReferenceException"/>. Giving it back a second time does nothing.
		/// </summary>
		public void Dispose()
		{
			var slots = _slots;
			if (slots == null)
			{
				return;
			}

			_slots = null;
			_json = null;
			_count = 0;
			if (slots.Length <= MaxRetainedSlots && _cachedSlots == null)
			{
				_cachedSlots = slots;
			}
		}

		internal int Add(int kindAndFlag, int start, int end)
		{
			int node = _count;
			int at = node * Slots;
			if (at + Slots > _slots.Length)
			{
				Array.Resize(ref _slots, _slots.Length * 2);
			}

			_slots[at] = kindAndFlag;
			_slots[at + 1] = start;
			_slots[at + 2] = end;
			_slots[at + 3] = node + 1;
			_count = node + 1;
			return node;
		}

		/// <summary>
		/// An object or an array has ended: note how much it holds and where the next value starts.
		/// </summary>
		internal void Close(int node, int count, bool repeatedNames)
		{
			int at = node * Slots;
			if (repeatedNames)
			{
				_slots[at] |= RepeatedNames;
			}

			_slots[at + 2] = count;
			_slots[at + 3] = _count;
		}

		/// <summary>
		/// An object or an array could not be read. The parser gives null for it, so its node and
		/// everything in it is replaced with a null.
		/// </summary>
		internal void Fail(int node)
		{
			_count = node;
			Add((int)JsonTapeKind.Null, _slots[node * Slots + 1], 0);
		}

		/// <summary>
		/// Check if a member of the object that is being read has the same name as the one at
		/// <paramref name="nameNode"/>, which is the last one so far. All names are simple strings.
		/// </summary>
		internal bool HasNameBefore(int objectNode, int nameNode)
		{
			int start = _slots[nameNode * Slots + 1] + 1;
			int length = _slots[nameNode * Slots + 2] - start - 1;
			int name = objectNode + 1;
			while (name < nameNode)
			{
				int otherStart = _slots[name * Slots + 1] + 1;
				int otherLength = _slots[name * Slots + 2] - otherStart - 1;
				if (otherLength == length && string.CompareOrdinal(_json, start, _json, otherStart, length) == 0)
				{
					return true;
				}

				name = _slots[(name + 1) * Slots + 3];
			}

			return false;
		}

		/// <summary>
		/// Get a dictionary that reads this object from its source text on first use.
		/// The dictionary keeps working after the tape is disposed.
		/// </summary>
		public ArrayDict GetDeferredObject(int node)
		{
			return KindOf(node) == JsonTapeKind.Object
				? new ArrayDict(_json, _slots[node * Slots + 1])
				: null;
		}

		/// <summary>
		/// Whether the dictionary still represents this object directly from the source text.
		/// </summary>
		public bool UsesSourceObject(int node, System.Collections.Generic.IDictionary<string, object> dictionary)
		{
			// a tape of no text has no object that a dictionary could stand for. Without this
			// check, every dictionary that is not deferred would look like the object at offset 0.
			return _json != null && dictionary is ArrayDict arrayDict && arrayDict.IsDeferredObject(_json, _slots[node * Slots + 1]);
		}

		/// <summary>
		/// What the value at <paramref name="node"/> is.
		/// </summary>
		public JsonTapeKind KindOf(int node)
		{
			return (JsonTapeKind)(_slots[node * Slots] & KindMask);
		}

		/// <summary>
		/// How many elements the array at <paramref name="node"/> has, or how many members the
		/// object has. Zero for every other kind.
		/// </summary>
		public int CountOf(int node)
		{
			int at = node * Slots;
			return (_slots[at] & KindMask) >= (int)JsonTapeKind.Array ? _slots[at + 2] : 0;
		}

		/// <summary>
		/// The first node inside the array or object at <paramref name="node"/>: the first element
		/// of an array, the name of the first member of an object. Go on with <see cref="Next"/>,
		/// and stop by counting to <see cref="CountOf"/> (twice that for an object, which has a
		/// name and a value for each member): the node after the last one belongs to something else.
		/// </summary>
		public int FirstChild(int node)
		{
			return node + 1;
		}

		/// <summary>
		/// The node after the value at <paramref name="node"/> and everything inside it.
		/// </summary>
		public int Next(int node)
		{
			return _slots[node * Slots + 3];
		}

		/// <summary>
		/// Find the value of the member called <paramref name="name"/> in the object at
		/// <paramref name="objectNode"/>. When the name is there more than once, the first one is
		/// found, as in the tree.
		/// </summary>
		/// <param name="objectNode">The object. Any other kind of node has no members.</param>
		/// <param name="name">The name to look for.</param>
		/// <param name="hint">
		/// Where to start looking. Give a variable that is zero before the first search in an
		/// object and is used for that object only: it is set to the member after the one that was
		/// found, so asking for the members in the order of the text finds each one at once.
		/// A hint that comes from another object makes the search miss members or find a member
		/// of an object inside this one; it does not make the search run forever.
		/// </param>
		/// <returns>The node of the value, or -1 when there is no such member.</returns>
		public int FindMember(int objectNode, string name, ref int hint)
		{
			int at = objectNode * Slots;
			int kind = _slots[at];
			if ((kind & KindMask) != (int)JsonTapeKind.Object || name == null)
			{
				return -1;
			}

			if (_slots[at + 2] == 0)
			{
				return -1;
			}

			int first = objectNode + 1;
			int end = _slots[at + 3];

			// with a name that is there twice the search has to start at the top to find the first.
			int from = (kind & RepeatedNames) == 0 && hint > first && hint < end ? hint : first;
			int nameNode = from;

			// the search goes around once, so it looks at each member once. Counting the members
			// ends it also when the hint is not the name of a member of this object: from such a
			// place the steps may never come back to where they started.
			int remaining = _slots[at + 2];
			do
			{
				int value = nameNode + 1;
				int next = _slots[value * Slots + 3];
				if (NameEquals(nameNode, name))
				{
					hint = next;
					return value;
				}

				nameNode = next >= end ? first : next;
			} while (--remaining > 0 && nameNode != from);

			return -1;
		}

		private bool NameEquals(int nameNode, string name)
		{
			int at = nameNode * Slots;
			if ((_slots[at] & SimpleString) != 0)
			{
				int start = _slots[at + 1] + 1;
				int length = _slots[at + 2] - start - 1;
				return length == name.Length && string.CompareOrdinal(_json, start, name, 0, length) == 0;
			}

			return string.Equals(GetString(nameNode), name, StringComparison.Ordinal);
		}

		/// <summary>
		/// The string at <paramref name="node"/>, or null when the node is not a string.
		/// </summary>
		public string GetString(int node)
		{
			int at = node * Slots;
			int kind = _slots[at];
			if ((kind & KindMask) != (int)JsonTapeKind.String)
			{
				return null;
			}

			if ((kind & SimpleString) != 0)
			{
				int start = _slots[at + 1] + 1;
				int length = _slots[at + 2] - start - 1;
				return length <= 0 ? string.Empty : _json.Substring(start, length);
			}

			using (var parser = new StringBasedParser(_json, _slots[at + 1]))
			{
				return parser.ReadString();
			}
		}

		/// <summary>
		/// Read the number at <paramref name="node"/>, as the parser reads it: as a whole number
		/// when the text has digits only and fits a <see cref="long"/>, and as a
		/// <see cref="double"/> otherwise.
		/// </summary>
		/// <param name="node">The node to read.</param>
		/// <param name="isWhole">Set when the number is given as <paramref name="whole"/>.</param>
		/// <param name="whole">The number, when <paramref name="isWhole"/> is set.</param>
		/// <param name="real">The number, when <paramref name="isWhole"/> is not set.</param>
		/// <returns>false when the node is not a number</returns>
		public bool TryGetNumber(int node, out bool isWhole, out long whole, out double real)
		{
			int at = node * Slots;
			int kind = _slots[at];
			if ((kind & KindMask) != (int)JsonTapeKind.Number)
			{
				isWhole = false;
				whole = 0;
				real = 0;
				return false;
			}

			int start = _slots[at + 1];
			int end = _slots[at + 2];
			bool negative = _json[start] == '-';
			if (negative)
			{
				++start;
			}

			if (JsonNumber.TryRead(_json, start, end, negative, out isWhole, out whole, out real))
			{
				return true;
			}

			object slow = JsonNumber.ReadSlow(_json, start, end, negative, (kind & Fraction) != 0);
			if (slow is long asLong)
			{
				isWhole = true;
				whole = asLong;
			}
			else
			{
				isWhole = false;
				real = (double)slow;
			}

			return true;
		}

		/// <summary>
		/// The value at <paramref name="node"/> as <see cref="Json.Deserialize(string)"/> gives it:
		/// an <see cref="ArrayDict"/>, a list, a string, a <see cref="long"/>, a
		/// <see cref="double"/>, a <see cref="bool"/> or null.
		/// </summary>
		public object ToObject(int node)
		{
			if (KindOf(node) < JsonTapeKind.Array)
			{
				return Materialize(node, null);
			}

			var scratch = JsonParseScratch.Rent();
			try
			{
				return Materialize(node, scratch);
			}
			finally
			{
				JsonParseScratch.Return(scratch);
			}
		}

		// Containers already know their sizes and where each entry starts. Build the tree from
		// those entries so callers that need a subtree do not scan its JSON a second time.
		private object Materialize(int node, JsonParseScratch scratch)
		{
			switch (KindOf(node))
			{
				case JsonTapeKind.Null:
					return null;
				case JsonTapeKind.True:
					return JsonNumber.True;
				case JsonTapeKind.False:
					return JsonNumber.False;
				case JsonTapeKind.String:
					return GetString(node);
				case JsonTapeKind.Number:
					TryGetNumber(node, out bool isWhole, out long whole, out double real);
					return isWhole ? JsonNumber.Box(whole) : (object)real;
				case JsonTapeKind.Array:
					int count = CountOf(node);
					var list = new System.Collections.Generic.List<object>(count);
					int child = FirstChild(node);
					for (int i = 0; i < count; i++)
					{
						list.Add(Materialize(child, scratch));
						child = Next(child);
					}

					return list;
				case JsonTapeKind.Object:
					int size = CountOf(node);
					var keys = size == 0 ? Array.Empty<string>() : new string[size];
					var values = size == 0 ? Array.Empty<object>() : new object[size];
					int name = FirstChild(node);
					for (int i = 0; i < size; i++)
					{
						int at = name * Slots;
						if ((_slots[at] & SimpleString) != 0)
						{
							int start = _slots[at + 1] + 1;
							keys[i] = scratch.GetKey(_json, start, _slots[at + 2] - start - 1);
						}
						else
						{
							keys[i] = GetString(name);
						}

						int value = name + 1;
						values[i] = Materialize(value, scratch);
						name = Next(value);
					}

					return new ArrayDict(keys, values, size);
				default:
					return null;
			}
		}
	}
}
