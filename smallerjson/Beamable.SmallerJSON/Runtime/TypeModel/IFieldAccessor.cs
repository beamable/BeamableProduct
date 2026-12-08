using System;
using System.Reflection;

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
	/// The default <see cref="IFieldAccessorFactory"/>. Its accessors call
	/// <see cref="FieldInfo.GetValue"/> and <see cref="FieldInfo.SetValue(object, object)"/>, which
	/// works on every runtime, including ones that cannot generate code (IL2CPP).
	/// </summary>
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
