using System.Drawing;
using EveOPreview.Services;

namespace EveOPreview.Configuration.Implementation
{
	/// <summary>
	/// Limit constants, default bounds, and fallbacks used by ApplyRestrictions and settings UI controls.
	/// </summary>
	public static class ThumbnailLimits
	{
		#region Refresh and Timeout Periods
#if LINUX
		public const int RefreshPeriodMin = 10;
		public const int RefreshPeriodMax = 1000;
#else
		public const int RefreshPeriodMin = 100;
		public const int RefreshPeriodMax = 2000;
#endif
		public const int RefreshPeriodDefault = 500;

		public const int ResizeTimeoutPeriodMin = 200;
		public const int ResizeTimeoutPeriodMax = 5000;
		public const int ResizeTimeoutPeriodDefault = 500;
		#endregion

		#region Size and Dimensions
		public const int MinThumbnailDimension = 1;
		public const int MaxThumbnailDimension = 999999;

		// The smallest and largest size a preview can have. The settings window has no control for them: they apply as they are in the
		// profile (these values for a new or reset one), and the reset of the Edge snapping card puts them back
		public static readonly Size ThumbnailMinimumSizeDefault = new Size(192, 108);
		public static readonly Size ThumbnailMaximumSizeDefault = new Size(960, 540);
		#endregion

		#region Hide Delay
		// How long the previews wait before they are hidden, for Hide previews when EVE client is not active and the hide-all hotkey,
		// in preview refresh timer ticks: 2 ticks, 1.0 second at the default refresh period (RefreshPeriodDefault, 500 ms). It is fixed
		// (the settings window has no control for it, and ApplyRestrictions replaces the HideThumbnailsDelay a profile holds with it), so
		// that a quick switch to another window and back does not hide the previews and show them again
		public const int HideThumbnailsDelayFixed = 2;
		#endregion

		#region Opacity
		public const int OpacityMin = 20;
		public const int OpacityMax = 100;

		// The percent a stored opacity (0.65) stands for: rounded, because a fraction is not exact in binary (0.65 as a float is
		// 0.64999998) and a cut would lose a step on every save and reload. The one rule for the track bar, the wizard and ApplyRestrictions
		public static int OpacityPercentOf(double opacity)
		{
			return (int)System.Math.Round(opacity * OpacityMax);
		}
		#endregion

		#region Zoom
		public const int ZoomFactorMin = 2;
		public const int ZoomFactorMax = 10;
		public const int ZoomFactorDefault = 2;
		#endregion

		#region Outlines and Highlights
		public const int OverlayLabelOutlineSizeMin = 0;
		public const int OverlayLabelOutlineSizeMax = 10;

		public const int SystemNameLabelOutlineSizeMin = 0;
		public const int SystemNameLabelOutlineSizeMax = 10;

		public const int ActiveClientHighlightThicknessMin = 1;
		// Up to 10 px (was 6): the settings box, the import clamps and ApplyRestrictions all read it
		public const int ActiveClientHighlightThicknessMax = 10;
		#endregion

		#region Snap to Grid
		public const int SnapToGridSizeMin = 1;
		public const int SnapToGridSizeMax = 999999;

		public const int SnapToGridSizeXDefault = 100;
		public const int SnapToGridSizeYDefault = 50;
		#endregion

		#region Enum Fallbacks
		public const CaptionBarStyle CaptionOnClientsStyleDefault = CaptionBarStyle.DoNothing;
		public const AnimationStyle WindowsAnimationStyleDefault = AnimationStyle.NoAnimationGlobal;
		// A solid line by default (was DashDotDot); a saved profile always holds its own style and keeps it
		public const OutlineStyle ActiveClientHighlightDashStyleDefault = OutlineStyle.Solid;
		public const ZoomAnchor ThumbnailZoomAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor OverlayLabelAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor SystemNameLabelAnchorDefault = ZoomAnchor.NE;
		// The character label's own place: bottom centre, which no other overlay element uses by default (the character label NW, the
		// system label NE, the cycle group indicator NW, the aggression marker E; the alert frame and corner marks are drawn only while an alert lasts)
		public const ZoomAnchor ClientLabelAnchorDefault = ZoomAnchor.S;
		public const ZoomAnchor CycleGroupIndicatorAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor AgressionAnchorDefault = ZoomAnchor.E;
		public const ZoomAnchor GameLogIconAnchorDefault = ZoomAnchor.SE;
		#endregion

		#region Game log
		// The size of the icon row, in percent of the size that follows the preview (OverlayLayout.IconSize)
		public const int GameLogIconSizePercentMin = 50;
		public const int GameLogIconSizePercentMax = 200;
		public const int GameLogIconSizePercentDefault = 100;
		#endregion

		#region Alert Colors
		public const int AlertColorsCount = 10;

		// The slots of the alert colours that have a default; the settings window's drawn preview shows AlertSlotDecloak's
		// (MainForm.PreviewAlertColor)
		public const int AlertSlotIntel = 0;
		public const int AlertSlotKill = 1;
		public const int AlertSlotDecloak = 2;
		public const int AlertSlotFaction = 3;
		public const int AlertSlotMiningOver = 4;

		public static readonly Color AlertColorIntelDefault = Color.Gold;
		public static readonly Color AlertColorKillDefault = Color.Red;
		public static readonly Color AlertColorDecloakDefault = Color.DeepSkyBlue;
		public static readonly Color AlertColorFactionDefault = Color.MediumOrchid;
		public static readonly Color AlertColorMiningOverDefault = Color.LimeGreen;

		public static Color[] CreateDefaultAlertColors()
		{
			var colors = new Color[AlertColorsCount];
			colors[AlertSlotIntel] = AlertColorIntelDefault;
			colors[AlertSlotKill] = AlertColorKillDefault;
			colors[AlertSlotDecloak] = AlertColorDecloakDefault;
			colors[AlertSlotFaction] = AlertColorFactionDefault;
			colors[AlertSlotMiningOver] = AlertColorMiningOverDefault;
			return colors;
		}
		#endregion

		#region Fonts
		public const float DefaultFontSize = 10.0f;
		public const FontStyle DefaultFontStyle = FontStyle.Bold;
		public static FontFamily DefaultFontFamily => FontFamily.GenericSansSerif;

		public static Font CreateDefaultFont()
		{
			return new Font(DefaultFontFamily, DefaultFontSize, DefaultFontStyle);
		}
		#endregion
	}
}