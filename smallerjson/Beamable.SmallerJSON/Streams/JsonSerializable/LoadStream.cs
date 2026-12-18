#if UNITY_2018_1_OR_NEWER || BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
#define BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
#endif

using Beamable.Common.Pooling;
using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
#if BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
using UnityEngine;
#endif
namespace Beamable.Serialization
{
	public partial class JsonSerializable
	{
		public interface ISerializableFactory
		{
			// Returns true if the factory /should/ be able to create the object, not if it will.  It's
			// possible for the factory to return true and then TryCreate to return null.  This indicates
			// to the caller that it's not possible to create the requested object (eg. in the case of
			// insufficient data in the dictionary).  Callers should both check CanCreate and null-check
			// the result from Create.
			bool CanCreate(Type type);
			ISerializable TryCreate(Type type, IDictionary<string, object> dict);
		}

		/// <summary>
		/// Class <c>LoadStream</c> is an IStreamSerializer for JsonSerializable
		/// Provides deserialization of Dictionary(string, object) into ISerializable objects
		/// </summary>
		public class LoadStream : ClassPool<LoadStream>, IStreamSerializer
		{
			public void Init(IDictionary<string, object> dict, JsonSerializable.ListMode m)
			{
				mode = m;
				curDict = dict;
				_tape = null;
				_node = NoNode;
				_hint = 0;
				factories.Clear();
			}

			/// <summary>
			/// Read from an object on a <see cref="JsonTape"/> and not from a dictionary. The values
			/// are then taken straight from the text of the document, and the dictionaries and lists
			/// of the tree are only made for the members that are asked for as such.
			///
			/// <see cref="curDict"/> holds a dictionary that materializes the object on demand.
			/// Once accessed or replaced, it becomes the source for subsequent stream reads.
			/// </summary>
			/// <param name="tape">The document.</param>
			/// <param name="objectNode">The node of the object to read, <see cref="JsonTape.Root"/> for the document itself.</param>
			/// <param name="m">How lists are read.</param>
			public void Init(JsonTape tape, int objectNode, JsonSerializable.ListMode m)
			{
				mode = m;
				curDict = tape.GetDeferredObject(objectNode);
				_tape = tape;
				_node = objectNode;
				_hint = 0;
				factories.Clear();
			}

			public override void OnRecycle()
			{
				curDict = null;
				_tape = null;
				_node = NoNode;
			}

			public bool isSaving { get { return false; } }
			public bool isLoading { get { return !isSaving; } }

			public bool HasKey(string key)
			{
				if (!UsesTape)
				{
					return curDict.ContainsKey(key);
				}

				// a check for a key is followed by a read of that key. The place to look at next
				// stays where it is, so that the read finds the key at once.
				int hint = _hint;
				return _tape.FindMember(_node, key, ref hint) >= 0;
			}

			public object GetValue(string key)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node >= 0)
					{
						JsonTapeKind kind = _tape.KindOf(node);
						if (kind == JsonTapeKind.Object)
						{
							return _tape.GetDeferredObject(node);
						}

						if (kind != JsonTapeKind.Array)
						{
							return _tape.ToObject(node);
						}
					}
				}

				return curDict[key];
			}
			public void SetValue(string key, object value) { JsonLog.Error("Set value called on load"); }

			public ListMode Mode { get { return mode; } }

			public IDictionary<string, object> curDict;
			public JsonSerializable.ListMode mode;

			private List<ISerializableFactory> factories = new List<ISerializableFactory>();

			// the other source: an object on a tape. _node is that object while the stream reads
			// from the tape, and NoNode while it reads from curDict. A serializer that accesses
			// the dictionary can change it, so subsequent reads must then see the dictionary.
			private const int NoNode = -1;
			private JsonTape _tape;
			private int _node = NoNode;

			private bool UsesTape => _node >= 0 && _tape.UsesSourceObject(_node, curDict);

			// where the next member is expected in the object on the tape. See JsonTape.FindMember.
			private int _hint;

			/// <summary>
			/// Find a member of the object on the tape.
			/// </summary>
			/// <returns>the node of its value, or a negative number</returns>
			private int Find(string key)
			{
				return _tape.FindMember(_node, key, ref _hint);
			}

			/// <summary>
			/// Get a member as a value of the tree, from either source.
			///
			/// Whoever gets a dictionary or a list may keep it or change it, and has to get the
			/// same one every time, the one that <see cref="curDict"/> holds.
			/// A string or a number is made from the tape. An object gives its dictionary, of
			/// which the tape has one: see <see cref="JsonTape.GetDeferredObject"/>. A list comes
			/// from <see cref="curDict"/>, which is what the stream reads from then on.
			/// </summary>
			private bool TryGetMember(string key, out object value)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						value = null;
						return false;
					}

					JsonTapeKind kind = _tape.KindOf(node);
					if (kind == JsonTapeKind.Object)
					{
						value = _tape.GetDeferredObject(node);
						return true;
					}

					if (kind != JsonTapeKind.Array)
					{
						value = _tape.ToObject(node);
						return true;
					}
				}

				return curDict.TryGetValue(key, out value);
			}

			/// <summary>
			/// Get a member to look at and then forget. A dictionary or a list from here is a copy
			/// of its own, made for this call: it must not be kept, handed on or changed.
			/// </summary>
			private bool PeekMember(string key, out object value)
			{
				if (!UsesTape)
				{
					return curDict.TryGetValue(key, out value);
				}

				int node = Find(key);
				if (node < 0)
				{
					value = null;
					return false;
				}

				if (_tape.MayHaveChanged(node))
				{
					// somebody has a dictionary of this member and can have changed it.
					return TryGetMember(key, out value);
				}

				value = _tape.ToObject(node);
				return true;
			}

			/// <summary>
			/// Whether an element of this type is made without keeping a list of the tree. The
			/// elements of such a list or array can be made from the tape, one by one.
			/// </summary>
			private static bool KeepsNoList(Type elemType)
			{
				return elemType != typeof(object) && !typeof(IList).IsAssignableFrom(elemType);
			}

			/// <summary>
			/// A list for the array at <paramref name="arrayNode"/>, the member <paramref name="key"/>,
			/// that is used to read from and then forgotten. The objects in it are the dictionaries
			/// the tape has for them; a list inside it is a copy of its own.
			///
			/// Whoever gets it says when the read is over, with <see cref="DoneReadingFrom"/>.
			/// </summary>
			private IList ListToReadFrom(int arrayNode, string key)
			{
				int count = _tape.CountOf(arrayNode);
				var list = new List<object>(count);
				int node = _tape.FirstChild(arrayNode);
				for (int i = 0; i < count; ++i)
				{
					list.Add(_tape.KindOf(node) == JsonTapeKind.Object ? _tape.GetDeferredObject(node) : _tape.ToObject(node));
					node = _tape.Next(node);
				}

				return new ListReadFromTape(_tape, arrayNode, _tape.Watch(curDict, key), list);
			}

			/// <summary>
			/// The read from a list that <see cref="ExtractList"/> gave is over.
			/// </summary>
			private static void DoneReadingFrom(IList list)
			{
				(list as ListReadFromTape)?.Done();
			}

			// How a list is read from the tape when its elements are models.
			//
			// The list of the tree is made when the dictionary of the object around it reads itself
			// from the text. The model of an element can make that happen while the elements are
			// read, through a dictionary it was given earlier, and can then change the list: put
			// another element in a place that was not read yet, add one, take one away. It can also
			// put another list in the place of that one, or take the member away.
			//
			// With the whole tree made first, the list is taken once and its elements are read from
			// that very list: the rest of them is read as that list is then, and a list that took its
			// place in the dictionary is not looked at. A reader of the tape does the same. It tells
			// the tape which member it reads (JsonTape.Watch), asks before every element whether the
			// dictionary has read itself, and goes on in the list that the dictionary held at that
			// moment, which the tape kept for it.

			/// <summary>
			/// The list that <see cref="ListToReadFrom"/> gives. It is the elements of the tape
			/// until the dictionary around the member has read itself from the text, and the list
			/// that was made for the member then from there on, whatever the dictionary holds
			/// for the member later. It is asked while the stream reads the object that the member
			/// belongs to, which is so for a reader that walks it.
			/// </summary>
			private sealed class ListReadFromTape : IList
			{
				private readonly JsonTape _tape;
				private readonly int _arrayNode;
				private readonly List<object> _fromTape;
				private int _watch;
				private IList _inTree;

				public ListReadFromTape(JsonTape tape, int arrayNode, int watch, List<object> fromTape)
				{
					_tape = tape;
					_arrayNode = arrayNode;
					_watch = watch;
					_fromTape = fromTape;
				}

				/// <summary>The read is over: the tape keeps nothing for it any longer.</summary>
				public void Done()
				{
					if (_watch >= 0)
					{
						// asked once more, so that a list that is still used after this stays the same one.
						IList last = Now;
						_tape.Unwatch(_watch);
						_watch = -1;
						_inTree = last;
					}
				}

				private IList Now
				{
					get
					{
						if (_inTree == null && _watch >= 0 && _tape.MayHaveChanged(_arrayNode))
						{
							object held;
							if (_tape.TryGetWatched(_watch, out held))
							{
								_inTree = held as IList;
							}
						}

						return _inTree ?? _fromTape;
					}
				}

				public int Count { get { return Now.Count; } }

				public object this[int index]
				{
					get { return Now[index]; }
					set { Now[index] = value; }
				}

				public bool IsFixedSize { get { return false; } }
				public bool IsReadOnly { get { return false; } }
				public bool IsSynchronized { get { return false; } }
				public object SyncRoot { get { return _fromTape; } }

				public int Add(object value)
				{
					return Now.Add(value);
				}

				public void Clear()
				{
					Now.Clear();
				}

				public bool Contains(object value)
				{
					return Now.Contains(value);
				}

				public int IndexOf(object value)
				{
					return Now.IndexOf(value);
				}

				public void Insert(int index, object value)
				{
					Now.Insert(index, value);
				}

				public void Remove(object value)
				{
					Now.Remove(value);
				}

				public void RemoveAt(int index)
				{
					Now.RemoveAt(index);
				}

				public void CopyTo(Array array, int index)
				{
					Now.CopyTo(array, index);
				}

				public IEnumerator GetEnumerator()
				{
					return Now.GetEnumerator();
				}
			}

			public void RegisterISerializableFactory(ISerializableFactory factory)
			{
				factories.Add(factory);
			}

			public void DeregisterISerializableFactory(ISerializableFactory factory)
			{
				factories.Remove(factory);
			}

			public bool SerializeNestedJson(string key, ref JsonString jsonString)
			{
				if (TryGetMember(key, out var tmp))
				{
					jsonString = JsonString.FromValue(tmp);
				}
				return true;
			}

			public bool Serialize(string key, ref IDictionary<string, object> target)
			{
				object tmp;
				if (TryGetMember(key, out tmp))
				{
					IDictionary<string, object> asDict = tmp as IDictionary<string, object>;
					if (asDict != null)  // support merge?
					{
						target = asDict;
						return true;
					}
				}

				return false;
			}

			public bool SerializeDictionary<TDict, T>(string parentKey, ref TDict target)
				where TDict : IDictionary<string, T>, new()
			{
				if (UsesTape && mode == ListMode.kReplace && factories.Count == 0 &&
				    typeof(ISerializable).IsAssignableFrom(typeof(T)))
				{
					int node = Find(parentKey);
					if (node < 0)
						return false;

					if (_tape.KindOf(node) == JsonTapeKind.Object && !_tape.MayHaveChanged(node) && HasOnlyObjectValues(node))
					{
						ReadObjectDictionaryFromTape<TDict, T>(node, ref target);
						return true;
					}
				}

				// a dictionary of strings or numbers keeps nothing of the tree. A dictionary of
				// objects does: each object reads itself from its dictionary.
				bool holdsNoTree = typeof(T) == typeof(string) || typeof(T).IsPrimitive || typeof(T).IsEnum;
				object tmp;
				if (holdsNoTree ? PeekMember(parentKey, out tmp) : TryGetMember(parentKey, out tmp))
				{
					IDictionary<string, object> asDict = tmp as IDictionary<string, object>;
					if (asDict == null)
					{
						if (mode != ListMode.kMerge)
							target = default(TDict);
						return false;
					}

					if (target == null)
					{
						target = new TDict();
					}

					// TODO: Check this!
					// if this.mode
					if (this.mode != ListMode.kMerge)
						target.Clear();

					ReadDictionaryEntries<TDict, T>(asDict, 0, target);
					return true;
				}
				return false;
			}

			/// <summary>
			/// Read the entries of <paramref name="asDict"/> into <paramref name="target"/>, without
			/// the first <paramref name="from"/> of them.
			/// </summary>
			private void ReadDictionaryEntries<TDict, T>(IDictionary<string, object> asDict, int from, TDict target)
				where TDict : IDictionary<string, T>
			{
				var iter = asDict.GetEnumerator();
				for (int i = 0; i < from; ++i)
				{
					if (!iter.MoveNext())
					{
						return;
					}
				}

				while (iter.MoveNext())
				{
					var key = iter.Current.Key;
					var value = iter.Current.Value;
					if (value == null)
					{
						// a null in the JSON: null for a type that can hold it, and the zero value for one that cannot.
						target[key] = default(T);
						continue;
					}

					var valueType = value.GetType();

					if (typeof(T) == valueType)
					{
						target[key] = (T)value;
					}
					else if (typeof(T).IsPrimitive && valueType.IsPrimitive)
					{
						target[key] = (T)Convert.ChangeType(value, typeof(T));
					}
					else
					{
						T elem;
						if (!target.TryGetValue(key, out elem))
						{
							object objElem = null;
							if (CreateElemType(typeof(T), value, ref objElem))
							{
								elem = (T)objElem;
								target[key] = elem;
							}
						}
						else
						{
							// It does exist, just deserialize
							IDictionary<string, object> d = curDict;
							int node = _node;
							curDict = asDict;
							_node = NoNode;
							try
							{
								InternalSerializeObject(iter.Current.Key, elem, typeof(T));
							}
							finally
							{
								curDict = d;
								_node = node;
							}
						}
					}
				}
			}

			public bool SerializeDictionary<T>(string parentKey, ref Dictionary<string, T> target)
			{
				return SerializeDictionary<Dictionary<string, T>, T>(parentKey, ref target);
			}

			// A dictionary of stream models can read its objects in place. The existing tree
			// path handles scalar conversions, factories and merge modes.
			private bool HasOnlyObjectValues(int dictionaryNode)
			{
				int name = _tape.FirstChild(dictionaryNode);
				for (int i = 0, count = _tape.CountOf(dictionaryNode); i < count; i++)
				{
					int value = name + 1;
					if (_tape.KindOf(value) != JsonTapeKind.Object)
						return false;

					name = _tape.Next(value);
				}

				return true;
			}

			private void ReadObjectDictionaryFromTape<TDict, T>(int dictionaryNode, ref TDict target)
				where TDict : IDictionary<string, T>, new()
			{
				if (target == null)
					target = new TDict();
				target.Clear();

				int name = _tape.FirstChild(dictionaryNode);
				var valueType = typeof(T);
				int count = _tape.CountOf(dictionaryNode);
				for (int i = 0; ; i++)
				{
					// The model of an entry can make the dictionary of this object read itself from
					// the text, through a dictionary it was given earlier, and can then change it:
					// put another object under a name that was not read yet, add a name, take one
					// away. With the whole tree made first, the entries are read from that very
					// dictionary, so the rest of them is read as it is then. Here it is asked before
					// every entry, and after the last one, and the rest is read from the dictionary
					// with the code that reads a tree. The entries of the dictionary are in the
					// order of the text until it is changed, so the place in it is known.
					if (_tape.MayHaveChanged(dictionaryNode) && _tape.HasReadItself(dictionaryNode))
					{
						ReadDictionaryEntries<TDict, T>(_tape.GetDeferredObject(dictionaryNode), i, target);
						return;
					}

					if (i >= count)
					{
						return;
					}

					string key = _tape.GetString(name);
					int value = name + 1;
					if (target.TryGetValue(key, out var existing))
					{
						// Duplicate keys update the existing value using the first matching
						// member, exactly as they do through the tree.
						int hint = 0;
						int first = _tape.FindMember(dictionaryNode, key, ref hint);
						var serializable = (ISerializable)existing;
						SerializeWithNode(ref serializable, first);
					}
					else
					{
						object item = null;
						if (CreateSerializableFromNode(valueType, value, ref item))
							target[key] = (T)item;
					}

					name = _tape.Next(value);
				}
			}

			public bool Serialize(string key, ref bool target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					JsonTapeKind kind = _tape.KindOf(node);
					target = kind == JsonTapeKind.True || (kind != JsonTapeKind.False && Convert.ToBoolean(_tape.ToObject(node)));
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToBoolean(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref bool? target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToBoolean(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref int target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToInt32(whole) : Convert.ToInt32(real);
					}
					else
					{
						target = Convert.ToInt32(_tape.ToObject(node));
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToInt32(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref int? target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToInt32(whole) : Convert.ToInt32(real);
						return true;
					}

					object value = _tape.ToObject(node);
					if (value == null)
						target = null;
					else
						target = Convert.ToInt32(value);
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToInt32(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref long target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToInt64(whole) : Convert.ToInt64(real);
					}
					else
					{
						target = Convert.ToInt64(_tape.ToObject(node));
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToInt64(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref long? target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToInt64(whole) : Convert.ToInt64(real);
						return true;
					}

					object value = _tape.ToObject(node);
					if (value == null)
						target = null;
					else
						target = Convert.ToInt64(value);
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToInt64(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref ulong target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					// a number that is not a long may be a whole number too large for one, which
					// the tape gives as it is and a double does not hold.
					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real) && isWhole)
					{
						target = Convert.ToUInt64(whole);
					}
					else
					{
						target = Convert.ToUInt64(_tape.ToObject(node));
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToUInt64(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref ulong? target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real) && isWhole)
					{
						target = Convert.ToUInt64(whole);
						return true;
					}

					object value = _tape.ToObject(node);
					if (value == null)
						target = null;
					else
						target = Convert.ToUInt64(value);
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToUInt64(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref float target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToSingle(whole) : Convert.ToSingle(real);
					}
					else
					{
						target = Convert.ToSingle(_tape.ToObject(node));
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToSingle(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref float? target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToSingle(whole) : Convert.ToSingle(real);
						return true;
					}

					object value = _tape.ToObject(node);
					if (value == null)
						target = null;
					else
						target = Convert.ToSingle(value);
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToSingle(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref double target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToDouble(whole) : Convert.ToDouble(real);
					}
					else
					{
						target = Convert.ToDouble(_tape.ToObject(node));
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					target = Convert.ToDouble(tmp);
					return true;
				}
				return false;
			}
			public bool Serialize(string key, ref double? target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.TryGetNumber(node, out bool isWhole, out long whole, out double real))
					{
						target = isWhole ? Convert.ToDouble(whole) : Convert.ToDouble(real);
						return true;
					}

					object value = _tape.ToObject(node);
					if (value == null)
						target = null;
					else
						target = Convert.ToDouble(value);
					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = Convert.ToDouble(tmp);
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref string target)
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					if (_tape.KindOf(node) == JsonTapeKind.String)
					{
						target = _tape.GetString(node);
					}
					else
					{
						object value = _tape.ToObject(node);
						target = value == null ? null : value.ToString();
					}

					return true;
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target = tmp.ToString();
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref Guid target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					return Guid.TryParse(tmp?.ToString(), out target);
				}
				return false;
			}


			public bool Serialize(string key, ref StringBuilder target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					if (tmp == null)
						target = null;
					else
						target.Append(tmp.ToString());
					return true;
				}
				return false;
			}

			private readonly string[] _standardFormats = new[] { "O" };
			public bool Serialize(string key, ref DateTime target, params string[] formats)
			{

				object tmp;
				if (PeekMember(key, out tmp))
				{
					if (tmp == null)
						return false;

					if (formats.Length == 0) formats = _standardFormats;
					for (var i = 0; i < formats.Length; i++)
					{
						try
						{
							target = DateTime.ParseExact(tmp.ToString(), formats[i], CultureInfo.InvariantCulture);
						}
						catch (FormatException)
						{
							continue;
						}

						return true;
					}

					JsonLog.Warning("DateTime could not deserialize: " + tmp + "  " + string.Join(",", formats) + "\n" + new StackTrace());
					return false;
				}
				return false;
			}

#if BEAMABLE_ENABLE_UNITY_SERIALIZATION_TYPES
			public bool Serialize(string key, ref Rect target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals == null || vals.Count != 4)
						return false;
					target = new Rect(Convert.ToSingle(vals[0]), Convert.ToSingle(vals[1]), Convert.ToSingle(vals[2]), Convert.ToSingle(vals[3]));
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref Vector2 v)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals != null && vals.Count == 2)
					{
						v.x = Convert.ToSingle(vals[0]);
						v.y = Convert.ToSingle(vals[1]);
						return true;
					}
				}
				return false;
			}

			public bool Serialize(string key, ref Vector3 v)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals != null && vals.Count == 3)
					{
						v.x = Convert.ToSingle(vals[0]);
						v.y = Convert.ToSingle(vals[1]);
						v.z = Convert.ToSingle(vals[2]);
						return true;
					}
				}
				return false;
			}

			public bool Serialize(string key, ref Vector4 v)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals != null && vals.Count == 4)
					{
						v.x = Convert.ToSingle(vals[0]);
						v.y = Convert.ToSingle(vals[1]);
						v.z = Convert.ToSingle(vals[2]);
						v.w = Convert.ToSingle(vals[3]);
						return true;
					}
				}
				return false;
			}

			public bool Serialize(string key, ref Color v)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals != null && vals.Count == 4)
					{
						v.r = Convert.ToSingle(vals[0]);
						v.g = Convert.ToSingle(vals[1]);
						v.b = Convert.ToSingle(vals[2]);
						v.a = Convert.ToSingle(vals[3]);
						return true;
					}
				}
				return false;
			}

			public bool Serialize(string key, ref Quaternion target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					IList vals = tmp as IList;
					if (vals == null || vals.Count != 4)
						return false;
					target = new Quaternion(Convert.ToSingle(vals[0]),
					   Convert.ToSingle(vals[1]),
					   Convert.ToSingle(vals[2]),
					   Convert.ToSingle(vals[3]));
					return true;
				}
				return false;
			}

			public bool Serialize(string key, ref Gradient target)
			{
				object tmp;
				if (PeekMember(key, out tmp))
				{
					// the parser gives a list of lists of numbers, never a List<List<float>>.
					IList data = tmp as IList;
					if (data == null || data.Count != 2)
						return false;

					IList alphaKeys = data[0] as IList;
					IList colorKeys = data[1] as IList;
					if (alphaKeys == null || colorKeys == null)
						return false;
					if (alphaKeys.Count % 2 != 0)
						return false;
					if (colorKeys.Count % 4 != 0)
						return false;

					if (target == null)
					{
						target = new Gradient();
					}

					var newAlphaKeys = new GradientAlphaKey[alphaKeys.Count / 2];
					var newColorKeys = new GradientColorKey[colorKeys.Count / 4];

					int index = 0;
					for (int i = 0; i < alphaKeys.Count; i = i + 2)
					{
						GradientAlphaKey ak = new GradientAlphaKey(Convert.ToSingle(alphaKeys[i + 1]), Convert.ToSingle(alphaKeys[i]));
						newAlphaKeys[index] = ak;
						index++;

					}
					index = 0;
					for (int i = 0; i < colorKeys.Count; i = i + 4)
					{
						GradientColorKey ck = new GradientColorKey(
							new Color(Convert.ToSingle(colorKeys[i + 1]), Convert.ToSingle(colorKeys[i + 2]), Convert.ToSingle(colorKeys[i + 3])),
							Convert.ToSingle(colorKeys[i]));
						newColorKeys[index] = ck;
						index++;
					}

					// in Unity the two properties give copies, so the arrays are filled first and assigned whole.
					target.alphaKeys = newAlphaKeys;
					target.colorKeys = newColorKeys;
					return true;
				}
				return false;
			}
#endif

			public bool Serialize<T>(string key, ref T value)
			   where T : ISerializable
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node < 0)
					{
						return false;
					}

					JsonTapeKind kind = _tape.KindOf(node);
					if (kind == JsonTapeKind.Null)
					{
						// clear if value is explicitly set to null
						value = default(T);
						return true;
					}

					if (value == null)
					{
						object elem = null;
						if (CreateElemFromNode(typeof(T), node, ref elem))
						{
							value = (T)elem;
						}
						return elem != null;
					}

					if (kind == JsonTapeKind.Object)
					{
						SerializeWithNode(ref value, node);
						return true;
					}

					// anything else is an error, which the code below reports.
				}

				object tmp;
				if (TryGetMember(key, out tmp))
				{
					if (tmp == null)
					{
						// clear if value is explicitly set to null
						value = default(T);
						return true;
					}

					if (value == null)
					{
						object elem = null;
						if (CreateElemType(typeof(T), tmp, ref elem))
						{
							value = (T)elem;
						}
						return elem != null;
					}

					if (value != null)
					{
						return InternalSerialize<T>(key, ref value);
					}
				}
				return false;
			}

			public bool SerializeInline<T>(string key, ref T value)
			   where T : ISerializable
			{
				if (value == null)
				{
					JsonLog.Error("Cannot deserialize into null value when type doesn't conform to new()");
					return false;
				}
				return InternalSerialize<T>(key, ref value);
			}

			private T ExtractKey<T>(string key) where T : class
			{
				object entry;
				if (!TryGetMember(key, out entry))
				{
					return default(T);
				}

				var list = entry as T;
				if (list == null && entry != null)
				{
					JsonLog.Error(string.Format("Could not match data ({0}) to field: {1} != {2}", key, typeof(T), entry.GetType()));
				}
				return list;
			}

			/// <summary>
			/// Get the list of a member, to make elements of <paramref name="elemType"/> from.
			/// </summary>
			private IList ExtractList(string key, Type elemType)
			{
				if (UsesTape && KeepsNoList(elemType))
				{
					int node = Find(key);
					if (node < 0)
					{
						return null;
					}

					if (_tape.KindOf(node) == JsonTapeKind.Array)
					{
						return ListToReadFrom(node, key);
					}

					// anything else is an error, which the code below reports.
				}

				return ExtractKey<IList>(key);
			}

			public bool SerializeILL<T>(string key, ref LinkedList<T> ill) where T : ClassPool<T>, new()
			{
				var list = ExtractList(key, typeof(T));
				if (list == null)
				{
					return false;
				}

				try
				{
					InternalSerializeILList<T>(list, ill);
				}
				finally
				{
					DoneReadingFrom(list);
				}

				return true;
			}

			private void InternalSerializeILList<T>(IList list, LinkedList<T> target)
			   where T : ClassPool<T>, new()
			{
				// create an elem and see if it has an id field
				Type elemType = typeof(T);

				if (target == null)
				{
					target = new LinkedList<T>();
				}

				// merge/replace existing based on id string
				// This is mainly used by our client/server sync, but can be used to merge/replace any data
				if ((mode == ListMode.kMerge) && (typeof(ISerializeIdentifiable).IsAssignableFrom(elemType)))
				{
					// go through the list of dictionaries (one per class) and see if ID's match
					for (int i = 0; i < list.Count; ++i)
					{
						var d = list[i] as IDictionary<string, object>;
						bool found = false;
						if (d != null && d.ContainsKey("id"))
						{
							long id = Convert.ToInt64(d["id"]);
							// see if we have an entry in our current list
							var node = target.First;
							while (node != null)
							{
								var val = node.Value;

								// Safety Checked Above
								var identifiable = (ISerializeIdentifiable)val;
								long lhs = identifiable.SerializationID;

								if (id == lhs)
								{
									// we do, so just deserialize it over the old one to preserve any data not specified
									SerializeWith(ref identifiable, d);
									found = true;
									break;
								}
								node = node.Next;
							}
						}

						// our id is not in the list, so add a new entry
						if (!found)
						{
							T elem = ClassPool<T>.Spawn();
							ISerializable ml = elem as ISerializable;
							SerializeWith(ref ml, d);
							target.AddLast(elem.poolNode);
						}
					}
				}
				else // replace or merge with no id
				{
					// clear list
					var node = target.First;
					while (node != null)
					{
						//we have a node that we will remove and recycle.  Remove it from the list before recycling.
						//removing node will set its own prev/next to null
						target.Remove(node);

						var ecp = node.Value as ClassPool<T>;
						if (ecp != null)
						{
							ecp.Recycle();
						}

						//now set our next item to be the new front of the list to continue clearing.
						node = target.First;
					}

					for (int j = 0; j < list.Count; ++j)
					{
						var d = list[j] as IDictionary<string, object>;
						T elem = ClassPool<T>.Spawn();
						ISerializable ml = elem as ISerializable;
						SerializeWith(ref ml, d);

						target.AddLast(elem.poolNode);
					}
				}
			}

			private void SerializeWith<T>(ref T serializable, IDictionary<string, object> dict)
			   where T : ISerializable
			{
				IDictionary<string, object> old = curDict;
				int oldNode = _node;
				int oldHint = _hint;
				curDict = dict;
				_node = NoNode;
				try
				{
					serializable.Serialize(this);
				}
				finally
				{
					curDict = old;
					_node = oldNode;
					_hint = oldHint;
				}
			}

			/// <summary>
			/// Let <paramref name="serializable"/> read itself from an object on the tape.
			/// </summary>
			private void SerializeWithNode<T>(ref T serializable, int objectNode)
			   where T : ISerializable
			{
				IDictionary<string, object> old = curDict;
				int oldNode = _node;
				int oldHint = _hint;
				curDict = _tape.GetDeferredObject(objectNode);
				_node = objectNode;
				_hint = 0;
				try
				{
					serializable.Serialize(this);
				}
				finally
				{
					curDict = old;
					_node = oldNode;
					_hint = oldHint;
				}
			}

			/// <summary>
			/// <see cref="CreateElemType"/> for a value on the tape. An object for a serializable
			/// type is read where it is. Every other value is made first, and goes the old way.
			/// A list that is made here is a copy of its own: see <see cref="KeepsNoList"/>.
			/// </summary>
			private bool CreateElemFromNode(Type elemType, int node, ref object target)
			{
				JsonTapeKind kind = _tape.KindOf(node);
				if (kind == JsonTapeKind.Object)
				{
					if (factories.Count == 0 && typeof(ISerializable).IsAssignableFrom(elemType))
					{
						return CreateSerializableFromNode(elemType, node, ref target);
					}

					// a factory, or an element that is the dictionary itself, gets the dictionary
					// the tape has for the object.
					return CreateElemType(elemType, _tape.GetDeferredObject(node), ref target);
				}
				else if (kind == JsonTapeKind.String && elemType == typeof(string))
				{
					target = _tape.GetString(node);
					return true;
				}

				return CreateElemType(elemType, _tape.ToObject(node), ref target);
			}

			private bool CreateSerializableFromNode(Type elemType, int node, ref object target)
			{
				if (_tape.MayHaveChanged(node))
				{
					// the dictionary of the object says what it holds now.
					return CreateElemType(elemType, _tape.GetDeferredObject(node), ref target);
				}

				// A partial object is not made: the tree path says so, and keeps nothing of the copy
				// it is given here. An object that says it is not partial is read where it is.
				int hint = 0;
				int partial = _tape.FindMember(node, "partial", ref hint);
				if (partial >= 0 && Convert.ToBoolean(_tape.ToObject(partial)))
				{
					return CreateElemType(elemType, _tape.ToObject(node), ref target);
				}

				object elem = CreateInstance(elemType);
				ISerializable serializable = (ISerializable)elem;
				SerializeWithNode(ref serializable, node);
				target = elem;
				return true;
			}

			/// <summary>
			/// Read the array at <paramref name="arrayNode"/> of the tape into <paramref name="target"/>.
			/// </summary>
			/// <param name="key">the member the array is, or null when it is the whole document.</param>
			internal void SerializeArrayNode<T>(int arrayNode, ref T[] target, string key = null)
			{
				int count = _tape.CountOf(arrayNode);

				//create new array if length has changed
				if (target == null || count != target.Length)
				{
					target = new T[count];
				}

				// nobody has the list of a whole document. For a member see ListReadFromTape.
				JsonTape tape = _tape;
				int watch = key != null ? tape.Watch(curDict, key) : -1;
				try
				{
					int node = tape.FirstChild(arrayNode);
					for (int i = 0; ; ++i)
					{
						// one comparison for every element while no dictionary has read itself.
						object held;
						if (watch >= 0 && tape.MayHaveChanged(arrayNode) && tape.TryGetWatched(watch, out held) && held is IList inTree)
						{
							// the array has the length the list had when the read began. A list that has
							// grown since does not fit, which is an error here as it is from a tree.
							for (; i < inTree.Count; ++i)
							{
								object fromList = null;
								CreateElemType(typeof(T), inTree[i], ref fromList);
								target[i] = fromList == null ? default(T) : (T)fromList;
							}

							return;
						}

						if (i >= count)
						{
							return;
						}

						object elem = null;
						CreateElemFromNode(typeof(T), node, ref elem);

						// an element that could not be made was reported, and is left empty.
						target[i] = elem == null ? default(T) : (T)elem;
						node = tape.Next(node);
					}
				}
				finally
				{
					tape.Unwatch(watch);
				}
			}

			private void InternalSerializeListSoftReplace(IList list, IList target, Type elemType)
			{
				// As list is deserialized, partition
				int outIndex = 0;
				for (int i = 0; i < list.Count; ++i)
				{
					var d = list[i] as IDictionary<string, object>;
					if (d == null) continue;

					bool found = false;
					object idObject;
					if (d.TryGetValue("id", out idObject))
					{
						long id = Convert.ToInt64(idObject);
						// see if we have an entry in our current list
						for (int j = 0; j < target.Count; ++j)
						{
							// Safety Checked Above
							var targetElem = (ISerializeIdentifiable)target[j];
							long lhs = targetElem.SerializationID;

							if (id == lhs)
							{
								SerializeWith(ref targetElem, d);
								if (outIndex < j)
								{
									target[j] = target[outIndex];
									target[outIndex] = targetElem;
								}
								if (outIndex <= j)
								{
									outIndex++;
								}
								found = true;
								break;
							}
						}
					}

					// our id is not in the list, so add a new entry
					if (!found)
					{
						object elem = null;
						if (CreateElemType(elemType, list[i], ref elem))
						{
							if (outIndex < target.Count)
							{
								target.Add(target[outIndex]);
								target[outIndex] = elem;
							}
							else
							{
								target.Add(elem);
							}
							outIndex++;
						}
					}
				}

				// remove end of array
				for (int i = target.Count - 1; i >= outIndex; --i)
				{
					var deleteable = target[i] as IDeletable;
					target.RemoveAt(i);
					if (deleteable != null)
					{
						deleteable.AfterDelete();
					}
				}
			}

			private void InternalSerializeList<TList>(IList list, TList target)
			   where TList : IList
			{
				// create an elem and see if it has an id field
				Type elemType = typeof(TList).GetGenericArguments()[0];

				// merge/replace existing based on id string
				// This is mainly used by our client/server sync, but can be used to merge/replace any data
				if ((mode == ListMode.kReplace) || (!typeof(ISerializeIdentifiable).IsAssignableFrom(elemType)) || target.Count == 0)
				{
					// replace or merge with no id
					target.Clear();
					for (int j = 0; j < list.Count; ++j)
					{
						object elem = null;
						if (CreateElemType(elemType, list[j], ref elem))
						{
							target.Add(elem);
						}
					}
				}
				else if (mode == ListMode.kSoftReplace)
				{
					InternalSerializeListSoftReplace(list, target, elemType);
				}
				else
				{
					// go through the list of dictionaries (one per class) and see if ID's match
					for (int i = 0; i < list.Count; ++i)
					{
						var d = list[i] as IDictionary<string, object>;
						bool found = false;
						if (d != null && d.ContainsKey("id"))
						{
							long id = Convert.ToInt64(d["id"]);
							// see if we have an entry in our current list
							for (int j = 0; j < target.Count; ++j)
							{
								// Safety Checked Above
								var targetElem = (ISerializeIdentifiable)target[j];
								long lhs = targetElem.SerializationID;

								if (id == lhs)
								{
									// we do, so just deserialize it over the old one to preserve any data not specified
									SerializeWith(ref targetElem, d);
									found = true;
									break;
								}
							}
						}

						// our id is not in the list, so add a new entry
						if (!found)
						{
							object elem = null;
							if (CreateElemType(elemType, list[i], ref elem))
							{
								target.Add(elem);
							}
						}
					}
				}
			}


			public bool SerializeKnownList<TElem>(string key, ref List<TElem> value) where TElem : ISerializable, new()
			{
				return SerializeList(key, ref value);
			}
			public bool SerializeList<TList>(string key, ref TList value) where TList : IList, new()
			{
				if (UsesTape)
				{
					int arrayNode = Find(key);
					if (arrayNode < 0)
					{
						return false;
					}

					Type elemType = typeof(TList).GetGenericArguments()[0];
					bool replaces = (mode == ListMode.kReplace) || (!typeof(ISerializeIdentifiable).IsAssignableFrom(elemType)) || value == null || value.Count == 0;
					if (_tape.KindOf(arrayNode) == JsonTapeKind.Array && replaces && KeepsNoList(elemType))
					{
						// replace or merge with no id
						var filled = value != null ? value : new TList();
						filled.Clear();
						JsonTape tape = _tape;
						int count = tape.CountOf(arrayNode);
						int node = tape.FirstChild(arrayNode);
						int watch = tape.Watch(curDict, key);
						try
						{
							for (int j = 0; ; ++j)
							{
								// one comparison for every element while no dictionary has read itself.
								object held;
								if (tape.MayHaveChanged(arrayNode) && tape.TryGetWatched(watch, out held) && held is IList inTree)
								{
									for (; j < inTree.Count; ++j)
									{
										object fromList = null;
										if (CreateElemType(elemType, inTree[j], ref fromList))
										{
											filled.Add(fromList);
										}
									}

									break;
								}

								if (j >= count)
								{
									break;
								}

								object elem = null;
								if (CreateElemFromNode(elemType, node, ref elem))
								{
									filled.Add(elem);
								}

								node = tape.Next(node);
							}
						}
						finally
						{
							tape.Unwatch(watch);
						}

						value = filled;
						return true;
					}

					// Elements that are matched by their id are read from a list. Anything that
					// is not an array is an error, which the code below reports.
				}

				var list = ExtractList(key, typeof(TList).GetGenericArguments()[0]);
				if (list == null)
				{
					return false;
				}

				var target = value != null ? value : new TList();
				try
				{
					InternalSerializeList<TList>(list, target);
				}
				finally
				{
					DoneReadingFrom(list);
				}

				value = target;
				return true;
			}

			public bool SerializeArray<T>(string key, ref T[] target)
			{
				if (UsesTape)
				{
					int arrayNode = Find(key);
					if (arrayNode < 0)
					{
						return false;
					}

					if (_tape.KindOf(arrayNode) == JsonTapeKind.Array && KeepsNoList(typeof(T)))
					{
						SerializeArrayNode(arrayNode, ref target, key);
						return true;
					}

					// Elements that keep a list are read from the list of the tree. Anything
					// that is not an array is an error, which the code below reports.
				}

				var list = ExtractList(key, typeof(T));
				if (list == null)
				{
					return false;
				}

				//create new array if length has changed
				if (target == null || list.Count != target.Length)
				{
					target = new T[list.Count];
				}

				// copy data, no smart merge/replace in this mode - full replace only..
				for (int i = 0; i < list.Count; ++i)
				{
					object elem = null;
					CreateElemType(typeof(T), list[i], ref elem);

					// an element that could not be made was reported, and is left empty.
					target[i] = elem == null ? default(T) : (T)elem;
				}
				return true;
			}

			private void InternalSerializeObject(string key, object value, Type type)
			{
				if (typeof(ISerializable).IsAssignableFrom(type))
				{
					ISerializable serializable = (ISerializable)value;
					InternalSerialize(key, ref serializable);
				}
				else if (typeof(IList).IsAssignableFrom(type))
				{
					var listIn = ExtractKey<IList>(key);
					var listOut = value as IList;
					if (listIn != null)
					{
						InternalSerializeList(listIn, listOut);
					}
				}
				else
				{
					throw new ArgumentException(string.Format("Invalid JsonSerializable dictionary value", type));
				}
			}

			private bool InternalSerialize<T>(string key, ref T value)
			   where T : ISerializable
			{
				if (UsesTape)
				{
					int node = Find(key);
					if (node >= 0 && _tape.KindOf(node) == JsonTapeKind.Object)
					{
						SerializeWithNode(ref value, node);
						return true;
					}

					// missing, null or an error, which the code below tells apart.
				}

				object entry;
				TryGetMember(key, out entry);
				if (entry == null)
				{
					return false;
				}

				IDictionary<string, object> d = entry as IDictionary<string, object>;
				if (d != null)
				{
					SerializeWith(ref value, d);
					return true;
				}
				else
				{
					JsonLog.Error(string.Format("Could not match data ({0}) to field: {1} != {2}", key, typeof(T), entry.GetType()));
					return false;
				}
			}

			private bool CreateElemType(Type elemType, object data, ref object target)
			{
				if (data == null)
				{
					// a null in the JSON: null for a type that can hold it, and the zero value for one that cannot.
					target = elemType.IsValueType && Nullable.GetUnderlyingType(elemType) == null
						? Activator.CreateInstance(elemType)
						: null;
					return true;
				}

				// a nullable that is not null is read as the value it holds.
				elemType = Nullable.GetUnderlyingType(elemType) ?? elemType;

				IDictionary<string, object> d = data as IDictionary<string, object>;
				var dataType = data.GetType();

				if (d != null && typeof(ISerializable).IsAssignableFrom(elemType))
				{
					ISerializable serializable = null;

					for (int i = 0; i < factories.Count; i++)
					{
						if (factories[i].CanCreate(elemType))
						{
							serializable = factories[i].TryCreate(elemType, d);
							target = serializable;
							if (target != null)
							{
								SerializeWith(ref serializable, d);
								return true;
							}
							else
							{
								JsonLog.Verbose("Nested update for {0}:{1} ignored, no root object found.", elemType.Name, d["id"]);
								return false;
							}
						}
					}

					if (JsonSerializable.IsPartial(d))
					{
						JsonLog.Verbose("Nested update for {0}:{1} ignored, no root object found.", elemType.Name, d["id"]);
						return false;
					}

					object elem = CreateInstance(elemType);
					serializable = (ISerializable)elem;
					SerializeWith(ref serializable, d);
					target = elem;
					return true;
				}
				else if (elemType == dataType)
				{
					target = data;
					return true;
				}
				else if (d != null && typeof(IDictionary).IsAssignableFrom(elemType))
				{
					// a map as an element: each value is made as the map's value type.
					Type valueType = typeof(object);
					foreach (var i in elemType.GetInterfaces())
					{
						if (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDictionary<,>))
						{
							valueType = i.GetGenericArguments()[1];
						}
					}

					var map = (IDictionary)CreateInstance(elemType);
					foreach (var kvp in d)
					{
						object value = null;
						if (kvp.Value == null || CreateElemType(valueType, kvp.Value, ref value))
						{
							map[kvp.Key] = value;
						}
					}
					target = map;
					return true;
				}
				else if (elemType.IsPrimitive && dataType.IsPrimitive)
				{
					target = Convert.ChangeType(data, elemType);
					return true;
				}
				else if (elemType == typeof(object))   // allow serialization of json data to type object
				{
					target = data;
					return true;
				}
				else if (elemType.IsEnum)
				{
					if (dataType.IsPrimitive)
					{
						target = Enum.ToObject(elemType, NumberForEnum(elemType, data));
					}
					else
					{
						target = Enum.Parse(elemType, data.ToString());
					}
					return true;
				}
				else
				{
					JsonLog.Error(string.Format("List derserialization error, type {0} != type {1}", elemType, data.GetType()));
					return false;
				}
			}

			// we have to handle value types manually because they have no constructors. Strangely, Activator.CreateInstance works fine
			// on OSX, but fails on the iPhone; likely due to a completely different path due to the AOT compiler.
			private object CreateInstance(Type type)
			{
				if (type == typeof(string))
				{
					return "";
				}
				else if (type == typeof(int))
				{
					return 0;
				}
				else if (type == typeof(float))
				{
					return 0.0f;
				}
				else if (type == typeof(double))
				{
					return 0.0;
				}
				else if (type == typeof(uint))
				{
					return (uint)0;
				}

				try
				{
					return Activator.CreateInstance(type);
				}
				catch (MissingMethodException)
				{
					JsonLog.Error(string.Format("Derserialization error, type {0} has no empty constructor.", type));
					return null;
				}
			}
		}

		public static bool IsPartial(IDictionary<string, object> dict)
		{
			object partial = null;
			if (dict.TryGetValue("partial", out partial))
			{
				return Convert.ToBoolean(partial);
			}
			return false;
		}
	}
}
