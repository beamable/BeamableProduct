using Beamable.Serialization.SmallerJSON;
using System;
using System.Text;

namespace Beamable.Editor.BeamCli.UI
{
	public static class JsonHighlighterUtil
	{
		private const string OBJECT_OPEN = "{";
		private const string OBJECT_CLOSE = "}";
		private const string ARRAY_OPEN = "[";
		private const string ARRAY_CLOSE = "]";
		private const string KEY_OPEN = "<color=#fbb863>";
		private const string KEY_CLOSE = "</color>";
		private const string VAL_OPEN = "<color=#ffeedb>";
		private const string BOOL_OPEN = "<color=#ffd9ae>";
		private const string STR_OPEN = "<color=#bfb8b5>";
		private const string VAL_CLOSE = KEY_CLOSE;
		private const string KEY_SEPARATOR = ": ";
		private const string VALUE_SEPARATOR = ", ";
		private const string INDENT = "  ";
		private const string LINEBREAK = "\n";
		
		public static string HighlightJson(string json)
		{
			var dict = (ArrayDict)Json.Deserialize(json);
			return HighlightJson(dict);
		}
		
		public static string HighlightJson(ArrayDict dict)
		{
			var highlighter = new Highlighter();
			Json.Walk(dict, highlighter);
			return highlighter.sb.ToString();
		}

		/// <summary>
		/// Writes the document with colours and indentation, as <see cref="Json.Walk"/> goes over it.
		/// </summary>
		private class Highlighter : IJsonTreeVisitor
		{
			public readonly StringBuilder sb = new StringBuilder();

			// how deep the line that is being written is indented.
			private int _indents;

			private void AppendIndents()
			{
				for (var i = 0; i < _indents; i++)
				{
					sb.Append(INDENT);
				}
			}

			public void BeginObject(int count)
			{
				sb.Append(OBJECT_OPEN);
				if (count > 0)
				{
					sb.Append(LINEBREAK);
				}

				_indents++;
			}

			public void Key(string key, int index)
			{
				if (index > 0)
				{
					// the entry before this one ends here.
					sb.Append(VALUE_SEPARATOR);
					sb.Append(LINEBREAK);
				}

				AppendIndents();
				sb.Append(KEY_OPEN);
				sb.Append(key);
				sb.Append(KEY_CLOSE);
				sb.Append(KEY_SEPARATOR);
			}

			public void EndObject(int count)
			{
				if (count > 0)
				{
					sb.Append(LINEBREAK);
				}

				_indents--;
				AppendIndents();
				sb.Append(OBJECT_CLOSE);
			}

			public void BeginArray(int count)
			{
				sb.Append(ARRAY_OPEN);
				_indents++;
			}

			public void Element(int index)
			{
				if (index > 0)
				{
					sb.Append(VALUE_SEPARATOR);
				}

				sb.Append(LINEBREAK);
				AppendIndents();
			}

			public void EndArray(int count)
			{
				sb.Append(LINEBREAK);
				_indents--;
				AppendIndents();
				sb.Append(ARRAY_CLOSE);
			}

			public void Value(object value)
			{
				if (value is int || value is float || value is long || value is ulong || value is double || value is bool)
				{
					sb.Append(BOOL_OPEN);
					sb.Append(value.ToString().ToLowerInvariant());
					sb.Append(VAL_CLOSE);
				}
				else if (value is string)
				{
					sb.Append(STR_OPEN);
					sb.Append("\"");
					sb.Append(VAL_CLOSE);

					sb.Append(BOOL_OPEN);
					sb.Append(value.ToString());
					sb.Append(VAL_CLOSE);

					sb.Append(STR_OPEN);
					sb.Append("\"");
					sb.Append(VAL_CLOSE);
				}
				else
				{
					// null, and any other kind of value, is left out.
				}
			}
		}
	}
}
