using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// What a serializer needs to know about a type: its serialized fields in order, and how to
	/// make an instance. A model is built once for each type by a <see cref="TypeModelCache"/>,
	/// and does not change afterwards.
	/// </summary>
	public sealed class SerializedTypeModel
	{
		private static readonly SerializedFieldModel[] NoFields = new SerializedFieldModel[0];

		// arrays, for loops that must not allocate an enumerator.
		internal readonly SerializedFieldModel[] FieldArray;
		internal readonly SerializedFieldModel[] AllFieldArray;

		private Dictionary<string, SerializedFieldModel> _bySerializedName;

		/// <summary>
		/// true when an object of this type can be filled while its JSON is read, member by
		/// member: each field is read from one name only, no two fields are read from the same
		/// name, and there are few enough fields to keep track of in one 64-bit number.
		/// When it is false, the JSON object is parsed first and the fields look their values up.
		/// </summary>
		internal readonly bool CanBeReadInOnePass;

		/// <summary>
		/// The type this model describes.
		/// </summary>
		public Type Type { get; }

		/// <summary>
		/// The serialized fields, in the order they are written, without the ignored ones.
		/// </summary>
		public ReadOnlyCollection<SerializedFieldModel> Fields { get; }

		/// <summary>
		/// The serialized fields, in the order they are written, with the ignored ones.
		/// </summary>
		public ReadOnlyCollection<SerializedFieldModel> AllFields { get; }

		/// <summary>
		/// When the type holds other values (a list, a dictionary, a nullable or another wrapper),
		/// the type of those values. Otherwise null.
		/// </summary>
		public Type ElementType { get; }

		/// <summary>
		/// true when the type implements <see cref="ISerializationCallbackReceiver"/>.
		/// </summary>
		public bool HasSerializationCallbacks { get; }

		/// <summary>
		/// true when the type declares a public constructor without parameters. A struct that does
		/// not declare one reports false, although <see cref="CreateInstance"/> works for it.
		/// </summary>
		public bool HasDefaultConstructor { get; }

		/// <param name="type">The type the model describes.</param>
		/// <param name="allFields">Every serialized field, in the order they are written, ignored ones included.</param>
		/// <param name="elementType">See <see cref="ElementType"/>.</param>
		public SerializedTypeModel(Type type, IEnumerable<SerializedFieldModel> allFields = null, Type elementType = null)
		{
			Type = type ?? throw new ArgumentNullException(nameof(type));
			ElementType = elementType;
			HasSerializationCallbacks = typeof(ISerializationCallbackReceiver).IsAssignableFrom(type);
			HasDefaultConstructor = type.GetConstructor(Type.EmptyTypes) != null;

			var all = new List<SerializedFieldModel>();
			var notIgnored = new List<SerializedFieldModel>();
			if (allFields != null)
			{
				foreach (var field in allFields)
				{
					if (field == null)
					{
						throw new ArgumentException("A field model is null.", nameof(allFields));
					}

					all.Add(field);
					if (!field.IsIgnored)
					{
						notIgnored.Add(field);
					}
				}
			}

			AllFieldArray = all.Count == 0 ? NoFields : all.ToArray();
			FieldArray = notIgnored.Count == all.Count ? AllFieldArray : notIgnored.ToArray();
			AllFields = new ReadOnlyCollection<SerializedFieldModel>(AllFieldArray);
			CanBeReadInOnePass = HasOneNameForEachField(FieldArray);
			Fields = ReferenceEquals(FieldArray, AllFieldArray)
				? AllFields
				: new ReadOnlyCollection<SerializedFieldModel>(FieldArray);
		}

		private static bool HasOneNameForEachField(SerializedFieldModel[] fields)
		{
			if (fields.Length > 64)
			{
				return false;
			}

			for (var i = 0; i < fields.Length; i++)
			{
				var field = fields[i];
				if (field.ReadName == null || field.FormerlySerializedAs.Count > 0)
				{
					return false;
				}

				for (var j = 0; j < i; j++)
				{
					if (string.Equals(field.ReadName, fields[j].ReadName, StringComparison.Ordinal))
					{
						return false;
					}
				}
			}

			return true;
		}

		/// <summary>
		/// Make a new instance of <see cref="Type"/> with its constructor without parameters.
		/// </summary>
		/// <exception cref="MissingMethodException">the type has no such constructor, or is abstract</exception>
		public object CreateInstance()
		{
			return Activator.CreateInstance(Type);
		}

		/// <summary>
		/// Find a field by the name it is written under. Ignored fields are included. When two
		/// fields share a name, the first one in <see cref="AllFields"/> is returned.
		/// </summary>
		public bool TryGetField(string serializedName, out SerializedFieldModel field)
		{
			var lookup = _bySerializedName;
			if (lookup == null)
			{
				// two threads may both build the lookup. They build the same content, so it does
				// not matter which one is kept.
				lookup = new Dictionary<string, SerializedFieldModel>(AllFieldArray.Length, StringComparer.Ordinal);
				for (var i = 0; i < AllFieldArray.Length; i++)
				{
					var candidate = AllFieldArray[i];
					if (!lookup.ContainsKey(candidate.SerializedName))
					{
						lookup.Add(candidate.SerializedName, candidate);
					}
				}

				_bySerializedName = lookup;
			}

			return lookup.TryGetValue(serializedName, out field);
		}

		public override string ToString()
		{
			return $"{Type.FullName} ({FieldArray.Length} fields)";
		}
	}
}
