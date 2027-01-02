namespace EveOPreview.Configuration
{
	// The drawn Characters page's settings (03-characters), registered on a page name of their own, so the search lists them under the Characters
	// item, after every other page's hits of the same rank. Each is named by the record's drawn label (Windowless.t.<key>), a setting of the More
	// settings window with its section's title before it; the search words stay the old Characters page's rows (SearchWordsKeys). The settings are
	// per character, keyed by title, so an entry has no single default or setter. The control name says where a hit goes (MainForm, the
	// Characters page's search hit):
	//   col:<n>           the table's column n on the selected row
	//   more:<s>[:<id>]   the selected row's More settings window, section s open, the element id focused (else the section)
	//   add:<t>           the Add character dialog on tab t
	//   app               the Add application button's menu, which opens the dialog
	//   anything else     the page's own element of that key, focused
	public static partial class SettingControls
	{
		// The page name the drawn Characters page's settings are registered on
		public const string CharactersPageName = "CharactersPage";

		public const string ColumnHit = "col:";

		public const string MoreSettingsHit = "more:";

		public const string AddCharacterHit = "add:";

		public const string AddApplicationHit = "app";

		private const string PreviewModeTitle = "48c482a6b1";
		private const string CustomPreviewTitle = "4d7506f419";
		private const string MarkersTitle = "0bbf100b02";

		private static void RegisterCharactersPageControls()
		{
			// The table's columns: Label, Hotkey, Never Minimize, Hide Preview, Login Screen
			RegisterCharacters("PerClientLabels", ColumnHit + "1", "74341e3c27", null, c => c.PerClientLabels, "CharactersTabPage.LabelColumn");
			RegisterCharacters("ClientHotkey", ColumnHit + "2", "22f6b6c33d", null, c => c.GetClientHotkeys(), "CharactersTabPage.HotkeyColumn");
			RegisterCharacters("PriorityClients", ColumnHit + "3", "93af88053d", null, c => null, "CharactersTabPage.NeverAutoMinimizeCheckBox");
			RegisterCharacters("DisableThumbnail", ColumnHit + "4", "1ab3bb000f", null, c => null, "CharactersTabPage.HidePreviewCheckBox");
			RegisterCharacters("PerClientNoLoginSupport", ColumnHit + "5", "48f88e92e0", null, c => c.PerClientNoLoginSupport, null);

			// The More settings window: Preview Mode, Custom Preview Settings, CPU Affinity, Saved Preview Positions, Custom Marker Settings
			RegisterCharacters("PerClientPreventPreviews", MoreSettingsHit + "0", PreviewModeTitle, null, c => c.PerClientPreventPreviews, "CharactersTabPage.CharacterPreviewModePanel");
			RegisterCharacters("PerClientPreventPreviewColor", MoreSettingsHit + "0:swatch@58337cb527", "58337cb527", PreviewModeTitle, c => c.PerClientPreventPreviewColor,
				"CharactersTabPage.CharacterPlainColorCheckBox");
			RegisterCharacters("PerClientPreventPreviewImage", MoreSettingsHit + "0:tb@5266132aab", "5266132aab", PreviewModeTitle, c => c.PerClientPreventPreviewImage, null);
			RegisterCharacters("PerClientThumbnailSize", MoreSettingsHit + "1:cb.sm@07a65dd648", "b7152342a2", CustomPreviewTitle, c => c.PerClientThumbnailSize,
				"CharactersTabPage.CharacterSizeCheckBox");
			RegisterCharacters("PerClientZoomAnchor", MoreSettingsHit + "1:cb.sm@fed8e03a98", "b7ac1c49db", CustomPreviewTitle, c => c.PerClientZoomAnchor,
				"CharactersTabPage.CharacterZoomAnchorCheckBox");
			RegisterCharacters("PerClientOpacity", MoreSettingsHit + "1:cb.sm#0", "f0fa69f38b", CustomPreviewTitle, c => c.PerClientOpacity, null);
			// The zoom factor and its anchor share the Zoom row: the row is found by the anchor's entry
			RegisterCharacters("PerClientZoomFactor", MoreSettingsHit + "1:cb.sm@fed8e03a98", "b7ac1c49db", CustomPreviewTitle, c => c.PerClientZoomFactor, null, searchable: false);
			RegisterCharacters("PerClientActiveClientHighlightColor", MoreSettingsHit + "1:cb.sm#1", "e0d8447b28", CustomPreviewTitle, c => c.PerClientActiveClientHighlightColor,
				"CharactersTabPage.CharacterHighlightColorCheckBox");
			RegisterCharacters("PerClientCoreAffinity", MoreSettingsHit + "2", "47bfa5db6f", null, c => c.PerClientCoreAffinity, "CharactersTabPage.CharacterCoreMaskCheckBox");
			// no profile key of its own: the positions are part of the layouts, which the file keeps outside the pages' keys
			RegisterCharacters("SavedPreviewPositions", MoreSettingsHit + "3", "f2d420ca02", null, c => null, "CharactersTabPage.SavedPreviewPositions");
			RegisterCharacters("PerClientHideName", MoreSettingsHit + "4:cb.sm#0", "c0a090d1b6", MarkersTitle, c => c.PerClientHideName, "CharactersTabPage.ShowNameCheckBox");
			RegisterCharacters("PerClientHideSystemName", MoreSettingsHit + "4:cb.sm#1", "cc5da38f01", MarkersTitle, c => c.PerClientHideSystemName, null);
			RegisterCharacters("PerClientHideWormholeClass", MoreSettingsHit + "4:cb.sm#2", "f076710cda", MarkersTitle, c => c.PerClientHideWormholeClass, null);
			RegisterCharacters("PerClientHideLabel", MoreSettingsHit + "4:cb.sm#3", "18d58f779f", MarkersTitle, c => c.PerClientHideLabel, null);
			RegisterCharacters("PerClientHideHighlight", MoreSettingsHit + "4:cb.sm#4", "7b2890ceab", MarkersTitle, c => c.PerClientHideHighlight, null);
			RegisterCharacters("PerClientHideStatusMarkers", MoreSettingsHit + "4:cb.sm#5", "f1dc927c9e", MarkersTitle, c => c.PerClientHideStatusMarkers, null);
			RegisterCharacters("PerClientHideDamageMeter", MoreSettingsHit + "4:cb.sm#6", "5fc2d242da", MarkersTitle, c => c.PerClientHideDamageMeter, null);
			// The symbols and the bleeds share the Status markers table, found by the box of its name right above it
			RegisterCharacters("PerClientRefusedMarkers", MoreSettingsHit + "4", "f1dc927c9e", MarkersTitle, c => c.PerClientRefusedMarkers, null, searchable: false);
			RegisterCharacters("PerClientRefusedBleeds", MoreSettingsHit + "4", "f1dc927c9e", MarkersTitle, c => c.PerClientRefusedBleeds, null, searchable: false);

			// The programs whose windows are previewed and their entries: ticked in the Add application dialog
			RegisterCharacters("ExecutablesToPreview", AddApplicationHit, "e5db594405", null, c => null, "CharactersTabPage.OpenWindowProgramColumn");
			RegisterCharacters("OtherPrograms", AddApplicationHit, "e5db594405", null, c => null, "CharactersTabPage.OpenWindowsList", searchable: false);
		}

		// The Add character dialog's three tabs, which hold no setting: help entries named by the tab with the dialog's title before it
		private static void RegisterCharactersHelpEntries()
		{
			string[] tabs = { "1607416b55", "878cee4006", "cc212c4133" };
			for (int tab = 0; tab < tabs.Length; tab++)
			{
				_helpEntries.Add(new SettingControlEntry(null, AddCharacterHit + tab, SettingControls.CharactersPageName, SettingLevel.Normal, null, c => null,
					labelLocaleKey: "Windowless.t." + tabs[tab], contextLabelLocaleKey: "Windowless.t.8aa76d4606"));
			}
		}

		private static void RegisterCharacters(string propertyName, string controlName, string labelRow, string contextRow,
			System.Func<IThumbnailConfiguration, object> getter, string searchWords, bool searchable = true)
		{
			Register(new SettingControlEntry(propertyName, controlName, SettingControls.CharactersPageName, SettingLevel.Normal, null, getter,
				labelLocaleKey: "Windowless.t." + labelRow, contextLabelLocaleKey: contextRow == null ? null : "Windowless.t." + contextRow,
				searchable: searchable, searchWordsKey: searchWords));
		}
	}
}
