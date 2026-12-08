#if DB_MICROSERVICE
// SmallerJSON moved out of this assembly and into the Beamable.SmallerJSON package.
// These forwards let assemblies that were compiled against an older Beamable.Common, where the
// types lived in Unity.Beamable.Runtime.Common, keep resolving them without being recompiled.
//
// This only applies to the dotnet build. In Unity, SmallerJSON has always been its own assembly.

using Beamable.Serialization.SmallerJSON;
using System.Runtime.CompilerServices;

[assembly: TypeForwardedTo(typeof(Json))]
[assembly: TypeForwardedTo(typeof(ArrayDict))]
[assembly: TypeForwardedTo(typeof(CannotSerializeException))]
[assembly: TypeForwardedTo(typeof(IRawJsonProvider))]
[assembly: TypeForwardedTo(typeof(RawJsonProvider))]
#endif
