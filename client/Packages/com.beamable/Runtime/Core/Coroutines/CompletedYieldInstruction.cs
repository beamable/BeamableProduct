using UnityEngine;

namespace Beamable.Coroutines
{
	public class CompletedYieldInstruction : CustomYieldInstruction
	{
#if UNITY_6000_7_OR_NEWER
		[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
		public static readonly CompletedYieldInstruction Instance = new CompletedYieldInstruction();

		public override bool keepWaiting
		{
			get { return false; }
		}
	}
}
