using System.Collections.Generic;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	// The drawn General page's settings and those of its Login screens window (01-general), registered on the page name the old General page
	// had (ProfileGeneralTabPage), so the search, the defaults and the save checks find them where they were. Each is named by the record's
	// drawn label (its locale row, Windowless.t.<key>), and its search words are the .Search row its control had on the old page or in the
	// old Login screens window, where it had one (searchWords); the element keys stand for the controls: the page, and the window for its own
	// settings, focus a search hit's element by its key. A check box's key is the one the record gives it, which is not always the key of the
	// text beside it (the label row is)
	public static partial class SettingControls
	{
		public const string GeneralPageName = "ProfileGeneralTabPage";

		private static void RegisterGeneralPageControls(ThumbnailConfiguration defaults)
		{
			// The Switching and Performance card
			RegisterGeneral("CycleKeepStackOrder", "ck#0", defaults.CycleKeepStackOrder, c => c.CycleKeepStackOrder, (c, v) => c.CycleKeepStackOrder = (bool)v, "4815816cd1", searchWords: "ProfileGeneralTabPage.CycleKeepStackOrderCheckBox");
			RegisterGeneral("MinimizeInactiveClients", "ck#1", defaults.MinimizeInactiveClients, c => c.MinimizeInactiveClients, (c, v) => c.MinimizeInactiveClients = (bool)v, "2c56064b4b", searchWords: "ProfileGeneralTabPage.MinimizeInactiveClientsCheckBox");
			RegisterGeneral("UnminimizeNextInCycle", "ck.ind16#0", defaults.UnminimizeNextInCycle, c => c.UnminimizeNextInCycle, (c, v) => c.UnminimizeNextInCycle = (bool)v, "57f76fa6ec", searchWords: "ProfileGeneralTabPage.UnminimizeNextInCycleCheckBox");
			RegisterGeneral("UseLazyMinimize", "ck#2", defaults.UseLazyMinimize, c => c.UseLazyMinimize, (c, v) => c.UseLazyMinimize = (bool)v, "226710929e", searchWords: "ProfileGeneralTabPage.UseLazyMinimizeCheckBox");
			RegisterGeneral("PriorityBoostEnabled", "ck#3", defaults.PriorityBoostEnabled, c => c.PriorityBoostEnabled, (c, v) => c.PriorityBoostEnabled = (bool)v, "0a6ea99ef9", searchWords: "ProfileGeneralTabPage.PriorityBoostEnabledCheckBox");
			RegisterGeneral("PriorityBoostNextInCycle", "ck.ind16#1", defaults.PriorityBoostNextInCycle, c => c.PriorityBoostNextInCycle, (c, v) => c.PriorityBoostNextInCycle = (bool)v, "0c357ce2a9", searchWords: "ProfileGeneralTabPage.PriorityBoostNextInCycleCheckBox");
			RegisterGeneral("EveOPriorityHigh", "ck#4", defaults.EveOPriorityHigh, c => c.EveOPriorityHigh, (c, v) => c.EveOPriorityHigh = (bool)v, "872af9e9a7", searchWords: "ProfileGeneralTabPage.EveOPriorityHighCheckBox");

			// The Global hotkeys card: the four lists' first-key boxes, the two switches that hold the hotkeys back, and the held modifiers
			RegisterGeneral("MinimizeAllClientsHotkeys", "keybox#0", defaults.MinimizeAllClientsHotkeys, c => c.MinimizeAllClientsHotkeys, (c, v) => c.MinimizeAllClientsHotkeys = (List<string>)v, "d5203c1894", searchWords: "ProfileGeneralTabPage.MinimizeAllKeysButton");
			RegisterGeneral("RefreshMinimizedClientsHotkeys", "keybox#1", defaults.RefreshMinimizedClientsHotkeys, c => c.RefreshMinimizedClientsHotkeys, (c, v) => c.RefreshMinimizedClientsHotkeys = (List<string>)v, "7cde0bb601");
			RegisterGeneral("ToggleHideAllPreviewsHotkeys", "keybox#2", defaults.ToggleHideAllPreviewsHotkeys, c => c.ToggleHideAllPreviewsHotkeys, (c, v) => c.ToggleHideAllPreviewsHotkeys = (List<string>)v, "9015c67f4b");
			RegisterGeneral("ToggleHotkeysHotkeys", "keybox#3", defaults.ToggleHotkeysHotkeys, c => c.ToggleHotkeysHotkeys, (c, v) => c.ToggleHotkeysHotkeys = (List<string>)v, "938a77d74b");
			RegisterGeneral("ContextualDisable", "ck#5", defaults.ContextualDisable, c => c.ContextualDisable, (c, v) => c.ContextualDisable = (bool)v, "f18b08687b");
			RegisterGeneral("CaretDisable", "ck#6", defaults.CaretDisable, c => c.CaretDisable, (c, v) => c.CaretDisable = (bool)v, "5ef9c9798e");
			RegisterGeneral("SwitchKeysWithHeldModifiers", "ck#7", defaults.SwitchKeysWithHeldModifiers, c => c.SwitchKeysWithHeldModifiers, (c, v) => c.SwitchKeysWithHeldModifiers = (bool)v, "21cb51f657", searchWords: "ProfileGeneralTabPage.SwitchKeysWithHeldModifiersCheckBox");
			RegisterGeneral("CharacterHotkeysWithHeldModifiers", "ck#8", defaults.CharacterHotkeysWithHeldModifiers, c => c.CharacterHotkeysWithHeldModifiers, (c, v) => c.CharacterHotkeysWithHeldModifiers = (bool)v, "760dfc039a", searchWords: "ProfileGeneralTabPage.CharacterHotkeysWithHeldModifiersCheckBox");

			// The Login screens window
			RegisterLoginWindow("ExcludeLoginScreensTogether", "ck@f9f7b3531e", defaults.ExcludeLoginScreensTogether, c => c.ExcludeLoginScreensTogether, (c, v) => c.ExcludeLoginScreensTogether = (bool)v, "39fa96fd2c", searchWords: "CharactersTabPage.ExcludeLoginScreensTogetherCheckBox");
			// Drawn as "Show preview for a client at the login screen": the box is ticked while the setting is off (LoginScreensWindow)
			RegisterLoginWindow("HideLoginClientThumbnail", "ck@39fa96fd2c", defaults.HideLoginClientThumbnail, c => c.HideLoginClientThumbnail, (c, v) => c.HideLoginClientThumbnail = (bool)v, "f9f7b3531e", searchWords: "CharactersTabPage.HideLoginClientThumbnailCheckBox");
			RegisterLoginWindow("KeepCharacterAfterLogOff", "ck@5687777976", defaults.KeepCharacterAfterLogOff, c => c.KeepCharacterAfterLogOff, (c, v) => c.KeepCharacterAfterLogOff = (bool)v, "396b92b5a3", searchWords: "CharactersTabPage.KeepCharacterAfterLogOffCheckBox");
			RegisterLoginWindow("LoginScreenCharacters", "btn:7739789b3f", defaults.LoginScreenCharacters, c => c.LoginScreenCharacters, (c, v) => c.LoginScreenCharacters = (List<string>)v, "7739789b3f", searchWords: "CharactersTabPage.LoginScreensButton");
			// App-wide (the app settings file, not the profile): the registry reads the profile, so, as for DarkMode, the getter answers the default
			RegisterLoginWindow("TellLoginScreensApart", "ck@396b92b5a3", false, c => false, (c, v) => { }, "5687777976", searchWords: "CharactersTabPage.TellLoginScreensApartCheckBox");
		}

		private static void RegisterGeneral(string propertyName, string element, object defaultValue, System.Func<IThumbnailConfiguration, object> getter,
			System.Action<IThumbnailConfiguration, object> setter, string labelRow, string searchWords = null)
		{
			Register(new SettingControlEntry(propertyName, element, SettingControls.GeneralPageName, SettingLevel.Normal, defaultValue, getter, setter,
				labelLocaleKey: "Windowless.t." + labelRow, searchWordsKey: searchWords));
		}

		private static void RegisterLoginWindow(string propertyName, string element, object defaultValue, System.Func<IThumbnailConfiguration, object> getter,
			System.Action<IThumbnailConfiguration, object> setter, string labelRow, string contextRow = null, SettingLevel level = SettingLevel.Normal,
			string searchWords = null)
		{
			Register(new SettingControlEntry(propertyName, element, SettingControls.GeneralPageName, level, defaultValue, getter, setter,
				windowName: SettingControlEntry.LoginScreensWindow, labelLocaleKey: "Windowless.t." + labelRow,
				contextLabelLocaleKey: (contextRow == null) ? null : "Windowless.t." + contextRow, searchWordsKey: searchWords));
		}
	}
}
