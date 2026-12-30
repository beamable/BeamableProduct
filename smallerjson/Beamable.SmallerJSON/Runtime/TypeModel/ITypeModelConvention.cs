using System;
using System.Collections.Generic;

namespace Beamable.Serialization.SmallerJSON.TypeModel
{
	/// <summary>
	/// The rules that decide how a type is serialized: which fields take part, in which order, and
	/// under which names.
	///
	/// A convention is asked once for each type; the answer is kept by a <see cref="TypeModelCache"/>.
	/// So an implementation may use slow reflection, but it must give the same answer every time,
	/// and it must be safe to call from several threads.
	///
	/// <see cref="UnityFieldConvention"/> holds the rules <see cref="Json"/> uses.
	/// </summary>
	public interface ITypeModelConvention
	{
		/// <summary>
		/// List the serialized fields of <paramref name="type"/>, in the order they are written.
		/// Return an empty list for a type that has none.
		/// </summary>
		IReadOnlyList<SerializedFieldDescription> DescribeFields(Type type);

		/// <summary>
		/// When <paramref name="type"/> holds other values (a list, a dictionary, a nullable or
		/// another wrapper), return the type of those values. Otherwise return null.
		///
		/// <see cref="TypeModelCache.Prewarm(Type)"/> uses the answer to reach the types a model
		/// refers to.
		/// </summary>
		Type GetElementType(Type type);
	}
}
