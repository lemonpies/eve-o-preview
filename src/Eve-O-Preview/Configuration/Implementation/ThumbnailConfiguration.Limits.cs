using System.Drawing;
using EveOPreview.NamedPipe.Messages;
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

		public const int ThumbnailRefreshPeriodMin = RefreshPeriodMin;
		public const int ThumbnailRefreshPeriodMax = RefreshPeriodMax;
		public const int ThumbnailRefreshPeriodDefault = RefreshPeriodDefault;

		public const int ResizeTimeoutPeriodMin = 200;
		public const int ResizeTimeoutPeriodMax = 5000;
		public const int ResizeTimeoutPeriodDefault = 500;

		public const int ThumbnailResizeTimeoutPeriodMin = ResizeTimeoutPeriodMin;
		public const int ThumbnailResizeTimeoutPeriodMax = ResizeTimeoutPeriodMax;
		public const int ThumbnailResizeTimeoutPeriodDefault = ResizeTimeoutPeriodDefault;
		#endregion

		#region Size and Dimensions
		public const int MinThumbnailDimension = 1;
		public const int MaxThumbnailDimension = 999999;

		public const int ThumbnailDimensionMin = MinThumbnailDimension;
		public const int ThumbnailDimensionMax = MaxThumbnailDimension;

		public const int ThumbnailMinimumSizeMin = MinThumbnailDimension;
		public const int ThumbnailMinimumSizeMax = MaxThumbnailDimension;
		public const int ThumbnailMaximumSizeMin = MinThumbnailDimension;
		public const int ThumbnailMaximumSizeMax = MaxThumbnailDimension;
		#endregion

		#region Opacity
		public const int OpacityMin = 20;
		public const int OpacityMax = 100;

		public const int ThumbnailOpacityMin = OpacityMin;
		public const int ThumbnailOpacityMax = OpacityMax;
		#endregion

		#region Zoom
		public const int ZoomFactorMin = 2;
		public const int ZoomFactorMax = 10;

		public const int ThumbnailZoomFactorMin = ZoomFactorMin;
		public const int ThumbnailZoomFactorMax = ZoomFactorMax;
		#endregion

		#region Outlines and Highlights
		public const int OverlayLabelOutlineSizeMin = 0;
		public const int OverlayLabelOutlineSizeMax = 10;

		public const int SystemNameLabelOutlineSizeMin = 0;
		public const int SystemNameLabelOutlineSizeMax = 10;

		public const int ActiveClientHighlightThicknessMin = 1;
		public const int ActiveClientHighlightThicknessMax = 6;
		#endregion

		#region Snap to Grid
		public const int SnapToGridSizeMin = 1;
		public const int SnapToGridSizeMax = 999999;

		public const int SnapToGridSizeXMin = SnapToGridSizeMin;
		public const int SnapToGridSizeXMax = SnapToGridSizeMax;
		public const int SnapToGridSizeYMin = SnapToGridSizeMin;
		public const int SnapToGridSizeYMax = SnapToGridSizeMax;

		public const int SnapToGridSizeXDefault = 100;
		public const int SnapToGridSizeYDefault = 50;

		public const int DefaultSnapToGridSizeX = SnapToGridSizeXDefault;
		public const int DefaultSnapToGridSizeY = SnapToGridSizeYDefault;
		public const int MaximumSnapToGridSize = SnapToGridSizeMax;

		public const int ThumbnailSnapToGridSizeXDefault = SnapToGridSizeXDefault;
		public const int ThumbnailSnapToGridSizeYDefault = SnapToGridSizeYDefault;
		#endregion

		#region Enum Fallbacks
		public const CaptionBarStyle CaptionOnClientsStyleDefault = CaptionBarStyle.DoNothing;
		public const AnimationStyle WindowsAnimationStyleDefault = AnimationStyle.NoAnimationGlobal;
		public const OutlineStyle ActiveClientHighlightDashStyleDefault = OutlineStyle.DashDotDot;
		public const ZoomAnchor ThumbnailZoomAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor OverlayLabelAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor SystemNameLabelAnchorDefault = ZoomAnchor.NE;
		public const ZoomAnchor CycleGroupIndicatorAnchorDefault = ZoomAnchor.NW;
		public const ZoomAnchor AgressionAnchorDefault = ZoomAnchor.E;
		#endregion

		#region Alert Colors
		public const int AlertColorsCount = 10;

		public static readonly Color AlertColorIntelDefault = Color.Gold;
		public static readonly Color AlertColorKillDefault = Color.Red;
		public static readonly Color AlertColorDecloakDefault = Color.DeepSkyBlue;
		public static readonly Color AlertColorFactionDefault = Color.MediumOrchid;
		public static readonly Color AlertColorMiningOverDefault = Color.LimeGreen;

		public static Color[] CreateDefaultAlertColors()
		{
			var colors = new Color[AlertColorsCount];
			colors[PipeAlertClient.AlertTypeIntel] = AlertColorIntelDefault;
			colors[PipeAlertClient.AlertTypeKill] = AlertColorKillDefault;
			colors[PipeAlertClient.AlertTypeDecloak] = AlertColorDecloakDefault;
			colors[PipeAlertClient.AlertTypeFaction] = AlertColorFactionDefault;
			colors[PipeAlertClient.AlertTypeMiningOver] = AlertColorMiningOverDefault;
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