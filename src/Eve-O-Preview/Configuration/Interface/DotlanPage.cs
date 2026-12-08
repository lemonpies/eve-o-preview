namespace EveOPreview.Configuration
{
	// The Dotlan button's page (the three pages): the system's own page, its region's map with the system marked, or its constellation's
	// page. The profile keeps the number, so a value is never renumbered; DotlanTargets holds each page's compiled address. 2 to 6 were
	// the region map with one of the map's overlays (jumps, ship kills, pod kills, NPC kills, NPC kill delta) previously: a profile that
	// holds one loads as Region (ThumbnailConfiguration.ApplyRestrictions), so those numbers are never reused
	public enum DotlanPage
	{
		System = 0,
		Region = 1,
		Constellation = 7
	}

	// The Dotlan button's two actions: which system a press looks up. The profile keeps the number, so a value is never
	// renumbered. Beside DotlanPage: the one file both test projects that compile the button's code link
	public enum DotlanAction
	{
		// The system of the client last in front, as the game log shows it on that client's preview
		FrontSystem = 0,
		// The system name the player copied to the Windows clipboard, read once at the press and checked against EVE-O's table
		Clipboard = 1
	}
}
