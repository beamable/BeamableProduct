using System;
using System.Collections.Generic;
using System.Reflection;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// What an <see cref="ITypeModelConvention"/> says about one serialized field: which field it
	/// is, and under which names it is written and read.
	/// </summary>
	public readonly struct SerializedFieldDescription
	{
		private static readonly string[] NoNames = new string[0];

		/// <summary>
		/// The field.
		/// </summary>
		public readonly FieldInfo Field;

		/// <summary>
		/// The name the field is written under.
		/// </summary>
		public readonly string SerializedName;

		/// <summary>
		/// The first name that is looked for when the field is read. Most of the time this is the
		/// same as <see cref="SerializedName"/>.
		/// </summary>
		public readonly string ReadName;

		/// <summary>
		/// Other names the field is read from when <see cref="ReadName"/> is absent, such as the
		/// names the field had before it was renamed.
		/// </summary>
		public readonly IReadOnlyList<string> FormerlySerializedAs;

		/// <summary>
		/// An ignored field is part of the type, but is left out of
		/// <see cref="SerializedTypeModel.Fields"/>. It is still listed in
		/// <see cref="SerializedTypeModel.AllFields"/>.
		/// </summary>
		public readonly bool IsIgnored;

		/// <param name="field">The field.</param>
		/// <param name="serializedName">The name the field is written under. Defaults to the name of the field.</param>
		/// <param name="readName">The first name looked for when reading. Defaults to <paramref name="serializedName"/>.</param>
		/// <param name="formerlySerializedAs">Other names the field is read from. Defaults to none.</param>
		/// <param name="isIgnored">See <see cref="IsIgnored"/>.</param>
		public SerializedFieldDescription(FieldInfo field,
		                                  string serializedName = null,
		                                  string readName = null,
		                                  IReadOnlyList<string> formerlySerializedAs = null,
		                                  bool isIgnored = false)
		{
			Field = field ?? throw new ArgumentNullException(nameof(field));
			SerializedName = serializedName ?? field.Name;
			ReadName = readName ?? SerializedName;
			FormerlySerializedAs = formerlySerializedAs ?? NoNames;
			IsIgnored = isIgnored;
		}
	}
}
