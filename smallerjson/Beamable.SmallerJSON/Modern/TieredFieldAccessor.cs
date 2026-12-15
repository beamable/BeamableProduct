// This file is for runtimes that have .NET 8 or later: the net8.0 build of the package, and Unity
// from the version that runs scripts on CoreCLR. Unity gets every file of this folder as source,
// and an older Unity (C# 9, .NET Standard 2.1) must see nothing in it, so the whole file is
// inside this condition. The shared code leaves out its portable version of each method under the
// opposite condition.
#if NET8_0_OR_GREATER
using System;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	internal static partial class FieldAccessDefaults
	{
		/// <summary>
		/// Where the runtime can compile code, accessors that compile a delegate for a field
		/// once the field has been used a number of times. Elsewhere (an ahead-of-time compiled
		/// app), reflection.
		/// </summary>
		/// <summary>
		/// The name of the <see cref="AppContext"/> switch that turns the compiled field
		/// accessors off, so that every field is read and written through reflection, as on the
		/// runtimes that cannot make code. Set it before the first use of <see cref="Json"/>:
		/// in the project file with a <c>RuntimeHostConfigurationOption</c>, or in code with
		/// <c>AppContext.SetSwitch("Beamable.SmallerJSON.DisableCompiledAccessors", true)</c>.
		/// The define <c>BEAMABLE_JSON_NO_COMPILED_ACCESSORS</c> does the same for a build.
		/// </summary>
		public const string DisableCompiledAccessorsSwitch = "Beamable.SmallerJSON.DisableCompiledAccessors";

		public static IFieldAccessorFactory Factory
		{
			get
			{
#if BEAMABLE_JSON_NO_COMPILED_ACCESSORS
				return ReflectionFieldAccessorFactory.Instance;
#else
				if (!RuntimeFeature.IsDynamicCodeCompiled)
				{
					return ReflectionFieldAccessorFactory.Instance;
				}

				if (AppContext.TryGetSwitch(DisableCompiledAccessorsSwitch, out bool disabled) && disabled)
				{
					return ReflectionFieldAccessorFactory.Instance;
				}

				return TieredFieldAccessorFactory.Instance;
#endif
			}
		}
	}

	/// <summary>
	/// Makes <see cref="TieredFieldAccessor"/>s.
	/// </summary>
	internal sealed class TieredFieldAccessorFactory : IFieldAccessorFactory
	{
		public static readonly TieredFieldAccessorFactory Instance = new TieredFieldAccessorFactory();

		public IFieldAccessor Create(FieldInfo field)
		{
			if (field == null)
			{
				throw new ArgumentNullException(nameof(field));
			}

			return new TieredFieldAccessor(field);
		}
	}

	/// <summary>
	/// Reads and writes a field through reflection at first, and through a compiled delegate
	/// once the field has been used <see cref="CompileAfter"/> times.
	///
	/// Compiling a delegate costs about as much as ten thousand reads through it save, so it is
	/// only done for fields that are used again and again. A program that reads one document and
	/// ends never pays for it.
	///
	/// A compiled read saves the reflection call. A compiled write of a number into JSON
	/// (<see cref="TryAppend"/>) also saves the box that reflection puts the number in.
	///
	/// What a delegate is given is checked before it runs. Anything it could not handle exactly
	/// as reflection does (a value of another type, a null for a number) goes to reflection, so
	/// that the result, and the exception when there is one, stay the same.
	/// </summary>
	internal sealed class TieredFieldAccessor : IFieldAccessor, IJsonFieldWriter
	{
		private const int CompileAfter = 64;

		private readonly FieldInfo _field;
		private readonly Type _declaringType;
		private readonly Type _fieldType;

		// only a value of exactly this type is written through the delegate. Null when every
		// value that fits the field may be: that is so for a field of a reference type.
		private readonly Type _exactValueType;
		private readonly bool _setThroughReflectionOnly;
		private readonly bool _canAppend;

		private int _reads;
		private int _writes;
		private int _appends;
		private Func<object, object> _get;
		private Action<object, object> _set;
		private Action<object, StringBuilder> _append;

		public TieredFieldAccessor(FieldInfo field)
		{
			_field = field;
			_declaringType = field.DeclaringType;
			_fieldType = field.FieldType;
			_exactValueType = _fieldType.IsValueType ? _fieldType : null;

			// reflection writes a readonly field; a delegate may not. A nullable field takes a
			// null or a boxed value of its inner type, which is left to reflection as well.
			_setThroughReflectionOnly = field.IsInitOnly
			                            || field.IsLiteral
			                            || field.IsStatic
			                            || _declaringType == null
			                            || _fieldType.IsByRef
			                            || _fieldType.IsPointer
			                            || Nullable.GetUnderlyingType(_fieldType) != null;
			_canAppend = !field.IsStatic && _declaringType != null && JsonFieldWriters.Find(_fieldType) != null;
		}

		public object GetValue(object target)
		{
			var get = _get;
			if (get == null)
			{
				if (_field.IsStatic || _declaringType == null || ++_reads < CompileAfter)
				{
					return _field.GetValue(target);
				}

				_get = get = CompileGetter();
			}

			// reflection says in its own words what is wrong with a target of another type.
			return _declaringType.IsInstanceOfType(target) ? get(target) : _field.GetValue(target);
		}

		public void SetValue(object target, object value)
		{
			if (_setThroughReflectionOnly)
			{
				_field.SetValue(target, value);
				return;
			}

			var set = _set;
			if (set == null)
			{
				if (++_writes < CompileAfter)
				{
					_field.SetValue(target, value);
					return;
				}

				_set = set = CompileSetter();
			}

			bool fits = _exactValueType != null
				? value != null && value.GetType() == _exactValueType
				: value == null || _fieldType.IsInstanceOfType(value);
			if (fits && _declaringType.IsInstanceOfType(target))
			{
				set(target, value);
			}
			else
			{
				_field.SetValue(target, value);
			}
		}

		public bool TryAppend(object target, StringBuilder builder)
		{
			if (!_canAppend)
			{
				return false;
			}

			var append = _append;
			if (append == null)
			{
				if (++_appends < CompileAfter)
				{
					return false;
				}

				_append = append = CompileAppender();
			}

			if (!_declaringType.IsInstanceOfType(target))
			{
				return false;
			}

			append(target, builder);
			return true;
		}

		private Expression FieldOf(ParameterExpression target)
		{
			// a struct is given in its box, and is read and written inside that box.
			Expression instance = _declaringType.IsValueType
				? Expression.Unbox(target, _declaringType)
				: Expression.Convert(target, _declaringType);
			return Expression.Field(instance, _field);
		}

		private Func<object, object> CompileGetter()
		{
			try
			{
				var target = Expression.Parameter(typeof(object), "target");
				var body = Expression.Convert(FieldOf(target), typeof(object));
				return Expression.Lambda<Func<object, object>>(body, target).Compile();
			}
			catch (Exception)
			{
				return _field.GetValue;
			}
		}

		private Action<object, object> CompileSetter()
		{
			try
			{
				var target = Expression.Parameter(typeof(object), "target");
				var value = Expression.Parameter(typeof(object), "value");
				var body = Expression.Assign(FieldOf(target), Expression.Convert(value, _fieldType));
				return Expression.Lambda<Action<object, object>>(body, target, value).Compile();
			}
			catch (Exception)
			{
				return _field.SetValue;
			}
		}

		private Action<object, StringBuilder> CompileAppender()
		{
			MethodInfo writer = JsonFieldWriters.Find(_fieldType);
			try
			{
				var target = Expression.Parameter(typeof(object), "target");
				var builder = Expression.Parameter(typeof(StringBuilder), "builder");
				Type argument = writer.GetParameters()[1].ParameterType;
				Expression fieldValue = FieldOf(target);
				if (fieldValue.Type != argument)
				{
					fieldValue = Expression.Convert(fieldValue, argument);
				}

				var body = Expression.Call(writer, builder, fieldValue);
				return Expression.Lambda<Action<object, StringBuilder>>(body, target, builder).Compile();
			}
			catch (Exception)
			{
				return (target, builder) => Json.AppendValue(builder, _field.GetValue(target));
			}
		}
	}

	/// <summary>
	/// The methods a compiled field writer calls. Each writes a value exactly as
	/// <see cref="Json.Serialize"/> writes the same value from a box.
	/// </summary>
	internal static class JsonFieldWriters
	{
		private static readonly MethodInfo Int64 = Method(nameof(AppendInt64));
		private static readonly MethodInfo UInt64 = Method(nameof(AppendUInt64));
		private static readonly MethodInfo Double = Method(nameof(AppendDouble));
		private static readonly MethodInfo Single = Method(nameof(AppendSingle));
		private static readonly MethodInfo Boolean = Method(nameof(AppendBoolean));

		private static MethodInfo Method(string name)
		{
			return typeof(JsonFieldWriters).GetMethod(name, BindingFlags.Public | BindingFlags.Static);
		}

		/// <summary>
		/// Get the method that writes a field of <paramref name="fieldType"/>, or null when
		/// there is none and the field is written from its box.
		/// </summary>
		public static MethodInfo Find(Type fieldType)
		{
			if (fieldType.IsGenericParameter)
			{
				return null;
			}

			if (fieldType.IsEnum)
			{
				// an enum is written as an int. For these underlying types that is the value
				// itself; for the wider ones a value may not fit, which the usual way reports.
				switch (Type.GetTypeCode(Enum.GetUnderlyingType(fieldType)))
				{
					case TypeCode.Int32:
					case TypeCode.Int16:
					case TypeCode.SByte:
					case TypeCode.Byte:
					case TypeCode.UInt16:
						return Int64;
					default:
						return null;
				}
			}

			switch (Type.GetTypeCode(fieldType))
			{
				case TypeCode.Int32:
				case TypeCode.Int64:
				case TypeCode.Int16:
				case TypeCode.SByte:
					return Int64;
				case TypeCode.UInt32:
				case TypeCode.UInt64:
				case TypeCode.UInt16:
				case TypeCode.Byte:
					return UInt64;
				case TypeCode.Double:
					return Double;
				case TypeCode.Single:
					return Single;
				case TypeCode.Boolean:
					return Boolean;
				default:
					return null;
			}
		}

		public static void AppendInt64(StringBuilder builder, long value)
		{
			JsonNumberFormat.Append(builder, value);
		}

		public static void AppendUInt64(StringBuilder builder, ulong value)
		{
			JsonNumberFormat.Append(builder, value);
		}

		public static void AppendDouble(StringBuilder builder, double value)
		{
#if !BEAMABLE_JSON_ALLOW_NAN
			if (double.IsNaN(value) || double.IsInfinity(value))
			{
				throw new CannotSerializeException("Beamable cannot serialize values that are NaN.");
			}
#endif
			JsonNumberFormat.Append(builder, value);
		}

		public static void AppendSingle(StringBuilder builder, float value)
		{
			JsonNumberFormat.Append(builder, value);
		}

		public static void AppendBoolean(StringBuilder builder, bool value)
		{
			builder.Append(value ? "true" : "false");
		}
	}
}
#endif
