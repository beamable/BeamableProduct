using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// The field rules of <see cref="Json"/>.
	///
	/// A field is serialized when it is an instance field that the type declares, or a public,
	/// protected or internal instance field that it inherits, unless
	/// <list type="bullet">
	/// <item>it is marked [NonSerialized] and not marked [SerializeField], or</item>
	/// <item>the compiler made it (the backing field of an auto-property or of an event) and it
	/// is not marked [SerializeField]. Use [field: SerializeField] to include an auto-property.</item>
	/// </list>
	/// Private fields are included, with or without [SerializeField]. Private fields of a base
	/// class are not. A field is written under its own name; the backing field of an auto-property
	/// "Name" is written as "&lt;Name&gt;k__BackingField". The order is the order reflection
	/// reports: the fields of the type first, then the inherited ones.
	///
	/// These rules are close to the ones of Unity's JsonUtility, but not the same.
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class UnityFieldConvention : ITypeModelConvention
	{
		public static readonly UnityFieldConvention Instance = new UnityFieldConvention();

		private const BindingFlags FIELD_FLAGS = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

		private static readonly Type SerializeFieldType = typeof(SerializeField);
		private static readonly Type CompilerGeneratedType = typeof(CompilerGeneratedAttribute);

		public IReadOnlyList<SerializedFieldDescription> DescribeFields(Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(nameof(type));
			}

			var fields = type.GetFields(FIELD_FLAGS);
			var result = new List<SerializedFieldDescription>(fields.Length);
			for (var i = 0; i < fields.Length; i++)
			{
				var field = fields[i];
				if (IsSerialized(field))
				{
					result.Add(new SerializedFieldDescription(field));
				}
			}

			return result;
		}

		/// <summary>
		/// The rule for one field. See the summary of the class.
		/// </summary>
		public static bool IsSerialized(FieldInfo field)
		{
			var hasSerializeField = field.GetCustomAttribute(SerializeFieldType) != null;
			// Compiler-generated backing fields are included only when explicitly marked [SerializeField].
			var isGeneratedByCompiler = field.GetCustomAttribute(CompilerGeneratedType) != null;
			// IsNotSerialized is true for a field marked [NonSerialized]. Modern .NET marks the property
			// obsolete, together with binary formatters; the flag it reads is still set by the compiler.
#pragma warning disable SYSLIB0050
			var isNotSerialized = field.IsNotSerialized;
#pragma warning restore SYSLIB0050
			return (hasSerializeField || !isNotSerialized) && (!isGeneratedByCompiler || hasSerializeField);
		}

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

			var nullable = Nullable.GetUnderlyingType(type);
			if (nullable != null)
			{
				return nullable;
			}

			if (!type.IsGenericType)
			{
				return null;
			}

			var arguments = type.GetGenericArguments();
			if (arguments.Length == 2 && typeof(IDictionary).IsAssignableFrom(type))
			{
				return arguments[1];
			}

			if (arguments.Length == 1 && typeof(IList).IsAssignableFrom(type))
			{
				return arguments[0];
			}

			return null;
		}
	}
}
