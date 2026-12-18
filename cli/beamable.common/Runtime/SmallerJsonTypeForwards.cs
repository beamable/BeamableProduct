#if DB_MICROSERVICE
// SmallerJSON moved out of this assembly and into the Beamable.SmallerJSON package.
// These forwards let assemblies that were compiled against an older Beamable.Common, where the
// types lived in Unity.Beamable.Runtime.Common, keep resolving them without being recompiled.
//
// This only applies to the dotnet build. In Unity, SmallerJSON has always been its own assembly.

using Beamable.Common.Pooling;
using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using System.Runtime.CompilerServices;

[assembly: TypeForwardedTo(typeof(Json))]
[assembly: TypeForwardedTo(typeof(ArrayDict))]
[assembly: TypeForwardedTo(typeof(CannotSerializeException))]
[assembly: TypeForwardedTo(typeof(IRawJsonProvider))]
[assembly: TypeForwardedTo(typeof(RawJsonProvider))]

// The JsonSerializable streams and the pools they use moved to the package as well. The types
// nested in JsonSerializable (ISerializable, IStreamSerializer, LoadStream, ...) follow it.
[assembly: TypeForwardedTo(typeof(JsonSerializable))]
[assembly: TypeForwardedTo(typeof(ISerializableExtension))]
[assembly: TypeForwardedTo(typeof(JsonString))]
[assembly: TypeForwardedTo(typeof(ClassPool<>))]
[assembly: TypeForwardedTo(typeof(StringBuilderPool))]
#endif
