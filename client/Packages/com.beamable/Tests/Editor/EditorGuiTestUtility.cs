using System.Reflection;
using UnityEngine;

namespace Beamable.Editor.Tests
{
    internal static class EditorGuiTestUtility
    {
        internal static void BeginGui(UnityEngine.Object owner)
        {
            var beginGui = typeof(GUIUtility).GetMethod("BeginGUI", BindingFlags.Static | BindingFlags.NonPublic);
            // This private API switches to EntityId later than GetEntityId becomes available.
            // Follow its actual parameter type instead of the public object-ID version boundary.
            var idMethod = beginGui.GetParameters()[1].ParameterType == typeof(int)
                ? "GetInstanceID" : "GetEntityId";
            var id = typeof(UnityEngine.Object).GetMethod(idMethod).Invoke(owner, null);
            beginGui.Invoke(null, new object[] { 1, id, 1 });
        }
    }
}
