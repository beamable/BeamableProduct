using System;
using System.Collections.Concurrent;

namespace Beamable.Serialization.SmallerJSON
{
	/// <summary>
	/// Reads and writes one type, or a family of types, in a way of its own.
	///
	/// <see cref="Json"/> works on a tree of plain values: <see cref="ArrayDict"/> for an object,
	/// a list for an array, <c>string</c>, <c>long</c>, <c>double</c>, <c>bool</c> and <c>null</c>.
	/// A converter turns one such value into an instance of its type, and back.
	///
	/// Register a converter with <see cref="JsonConverterRegistry.Add"/> on <see cref="Json.Converters"/>.
	/// </summary>
	public interface IJsonTypeConverter
	{
		/// <summary>
		/// Check if this converter handles <paramref name="type"/>. The answer is asked once for
		/// each type and kept, so it must not change.
		/// </summary>
		/// <param name="type">the type of a field, an element, or the value that is written</param>
		bool CanConvert(Type type);

		/// <summary>
		/// Make an instance of <paramref name="type"/> from a value of the tree.
		/// </summary>
		/// <param name="node">the value from the JSON. Never null: a null is handled before the converter is asked.</param>
		/// <param name="type">the type to make, with <see cref="Nullable{T}"/> already removed</param>
		object FromJson(object node, Type type);

		/// <summary>
		/// Turn <paramref name="value"/> into a value of the tree, which is then written in its place.
		/// Return <paramref name="value"/> itself to have it written the usual way.
		/// </summary>
		/// <param name="value">the instance to write. Never null.</param>
		object ToJson(object value);
	}

	/// <summary>
	/// Makes the instance that an object in the JSON is read into, for types that cannot be made
	/// with a constructor without parameters. In Unity, a <c>ScriptableObject</c> is such a type.
	///
	/// Register a factory with <see cref="JsonConverterRegistry.AddInstanceFactory"/> on
	/// <see cref="Json.Converters"/>.
	/// </summary>
	public interface IJsonInstanceFactory
	{
		/// <summary>
		/// Check if this factory makes instances of <paramref name="type"/>. The answer is asked
		/// once for each type and kept, so it must not change.
		/// </summary>
		bool CanCreate(Type type);

		/// <summary>
		/// Make a new, empty instance of <paramref name="type"/>. Its fields are filled afterwards.
		/// </summary>
		object Create(Type type);
	}

	/// <summary>
	/// The converters and instance factories that <see cref="Json"/> uses. See <see cref="Json.Converters"/>.
	///
	/// When two converters handle the same type, the one that was added last is used.
	/// The registry is safe to use from several threads. Add converters at startup: adding or
	/// removing one makes the registry forget what it worked out for each type so far.
	/// </summary>
#if UNITY_6000_7_OR_NEWER
	[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
	public sealed class JsonConverterRegistry
	{
		private static readonly IJsonTypeConverter[] NoConverters = new IJsonTypeConverter[0];
		private static readonly IJsonInstanceFactory[] NoFactories = new IJsonInstanceFactory[0];

		/// <summary>
		/// What is registered, and what was worked out for each type from exactly that. The
		/// lists are never changed: adding or removing makes a new state. A reader takes the
		/// state once and uses its lists and its answers together, so an answer that was worked
		/// out from the old lists is never kept beside the new ones.
		/// </summary>
		private sealed class State
		{
			public readonly IJsonTypeConverter[] Converters;
			public readonly IJsonInstanceFactory[] Factories;

			// a type that no converter handles is kept too, with a null value.
			public readonly ConcurrentDictionary<Type, IJsonTypeConverter> ConverterByType = new ConcurrentDictionary<Type, IJsonTypeConverter>();
			public readonly ConcurrentDictionary<Type, IJsonInstanceFactory> FactoryByType = new ConcurrentDictionary<Type, IJsonInstanceFactory>();

			public State(IJsonTypeConverter[] converters, IJsonInstanceFactory[] factories)
			{
				Converters = converters;
				Factories = factories;
			}
		}

		private readonly object _lock = new object();
		private volatile State _state = new State(NoConverters, NoFactories);

		/// <summary>
		/// How many converters are registered.
		/// </summary>
		public int ConverterCount => _state.Converters.Length;

		/// <summary>
		/// How many instance factories are registered.
		/// </summary>
		public int InstanceFactoryCount => _state.Factories.Length;

		private static T[] With<T>(T[] items, T item)
		{
			var next = new T[items.Length + 1];
			Array.Copy(items, next, items.Length);
			next[items.Length] = item;
			return next;
		}

		private static T[] Without<T>(T[] items, int index)
		{
			var next = new T[items.Length - 1];
			Array.Copy(items, 0, next, 0, index);
			Array.Copy(items, index + 1, next, index, next.Length - index);
			return next;
		}

		/// <summary>
		/// Register a converter. It is asked before the converters that were added earlier.
		/// Adding the same converter twice has no effect.
		/// </summary>
		public void Add(IJsonTypeConverter converter)
		{
			if (converter == null)
			{
				throw new ArgumentNullException(nameof(converter));
			}

			lock (_lock)
			{
				var state = _state;
				if (Array.IndexOf(state.Converters, converter) >= 0)
				{
					return;
				}

				_state = new State(With(state.Converters, converter), state.Factories);
			}
		}

		/// <summary>
		/// Remove a converter.
		/// </summary>
		/// <returns>true when the converter was registered</returns>
		public bool Remove(IJsonTypeConverter converter)
		{
			lock (_lock)
			{
				var state = _state;
				var index = Array.IndexOf(state.Converters, converter);
				if (index < 0)
				{
					return false;
				}

				_state = new State(Without(state.Converters, index), state.Factories);
				return true;
			}
		}

		/// <summary>
		/// Register an instance factory. It is asked before the factories that were added earlier.
		/// Adding the same factory twice has no effect.
		/// </summary>
		public void AddInstanceFactory(IJsonInstanceFactory factory)
		{
			if (factory == null)
			{
				throw new ArgumentNullException(nameof(factory));
			}

			lock (_lock)
			{
				var state = _state;
				if (Array.IndexOf(state.Factories, factory) >= 0)
				{
					return;
				}

				_state = new State(state.Converters, With(state.Factories, factory));
			}
		}

		/// <summary>
		/// Remove an instance factory.
		/// </summary>
		/// <returns>true when the factory was registered</returns>
		public bool RemoveInstanceFactory(IJsonInstanceFactory factory)
		{
			lock (_lock)
			{
				var state = _state;
				var index = Array.IndexOf(state.Factories, factory);
				if (index < 0)
				{
					return false;
				}

				_state = new State(state.Converters, Without(state.Factories, index));
				return true;
			}
		}

		/// <summary>
		/// Remove every converter and every instance factory.
		/// </summary>
		public void Clear()
		{
			lock (_lock)
			{
				_state = new State(NoConverters, NoFactories);
			}
		}

		/// <summary>
		/// Find the converter for a type.
		/// </summary>
		/// <returns>true when a registered converter handles <paramref name="type"/></returns>
		public bool TryGetConverter(Type type, out IJsonTypeConverter converter)
		{
			var state = _state;
			var converters = state.Converters;
			if (converters.Length == 0 || type == null)
			{
				converter = null;
				return false;
			}

			var byType = state.ConverterByType;
			if (!byType.TryGetValue(type, out converter))
			{
				converter = null;
				for (var i = converters.Length - 1; i >= 0; i--)
				{
					if (converters[i].CanConvert(type))
					{
						converter = converters[i];
						break;
					}
				}

				byType[type] = converter;
			}

			return converter != null;
		}

		/// <summary>
		/// Make an instance of a type with a registered factory.
		/// </summary>
		/// <returns>true when a registered factory made the instance</returns>
		public bool TryCreateInstance(Type type, out object instance)
		{
			var state = _state;
			var factories = state.Factories;
			if (factories.Length == 0 || type == null)
			{
				instance = null;
				return false;
			}

			var byType = state.FactoryByType;
			if (!byType.TryGetValue(type, out var factory))
			{
				factory = null;
				for (var i = factories.Length - 1; i >= 0; i--)
				{
					if (factories[i].CanCreate(type))
					{
						factory = factories[i];
						break;
					}
				}

				byType[type] = factory;
			}

			if (factory == null)
			{
				instance = null;
				return false;
			}

			instance = factory.Create(type);
			return instance != null;
		}
	}
}
