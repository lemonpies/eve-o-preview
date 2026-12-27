using System;
using System.Drawing;
using EveOPreview.Services;

namespace EveOPreview.Configuration.Implementation
{
	/// <summary>
	/// Limit constants, default bounds, and fallbacks used by ApplyRestrictions and settings UI controls.
	/// </summary>
	public static partial class ThumbnailLimits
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
		// The smallest and largest size a preview can have. They are fixed: no profile holds them (an older profile's
		// ThumbnailMinimumSize and ThumbnailMaximumSize keys load without error, are ignored and are left out on the next save), so a
		// profile whose minimum equals its maximum no longer locks every preview at one size
		public static readonly Size ThumbnailMinimumSizeDefault = new Size(64, 36);
		public static readonly Size ThumbnailMaximumSizeDefault = new Size(960, 540);
		#endregion

		#region Hide Delay
		// How long the previews wait before they are hidden, for Hide previews when EVE client is not active and the hide-all hotkey,
		// in preview refresh timer ticks: 2 ticks, 1.0 second at the default refresh period (RefreshPeriodDefault, 500 ms). It is fixed
		// and no profile key (an older profile's HideThumbnailsDelay loads without error, is ignored and is left out on the next save), so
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
		// The Zoom list's last row, 15x
		public const int ZoomFactorMax = 15;
		public const int ZoomFactorDefault = 2;
		#endregion

		#region Outlines and Highlights
		public const int OverlayLabelOutlineSizeMin = 0;
		public const int OverlayLabelOutlineSizeMax = 10;

		public const int SystemNameLabelOutlineSizeMin = 0;
		public const int SystemNameLabelOutlineSizeMax = 10;

		public const int ClientLabelOutlineSizeMin = 0;
		public const int ClientLabelOutlineSizeMax = 10;

		public const int ActiveClientHighlightThicknessMin = 1;
		// Up to 10 px (was 6): the settings box, the import clamps and ApplyRestrictions all read it
		public const int ActiveClientHighlightThicknessMax = 10;
		#endregion

		#region Snap to Grid
		// The grid's distance is fixed (the 02 mock-up draws the snap switch without the two size boxes): a profile that still
		// holds ThumbnailSnapToGrid's old SizeX / SizeY keys loads, and they are no longer read or written
		public const int SnapToGridDistanceX = 100;
		public const int SnapToGridDistanceY = 50;
		#endregion

		#region Enum Fallbacks
		public const CaptionBarStyle CaptionOnClientsStyleDefault = CaptionBarStyle.DoNothing;
		public const AnimationStyle WindowsAnimationStyleDefault = AnimationStyle.OriginalAnimation;
		// The two comets by default, Flow in the list (was a solid line); a saved profile always holds its own style and keeps it (two
		// patterned styles of earlier as Dash, ThumbnailConfiguration.LoadedOutlineStyle)
		public const OutlineStyle ActiveClientHighlightDashStyleDefault = OutlineStyle.DualComet;
		public const ZoomAnchor ThumbnailZoomAnchorDefault = ZoomAnchor.NW;
		// The character name: the left edge, a hair under the top. Its place is off the nine anchors, so the anchor is only what a version
		// that knows no places reads
		public const ZoomAnchor OverlayLabelAnchorDefault = ZoomAnchor.N;
		public static readonly PartPlace OverlayLabelPlaceDefault = new PartPlace(0.0, 0.001);
		public const ZoomAnchor SystemNameLabelAnchorDefault = ZoomAnchor.SE;
		// The custom label: the bottom left corner
		public const ZoomAnchor ClientLabelAnchorDefault = ZoomAnchor.SW;
		// The status markers' block: the left edge, just under the middle. Its place is off the nine anchors, as the character name's is
		public const ZoomAnchor GameLogIconAnchorDefault = ZoomAnchor.SW;
		public static readonly PartPlace GameLogIconPlaceDefault = new PartPlace(0.0, 0.511);
		// The damage meter's block: the top right, which no other component uses by default (the ISK counter's text is at the bottom left)
		public const ZoomAnchor GameLogDamageAnchorDefault = ZoomAnchor.NE;
		// The wormhole class: the right edge, above System name at the bottom right. It has no anchor key
		public static readonly PartPlace WormholeClassPlaceDefault = new PartPlace(1.0, 0.859);
		// The damage meter's lines until the player picks other colours: incoming damage in red, outgoing in cyan
		public static readonly Color GameLogDamageIncomingColorDefault = Color.FromArgb(239, 68, 68);
		public static readonly Color GameLogDamageOutgoingColorDefault = Color.FromArgb(34, 211, 238);

		// A picked colour as the profile keeps it: none where it is the default, so the key stays out of the file
		public static Color? UnlessDefault(Color color, Color fallback)
		{
			return color.ToArgb() == fallback.ToArgb() ? (Color?)null : color;
		}
		#endregion

		#region Game log
		// The size of the icon row, in percent of the size that follows the preview (OverlayLayout.IconSize)
		public const int GameLogIconSizePercentMin = 75;
		public const int GameLogIconSizePercentMax = 600;
		public const int GameLogIconSizePercentDefault = 345;
		// How many symbols the status markers' row shows at once, the most urgent first, while "Only show N symbols
		// simultaneously per preview" is ticked (GameLogLimitSimultaneousSymbols, ticked by default). The number runs from
		// 1 to the count of statuses (StatusOrder.DefaultNames); a fresh profile starts it at 3, as many as
		// fit side by side at the default size on a preview of the default size. Unticked, the row's cap is the maximum
		public const int GameLogMaxSymbolsMin = 1;
		public const int GameLogMaxSymbolsMax = 19;
		public const int GameLogMaxSymbolsDefault = 3;

		// The most symbols a row shows at once: every status's one while the cap is not ticked, else the number held to its range
		public static int SymbolCapOf(bool limited, int most)
		{
			return limited ? System.Math.Max(ThumbnailLimits.GameLogMaxSymbolsMin, System.Math.Min(most, ThumbnailLimits.GameLogMaxSymbolsMax)) : ThumbnailLimits.GameLogMaxSymbolsMax;
		}
		#endregion

		#region Intel and Dotlan buttons
		// The size of each floating button, in percent of its 22 logical pixels (100 % is the drawn 22 px icon, and each button has its
		// own size)
		public const int IntelButtonScalePercentMin = 50;
		public const int IntelButtonScalePercentMax = 300;
		public const int IntelButtonScalePercentDefault = 100;
		public const int IntelButtonScalePercentStep = 10;

		// What a slider reports (any whole number of its range) as a step of the slider: the nearest 10, inside 50 to 300
		public static int SnapIntelButtonScalePercent(int percent)
		{
			int stepped = ((percent + (IntelButtonScalePercentStep / 2)) / IntelButtonScalePercentStep) * IntelButtonScalePercentStep;
			return ClampIntelButtonScalePercent(stepped);
		}

		// A floating button's size held inside 50 to 300 percent (a slider's step, a view's setter, a profile loaded)
		public static int ClampIntelButtonScalePercent(int percent)
		{
			return Math.Max(IntelButtonScalePercentMin, Math.Min(IntelButtonScalePercentMax, percent));
		}
		#endregion

		#region Fonts
		public const float DefaultFontSize = 11.0f;
		public const FontStyle DefaultFontStyle = FontStyle.Bold;
		public static FontFamily DefaultFontFamily => FontFamily.GenericSansSerif;

		public static Font CreateDefaultFont()
		{
			return new Font(DefaultFontFamily, DefaultFontSize, DefaultFontStyle);
		}
		#endregion
	}
}