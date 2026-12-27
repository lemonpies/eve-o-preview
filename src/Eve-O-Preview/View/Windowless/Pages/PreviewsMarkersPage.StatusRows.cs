namespace EveOPreview.View.Windowless.Pages
{
	// The statuses' name rows, in a file of their own so the settings registry (SettingControls.RegisterStatusMarkers) compiles where the page
	// does not: EveoLogic.Tests links it with the registry to search the real entries
	internal sealed partial class PreviewsMarkersPage
	{
		/// <summary>The 19 statuses' name rows in their default priority order (G5; StatusOrder.DefaultNames), the fleet warp and the fleet regroup no drawing draws, then Excluded from cycle group, last (Undrawn).</summary>
		internal static readonly string[] StatusRows =
		{
			"f040e709aa", "1709e7228d", "184b9c0287", "65864c803b", "771e05f27b", "31c2c85cef", "d7760e123b", "99d82d1075", "8d9a24985e", "ff84220a1c",
			"8c90653a4e", "b6e617b212", "f543bf507a", "aa475bd2db", "43089e2985", "2bffb3b67c", "553e29a5fd", "94e315662b", PreviewsMarkersPage.CycleRow,
		};

		/// <summary>The name row of Excluded from cycle group: a status of the table like the others, last in the default priority order.</summary>
		internal const string CycleRow = "bba6dd5a2a";
	}
}
