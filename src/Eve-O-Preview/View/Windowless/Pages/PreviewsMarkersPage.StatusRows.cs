namespace EveOPreview.View.Windowless.Pages
{
	// The statuses' name rows, in a file of their own so the settings registry (SettingControls.RegisterStatusMarkers) compiles where the page
	// does not: EveoLogic.Tests links it with the registry to search the real entries
	internal sealed partial class PreviewsMarkersPage
	{
		/// <summary>The 19 statuses' name rows in their default priority order (G5; StatusOrder.DefaultNames, name for name), the fleet warp and the fleet regroup no drawing draws (Undrawn) and Excluded from cycle group among them.</summary>
		internal static readonly string[] StatusRows =
		{
			"f040e709aa", "1709e7228d", "184b9c0287", "65864c803b", "771e05f27b", "8d9a24985e", "ff84220a1c", "31c2c85cef", "d7760e123b", "99d82d1075",
			"8c90653a4e", "553e29a5fd", "94e315662b", "f543bf507a", "b6e617b212", PreviewsMarkersPage.CycleRow, "aa475bd2db", "2bffb3b67c", "43089e2985",
		};

		/// <summary>The name row of Excluded from cycle group: a status of the table like the others.</summary>
		internal const string CycleRow = "bba6dd5a2a";
	}
}
