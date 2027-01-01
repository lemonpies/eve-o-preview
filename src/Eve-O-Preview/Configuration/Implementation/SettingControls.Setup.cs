using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	// The drawn Setup page's settings and Debug mode in its EVE-BridgeView files and logs window (07-setup), registered on the page's own name,
	// so the search, the defaults and the save checks find them. Each is named by the record's drawn label (its locale row,
	// Windowless.t.<key>) and keeps the search words of its old control (SearchWordsKeys); the element keys stand for the controls: the page,
	// and the window for Debug mode, focus a search hit's element by its key. The app-wide ones (the app settings file, not the profile) answer
	// their default from the registry, which reads the profile, as DarkMode always did
	public static partial class SettingControls
	{
		public const string SetupPageName = "SetupPage";

		private static void RegisterSetupPageControls(ThumbnailConfiguration defaults)
		{
			// The Preferences card
			Register(new SettingControlEntry("Language", "cmb@89b86ab0e6", SettingControls.SetupPageName, SettingLevel.Normal, "en-US", c => c.Language, (c, v) => c.Language = (string)v,
				labelLocaleKey: "Windowless.t.89b86ab0e6", searchWordsKey: "GeneralTabPage.LanguageCombo"));
			Register(new SettingControlEntry("DarkMode", "seg@a797e30923", SettingControls.SetupPageName, SettingLevel.Normal, AppTheme.FollowWindows, c => AppTheme.FollowWindows, (c, v) => { },
				labelLocaleKey: "Windowless.t.a797e30923"));
			Register(new SettingControlEntry("SettingsWindowAlwaysOnTop", "ck#0", SettingControls.SetupPageName, SettingLevel.Normal, false, c => false, (c, v) => { },
				labelLocaleKey: "Windowless.t.2df439b293", searchWordsKey: "ThumbnailTabPage.ShowThumbnailsAlwaysOnTopCheckBox"));
			Register(new SettingControlEntry("StartMinimized", "ck#1", SettingControls.SetupPageName, SettingLevel.Normal, defaults.StartMinimized, c => c.StartMinimized, (c, v) => c.StartMinimized = (bool)v,
				labelLocaleKey: "Windowless.t.493e606f45", searchWordsKey: "GeneralTabPage.StartMinimizedCheckBox"));
			Register(new SettingControlEntry("MinimizeToTray", "ck#2", SettingControls.SetupPageName, SettingLevel.Normal, defaults.MinimizeToTray, c => c.MinimizeToTray, (c, v) => c.MinimizeToTray = (bool)v,
				labelLocaleKey: "Windowless.t.a4bde3cfa1", searchWordsKey: "GeneralTabPage.MinimizeToTrayCheckBox"));
			Register(new SettingControlEntry("MinimizeInsteadOfClosing", "ck#3", SettingControls.SetupPageName, SettingLevel.Normal, defaults.MinimizeInsteadOfClosing, c => c.MinimizeInsteadOfClosing,
				(c, v) => c.MinimizeInsteadOfClosing = (bool)v, labelLocaleKey: "Windowless.t.49b6038de5", searchWordsKey: "GeneralTabPage.MinimizeInsteadOfClosingCheckBox"));
			Register(new SettingControlEntry("CheckForUpdates", "ck#4", SettingControls.SetupPageName, SettingLevel.Normal, true, c => true, (c, v) => { },
				labelLocaleKey: "Windowless.t.a34a7fc11f", searchWordsKey: "GeneralTabPage.CheckForUpdatesCheckBox"));
			Register(new SettingControlEntry("CaptionOnClientsStyle", "seg@2a4f1f70eb", SettingControls.SetupPageName, SettingLevel.Normal, defaults.CaptionOnClientsStyle, c => c.CaptionOnClientsStyle,
				(c, v) => c.CaptionOnClientsStyle = (CaptionBarStyle)v, labelLocaleKey: "Windowless.t.2a4f1f70eb", searchWordsKey: "ProfileGeneralTabPage.CaptionBarStylePanel"));
			Register(new SettingControlEntry("WindowsAnimationStyle", "seg@62afd21e88", SettingControls.SetupPageName, SettingLevel.Normal, defaults.WindowsAnimationStyle, c => c.WindowsAnimationStyle,
				(c, v) => c.WindowsAnimationStyle = (AnimationStyle)v, labelLocaleKey: "Windowless.t.62afd21e88", searchWordsKey: "ProfileGeneralTabPage.AnimationStylePanel"));

			// Debug mode, in the files and logs window: the search opens it. No setter: turning it on or off also starts or clears the reminder's
			// counts, which only the window's own path does (MainFormPresenter.Profiles.cs)
			Register(new SettingControlEntry("DebugMode", "ck", SettingControls.SetupPageName, SettingLevel.Normal, false, c => false, windowName: SettingControlEntry.FilesAndLogsWindow,
				labelLocaleKey: "Windowless.t.6915e7ee25", searchWordsKey: "GeneralTabPage.DebugModeCheckBox"));
		}
	}
}
