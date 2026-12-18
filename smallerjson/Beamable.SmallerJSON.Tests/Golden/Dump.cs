using Beamable.Serialization.SmallerJSON;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Golden;

/// <summary>
/// Writes values as text for the golden files. It does not use the library's own serializer, so
/// a change in the serializer cannot hide a change in the parser or the object mapper.
/// The output is plain ASCII on one line.
/// </summary>
public static class Dump
{
	private const int MAX_DEPTH = 14;

	/// <summary>
	/// Quote a string, with everything outside printable ASCII written as \uXXXX.
	/// </summary>
	public static string Quote(string value)
	{
		if (value == null) return "null";
		var sb = new StringBuilder(value.Length + 2);
		sb.Append('"');
		foreach (var c in value)
		{
			if (c == '"' || c == '\\')
			{
				sb.Append('\\').Append(c);
			}
			else if (c >= 32 && c <= 126)
			{
				sb.Append(c);
			}
			else
			{
				sb.Append("\\u").Append(((int)c).ToString("x4"));
			}
		}

		sb.Append('"');
		return sb.ToString();
	}

	/// <summary>
	/// Describe the untyped tree the parser returns. Numbers carry a suffix, so that a long and a
	/// double with the same value read differently.
	/// </summary>
	public static string Tree(object node)
	{
		var sb = new StringBuilder();
		Tree(node, sb);
		return sb.ToString();
	}

	private static void Tree(object node, StringBuilder sb)
	{
		switch (node)
		{
			case null:
				sb.Append("null");
				break;
			case string s:
				sb.Append(Quote(s));
				break;
			case bool b:
				sb.Append(b ? "true" : "false");
				break;
			case long l:
				sb.Append(l.ToString(CultureInfo.InvariantCulture)).Append('L');
				break;
			case double d:
				sb.Append(d.ToString("R", CultureInfo.InvariantCulture)).Append('D');
				break;
			case ArrayDict dict:
				sb.Append('{');
				var firstEntry = true;
				foreach (var kvp in dict)
				{
					if (!firstEntry) sb.Append(',');
					firstEntry = false;
					sb.Append(Quote(kvp.Key)).Append(':');
					Tree(kvp.Value, sb);
				}

				sb.Append('}');
				break;
			case IList list:
				if (!(node is List<object>)) sb.Append('<').Append(Name(node.GetType())).Append('>');
				sb.Append('[');
				for (var i = 0; i < list.Count; i++)
				{
					if (i > 0) sb.Append(',');
					Tree(list[i], sb);
				}

				sb.Append(']');
				break;
			default:
				sb.Append('<').Append(Name(node.GetType())).Append('>')
				  .Append(Convert.ToString(node, CultureInfo.InvariantCulture));
				break;
		}
	}

	/// <summary>
	/// Describe a typed object graph: every instance field at every level of the class hierarchy,
	/// whether or not the library treats it as serialized.
	/// </summary>
	public static string Graph(object value)
	{
		var sb = new StringBuilder();
		Graph(value, sb, 0);
		return sb.ToString();
	}

	private static void Graph(object value, StringBuilder sb, int depth)
	{
		if (value == null)
		{
			sb.Append("null");
			return;
		}

		if (depth > MAX_DEPTH)
		{
			sb.Append("<too deep>");
			return;
		}

		var type = value.GetType();
		if (value is string s)
		{
			sb.Append(Quote(s));
			return;
		}

		if (type.IsPrimitive || type.IsEnum || value is decimal)
		{
			var text = value is char c ? Quote(c.ToString())
				: value is float f ? f.ToString("R", CultureInfo.InvariantCulture)
				: value is double d ? d.ToString("R", CultureInfo.InvariantCulture)
				: Convert.ToString(value, CultureInfo.InvariantCulture);
			sb.Append(Name(type)).Append('(').Append(text).Append(')');
			return;
		}

		if (value is Delegate || value is Type || value is MemberInfo)
		{
			sb.Append('<').Append(Name(type)).Append('>');
			return;
		}

		if (value is IDictionary dictionary)
		{
			sb.Append(Name(type)).Append('{');
			var firstEntry = true;
			// the enumerator is used directly: not every IDictionary yields DictionaryEntry from a foreach.
			var entries = dictionary.GetEnumerator();
			while (entries.MoveNext())
			{
				if (!firstEntry) sb.Append(',');
				firstEntry = false;
				Graph(entries.Key, sb, depth + 1);
				sb.Append(':');
				Graph(entries.Value, sb, depth + 1);
			}

			sb.Append('}');
			return;
		}

		if (value is IList list)
		{
			sb.Append(Name(type)).Append('[');
			for (var i = 0; i < list.Count; i++)
			{
				if (i > 0) sb.Append(',');
				Graph(list[i], sb, depth + 1);
			}

			sb.Append(']');
			return;
		}

		if (value is IEnumerable enumerable)
		{
			// sets and queues: the elements, not the private fields of the runtime's collection.
			sb.Append(Name(type)).Append('(');
			var firstElement = true;
			foreach (var element in enumerable)
			{
				if (!firstElement) sb.Append(',');
				firstElement = false;
				Graph(element, sb, depth + 1);
			}

			sb.Append(')');
			return;
		}

		sb.Append(Name(type)).Append('{');
		var first = true;
		for (var level = type; level != null && level != typeof(object) && level != typeof(ValueType); level = level.BaseType)
		{
			var fields = level
			             .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
			             .OrderBy(field => field.MetadataToken);
			foreach (var field in fields)
			{
				if (!first) sb.Append(',');
				first = false;
				sb.Append(field.Name).Append('=');
				Graph(field.GetValue(value), sb, depth + 1);
			}
		}

		sb.Append('}');
	}

	public static string Name(Type type)
	{
		if (type.IsArray)
		{
			return Name(type.GetElementType()) + "[]";
		}

		if (!type.IsGenericType)
		{
			return type.Name;
		}

		var name = type.Name;
		var tick = name.IndexOf('`');
		if (tick >= 0) name = name.Substring(0, tick);
		return name + "<" + string.Join(",", type.GetGenericArguments().Select(Name)) + ">";
	}
}
