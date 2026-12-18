using System.Drawing;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration
{
	// The drawn Previews page's settings (02-previews), registered on the page name the old Previews page had (ThumbnailTabPage), so the
	// search, the defaults and the save checks find them on the page that shows them. Each is named by the record's drawn label: its locale
	// row (Windowless.t.<key>), with its row's or card's text before it where the label is a column's ("Character name: Font color"), and
	// its search words are the .Search row its control had on the old Previews, Overlay or General page, where it had one (searchWords). The
	// element keys stand for the controls: the page focuses a search hit's element by its key; a setting of a dialog is found at the button
	// that opens it, and a status's settings at the Status markers tab's list. The order is the profile file's: the keys keep their places
	public static partial class SettingControls
	{
		// The page name the drawn Previews page's settings are registered on (the old Previews page's)
		public const string PreviewsPageName = "ThumbnailTabPage";

		// The second tab's elements carry this before their key, so a search hit shows Status markers first
		public const string MarkersTabPrefix = "markers:";

		private static void RegisterPreviewsPageControls()
		{
			ThumbnailConfiguration d = new ThumbnailConfiguration();

			// Display
			RegisterPreviews("ThumbnailsOpacity", "sl@f0fa69f38b", d.ThumbnailOpacity, c => c.ThumbnailOpacity, (c, v) => c.ThumbnailOpacity = (double)v, "f0fa69f38b", searchWords: "ThumbnailTabPage.ThumbnailOpacityTrackBar");
			RegisterPreviews("ThumbnailSize", "num#0", d.ThumbnailSize, c => c.ThumbnailSize, (c, v) => c.ThumbnailSize = (Size)v, "b7152342a2", searchWords: "ThumbnailTabPage.ThumbnailsWidthNumericEdit");
			RegisterPreviews("LockThumbnailSizeRatio", "btn.ico", d.LockThumbnailSizeRatio, c => c.LockThumbnailSizeRatio, (c, v) => c.LockThumbnailSizeRatio = (bool)v, "370bda7fc6");
			RegisterPreviews("PreventPreviews", "ck#0", d.PreventPreviews, c => c.PreventPreviews, (c, v) => c.PreventPreviews = (bool)v, "f2d02acad6", searchWords: "ThumbnailTabPage.PreventPreviewsCheckBox");
			RegisterPreviews("PreventPreviewColor", "sw", d.PreventPreviewColor, c => c.PreventPreviewColor, (c, v) => c.PreventPreviewColor = (Color)v, "1d0c8304ba", "f2d02acad6", searchWords: "ThumbnailTabPage.PreventPreviewColorButton");
			RegisterPreviews("ShowThumbnailFrames", "ck@616ae7c8fd", d.ShowThumbnailFrames, c => c.ShowThumbnailFrames, (c, v) => c.ShowThumbnailFrames = (bool)v, "d751148172", searchWords: "ThumbnailTabPage.ShowThumbnailFramesCheckBox");

			// Behavior & layout
			RegisterPreviews("HideActiveClientThumbnail", "ck#2", d.HideActiveClientThumbnail, c => c.HideActiveClientThumbnail, (c, v) => c.HideActiveClientThumbnail = (bool)v, "a49c5ff62d", searchWords: "ProfileGeneralTabPage.HideActiveClientThumbnailCheckBox");
			RegisterPreviews("LockThumbnailLocation", "ck#6", d.LockThumbnailLocation, c => c.LockThumbnailLocation, (c, v) => c.LockThumbnailLocation = (bool)v, "e52bf111cc", searchWords: "ProfileGeneralTabPage.LockThumbnailLocationCheckbox");
			RegisterPreviews("ThumbnailSnapToGrid", "ck#8", d.ThumbnailSnapToGrid, c => c.ThumbnailSnapToGrid, (c, v) => c.ThumbnailSnapToGrid = (bool)v, "62dc9061b7", searchWords: "ThumbnailTabPage.ThumbnailSnapToGridCheckBox");
			RegisterPreviews("EnableThumbnailZoom", "ck#9", d.ThumbnailZoomEnabled, c => c.ThumbnailZoomEnabled, (c, v) => c.ThumbnailZoomEnabled = (bool)v, "effe21c14f", searchWords: "ThumbnailTabPage.EnableThumbnailZoomCheckBox");
			RegisterPreviews("ThumbnailZoomFactor", "cmb#0", d.ThumbnailZoomFactor, c => c.ThumbnailZoomFactor, (c, v) => c.ThumbnailZoomFactor = (int)v, "9b3cbed5c4", searchWords: "ThumbnailTabPage.ThumbnailZoomFactorNumericEdit");
			RegisterPreviews("ShowThumbnailsAlwaysOnTop", "ck#1", d.ShowThumbnailsAlwaysOnTop, c => c.ShowThumbnailsAlwaysOnTop, (c, v) => c.ShowThumbnailsAlwaysOnTop = (bool)v, "5042e2f4c5", searchWords: "ThumbnailTabPage.ShowThumbnailsAlwaysOnTopCheckBox");
			RegisterPreviews("HideThumbnailsOnLostFocus", "ck#3", d.HideThumbnailsOnLostFocus, c => c.HideThumbnailsOnLostFocus, (c, v) => c.HideThumbnailsOnLostFocus = (bool)v, "a927185b8f", searchWords: "ThumbnailTabPage.HideThumbnailsOnLostFocusCheckBox");
			RegisterPreviews("EnableClientLayoutTracking", "ck#5", d.EnableClientLayoutTracking, c => c.EnableClientLayoutTracking, (c, v) => c.EnableClientLayoutTracking = (bool)v, "545bb6232a", searchWords: "ThumbnailTabPage.EnableClientLayoutTrackingCheckBox");
			RegisterPreviews("EnablePerClientThumbnailLayouts", "ck#4", d.EnablePerClientThumbnailLayouts, c => c.EnablePerClientThumbnailLayouts, (c, v) => c.EnablePerClientThumbnailLayouts = (bool)v, "f53c6cd26e", searchWords: "ThumbnailTabPage.EnablePerClientThumbnailsLayoutsCheckBox");
			RegisterPreviews("EnableThumbnailSnap", "ck#7", d.EnableThumbnailSnap, c => c.EnableThumbnailSnap, (c, v) => c.EnableThumbnailSnap = (bool)v, "51da058834", searchWords: "ThumbnailTabPage.EnableThumbnailSnapCheckBox");
			RegisterPreviews("PreventPreviewImage", "btn.sm:c3b69e661e", null, c => c.PreventPreviewImage, null, "2c3cafa4db", "f2d02acad6");
			RegisterPreviews("ThumbnailZoomAnchor", "cmb#1", d.ThumbnailZoomAnchor, c => c.ThumbnailZoomAnchor, (c, v) => c.ThumbnailZoomAnchor = (ZoomAnchor)v, "fd8e45bac7", searchWords: "ThumbnailTabPage.ZoomAnchorPicker");

			// The Other settings dialog's three, found at the button that opens it
			RegisterPreviews("ThumbnailRefreshPeriod", "btn.sm:2196381f16", d.ThumbnailRefreshPeriod, c => c.ThumbnailRefreshPeriod, (c, v) => c.ThumbnailRefreshPeriod = (int)v, "2196381f16");
			RegisterPreviews("ThumbnailResizeTimeoutPeriod", "btn.sm:2196381f16", d.ThumbnailResizeTimeoutPeriod, c => c.ThumbnailResizeTimeoutPeriod, (c, v) => c.ThumbnailResizeTimeoutPeriod = (int)v, "2196381f16", searchable: false);
			RegisterPreviews("EnableWineCompatibilityMode", "btn.sm:2196381f16", d.EnableWineCompatibilityMode, c => c.EnableWineCompatibilityMode, (c, v) => c.EnableWineCompatibilityMode = (bool)v, "2196381f16", searchable: false);

			// Overlay components: each row's box, then its columns' settings under the row's name
			RegisterPreviews("ShowThumbnailOverlays", "ck#10", d.ShowThumbnailOverlays, c => c.ShowThumbnailOverlays, (c, v) => c.ShowThumbnailOverlays = (bool)v, "c0a090d1b6", searchWords: "OverlayTabPage.ShowThumbnailOverlaysCheckBox");
			RegisterPreviews("OverlayLabelColor", "sw@c0a090d1b6#0", d.OverlayLabelColor, c => c.OverlayLabelColor, (c, v) => c.OverlayLabelColor = (Color)v, "1d269b4a87", "c0a090d1b6", searchWords: "OverlayTabPage.OverlayLabelColorButton");
			RegisterPreviews("OverlayLabelOutlineColor", "sw@c0a090d1b6#1", d.OverlayLabelOutlineColor, c => c.OverlayLabelOutlineColor, (c, v) => c.OverlayLabelOutlineColor = (Color)v, "ce2e6ecdb4", "c0a090d1b6", searchWords: "OverlayTabPage.OverlayLabelOutlineColorButton");
			RegisterPreviews("OverlayLabelOutlineSize", "num@c0a090d1b6", d.OverlayLabelOutlineSize, c => c.OverlayLabelOutlineSize, (c, v) => c.OverlayLabelOutlineSize = (int)v, "ca1ce5aebd", "c0a090d1b6", searchWords: "OverlayTabPage.OverlayLabelOutlineSizeNumericEdit");
			RegisterPreviews("OverlayLabelFont", "btn@c0a090d1b6", d.OverlayLabelFont, c => c.OverlayLabelFont, (c, v) => c.OverlayLabelFont = (Font)v, "b97c4d4cdd", "c0a090d1b6", searchWords: "OverlayTabPage.btnLabelFont");
			RegisterPreviews("OverlayLabelAnchor", "cmb@c0a090d1b6", d.OverlayLabelAnchor, c => c.OverlayLabelAnchor, (c, v) => c.OverlayLabelAnchor = (ZoomAnchor)v, "cf1c85adba", "c0a090d1b6", searchWords: "OverlayTabPage.OverlayLabelAnchorPicker");
			RegisterPreviews("EnableActiveClientHighlight", "ck@1d0c8304ba", d.EnableActiveClientHighlight, c => c.EnableActiveClientHighlight, (c, v) => c.EnableActiveClientHighlight = (bool)v, "ee67391c09", searchWords: "OverlayTabPage.EnableActiveClientHighlightCheckBox");
			RegisterPreviews("ActiveClientHighlightColor", "sw@1d0c8304ba", d.ActiveClientHighlightColor, c => c.ActiveClientHighlightColor, (c, v) => c.ActiveClientHighlightColor = (Color)v, "1d0c8304ba", "ee67391c09", searchWords: "OverlayTabPage.ActiveClientHighlightColorButton");
			RegisterPreviews("ActiveClientHighlightDashStyle", "cmb@b7152342a2", d.ActiveClientHighlightDashStyle, c => c.ActiveClientHighlightDashStyle, (c, v) => c.ActiveClientHighlightDashStyle = (OutlineStyle)v, "d00635865c", "ee67391c09", searchable: false);
			RegisterPreviews("ActiveClientHighlightThickness", "sl@b7152342a2#1", d.ActiveClientHighlightThickness, c => c.ActiveClientHighlightThickness, (c, v) => c.ActiveClientHighlightThickness = (int)v, "b7152342a2", "ee67391c09", searchWords: "OverlayTabPage.ActiveClientHighlightThicknessNumericEdit");
			RegisterPreviews("SystemNameLabelColor", "sw@cc5da38f01#0", d.SystemNameLabelColor, c => c.SystemNameLabelColor, (c, v) => c.SystemNameLabelColor = (Color)v, "1d269b4a87", "cc5da38f01", searchWords: "OverlayTabPage.SystemNameLabelColorButton");
			RegisterPreviews("SystemNameLabelOutlineColor", "sw@cc5da38f01#1", d.SystemNameLabelOutlineColor, c => c.SystemNameLabelOutlineColor, (c, v) => c.SystemNameLabelOutlineColor = (Color)v, "ce2e6ecdb4", "cc5da38f01", searchWords: "OverlayTabPage.SystemNameLabelOutlineColorButton");
			RegisterPreviews("SystemNameLabelOutlineSize", "num@cc5da38f01", d.SystemNameLabelOutlineSize, c => c.SystemNameLabelOutlineSize, (c, v) => c.SystemNameLabelOutlineSize = (int)v, "ca1ce5aebd", "cc5da38f01", searchWords: "OverlayTabPage.SystemNameLabelOutlineSizeNumericEdit");
			RegisterPreviews("SystemNameLabelFont", "btn@cc5da38f01", d.SystemNameLabelFont, c => c.SystemNameLabelFont, (c, v) => c.SystemNameLabelFont = (Font)v, "b97c4d4cdd", "cc5da38f01", searchWords: "OverlayTabPage.SystemNameLabelFontButton");
			RegisterPreviews("SystemNameLabelAnchor", "cmb@cc5da38f01", d.SystemNameLabelAnchor, c => c.SystemNameLabelAnchor, (c, v) => c.SystemNameLabelAnchor = (ZoomAnchor)v, "cf1c85adba", "cc5da38f01", searchWords: "OverlayTabPage.SystemNameLabelAnchorPicker");
			RegisterPreviews("ClientLabelEnabled", "ck#12", d.ClientLabelEnabled, c => c.ClientLabelEnabled, (c, v) => c.ClientLabelEnabled = (bool)v, "74341e3c27");
			RegisterPreviews("ClientLabelColor", "sw@74341e3c27#0", d.ClientLabelColor, c => c.ClientLabelColor, (c, v) => c.ClientLabelColor = (Color)v, "1d269b4a87", "74341e3c27");
			RegisterPreviews("ClientLabelOutlineColor", "sw@74341e3c27#1", d.ClientLabelOutlineColor, c => c.ClientLabelOutlineColor, (c, v) => c.ClientLabelOutlineColor = (Color)v, "ce2e6ecdb4", "74341e3c27");
			RegisterPreviews("ClientLabelOutlineSize", "num@74341e3c27", d.ClientLabelOutlineSize, c => c.ClientLabelOutlineSize, (c, v) => c.ClientLabelOutlineSize = (int)v, "ca1ce5aebd", "74341e3c27");
			RegisterPreviews("ClientLabelFont", "btn@74341e3c27", d.ClientLabelFont, c => c.ClientLabelFont, (c, v) => c.ClientLabelFont = (Font)v, "b97c4d4cdd", "74341e3c27");
			RegisterPreviews("ClientLabelAnchor", "cmb@74341e3c27", d.ClientLabelAnchor, c => c.ClientLabelAnchor, (c, v) => c.ClientLabelAnchor = (ZoomAnchor)v, "cf1c85adba", "74341e3c27", searchWords: "OverlayTabPage.ClientLabelAnchorPicker");
			// The game log's two doors (Status markers, System name) and the Status markers row's size, place and log folder
			RegisterPreviews("GameLogEnabled", "ck@6463020d7a",d.GameLogEnabled, c => c.GameLogEnabled, (c, v) => c.GameLogEnabled = (bool)v, "f1dc927c9e");
			RegisterPreviews("GameLogSystemName", "ck#11", d.GameLogSystemName, c => c.GameLogSystemName, (c, v) => c.GameLogSystemName = (bool)v, "cc5da38f01");
			RegisterPreviews("GameLogIconAnchor", "cmb@f1dc927c9e", d.GameLogIconAnchor, c => c.GameLogIconAnchor, (c, v) => c.GameLogIconAnchor = (ZoomAnchor)v, "cf1c85adba", "f1dc927c9e");
			RegisterPreviews("GameLogIconSizePercent", "sl@f1dc927c9e", d.GameLogIconSizePercent, c => c.GameLogIconSizePercent, (c, v) => c.GameLogIconSizePercent = (int)v, "b7152342a2", "f1dc927c9e");
			RegisterPreviews("GameLogFolder", "btn:c3c9225b03", d.GameLogFolder, c => c.GameLogFolder, (c, v) => c.GameLogFolder = (string)v, "c3c9225b03");
			RegisterPreviews("CycleGroupIndicatorAnchor", "cmb@6463020d7a", d.CycleGroupIndicatorAnchor, c => c.CycleGroupIndicatorAnchor, (c, v) => c.CycleGroupIndicatorAnchor = (ZoomAnchor)v, "cf1c85adba", "6463020d7a", searchWords: "OverlayTabPage.CycleGroupIndicatorAnchorPicker");

			RegisterStatusMarkers(d);
			RegisterIntelPageControls(d);
		}

		// The Status markers tab: each status's Symbol and Bleed boxes, its symbol colour and bleed colour (under its name), the order of
		// the 14, the two Strength sliders and the two pulses
		private static void RegisterStatusMarkers(ThumbnailConfiguration d)
		{
			string list = SettingControls.MarkersTabPrefix + "st-rows";
			for (int i = 0; i < StatusMarkerRows.All.Count; i++)
			{
				StatusMarkerRow r = StatusMarkerRows.All[i];
				string name = View.Windowless.Pages.PreviewsMarkersPage.StatusRows[i];
				if (r.HasSymbol)
				{
					// the neutralizer's one Symbol box sets the neutralizer's and the nosferatu's keys; the second is listed, not searched
					string symbolKey = SettingControls.StatusSymbolKey(r.Name);
					RegisterPreviews(symbolKey, list, r.SymbolOf(d), c => r.SymbolOf(c), (c, v) => r.SetSymbol(c, (bool)v), "3f84ef531f", name);
					if (r.Name == "Neutralizer")
					{
						RegisterPreviews("GameLogNosferatuOnYou", list, d.GameLogNosferatuOnYou, c => c.GameLogNosferatuOnYou, (c, v) => c.GameLogNosferatuOnYou = (bool)v, "3f84ef531f", name, searchable: false);
					}

					RegisterPreviews($"GameLog{r.Name}SymbolColor", list, r.SymbolColorOf(d), c => r.SymbolColorOf(c), (c, v) => r.SetSymbolColor(c, (Color)v), "6236cae17e", name);
				}

				RegisterPreviews(SettingControls.StatusBleedKey(r.Name), list, r.BleedOf(d), c => r.BleedOf(c), (c, v) => r.SetBleed(c, (bool)v), "311524bb82", name);
				RegisterPreviews($"GameLog{r.Name}BleedColorChoice", list, r.BleedColorShown(d), c => r.BleedColorShown(c), (c, v) => r.SetBleedColor(c, (Color)v), "02b4a1a16e", name,
					searchWords: SettingControls.OldBleedRows(SettingControls.OldBleedEffects.Where(e => e.Status == r.Name), "ColorPicker"));
			}

			RegisterPreviews("GameLogStatusOrder", list, null, c => c.GameLogStatusOrder, (c, v) => c.GameLogStatusOrder = (System.Collections.Generic.List<string>)v, "886cbff9d9", searchable: false);
			RegisterPreviews("GameLogBleedReach", SettingControls.MarkersTabPrefix + "sl@c032adc1ff", d.GameLogBleedReach, c => c.GameLogBleedReach, (c, v) => c.GameLogBleedReach = (double)v, "c032adc1ff", "724bcbdae1",
				searchWords: SettingControls.OldBleedRows(SettingControls.OldBleedEffects, "ReachSlider"));
			RegisterPreviews("GameLogBleedStrength", SettingControls.MarkersTabPrefix + "sl@23eb4d3f41", d.GameLogBleedStrength, c => c.GameLogBleedStrength, (c, v) => c.GameLogBleedStrength = (double)v, "23eb4d3f41", "724bcbdae1",
				searchWords: SettingControls.OldBleedRows(SettingControls.OldBleedEffects, "StrengthSlider"));
			RegisterPreviews("GameLogStatusSymbolPulse", SettingControls.MarkersTabPrefix + "tgl-wrap@93799e1dee", d.GameLogStatusSymbolPulse, c => c.GameLogStatusSymbolPulse, (c, v) => c.GameLogStatusSymbolPulse = (bool)v, "7a42eb1795", "b3cc660b91");
			RegisterPreviews("GameLogStatusBleedPulse", SettingControls.MarkersTabPrefix + "tgl-wrap@7a42eb1795", d.GameLogStatusBleedPulse, c => c.GameLogStatusBleedPulse, (c, v) => c.GameLogStatusBleedPulse = (bool)v, "93799e1dee", "b3cc660b91", searchWords: "OverlayTabPage.GameLogStatusBleedPulseCheckBox");
		}

		// The old Overlay page's bleed effects, by the names their controls' search rows keep, and the status each now is on Tab 2: the
		// neutralizer's row stands for the old neutralizer and nosferatu effects both
		private static readonly (string Status, string Effect)[] OldBleedEffects =
		{
			("WarpScramble", "WarpScramble"), ("WarpDisruption", "WarpDisruption"), ("DidntWarp", "DidntWarp"), ("UnderFire", "UnderFire"),
			("Neutralizer", "NeutralizerOnYou"), ("Neutralizer", "NosferatuOnYou"), ("Decloak", "DecloakEffect"),
		};

		// The search rows of the effects' old bleed control of one kind (ColorPicker, ReachSlider, StrengthSlider), as one searchWords; null
		// when the effects had none (a status the old page had no bleed controls for)
		private static string OldBleedRows(System.Collections.Generic.IEnumerable<(string Status, string Effect)> effects, string control)
		{
			string rows = string.Join(SettingControlEntry.SearchWordsSeparator, effects.Select(e => $"OverlayTabPage.GameLog{e.Effect}Bleed{control}"));
			return (rows.Length == 0) ? null : rows;
		}

		// A status's Symbol box's profile key: the status's own name, Under fire's its Symbol key (its old key is its bleed), the
		// neutralizer's the neutralizer's
		private static string StatusSymbolKey(string status)
		{
			return (status == "UnderFire") ? "GameLogUnderFireSymbol" : (status == "Neutralizer") ? "GameLogEnergyOnYou" : "GameLog" + status;
		}

		// A status's Bleed box's profile key: Under fire's and the Decloaked status's are their older keys
		private static string StatusBleedKey(string status)
		{
			return (status == "UnderFire") ? "GameLogUnderFire" : (status == "Decloak") ? "GameLogDecloakEffect" : "GameLog" + status + "Bleed";
		}

		private static void RegisterPreviews(string propertyName, string element, object defaultValue, System.Func<IThumbnailConfiguration, object> getter,
			System.Action<IThumbnailConfiguration, object> setter, string labelRow, string contextRow = null, bool searchable = true, string searchWords = null)
		{
			Register(new SettingControlEntry(propertyName, element, SettingControls.PreviewsPageName, SettingLevel.Normal, defaultValue, getter, setter,
				labelLocaleKey: "Windowless.t." + labelRow, contextLabelLocaleKey: (contextRow == null) ? null : "Windowless.t." + contextRow, searchable: searchable,
				searchWordsKey: searchWords));
		}
	}
}
