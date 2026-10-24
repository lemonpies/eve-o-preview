using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Controls
{
	/// <summary>The names of the nine cells of an anchor grid ("Top left" ... "Bottom right"), in the language of the settings window.</summary>
	internal static class AnchorCellNames
	{
		private static readonly string[] Defaults =
		{
			"Top left", "Top", "Top right", "Left", "Center", "Right", "Bottom left", "Bottom", "Bottom right"
		};

		public static string Of(ZoomAnchor anchor)
		{
			int index = (int)anchor;
			if (index < 0 || index >= AnchorCellNames.Defaults.Length)
			{
				return string.Empty;
			}

			return LocalizationExtensions.GetString($"MainForm.AnchorCell.{anchor}", AnchorCellNames.Defaults[index]);
		}
	}
}
