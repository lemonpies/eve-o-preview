namespace EveOPreview.Configuration
{
	// The drawn Cycle groups page's settings (04-cycle-groups): the selected group's two key boxes and its priority check box, registered on
	// a page name of their own, so the search lists them under the Cycle groups item and opens page 04 with the control focused
	// (CycleGroupsPage.SearchTarget, which knows them by the control names the old Cycle groups window gave them). Each is named by the
	// record's drawn label (Windowless.t.<key>), as 05's are; the search words stay the Characters page's rows (localePageName). The keys
	// belong to the selected group, so an entry has no single default or setter
	public static partial class SettingControls
	{
		// The page name the drawn Cycle groups page's settings are registered on
		public const string CycleGroupsPageName = "CycleGroupsPage";

		private static void RegisterCycleGroupsPageControls()
		{
			RegisterCycleGroups("CycleForwardKeysButton", "ba4e722612");
			RegisterCycleGroups("CycleBackwardKeysButton", "1f5bafe101");
			RegisterCycleGroups("CycleGroupKeepPlaceCheckBox", "d04a078616");
		}

		private static void RegisterCycleGroups(string controlName, string labelRow)
		{
			Register(new SettingControlEntry("CycleGroups", controlName, SettingControls.CycleGroupsPageName, SettingLevel.Normal, null, c => c.CycleGroups,
				localePageName: "CharactersTabPage", labelLocaleKey: "Windowless.t." + labelRow));
		}
	}
}
