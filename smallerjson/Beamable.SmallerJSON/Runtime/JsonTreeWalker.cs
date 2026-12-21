using System.Collections;
using System.Collections.Generic;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Receives the parts of a JSON tree, in the order they are written in a document.
	/// Pass one to <see cref="Json.Walk"/>.
	///
	/// Use it for anything that goes over a whole document: printing it with indentation or
	/// colours, measuring it, searching it.
	/// </summary>
	public interface IJsonTreeVisitor
	{
		/// <summary>
		/// An object starts.
		/// </summary>
		/// <param name="count">how many entries the object has</param>
		void BeginObject(int count);

		/// <summary>
		/// The key of the next entry of the object that is open. Its value follows.
		/// </summary>
		/// <param name="key">the key, as text, not escaped</param>
		/// <param name="index">the position of the entry in the object, from 0</param>
		void Key(string key, int index);

		/// <summary>
		/// The object that was started last ends.
		/// </summary>
		/// <param name="count">how many entries the object has</param>
		void EndObject(int count);

		/// <summary>
		/// An array starts.
		/// </summary>
		/// <param name="count">how many elements the array has</param>
		void BeginArray(int count);

		/// <summary>
		/// The next element of the array that is open follows.
		/// </summary>
		/// <param name="index">the position of the element in the array, from 0</param>
		void Element(int index);

		/// <summary>
		/// The array that was started last ends.
		/// </summary>
		/// <param name="count">how many elements the array has</param>
		void EndArray(int count);

		/// <summary>
		/// A value that is not an object or an array: a <c>string</c>, a <c>long</c>, a <c>double</c>,
		/// a <c>bool</c> or <c>null</c> when the tree comes from the parser, and whatever else the
		/// tree holds when it was built by hand.
		/// </summary>
		void Value(object value);
	}

	public static partial class Json
	{
		/// <summary>
		/// Go over a JSON tree, such as the one <see cref="Deserialize(string)"/> returns, and tell
		/// <paramref name="visitor"/> about every part of it, in document order.
		///
		/// A dictionary with string keys is an object, any other list or array is an array, and
		/// everything else is a value.
		/// </summary>
		/// <param name="tree">the root of the tree. It may be a single value, or null.</param>
		/// <param name="visitor">receives the parts of the tree</param>
		public static void Walk(object tree, IJsonTreeVisitor visitor)
		{
			if (visitor == null)
			{
				throw new System.ArgumentNullException(nameof(visitor));
			}

			WalkValue(tree, visitor, 0);
		}

		// depth is how many objects and arrays this node is inside. See JsonDepth.
		private static void WalkValue(object node, IJsonTreeVisitor visitor, int depth)
		{
			if (depth >= JsonDepth.Max && (node is IDictionary<string, object> || (node is IList && !(node is string))))
			{
				JsonDepth.ThrowTooDeepToConvert();
			}

			if (node is ArrayDict arrayDict)
			{
				// the common case, without an allocation for the enumerator.
				var count = arrayDict.Count;
				visitor.BeginObject(count);
				for (int index = 0; index < count; index++)
				{
					visitor.Key(arrayDict.KeyAt(index), index);
					WalkValue(arrayDict.ValueAt(index), visitor, depth + 1);
				}

				visitor.EndObject(count);
				return;
			}

			if (node is IDictionary<string, object> dictionary)
			{
				var count = dictionary.Count;
				visitor.BeginObject(count);
				var index = 0;
				foreach (var entry in dictionary)
				{
					visitor.Key(entry.Key, index++);
					WalkValue(entry.Value, visitor, depth + 1);
				}

				visitor.EndObject(count);
				return;
			}

			if (node is IList list && !(node is string))
			{
				var count = list.Count;
				visitor.BeginArray(count);
				for (var i = 0; i < count; i++)
				{
					visitor.Element(i);
					WalkValue(list[i], visitor, depth + 1);
				}

				visitor.EndArray(count);
				return;
			}

			visitor.Value(node);
		}
	}
}
