// The editor menu item of ClassPool is under these constants of Beamable.Common, in every version.
#if UNITY_EDITOR
namespace Beamable.Common
{
	// ClassPool on main adds an editor menu item under these.
	public static class Constants
	{
		public static class MenuItems
		{
			public static class Windows
			{
				public static class Paths { public const string MENU_ITEM_PATH_WINDOW_BEAMABLE_UTILITIES = "Window/Beamable/Utilities"; }
				public static class Orders { public const int MENU_ITEM_PATH_WINDOW_PRIORITY_3 = 60; }
			}
		}
	}
}
#endif
