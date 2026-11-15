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
}
