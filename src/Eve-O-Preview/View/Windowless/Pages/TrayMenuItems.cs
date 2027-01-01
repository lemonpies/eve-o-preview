using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The tray icon's menu as shell-tray-icon-menu.html draws it (TR1-TR27 of the page 06 comparison): Profiles with its submenu (one row per
	/// profile, the active one ticked, a name past 320 px cut with "…" and shown whole on hover: TrayMenuElement), Hide all previews and
	/// Hotkeys on (ticked while previews are hidden, while the hotkeys are on), Open settings window, a separator and Close EVE-BridgeView. The
	/// Dark Mode item and the title row are not drawn and go (TR14, TR15); the tray icon's double-click and its tooltip stay (TR25, TR26). The
	/// rows' texts are the mock-up's, in the current language
	/// </summary>
	public static class TrayMenuItems
	{
		public const string ProfilesId = "profiles";
		public const string HideAllPreviewsId = "hide-all-previews";
		public const string HotkeysOnId = "hotkeys-on";
		public const string OpenSettingsId = "open-settings";
		public const string CloseId = "close";

		// A profile's row: its id is the prefix and the profile's name, so no name can be taken for another row's id
		private const string ProfilePrefix = "profile:";

		/// <summary>The menu's rows in the drawn order, for these profiles and this state.</summary>
		public static IReadOnlyList<TrayMenuItem> Build(IReadOnlyList<string> profiles, string activeProfile, bool previewsHidden, bool hotkeysOn)
		{
			List<TrayMenuItem> names = (profiles ?? new List<string>()).Select(name => new TrayMenuItem(ProfilePrefix + name, name)
			{
				Ticked = string.Equals(name, activeProfile, System.StringComparison.OrdinalIgnoreCase),
				UserData = true
			}).ToList();
			return new List<TrayMenuItem>
			{
				new TrayMenuItem(ProfilesId, TrayMenuItems.Text("0c2a930099", "Profiles"), names),
				new TrayMenuItem(HideAllPreviewsId, TrayMenuItems.Text("00bc3ae566", "Hide all previews")) { Ticked = previewsHidden },
				new TrayMenuItem(HotkeysOnId, TrayMenuItems.Text("2443aac8d5", "Hotkeys on")) { Ticked = hotkeysOn },
				new TrayMenuItem(OpenSettingsId, TrayMenuItems.Text("5edc629067", "Open settings window")),
				TrayMenuItem.Separator(),
				new TrayMenuItem(CloseId, TrayMenuItems.Text("0a0ea4f70c", "Close EVE-BridgeView"))
			};
		}

		/// <summary>The profile a row of the Profiles submenu stands for, or null for any other row.</summary>
		public static string ProfileOf(TrayMenuItem item)
		{
			return item?.Id != null && item.Id.StartsWith(ProfilePrefix, System.StringComparison.Ordinal) ? item.Id.Substring(ProfilePrefix.Length) : null;
		}

		private static string Text(string key, string english) => LocalizationExtensions.GetString("Windowless.t." + key, english);
	}
}
