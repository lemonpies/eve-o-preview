namespace EveOPreview.Configuration
{
	// The Dotlan button's page: the system's own page, or its region's map with the system marked and one of the map's overlays.
	// The profile keeps the number, so a value is never renumbered; DotlanTargets holds each page's compiled address
	public enum DotlanPage
	{
		System = 0,
		RegionMap = 1,
		Jumps = 2,
		ShipKills = 3,
		PodKills = 4,
		NpcKills = 5,
		NpcDelta = 6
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
