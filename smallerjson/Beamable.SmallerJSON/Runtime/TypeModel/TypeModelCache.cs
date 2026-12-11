using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// Builds the <see cref="SerializedTypeModel"/> of a type once, and keeps it.
	///
	/// A cache belongs to one <see cref="ITypeModelConvention"/>. Every method is safe to call
	/// from several threads.
	/// </summary>
	public sealed class TypeModelCache
	{
		private readonly ConcurrentDictionary<Type, SerializedTypeModel> _models =
			new ConcurrentDictionary<Type, SerializedTypeModel>();

		private readonly Func<Type, SerializedTypeModel> _build;

		/// <summary>
		/// The rules this cache builds models with.
		/// </summary>
		public ITypeModelConvention Convention { get; }

		/// <summary>
		/// Makes the accessors of the fields in the models this cache builds.
		/// </summary>
		public IFieldAccessorFactory AccessorFactory { get; }

		/// <summary>
		/// The number of types that have a model in the cache.
		/// </summary>
		public int Count => _models.Count;

		/// <param name="convention">The rules to build models with.</param>
		/// <param name="accessorFactory">Makes the field accessors. Without one, reflection is used, and on modern .NET delegates that are compiled for the fields that are used often.</param>
		public TypeModelCache(ITypeModelConvention convention, IFieldAccessorFactory accessorFactory = null)
		{
			Convention = convention ?? throw new ArgumentNullException(nameof(convention));
			AccessorFactory = accessorFactory ?? FieldAccessDefaults.Factory;
			_build = Build;
		}

		/// <summary>
		/// Get the model of <paramref name="type"/>. The first call for a type builds the model;
		/// later calls return the same instance.
		/// </summary>
		public SerializedTypeModel Get(Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(nameof(type));
			}

			// when two threads ask for a new type at the same time, both may build a model, but
			// only one of the two is kept and returned to both.
			return _models.GetOrAdd(type, _build);
		}

		/// <summary>
		/// Get the model of <paramref name="type"/> only when the cache already has it.
		/// </summary>
		public bool TryGetCached(Type type, out SerializedTypeModel model)
		{
			if (type == null)
			{
				model = null;
				return false;
			}

			return _models.TryGetValue(type, out model);
		}

		/// <summary>
		/// Build the models of <paramref name="type"/> and of every type that can be reached from
		/// it through fields and element types, so that later calls to <see cref="Get"/> find them
		/// ready.
		/// </summary>
		public void Prewarm(Type type)
		{
			if (type == null)
			{
				throw new ArgumentNullException(nameof(type));
			}

			Prewarm(new[] { type });
		}

		/// <summary>
		/// See <see cref="Prewarm(Type)"/>.
		/// </summary>
		public void Prewarm(IEnumerable<Type> types)
		{
			if (types == null)
			{
				throw new ArgumentNullException(nameof(types));
			}

			// a stack and a set of visited types, not recursion: type graphs have cycles, and can be deep.
			var visited = new HashSet<Type>();
			var pending = new Stack<Type>();
			foreach (var type in types)
			{
				if (type != null && visited.Add(type))
				{
					pending.Push(type);
				}
			}

			while (pending.Count > 0)
			{
				var type = pending.Pop();
				if (IsLeaf(type))
				{
					continue;
				}

				var model = Get(type);
				if (model.ElementType != null && visited.Add(model.ElementType))
				{
					pending.Push(model.ElementType);
				}

				var fields = model.AllFieldArray;
				for (var i = 0; i < fields.Length; i++)
				{
					var fieldType = fields[i].FieldType;
					if (fieldType != null && visited.Add(fieldType))
					{
						pending.Push(fieldType);
					}
				}
			}
		}

		/// <summary>
		/// Types that are written as one value. Their fields are of no interest, so prewarming
		/// does not build a model for them.
		/// </summary>
		private static bool IsLeaf(Type type)
		{
			return type.IsPrimitive
			       || type.IsEnum
			       || type.IsPointer
			       || type.IsGenericParameter
			       || type == typeof(string)
			       || type == typeof(decimal)
			       || type == typeof(object);
		}

		/// <summary>
		/// Put a model that was built somewhere else into the cache, in place of the one the
		/// convention would give. Use it for a type that needs its own rules, or for a model that
		/// was generated ahead of time.
		/// </summary>
		public void Register(SerializedTypeModel model)
		{
			if (model == null)
			{
				throw new ArgumentNullException(nameof(model));
			}

			_models[model.Type] = model;
		}

		/// <summary>
		/// Forget the model of <paramref name="type"/>. The next <see cref="Get"/> builds it again.
		/// </summary>
		/// <returns>true when there was a model to forget</returns>
		public bool Remove(Type type)
		{
			return type != null && _models.TryRemove(type, out _);
		}

		/// <summary>
		/// Forget every model, registered ones included.
		/// </summary>
		public void Clear()
		{
			_models.Clear();
		}

		private SerializedTypeModel Build(Type type)
		{
			var descriptions = Convention.DescribeFields(type);
			var count = descriptions == null ? 0 : descriptions.Count;
			var fields = new SerializedFieldModel[count];
			for (var i = 0; i < count; i++)
			{
				var description = descriptions[i];
				fields[i] = new SerializedFieldModel(description, AccessorFactory.Create(description.Field));
			}

			return new SerializedTypeModel(type, fields, Convention.GetElementType(type));
		}
	}
}
