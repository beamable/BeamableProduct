using System;
using System.Reflection;
using System.Text;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// Reads and writes one field of an object.
	///
	/// The default implementation uses reflection. The interface exists so that a faster one
	/// (a compiled delegate, or generated code) can take its place without a change to the callers.
	/// </summary>
	public interface IFieldAccessor
	{
		/// <summary>
		/// Read the field from <paramref name="target"/>.
		/// </summary>
		object GetValue(object target);

		/// <summary>
		/// Write the field on <paramref name="target"/>. When the target is a struct it is the
		/// boxed value, and the box is changed in place.
		/// </summary>
		void SetValue(object target, object value);
	}

	/// <summary>
	/// Makes the <see cref="IFieldAccessor"/> for a field. A <see cref="TypeModelCache"/> calls it
	/// once for each field, when it builds the model of a type.
	/// </summary>
	public interface IFieldAccessorFactory
	{
		IFieldAccessor Create(FieldInfo field);
	}

	/// <summary>
	/// An accessor that can write the value of its field straight into a JSON text, without
	/// handing the value out as an <see cref="object"/> first. For a number or a bool that saves
	/// the box. The serializer asks for it; an accessor does not have to offer it.
	/// </summary>
	internal interface IJsonFieldWriter
	{
		/// <summary>
		/// Append the value of the field on <paramref name="target"/> as JSON.
		/// </summary>
		/// <returns>false when the accessor does not write this field itself; nothing was appended then</returns>
		bool TryAppend(object target, StringBuilder builder);
	}

	/// <summary>
	/// What a <see cref="TypeModelCache"/> uses when it is not given a factory. The portable
	/// build, which is what Unity compiles, uses reflection. Modern .NET has its own answer in
	/// the <c>Modern</c> folder.
	/// </summary>
	internal static partial class FieldAccessDefaults
	{
#if !NET8_0_OR_GREATER
		public static IFieldAccessorFactory Factory => ReflectionFieldAccessorFactory.Instance;
#endif
	}

	/// <summary>
	/// The <see cref="IFieldAccessorFactory"/> that works everywhere. Its accessors call
	/// <see cref="FieldInfo.GetValue"/> and <see cref="FieldInfo.SetValue(object, object)"/>, which
	/// works on every runtime, including ones that cannot generate code (IL2CPP).
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class ReflectionFieldAccessorFactory : IFieldAccessorFactory
	{
		public static readonly ReflectionFieldAccessorFactory Instance = new ReflectionFieldAccessorFactory();

		public IFieldAccessor Create(FieldInfo field)
		{
			if (field == null)
			{
				throw new ArgumentNullException(nameof(field));
			}

			return new ReflectionFieldAccessor(field);
		}

		private sealed class ReflectionFieldAccessor : IFieldAccessor
		{
			private readonly FieldInfo _field;

			public ReflectionFieldAccessor(FieldInfo field)
			{
				_field = field;
			}

			public object GetValue(object target)
			{
				return _field.GetValue(target);
			}

			public void SetValue(object target, object value)
			{
				_field.SetValue(target, value);
			}
		}
	}
}
