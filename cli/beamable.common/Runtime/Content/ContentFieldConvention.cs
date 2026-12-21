using Beamable.Content;
using Beamable.Serialization.SmallerJSON.TypeModel;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Beamable.Common.Content
{
	/// <summary>
	/// The rules that decide which fields of a content type are serialized, and under which names.
	/// <see cref="TypeFieldInfoReflectionCache"/> uses them through a <see cref="TypeModelCache"/>.
	///
	/// A field is serialized when it is
	/// <list type="bullet">
	/// <item>a public instance field, declared or inherited, that is not marked [NonSerialized]
	/// and is not a delegate, or</item>
	/// <item>a non-public instance field, declared by the type or by one of its base types, that
	/// is marked [SerializeField] or [ContentField].</item>
	/// </list>
	/// The walk over the base types ends at <see cref="object"/>, <see cref="ScriptableObject"/>
	/// and <see cref="ContentObject"/>. A type the walk cannot start from (one of those three, or
	/// a type that implements <see cref="IContentObject"/> directly on top of <see cref="object"/>)
	/// has no serialized fields at all.
	///
	/// The name comes from <see cref="ContentFieldAttribute.SerializedName"/>. Without it, the
	/// backing field of an auto-property "Name" is written as "Name", and every other field under
	/// its own name. Fields are ordered by that name. A field marked [IgnoreContentField] is
	/// described as ignored.
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class ContentFieldConvention : ITypeModelConvention
	{
		public static readonly ContentFieldConvention Instance = new ContentFieldConvention();

		private static readonly SerializedFieldDescription[] NoFields = new SerializedFieldDescription[0];

		public IReadOnlyList<SerializedFieldDescription> DescribeFields(Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(nameof(type));
			}

			var privateFields = new List<FieldInfo>();
			if (!TryCollectPrivateFields(type, privateFields))
			{
				return NoFields;
			}

			var publicFields = type.GetFields(BindingFlags.Public | BindingFlags.Instance).Where(field =>
				field.GetCustomAttribute<NonSerializedAttribute>() == null &&
				!typeof(Delegate).IsAssignableFrom(field.FieldType));

			// the order is by name, with the comparison of the current culture. Fields with equal
			// names keep the order they were found in: public ones first.
			return publicFields.Union(privateFields)
			                   .Select(Describe)
			                   .OrderBy(description => description.SerializedName)
			                   .ToArray();
		}

		/// <summary>
		/// Check if the walk over the base types ends at <paramref name="type"/>, before any of
		/// its fields are read.
		/// </summary>
		public static bool IsStopType(Type type)
		{
			if (type == null || type == typeof(object) || type == typeof(ScriptableObject) || type == typeof(ContentObject))
			{
				return true;
			}

			// XXX: Revisit this check when we allow customers to only implement IContentObject instead of subclass ContentObject
			return type.BaseType == typeof(object) && typeof(IContentObject).IsAssignableFrom(type);
		}

		/// <summary>
		/// Private fields are only reported by reflection for the type that declares them, so the
		/// base types are walked by hand.
		/// </summary>
		/// <returns>false when <paramref name="type"/> is a stop type</returns>
		private static bool TryCollectPrivateFields(Type type, List<FieldInfo> into)
		{
			if (IsStopType(type))
			{
				return false;
			}

			for (var current = type; !IsStopType(current); current = current.BaseType)
			{
				var declared = current.GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
				for (var i = 0; i < declared.Length; i++)
				{
					var field = declared[i];
					if (field.GetCustomAttribute(typeof(SerializeField)) != null ||
					    field.GetCustomAttribute(typeof(ContentFieldAttribute)) != null)
					{
						into.Add(field);
					}
				}
			}

			return true;
		}

		/// <summary>
		/// The names of one field.
		/// </summary>
		public static SerializedFieldDescription Describe(FieldInfo field)
		{
			var attr = field.GetCustomAttribute<ContentFieldAttribute>();
			string serializedName;
			string readName = null;
			var formerlySerializedAs = new List<string>();
			var isBackingField = false;
			if (attr != null && !string.IsNullOrEmpty(attr.SerializedName))
			{
				serializedName = attr.SerializedName;
			}
			else if (FieldNaming.TryGetPropertyName(field.Name, out var propertyName))
			{
				// an auto-property is written under the name of the property, and is read from the
				// name of the backing field first.
				serializedName = propertyName;
				readName = FieldNaming.GetBackingFieldName(propertyName);
				isBackingField = true;
			}
			else
			{
				serializedName = field.Name;
			}

			if (attr != null && attr.FormerlySerializedAs != null)
			{
				for (var index = 0; index < attr.FormerlySerializedAs.Length; index++)
				{
					formerlySerializedAs.Add(attr.FormerlySerializedAs[index]);
				}
			}
			else
			{
				var formerlySerializedAttrs = field.GetCustomAttributes<UnityEngine.Serialization.FormerlySerializedAsAttribute>();
				foreach (var formerlyAttr in formerlySerializedAttrs)
				{
					if (!string.IsNullOrEmpty(formerlyAttr.oldName))
					{
						formerlySerializedAs.Add(formerlyAttr.oldName);
					}
				}
			}

			if (isBackingField)
			{
				// the name of the property is the last name the field is read from.
				formerlySerializedAs.Add(serializedName);
			}

			var isIgnored = field.GetCustomAttribute<IgnoreContentFieldAttribute>() != null;
			return new SerializedFieldDescription(field, serializedName, readName, formerlySerializedAs, isIgnored);
		}

		/// <summary>
		/// The type inside an <see cref="Optional"/>, a dictionary with typed values, a list, an
		/// array or a nullable. Null for every other type.
		/// </summary>
		public Type GetElementType(Type type)
		{
			if (type == null)
			{
				return null;
			}

			if (type.IsArray)
			{
				return type.GetElementType();
			}

			if (typeof(Optional).IsAssignableFrom(type))
			{
				// the wrapped type is only known to an instance.
				return TryCreate(type, out var instance) ? ((Optional)instance).GetOptionalType() : null;
			}

			if (typeof(IDictionaryWithValue).IsAssignableFrom(type))
			{
				return TryCreate(type, out var instance) ? ((IDictionaryWithValue)instance).ValueType : null;
			}

			if (typeof(IList).IsAssignableFrom(type))
			{
				for (var current = type; current != null && current != typeof(object); current = current.BaseType)
				{
					if (current.GenericTypeArguments.Length == 1)
					{
						return current.GenericTypeArguments[0];
					}
				}

				return null;
			}

			return Nullable.GetUnderlyingType(type);
		}

		private static bool TryCreate(Type type, out object instance)
		{
			instance = null;
			if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters)
			{
				return false;
			}

			try
			{
				instance = Activator.CreateInstance(type);
				return instance != null;
			}
			catch (Exception)
			{
				// a type without a usable constructor. The element type stays unknown, which only
				// means that prewarming does not reach it.
				return false;
			}
		}
	}
}
