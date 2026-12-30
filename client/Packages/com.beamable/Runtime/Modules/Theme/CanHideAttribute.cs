
using UnityEngine;

namespace Beamable.Theme
{

	public class CanHideAttribute : PropertyAttribute
	{
#if UNITY_6000_7_OR_NEWER
		[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
		public static bool Hide = false;
	}

}
