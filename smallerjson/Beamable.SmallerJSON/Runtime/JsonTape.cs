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
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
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
		// an object that a dictionary was handed out for. See GetDeferredObject.
		private const int HandedOut = 16;

		// for each node: kind and flag, where it starts in the text, where it ends (for an object
		// or an array: how many members or elements it has), and the node after it.
		private const int Slots = 4;
		private const int InitialNodes = 64;

		// a tape that grew larger than this gives its memory back to the garbage collector.
		// This is 1 MB for each thread that has read a document, at most. A response of 240 KB
		// with 500 items needs about 640 KB, and is read again and again: a lower limit would
		// make each of those reads allocate the tape anew.
		private const int MaxRetainedSlots = 256 * 1024;

		// the array of the last tape that was given back on this thread. Only the array is kept:
		// a tape that is given back twice, or used after it was given back, would otherwise be
		// the same object as the tape of the next document.
		[ThreadStatic]
		private static int[] _cachedSlots;

		private string _json;
		private int[] _slots;
		private int _count;

		// The dictionaries that were handed out for objects of this document, and the text they
		// read themselves from. Unlike the fields above these stay when the tape is given back:
		// a dictionary can be kept and read later. See GetDeferredObject.
		private string _handedJson;
		private ArrayDict _handedFirst;
		private ArrayDict[] _handed;
		private int _handedCount;

		// how many objects the document has: no more dictionaries than that are handed out.
		private int _objectCount;
		private int _handedLastStart;
		private bool _handedInOrder = true;
		private object _gate;

		// set once a dictionary has read itself from the text. The objects inside it have their
		// dictionaries from then on, which were not asked for by node: every object is looked up.
		private bool _handedByReading;

		// the dictionaries that the one that is reading itself has made so far. They join the
		// others when it is done: nothing looks for them before that, and the list of the others
		// stays sorted while it is searched.
		// They are kept for the thread and not for the tape: a thread has one dictionary reading itself
		// at a time, and a tape, which is made for every document, is no larger for it.
		[ThreadStatic]
		private static ArrayDict[] _parsed;
		[ThreadStatic]
		private static int _parsedCount;

		// the part of the text that dictionaries have read themselves from, as one stretch from
		// the first of them to the end of the last. A dictionary can only be changed after it has
		// read itself, so whatever lies outside this stretch is still what the text says.
		private int _readLow = int.MaxValue;
		private int _readHigh;

		// the members that a reader is in the middle of, innermost last. See Watch.
		private Watched[] _watches;
		private int _watchCount;

		// the array of the last tape that was given back on this thread, as _cachedSlots is.
		[ThreadStatic]
		private static Watched[] _cachedWatches;

		private struct Watched
		{
			public ArrayDict Owner;
			public string Key;
			public object Value;
			public bool Read;
		}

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

			var watches = _watches;
			if (watches != null)
			{
				// a reader that was left by an exception did not take its own back.
				Array.Clear(watches, 0, _watchCount);
				_watches = null;
				_watchCount = 0;
				if (_cachedWatches == null)
				{
					_cachedWatches = watches;
				}
			}
		}

		internal int AddObject(int start)
		{
			++_objectCount;
			return Add((int)JsonTapeKind.Object, start, 0);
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
		/// Get the dictionary of the object at <paramref name="node"/>. It reads the object from
		/// the text of the document when it is first used, and it keeps working after the tape
		/// is given back.
		///
		/// An object has one dictionary. Asking twice gives the same one. When the dictionary
		/// of an object around it reads itself from the text, it holds this dictionary in the place
		/// of this object and does not make a second one; and the dictionaries it does make, for
		/// the objects nobody asked for yet, are the ones that are given here afterwards. So it
		/// does not matter in which order the dictionaries of a document are asked for and
		/// read: a change made through one of them is seen through every other.
		///
		/// The dictionaries may be read from any thread once the tape is no longer written to.
		/// </summary>
		/// <returns>The dictionary, or null when the node is not an object.</returns>
		public ArrayDict GetDeferredObject(int node)
		{
			int at = node * Slots;
			int kind = _slots[at];
			if ((kind & KindMask) != (int)JsonTapeKind.Object)
			{
				return null;
			}

			int start = _slots[at + 1];
			if ((kind & HandedOut) != 0 || _handedByReading)
			{
				lock (Gate)
				{
					var known = FindHandedOut(start);
					if (known != null)
					{
						return known;
					}
				}
			}

			_slots[at] = kind | HandedOut;
			var made = new ArrayDict(this, start);
			if (_handedFirst == null)
			{
				// most documents are read through the dictionary of the root alone.
				_handedJson = _json;
				_handedFirst = made;
				return made;
			}

			Remember(made, start);
			return made;
		}

		private void Remember(ArrayDict dictionary, int start)
		{
			if (_handed == null)
			{
				_handed = new ArrayDict[4];
			}
			else if (_handedCount == _handed.Length)
			{
				// a document that is read through a stream hands out a dictionary for nearly
				// every object it has. Once there are more than a few, the list goes to that
				// size at once: growing it by doubling allocates three times as much.
				int size = _handedCount * 2;
				if (_objectCount > _handedCount && (_handedCount >= 16 || size > _objectCount))
				{
					size = _objectCount;
				}

				Array.Resize(ref _handed, size);
			}

			// members are mostly read in the order of the text, which keeps the list sorted.
			if (_handedCount > 0 && start < _handedLastStart)
			{
				_handedInOrder = false;
			}

			_handedLastStart = start;
			_handed[_handedCount++] = dictionary;
		}

		/// <summary>
		/// A dictionary that reads itself from the text made <paramref name="dictionary"/> for
		/// an object inside it, the one that starts at <paramref name="start"/>. From here on
		/// that is the dictionary of that object. The caller holds the <see cref="Gate"/>.
		/// </summary>
		internal void RememberParsed(ArrayDict dictionary, int start)
		{
			dictionary.DeferredStart = start;
			if (_parsed == null)
			{
				_parsed = new ArrayDict[8];
			}
			else if (_parsedCount == _parsed.Length)
			{
				Array.Resize(ref _parsed, _parsedCount * 2);
			}

			_parsed[_parsedCount++] = dictionary;
		}

		private object Gate
		{
			get
			{
				return _gate ?? System.Threading.Interlocked.CompareExchange(ref _gate, new object(), null) ?? _gate;
			}
		}

		/// <summary>
		/// The dictionary that was handed out for the object that starts at <paramref name="start"/>
		/// in the text, or null. The caller holds the <see cref="Gate"/>.
		/// </summary>
		internal ArrayDict FindHandedOut(int start)
		{
			var first = _handedFirst;
			if (first == null)
			{
				return null;
			}

			if (first.DeferredStart == start)
			{
				return first;
			}

			int count = _handedCount;
			if (count == 0)
			{
				return null;
			}

			if (!_handedInOrder)
			{
				Array.Sort(_handed, 0, count, HandedOutOrder.Instance);
				_handedLastStart = _handed[count - 1].DeferredStart;
				_handedInOrder = true;
			}

			int low = 0;
			int high = count - 1;
			while (low <= high)
			{
				int middle = low + ((high - low) >> 1);
				var candidate = _handed[middle];
				int candidateStart = candidate.DeferredStart;
				if (candidateStart == start)
				{
					return candidate;
				}

				if (candidateStart < start)
				{
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}

			return null;
		}

#if UNITY_6000_7_OR_NEWER
		[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
		private sealed class HandedOutOrder : System.Collections.Generic.IComparer<ArrayDict>
		{
			public static readonly HandedOutOrder Instance = new HandedOutOrder();

			public int Compare(ArrayDict x, ArrayDict y)
			{
				return x.DeferredStart.CompareTo(y.DeferredStart);
			}
		}

		/// <summary>
		/// Let <paramref name="dictionary"/>, which was handed out by this tape, read its object
		/// from the text. One dictionary of a document is read at a time, so two threads that
		/// use the same dictionary for the first time both find it complete.
		/// </summary>
		internal void Materialize(ArrayDict dictionary)
		{
			lock (Gate)
			{
				if (!dictionary.IsDeferred)
				{
					return;
				}

				try
				{
					using (var parser = new StringBasedParser(_handedJson, dictionary.DeferredStart, this))
					{
						var parsed = parser.ParseHandedOutObject() as ArrayDict;

						// noted before the dictionary can be used, and so before it can be changed.
						int start = dictionary.DeferredStart;
						_readLow = Math.Min(_readLow, start);
						_readHigh = Math.Max(_readHigh, Math.Max(parser.Position, start + 1));
						dictionary.Fill(parsed);

						// before the dictionary can be used, and so before a member of it can be replaced.
						for (int i = 0; i < _watchCount; i++)
						{
							if (ReferenceEquals(_watches[i].Owner, dictionary) && !_watches[i].Read)
							{
								object held;
								dictionary.TryGetValue(_watches[i].Key, out held);
								_watches[i].Value = held;
								_watches[i].Read = true;
							}
						}
					}

					for (int i = 0; i < _parsedCount; i++)
					{
						Remember(_parsed[i], _parsed[i].DeferredStart);
						_handedByReading = true;
					}
				}
				finally
				{
					// the dictionaries of a reading that failed are not kept: nobody has them.
					_parsed = null;
					_parsedCount = 0;
				}
			}
		}

		/// <summary>
		/// Whether the value at <paramref name="node"/> may no longer be what the text says: a
		/// dictionary that was handed out for an object in it, or around it, has read itself from
		/// the text, and whoever has that dictionary can have changed it since. A reader that
		/// gets true has to go through the dictionaries; see <see cref="GetDeferredObject"/>.
		///
		/// False is exact. True can be given for a value that is unchanged: the dictionaries
		/// that have read themselves are kept as one stretch of the text, not one by one.
		/// </summary>
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
		public bool MayHaveChanged(int node)
		{
			// nearly every document is read without a dictionary reading itself, and every element of
			// every list asks: that case is one comparison where it is asked.
			return _readHigh != 0 && LiesInWhatWasRead(node);
		}

		private bool LiesInWhatWasRead(int node)
		{
			int high = _readHigh;
			int at = node * Slots;
			if (_slots[at + 1] >= high)
			{
				return false;
			}

			// the value ends before the node after it starts.
			int after = _slots[at + 3];
			return after >= _count || _slots[after * Slots + 1] > _readLow;
		}

		/// <summary>
		/// Say that a member of an object is about to be read from the tape, piece by piece: the elements
		/// of the list that is the member <paramref name="key"/> of the object that <paramref name="owner"/>
		/// is the dictionary of, which has not read itself from the text.
		///
		/// The list of the tree does not exist then. It is made when the dictionary reads itself, which
		/// the model of an element can cause in the middle of the read, and which the same model can
		/// follow by putting another value in the place of the list. A reader of a whole tree took the
		/// list once, before any of that, and goes on in it whatever happens to the dictionary. For a
		/// reader of the tape to do the same, the tape keeps what the dictionary held for the key at the
		/// moment it read itself: <see cref="TryGetWatched"/> gives it.
		///
		/// Reads are nested, and end in the order they began in reverse: <see cref="Unwatch"/> ends this
		/// one, and with it any that began after it and was left without ending.
		/// </summary>
		/// <returns>what <see cref="TryGetWatched"/> and <see cref="Unwatch"/> are given.</returns>
		public int Watch(System.Collections.Generic.IDictionary<string, object> owner, string key)
		{
			var watches = _watches;
			int at = _watchCount;
			if (watches == null)
			{
				watches = _cachedWatches ?? new Watched[8];
				_cachedWatches = null;
				_watches = watches;
			}
			else if (at == watches.Length)
			{
				Array.Resize(ref _watches, at * 2);
				watches = _watches;
			}

			watches[at].Owner = owner as ArrayDict;
			watches[at].Key = key;
			_watchCount = at + 1;
			return at;
		}

		/// <summary>
		/// What the dictionary held for the member of <paramref name="watch"/> when it read itself from the
		/// text. False while it has not: the member is then still what the tape says, apart from what
		/// <see cref="MayHaveChanged"/> tells of the objects in it.
		/// </summary>
		public bool TryGetWatched(int watch, out object value)
		{
			if ((uint)watch < (uint)_watchCount && _watches[watch].Read)
			{
				value = _watches[watch].Value;
				return true;
			}

			value = null;
			return false;
		}

		/// <summary>
		/// End the read that <see cref="Watch"/> began. Nothing is kept of it.
		/// </summary>
		public void Unwatch(int watch)
		{
			int count = _watchCount;
			if ((uint)watch >= (uint)count)
			{
				return;
			}

			var watches = _watches;
			for (int i = count - 1; i >= watch; --i)
			{
				watches[i] = default(Watched);
			}

			_watchCount = watch;
		}

		/// <summary>
		/// Whether <paramref name="dictionary"/> is the dictionary of the object at
		/// <paramref name="node"/> and has not read itself from the text yet. Until then the
		/// object on the tape and the dictionary hold the same members.
		/// </summary>
		public bool UsesSourceObject(int node, System.Collections.Generic.IDictionary<string, object> dictionary)
		{
			return dictionary is ArrayDict arrayDict && arrayDict.IsDeferredObject(this, _slots[node * Slots + 1]);
		}

		/// <summary>
		/// Whether the dictionary of the object at <paramref name="node"/> has read itself from
		/// the text. Only after that can a member of the object have been replaced, added or
		/// taken away: nobody can change a dictionary without making it read itself first.
		///
		/// This is exact, where <see cref="MayHaveChanged"/> also says yes when only an object
		/// inside this one, or next to it, was read.
		/// </summary>
		public bool HasReadItself(int node)
		{
			int at = node * Slots;
			if ((_slots[at] & HandedOut) == 0 && !_handedByReading)
			{
				// there is no dictionary of this object.
				return false;
			}

			lock (Gate)
			{
				var known = FindHandedOut(_slots[at + 1]);
				return known != null && !known.IsDeferred;
			}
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
			return GetString(node, null);
		}

		// with the scratch of the caller when it has one: renting a second one while the first
		// is out makes a new one, which is thrown away when the first goes back.
		private string GetString(int node, JsonParseScratch scratch)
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

			if (scratch != null)
			{
				return new StringBasedParser(_json, _slots[at + 1], scratch).ReadString();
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
			else if (slow is ulong large)
			{
				// too large for a long: ToObject gives the number itself.
				isWhole = false;
				real = large;
			}
			else
			{
				isWhole = false;
				real = (double)slow;
			}

			return true;
		}

		/// <summary>
		/// The number at <paramref name="node"/> as the parsers give it: a <see cref="long"/>, a
		/// <see cref="ulong"/> when it is whole and too large for a long, or a <see cref="double"/>.
		/// </summary>
		private object NumberOf(int node)
		{
			int at = node * Slots;
			int start = _slots[at + 1];
			int end = _slots[at + 2];
			bool negative = _json[start] == '-';
			if (negative)
			{
				++start;
			}

			if (JsonNumber.TryRead(_json, start, end, negative, out object simple))
			{
				return simple;
			}

			return JsonNumber.ReadSlow(_json, start, end, negative, (_slots[at] & Fraction) != 0);
		}

		/// <summary>
		/// The value at <paramref name="node"/> as <see cref="Json.Deserialize(string)"/> gives it:
		/// an <see cref="ArrayDict"/>, a list, a string, a <see cref="long"/>, a
		/// <see cref="ulong"/> (a whole number too large for a long), a <see cref="double"/>,
		/// a <see cref="bool"/> or null.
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
					return GetString(node, scratch);
				case JsonTapeKind.Number:
					return NumberOf(node);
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
							keys[i] = GetString(name, scratch);
						}

						int value = name + 1;
						values[i] = Materialize(value, scratch);
						name = Next(value);
					}

					var made = new ArrayDict(keys, values, size);
					if ((_slots[node * Slots] & RepeatedNames) == 0)
					{
						// the names were compared when the tape was written.
						made.MarkKeysAllDifferent();
					}

					return made;
				default:
					return null;
			}
		}
	}
}
