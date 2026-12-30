using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// One serialized field of a type: its names, its type, and a way to read and write it.
	/// Instances do not change after they are built, and are safe to use from several threads.
	/// </summary>
	public sealed class SerializedFieldModel
	{
		private readonly IFieldAccessor _accessor;
		private readonly IJsonFieldWriter _writer;
		private readonly string[] _formerNames;

		/// <summary>
		/// The field this model describes.
		/// </summary>
		public FieldInfo RawField { get; }

		/// <summary>
		/// The declared type of the field.
		/// </summary>
		public Type FieldType { get; }

		/// <summary>
		/// The name the field is written under.
		/// </summary>
		public string SerializedName { get; }

		/// <summary>
		/// What is written before the value of the field: the name in quotes, and the colon.
		/// </summary>
		internal string JsonNamePrefix { get; }

		/// <summary>
		/// The first name that is looked for when the field is read.
		/// </summary>
		public string ReadName { get; }

		/// <summary>
		/// Other names the field is read from when <see cref="ReadName"/> is absent.
		/// </summary>
		public ReadOnlyCollection<string> FormerlySerializedAs { get; }

		/// <summary>
		/// An ignored field is listed in <see cref="SerializedTypeModel.AllFields"/> only.
		/// </summary>
		public bool IsIgnored { get; }

		public SerializedFieldModel(SerializedFieldDescription description, IFieldAccessor accessor = null)
		{
			RawField = description.Field ?? throw new ArgumentException("The description has no field.", nameof(description));
			FieldType = RawField.FieldType;
			SerializedName = description.SerializedName;

			// a name is nearly always plain. One that a convention made up may hold a quote or
			// a backslash, which would break the document. Characters outside ASCII stay as they are.
			JsonNamePrefix = "\"" + Json.EscapeString(SerializedName, false) + "\":";
			ReadName = description.ReadName;
			IsIgnored = description.IsIgnored;

			var formerNames = description.FormerlySerializedAs;
			_formerNames = new string[formerNames == null ? 0 : formerNames.Count];
			for (var i = 0; i < _formerNames.Length; i++)
			{
				_formerNames[i] = formerNames[i];
			}

			FormerlySerializedAs = new ReadOnlyCollection<string>(_formerNames);
			_accessor = accessor ?? ReflectionFieldAccessorFactory.Instance.Create(RawField);
			_writer = _accessor as IJsonFieldWriter;
		}

		/// <summary>
		/// Append the value of the field on <paramref name="target"/> as JSON, when the accessor
		/// can do that without boxing the value. See <see cref="IJsonFieldWriter"/>.
		/// </summary>
		/// <returns>false when nothing was appended, and the value must be read and written the usual way</returns>
		internal bool TryAppend(object target, StringBuilder builder)
		{
			return _writer != null && _writer.TryAppend(target, builder);
		}

		/// <summary>
		/// Read the field from <paramref name="target"/>.
		/// </summary>
		public object GetValue(object target)
		{
			return _accessor.GetValue(target);
		}

		/// <summary>
		/// Write the field on <paramref name="target"/>. The value must fit the field; when it
		/// does not, the accessor throws.
		/// </summary>
		public void SetValue(object target, object value)
		{
			_accessor.SetValue(target, value);
		}

		/// <summary>
		/// Write the field on <paramref name="target"/>, but only when <paramref name="value"/> is
		/// an instance of <see cref="FieldType"/>. A null value is never written.
		/// </summary>
		/// <returns>true when the field was written</returns>
		public bool TrySetValue(object target, object value)
		{
			if (!FieldType.IsInstanceOfType(value))
			{
				return false;
			}

			_accessor.SetValue(target, value);
			return true;
		}

		/// <summary>
		/// Find the value of this field in a parsed JSON object. <see cref="ReadName"/> is tried
		/// first, and then each of <see cref="FormerlySerializedAs"/> in order.
		/// </summary>
		public bool TryRead(IDictionary<string, object> source, out object value)
		{
			if (source.TryGetValue(ReadName, out value))
			{
				return true;
			}

			for (var i = 0; i < _formerNames.Length; i++)
			{
				if (source.TryGetValue(_formerNames[i], out value))
				{
					return true;
				}
			}

			value = null;
			return false;
		}

		/// <summary>
		/// Check if <paramref name="name"/> is one of the names this field is read from.
		/// The comparison is ordinal.
		/// </summary>
		public bool IsReadFrom(string name)
		{
			if (string.Equals(name, ReadName, StringComparison.Ordinal))
			{
				return true;
			}

			for (var i = 0; i < _formerNames.Length; i++)
			{
				if (string.Equals(name, _formerNames[i], StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		internal int FindOnTape(JsonTape tape, int node, ref int hint)
		{
			int member = tape.FindMember(node, ReadName, ref hint);
			for (int i = 0; member < 0 && i < _formerNames.Length; i++)
			{
				member = tape.FindMember(node, _formerNames[i], ref hint);
			}

			return member;
		}

		public override string ToString()
		{
			return $"{RawField.DeclaringType?.Name}.{RawField.Name} as \"{SerializedName}\"";
		}
	}
}
