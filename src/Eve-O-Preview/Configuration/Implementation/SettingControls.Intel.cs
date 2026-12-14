using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	// The drawn Intel page's settings (05-intel), registered on the page name the old Intel page had (IntelTabPage), so the search, the
	// defaults and the save checks find them where they were. Each is named by the record's drawn label (05 D48): its locale row
	// (Windowless.t.<key>), the duplicate "Button size" with its card's title before it. The element keys stand for the controls: the page
	// focuses a search hit's element by its key (IntelPage.FocusSearchHit). The mode bar shows both a feature's switch and its hide setting
	// (item 28), so the hide setting is not listed by the search on its own
	public static partial class SettingControls
	{
		// The page name the drawn Intel page's settings are registered on (the old Intel page's)
		public const string IntelPageName = "IntelTabPage";

		private static void RegisterIntelPageControls(ThumbnailConfiguration defaults)
		{
			// The Intel card: its mode bar, which is the feature's switch and its hide setting, and its paste hotkey
			RegisterIntel("IntelButtonEnabled", "seg#0", defaults.IntelButtonEnabled, c => c.IntelButtonEnabled, (c, v) => c.IntelButtonEnabled = (bool)v, "9de7d5f01b");
			RegisterIntel("IntelButtonHidden", "seg#0", defaults.IntelButtonHidden, c => c.IntelButtonHidden, (c, v) => c.IntelButtonHidden = (bool)v, "9de7d5f01b", searchable: false);
			RegisterIntel("IntelClipboardHotkey", "keybox@e659cdd9f0", defaults.IntelClipboardHotkey, c => c.IntelClipboardHotkey, (c, v) => c.IntelClipboardHotkey = (string)v, "e659cdd9f0");

			// The Dotlan card: its mode bar, its page (1179) and its two actions' hotkeys
			RegisterIntel("DotlanButtonEnabled", "seg#1", defaults.DotlanButtonEnabled, c => c.DotlanButtonEnabled, (c, v) => c.DotlanButtonEnabled = (bool)v, "df392ef6fd");
			RegisterIntel("DotlanButtonHidden", "seg#1", defaults.DotlanButtonHidden, c => c.DotlanButtonHidden, (c, v) => c.DotlanButtonHidden = (bool)v, "df392ef6fd", searchable: false);
			RegisterIntel("DotlanButtonPage", "cmb@fb06270f7c", defaults.DotlanButtonPage, c => c.DotlanButtonPage, (c, v) => c.DotlanButtonPage = (DotlanPage)v, "fb06270f7c");
			RegisterIntel("DotlanSystemHotkey", "keybox@cb16d2ed81", defaults.DotlanSystemHotkey, c => c.DotlanSystemHotkey, (c, v) => c.DotlanSystemHotkey = (string)v, "cb16d2ed81");
			RegisterIntel("DotlanClipboardHotkey", "keybox@f9d6c5cfc6", defaults.DotlanClipboardHotkey, c => c.DotlanClipboardHotkey, (c, v) => c.DotlanClipboardHotkey = (string)v, "f9d6c5cfc6");

			// Each button's size (each its own by design), in its card: the Intel card's (D17) and the Dotlan card's (D28)
			RegisterIntel("IntelButtonScalePercent", "sl@6779b6807d#0", defaults.IntelButtonScalePercent, c => c.IntelButtonScalePercent, (c, v) => c.IntelButtonScalePercent = (int)v, "6779b6807d", "e279ba72ef");
			RegisterIntel("DotlanButtonScalePercent", "sl@6779b6807d#1", defaults.DotlanButtonScalePercent, c => c.DotlanButtonScalePercent, (c, v) => c.DotlanButtonScalePercent = (int)v, "6779b6807d", "a673798fbd");
		}

		private static void RegisterIntel(string propertyName, string element, object defaultValue, System.Func<IThumbnailConfiguration, object> getter,
			System.Action<IThumbnailConfiguration, object> setter, string labelRow, string contextRow = null, bool searchable = true)
		{
			Register(new SettingControlEntry(propertyName, element, SettingControls.IntelPageName, SettingLevel.Normal, defaultValue, getter, setter,
				labelLocaleKey: "Windowless.t." + labelRow, contextLabelLocaleKey: (contextRow == null) ? null : "Windowless.t." + contextRow, searchable: searchable));
		}
	}
}
