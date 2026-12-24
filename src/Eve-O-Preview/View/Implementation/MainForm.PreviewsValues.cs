using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Previews page's values as the window keeps them: the presenter pushes them at every load (PushPreviewsToView, PushOverlayToView,
	// MainFormPresenter.Settings) and reads them at every save, whether or not the page was ever shown. Tab 1 shows them while it is built
	// (ShowPreviewsValues) and its edits set them and report them as the old pages' controls did: a box or a choice saves at once
	// (ApplicationSettingsChanged), a slider or a number saves when it rests (ApplicationSettingsCoalescedChanged), and the settings with an
	// edit path of their own (the labels, the highlight's thickness, the snap) report through their Actions
	public partial class MainForm
	{
		private double _thumbnailOpacity = 1.0;
		private bool _showThumbnailOverlays = true;
		private bool _showThumbnailFrames;
		private bool _lockThumbnailLocation;
		private bool _thumbnailSnapToGrid;
		private bool _enableThumbnailSnap = true;
		private bool _enableThumbnailZoom;
		private int _thumbnailZoomFactor = ThumbnailLimits.ZoomFactorDefault;
		private ViewZoomAnchor _thumbnailZoomAnchor = ViewZoomAnchor.NW;
		// Where the character name stands on a preview (PartPlace: anywhere, the nine anchors among the places)
		private PartPlace _overlayLabelPlace = PartPlace.FromAnchor(ZoomAnchor.NW);
		private bool _enableClientLayoutTracking;
		private bool _hideActiveClientThumbnail;
		private bool _showThumbnailsAlwaysOnTop = true;
		private bool _preventPreviews;
		private bool _hideThumbnailsOnLostFocus;
		private bool _enablePerClientThumbnailLayouts;
		private bool _enableActiveClientHighlight;
		private Color _activeClientHighlightColor;
		private Color _preventPreviewColor;
		private string _preventPreviewImage = string.Empty;
		private ViewOutlineStyle _activeClientOutlineStyle = ViewOutlineStyle.Solid;
		private int _activeClientHighlightThickness = ThumbnailLimits.ActiveClientHighlightThicknessMin;
		private int _thumbnailRefreshPeriod = ThumbnailLimits.RefreshPeriodDefault;
		private int _thumbnailResizeTimeoutPeriod = ThumbnailLimits.ResizeTimeoutPeriodDefault;
		private bool _enableWineCompatibilityMode;
		private (Color Fore, Color Outline, int OutlineSize, Font Font) _overlayLabel = (Color.White, Color.Black, 1, ThumbnailLimits.CreateDefaultFont());
		private (Color Fore, Color Outline, int OutlineSize, Font Font, PartPlace Place) _systemNameLabel = (Color.White, Color.Black, 1, ThumbnailLimits.CreateDefaultFont(), PartPlace.FromAnchor(ZoomAnchor.SE));
		private (bool Enabled, Color Fore, Color Outline, int OutlineSize, Font Font, PartPlace Place) _clientLabel = (false, Color.White, Color.Black, 1, ThumbnailLimits.CreateDefaultFont(), PartPlace.FromAnchor(ZoomAnchor.E));

		/// <summary>Test seam: the file the Choose… dialog answers (null: cancelled), in place of Windows' file picker.</summary>
		internal Func<string, string> PreventPreviewImageDialogSeam { get; set; }

		public double ThumbnailOpacity { get => this._thumbnailOpacity; set { this._thumbnailOpacity = value; this.ShowPreviewsValues(); } }
		public bool ShowThumbnailOverlays { get => this._showThumbnailOverlays; set { this._showThumbnailOverlays = value; this.ShowPreviewsValues(); } }
		public bool ShowThumbnailFrames { get => this._showThumbnailFrames; set { this._showThumbnailFrames = value; this.ShowPreviewsValues(); } }
		public bool LockThumbnailLocation { get => this._lockThumbnailLocation; set { this._lockThumbnailLocation = value; this.ShowPreviewsValues(); } }
		public bool ThumbnailSnapToGrid { get => this._thumbnailSnapToGrid; set { this._thumbnailSnapToGrid = value; this.ShowPreviewsValues(); } }
		public bool EnableThumbnailSnap { get => this._enableThumbnailSnap; set { this._enableThumbnailSnap = value; this.ShowPreviewsValues(); } }
		public bool EnableThumbnailZoom { get => this._enableThumbnailZoom; set { this._enableThumbnailZoom = value; this.ShowPreviewsValues(); } }
		public int ThumbnailZoomFactor { get => this._thumbnailZoomFactor; set { this._thumbnailZoomFactor = value; this.ShowPreviewsValues(); } }
		public ViewZoomAnchor ThumbnailZoomAnchor { get => this._thumbnailZoomAnchor; set { this._thumbnailZoomAnchor = value; this.ShowPreviewsValues(); } }
		public PartPlace OverlayLabelPlace { get => this._overlayLabelPlace; set { this._overlayLabelPlace = value; this.ShowPreviewsValues(); } }
		public bool EnableClientLayoutTracking { get => this._enableClientLayoutTracking; set { this._enableClientLayoutTracking = value; this.ShowPreviewsValues(); } }
		public bool HideActiveClientThumbnail { get => this._hideActiveClientThumbnail; set { this._hideActiveClientThumbnail = value; this.ShowPreviewsValues(); } }
		public bool ShowThumbnailsAlwaysOnTop { get => this._showThumbnailsAlwaysOnTop; set { this._showThumbnailsAlwaysOnTop = value; this.ShowPreviewsValues(); } }
		public bool PreventPreviews { get => this._preventPreviews; set { this._preventPreviews = value; this.ShowPreviewsValues(); } }
		public bool HideThumbnailsOnLostFocus { get => this._hideThumbnailsOnLostFocus; set { this._hideThumbnailsOnLostFocus = value; this.ShowPreviewsValues(); } }
		public bool EnablePerClientThumbnailLayouts { get => this._enablePerClientThumbnailLayouts; set { this._enablePerClientThumbnailLayouts = value; this.ShowPreviewsValues(); } }
		public bool EnableActiveClientHighlight { get => this._enableActiveClientHighlight; set { this._enableActiveClientHighlight = value; this.ShowPreviewsValues(); } }
		public Color ActiveClientHighlightColor { get => this._activeClientHighlightColor; set { this._activeClientHighlightColor = value; this.ShowPreviewsValues(); } }
		public Color PreventPreviewColor { get => this._preventPreviewColor; set { this._preventPreviewColor = value; this.ShowPreviewsValues(); } }
		public string PreventPreviewImage { get => this._preventPreviewImage; set { this._preventPreviewImage = value ?? string.Empty; this.ShowPreviewsValues(); } }
		public ViewOutlineStyle ActiveClientOutlineStyle { get => this._activeClientOutlineStyle; set { this._activeClientOutlineStyle = value; this.ShowPreviewsValues(); } }
		public int ActiveClientHighlightThickness { get => this._activeClientHighlightThickness; set { this._activeClientHighlightThickness = value; this.ShowPreviewsValues(); } }
		public int ThumbnailRefreshPeriod { get => this._thumbnailRefreshPeriod; set => this._thumbnailRefreshPeriod = value; }
		public int ThumbnailResizeTimeoutPeriod { get => this._thumbnailResizeTimeoutPeriod; set => this._thumbnailResizeTimeoutPeriod = value; }
		public bool EnableWineCompatibilityMode { get => this._enableWineCompatibilityMode; set => this._enableWineCompatibilityMode = value; }

		public Color OverlayLabelColor { get => this._overlayLabel.Fore; set { this._overlayLabel.Fore = value; this.ShowPreviewsValues(); } }
		public Color OverlayLabelOutlineColor { get => this._overlayLabel.Outline; set { this._overlayLabel.Outline = value; this.ShowPreviewsValues(); } }
		public int OverlayLabelOutlineSize { get => this._overlayLabel.OutlineSize; set { this._overlayLabel.OutlineSize = value; this.ShowPreviewsValues(); } }
		public Font OverlayLabelFont { get => this._overlayLabel.Font; set { this._overlayLabel.Font = value; this.ShowPreviewsValues(); } }
		public PartPlace SystemNameLabelPlace { get => this._systemNameLabel.Place; set { this._systemNameLabel.Place = value; this.ShowPreviewsValues(); } }
		public Color SystemNameLabelColor { get => this._systemNameLabel.Fore; set { this._systemNameLabel.Fore = value; this.ShowPreviewsValues(); } }
		public Color SystemNameLabelOutlineColor { get => this._systemNameLabel.Outline; set { this._systemNameLabel.Outline = value; this.ShowPreviewsValues(); } }
		public int SystemNameLabelOutlineSize { get => this._systemNameLabel.OutlineSize; set { this._systemNameLabel.OutlineSize = value; this.ShowPreviewsValues(); } }
		public Font SystemNameLabelFont { get => this._systemNameLabel.Font; set { this._systemNameLabel.Font = value; this.ShowPreviewsValues(); } }
		public PartPlace ClientLabelPlace { get => this._clientLabel.Place; set { this._clientLabel.Place = value; this.ShowPreviewsValues(); } }
		public bool ClientLabelEnabled { get => this._clientLabel.Enabled; set { this._clientLabel.Enabled = value; this.ShowPreviewsValues(); } }
		public Color ClientLabelColor { get => this._clientLabel.Fore; set { this._clientLabel.Fore = value; this.ShowPreviewsValues(); } }
		public Color ClientLabelOutlineColor { get => this._clientLabel.Outline; set { this._clientLabel.Outline = value; this.ShowPreviewsValues(); } }
		public int ClientLabelOutlineSize { get => this._clientLabel.OutlineSize; set { this._clientLabel.OutlineSize = value; this.ShowPreviewsValues(); } }
		public Font ClientLabelFont { get => this._clientLabel.Font; set { this._clientLabel.Font = value; this.ShowPreviewsValues(); } }

		public Action<bool> EnableThumbnailSnapChanged { get; set; }
		public Action<int> ThumbnailRefreshPeriodChanged { get; set; }
		public Action<int> ThumbnailResizeTimeoutPeriodChanged { get; set; }
		public Action<bool> EnableWineCompatibilityModeChanged { get; set; }
		public Action<int> ActiveClientHighlightThicknessChanged { get; set; }
		public Action<PartPlace> SystemNameLabelPlaceChanged { get; set; }
		public Action<PartPlace> ClientLabelPlaceChanged { get; set; }
		public Action<Color> SystemNameLabelColorChanged { get; set; }
		public Action<Color> SystemNameLabelOutlineColorChanged { get; set; }
		public Action<int> SystemNameLabelOutlineSizeChanged { get; set; }
		public Action<Font> SystemNameLabelFontChanged { get; set; }
		public Action<bool> ClientLabelEnabledChanged { get; set; }
		public Action<Color> ClientLabelColorChanged { get; set; }
		public Action<Color> ClientLabelOutlineColorChanged { get; set; }
		public Action<int> ClientLabelOutlineSizeChanged { get; set; }
		public Action<Font> ClientLabelFontChanged { get; set; }

		// The previews take a new zoom factor or place at their next zoom: nothing on the page shows it apart from its own boxes
		public void RefreshZoomSettings()
		{
			this.ShowPreviewsValues();
		}

		// Tab 1 and the setup wizard's Step 5 while it shows: both show what the window keeps
		private IEnumerable<PreviewsPage> PreviewsSettingsPages => new[] { this._previewsTabs?.Settings, this._wizardPreviews }.Where(page => page != null);

		// Tab 1 shows the window's values, raising nothing (a refill), and the setup wizard's Step 5 while it shows
		private void ShowPreviewsValues()
		{
			if (this._showingPreviewsValues)
			{
				return;
			}

			this._showingPreviewsValues = true;
			try
			{
				foreach (PreviewsPage page in this.PreviewsSettingsPages.ToList())
				{
					this.ShowPreviewsValues(page);
				}

				this.ShowDummyParts();
			}
			finally
			{
				this._showingPreviewsValues = false;
			}
		}

		private void ShowPreviewsValues(PreviewsPage page)
		{
			this.ShowPreviewsSize(page);
			page.SetChecked("ck#0", this._preventPreviews);
			page.SetColor("sw", this._preventPreviewColor);
			page.SetPickedFile(this._preventPreviewImage);
			page.SetChecked("ck#1", this._showThumbnailFrames);
			page.SetChecked("ck#2", this._showThumbnailsAlwaysOnTop);
			page.SetChecked("ck#3", this._hideActiveClientThumbnail);
			page.SetChecked("ck#4", this._hideThumbnailsOnLostFocus);
			page.SetChecked("ck#5", this._enablePerClientThumbnailLayouts);
			page.SetChecked("ck#6", this._enableClientLayoutTracking);
			page.SetChecked("ck#7", this._lockThumbnailLocation);
			page.SetChecked("ck#8", this._enableThumbnailSnap);
			page.SetChecked("ck#9", this._thumbnailSnapToGrid);
			page.SetChecked("ck#10", this._enableThumbnailZoom);
			page.SetChoice("cmb#0", this._thumbnailZoomFactor - PreviewsPage.ZoomFirst);
			page.SetChoice("cmb#1", (int)this._thumbnailZoomAnchor);
			this.ShowLabelRow(page, "c0a090d1b6", "ck#11", this._showThumbnailOverlays, this._overlayLabel.Font, this._overlayLabel.Fore, this._overlayLabel.Outline, this._overlayLabel.OutlineSize);
			this.ShowLabelRow(page, "e7bb309bbf", "ck#12", this._clientLabel.Enabled, this._clientLabel.Font, this._clientLabel.Fore, this._clientLabel.Outline, this._clientLabel.OutlineSize);
			this.ShowLabelRow(page, "cc5da38f01", "ck#13", this._gameLogChoices.SystemName, this._systemNameLabel.Font, this._systemNameLabel.Fore, this._systemNameLabel.Outline, this._systemNameLabel.OutlineSize);
			this.ShowFontRow(page, PreviewsPage.WormholeClassRow, "wh-ck", this._gameLogChoices.WormholeClass, this._gameLogChoices.WormholeClassFont);
			page.SetChecked("ac-ck", this._enableActiveClientHighlight);
			page.SetSlider("ac-size", ThumbnailLimits.ActiveClientHighlightThicknessMin, ThumbnailLimits.ActiveClientHighlightThicknessMax, this._activeClientHighlightThickness);
			page.SetChoice("ac-style", (int)this._activeClientOutlineStyle);
			page.SetColor("ac-color", this._activeClientHighlightColor);
			page.SetChecked("ck#14", this._gameLogChoices.Enabled);
			page.SetSlider("sl@f1dc927c9e", ThumbnailLimits.GameLogIconSizePercentMin, ThumbnailLimits.GameLogIconSizePercentMax, this._gameLogChoices.IconSizePercent);
			page.SetChecked("dps-ck", this._gameLogChoices.DamageMeter);
			page.SetColor("dps-in-color", this._gameLogChoices.DamageIncomingColor);
			page.SetColor("dps-out-color", this._gameLogChoices.DamageOutgoingColor);
			this._previewsTabs?.Markers.SetMarkersOn(this._gameLogChoices.Enabled);
		}

		private bool _showingPreviewsValues;

		// An overlay row: its box, its Size slider (the font's point size), its font's name and its two colours and the edge (its place is the
		// Dummy preview's: the parts are dragged there)
		private void ShowLabelRow(PreviewsPage page, string row, string box, bool on, Font font, Color fore, Color outline, int outlineSize)
		{
			this.ShowFontRow(page, row, box, on, font);
			page.SetColor("sw@" + row + "#0", fore);
			page.SetColor("sw@" + row + "#1", outline);
			page.SetNumber("num@" + row, ThumbnailLimits.OverlayLabelOutlineSizeMin, ThumbnailLimits.OverlayLabelOutlineSizeMax, outlineSize);
		}

		// The part every overlay row has, and all of the Wormhole class row's: its box, its Size slider and its font's name
		private void ShowFontRow(PreviewsPage page, string row, string box, bool on, Font font)
		{
			page.SetChecked(box, on);
			page.SetSlider("sl@" + row, MainForm.LabelSizeMin, MainForm.LabelSizeMax, (int)Math.Round(Math.Max(MainForm.LabelSizeMin, Math.Min(MainForm.LabelSizeMax, font?.SizeInPoints ?? ThumbnailLimits.DefaultFontSize))));
			page.SetFontName("btn@" + row, font?.Name ?? string.Empty);
		}

		// The label rows' Size slider: the font's point size, as the old pages' size boxes held it
		private const int LabelSizeMin = 6;
		private const int LabelSizeMax = 36;

		// Tab 1's edits as the window's own
		private void BindPreviewsSettings(PreviewsPage page)
		{
			page.OverwritePreviewsChanged = value => this.PreviewsEdited(() => this._preventPreviews = value);
			page.OverwriteColorClicked = () => this.RunAfterClick(() => this.PickColor(this._preventPreviewColor, color => this.PreviewsEdited(() => this._preventPreviewColor = color)));
			page.ChooseFileClicked = () => this.RunAfterClick(this.ChoosePreventPreviewImage);
			page.ClearFileClicked = () => this.PreviewsEdited(() =>
			{
				this._preventPreviewImage = string.Empty;
				this.ShowPreviewsValues();
			});
			page.ShowFramesChanged = value => this.PreviewsEdited(() => this._showThumbnailFrames = value);
			page.AlwaysOnTopChanged = value => this.PreviewsEdited(() => this._showThumbnailsAlwaysOnTop = value);
			page.HideActiveChanged = value => this.PreviewsEdited(() => this._hideActiveClientThumbnail = value);
			page.HideInactiveChanged = value => this.PreviewsEdited(() => this._hideThumbnailsOnLostFocus = value);
			page.UniqueLayoutChanged = value => this.PreviewsEdited(() => this._enablePerClientThumbnailLayouts = value);
			page.TrackLocationsChanged = value => this.PreviewsEdited(() => this._enableClientLayoutTracking = value);
			page.LockPositionsChanged = value => this.PreviewsEdited(() => this._lockThumbnailLocation = value);
			page.SnapToPreviewsChanged = value =>
			{
				this._enableThumbnailSnap = value;
				this.EnableThumbnailSnapChanged?.Invoke(value);
			};
			page.SnapToGridChanged = value => this.PreviewsEdited(() => this._thumbnailSnapToGrid = value);
			page.ZoomEnabledChanged = value => this.PreviewsEdited(() => this._enableThumbnailZoom = value);
			page.ZoomFactorChanged = index => this.PreviewsEdited(() => this._thumbnailZoomFactor = index + PreviewsPage.ZoomFirst);
			page.ZoomDirectionChanged = index => this.PreviewsEdited(() => this._thumbnailZoomAnchor = (ViewZoomAnchor)index);

			page.CharacterNameChanged = value => this.PreviewsEdited(() => this._showThumbnailOverlays = value);
			page.NameSizeChanged = size => this.PreviewsEdited(() => this._overlayLabel.Font = MainForm.Resized(this._overlayLabel.Font, size), true);
			page.NameFontClicked = () => this.RunAfterClick(() => this.PickFont(this._overlayLabel.Font, "c0a090d1b6", font => this.PreviewsEdited(() => this._overlayLabel.Font = font)));
			page.NameFontColorClicked = () => this.RunAfterClick(() => this.PickColor(this._overlayLabel.Fore, color => this.PreviewsEdited(() => this._overlayLabel.Fore = color)));
			page.NameEdgeColorClicked = () => this.RunAfterClick(() => this.PickColor(this._overlayLabel.Outline, color => this.PreviewsEdited(() => this._overlayLabel.Outline = color)));
			page.NameEdgeChanged = edge => this.PreviewsEdited(() => this._overlayLabel.OutlineSize = (int)edge, true);

			page.SystemNameChanged = value => this.GameLogChoicesEdited(choices => choices.SystemName = value);
			page.SystemSizeChanged = size => this.LabelEdited(ref this._systemNameLabel.Font, MainForm.Resized(this._systemNameLabel.Font, size), this.SystemNameLabelFontChanged);
			page.SystemFontClicked = () => this.RunAfterClick(() => this.PickFont(this._systemNameLabel.Font, "cc5da38f01", font => this.LabelEdited(ref this._systemNameLabel.Font, font, this.SystemNameLabelFontChanged)));
			page.SystemFontColorClicked = () => this.RunAfterClick(() => this.PickColor(this._systemNameLabel.Fore, color => this.LabelEdited(ref this._systemNameLabel.Fore, color, this.SystemNameLabelColorChanged)));
			page.SystemEdgeColorClicked = () => this.RunAfterClick(() => this.PickColor(this._systemNameLabel.Outline, color => this.LabelEdited(ref this._systemNameLabel.Outline, color, this.SystemNameLabelOutlineColorChanged)));
			page.SystemEdgeChanged = edge => this.LabelEdited(ref this._systemNameLabel.OutlineSize, (int)edge, this.SystemNameLabelOutlineSizeChanged);

			// The Wormhole class row under it: its switch, and its font as the other rows' (the size on its slider)
			page.WormholeClassChanged = value => this.GameLogChoicesEdited(choices => choices.WormholeClass = value);
			page.WormholeSizeChanged = size => this.WormholeFontEdited(MainForm.Resized(this._gameLogChoices.WormholeClassFont, size));
			page.WormholeFontClicked = () => this.RunAfterClick(() => this.PickFont(this._gameLogChoices.WormholeClassFont, PreviewsPage.WormholeClassRow, this.WormholeFontEdited));

			page.LabelChanged = value => this.LabelEdited(ref this._clientLabel.Enabled, value, this.ClientLabelEnabledChanged);
			page.LabelSizeChanged = size => this.LabelEdited(ref this._clientLabel.Font, MainForm.Resized(this._clientLabel.Font, size), this.ClientLabelFontChanged);
			page.LabelFontClicked = () => this.RunAfterClick(() => this.PickFont(this._clientLabel.Font, "e7bb309bbf", font => this.LabelEdited(ref this._clientLabel.Font, font, this.ClientLabelFontChanged)));
			page.LabelFontColorClicked = () => this.RunAfterClick(() => this.PickColor(this._clientLabel.Fore, color => this.LabelEdited(ref this._clientLabel.Fore, color, this.ClientLabelColorChanged)));
			page.LabelEdgeColorClicked = () => this.RunAfterClick(() => this.PickColor(this._clientLabel.Outline, color => this.LabelEdited(ref this._clientLabel.Outline, color, this.ClientLabelOutlineColorChanged)));
			page.LabelEdgeChanged = edge => this.LabelEdited(ref this._clientLabel.OutlineSize, (int)edge, this.ClientLabelOutlineSizeChanged);

			page.ActiveClientChanged = value => this.PreviewsEdited(() => this._enableActiveClientHighlight = value);
			page.ActiveSizeChanged = size => this.LabelEdited(ref this._activeClientHighlightThickness, size, this.ActiveClientHighlightThicknessChanged);
			page.ActiveStyleChanged = index => this.PreviewsEdited(() => this._activeClientOutlineStyle = (ViewOutlineStyle)index);
			page.ActiveColorClicked = () => this.RunAfterClick(() => this.PickColor(this._activeClientHighlightColor, color => this.PreviewsEdited(() => this._activeClientHighlightColor = color)));

			page.StatusMarkersChanged = value => this.GameLogChoicesEdited(choices => choices.Enabled = value);
			page.MarkersSizeChanged = size => this.GameLogChoicesEdited(choices => choices.IconSizePercent = size);
			// The DPS meter's row under Status markers: its switch and its In and Out colours, each picked in the drawn Select colour window
			page.DamageMeterChanged = value => this.GameLogChoicesEdited(choices => choices.DamageMeter = value);
			page.DamageInColorClicked = () => this.RunAfterClick(() => this.PickColor(this._gameLogChoices.DamageIncomingColor, color => this.GameLogChoicesEdited(choices => choices.DamageIncomingColor = color)));
			page.DamageOutColorClicked = () => this.RunAfterClick(() => this.PickColor(this._gameLogChoices.DamageOutgoingColor, color => this.GameLogChoicesEdited(choices => choices.DamageOutgoingColor = color)));
			this.BindPreviewsSize(page);
		}

		// An edit the presenter reads with the page's other values (its save of the application's settings); a slider or a number saves
		// when it rests. The open Dummy shows the parts whose components are ticked now
		private void PreviewsEdited(Action change, bool resting = false)
		{
			change();
			this.ShowDummyParts();
			if (resting)
			{
				this.ApplicationSettingsCoalescedChanged?.Invoke();
			}
			else
			{
				this.ApplicationSettingsChanged?.Invoke();
			}
		}

		// An edit with its own path to the presenter (the labels' settings, the highlight's thickness): the value and its Action. The page
		// shows it at once (a picked colour on its tile, a picked font's name on its button and its size on the Size slider), as the edits
		// the presenter pushes back show (RefreshZoomSettings); the open Dummy shows the Label while its box is ticked (ShowDummyParts)
		private void LabelEdited<T>(ref T field, T value, Action<T> changed)
		{
			field = value;
			this.ShowPreviewsValues();
			changed?.Invoke(value);
		}

		// The wormhole class's font, picked or resized
		private void WormholeFontEdited(Font font) => this.GameLogChoicesEdited(choices => choices.WormholeClassFont = font);

		// A font at another point size, its family and style kept
		private static Font Resized(Font font, int size)
		{
			Font from = font ?? ThumbnailLimits.CreateDefaultFont();
			return new Font(from.FontFamily, size, from.Style, GraphicsUnit.Point);
		}

		// The drawn Select colour window (the shared pickers' drawing) over the window, on a colour: OK hands the new colour on
		private void PickColor(Color current, Action<Color> chosen)
		{
			string language = this._previewsSettingsCanvas.Language;
			ColorPickerTexts texts = new ColorPickerTexts
			{
				Title = ProfilesPage.Row("7c94dc13b3", language),
				Hex = ProfilesPage.Row("2eb18b6c52", language),
				Red = ProfilesPage.Row("06576556d1", language),
				Green = ProfilesPage.Row("a36a6718f5", language),
				Blue = ProfilesPage.Row("ae4f281df5", language),
				Ok = ProfilesPage.Row("9ce3bd4224", language),
				Cancel = ProfilesPage.Row("77dfd2135f", language),
			};
			using (DialogWindow dialog = ColorPicker.BuildColorPicker(current, texts, out ColorPickerBody body))
			{
				dialog.DialogCanvas.Language = language;
				if (this.ShowPreviewsPicker(dialog) == System.Windows.Forms.DialogResult.OK)
				{
					chosen(body.Colour);
				}
			}
		}

		// The drawn Overlay font window over the window, on a font: OK hands the new font on. While it is open each pick shows on its row
		// (row: the overlay row's key), the font's name on the row's font button and its size on the row's Size slider, through the window's
		// ValueChanged (its Revert on any answer but OK raises it with the old font); nothing is saved before OK. The window's handler is
		// taken off when it closes, and the rows show the kept values again unless OK hands a new font on
		private void PickFont(Font current, string row, Action<Font> chosen)
		{
			string language = this._previewsSettingsCanvas.Language;
			FontPickerTexts texts = new FontPickerTexts
			{
				Title = ProfilesPage.Row("716ef9b403", language),
				Font = ProfilesPage.Row("b97c4d4cdd", language),
				Style = ProfilesPage.Row("99a0efc6cf", language),
				Size = ProfilesPage.Row("cb98783ec3", language),
				Styles = new[] { ProfilesPage.Row("8d4e4ef3ea", language), ProfilesPage.Row("19e07430ee", language), ProfilesPage.Row("1616e2e540", language), ProfilesPage.Row("97706b2eb3", language) },
				Reset = ProfilesPage.Row("39c90eb758", language),
				Ok = ProfilesPage.Row("9ce3bd4224", language),
				Cancel = ProfilesPage.Row("77dfd2135f", language),
			};
			Font from = current ?? ThumbnailLimits.CreateDefaultFont();
			using Font fallback = ThumbnailLimits.CreateDefaultFont();
			string[] families = Array.ConvertAll(FontFamily.Families, family => family.Name);
			int[] sizes = { 6, 7, 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36 };
			using (DialogWindow dialog = FontPicker.BuildFontPicker(families, sizes, (from.Name, from.Style, (int)Math.Round(from.SizeInPoints)),
				(fallback.Name, fallback.Style, (int)Math.Round(fallback.SizeInPoints)), texts, out FontPickerBody body))
			{
				dialog.DialogCanvas.Language = language;
				FontPickerBody picker = body;
				EventHandler showPick = (sender, e) => this.ShowFontPick(row, picker.Chosen);
				picker.ValueChanged += showPick;
				bool ok;
				try
				{
					ok = this.ShowPreviewsPicker(dialog) == System.Windows.Forms.DialogResult.OK;
				}
				finally
				{
					picker.ValueChanged -= showPick;
				}

				if (ok)
				{
					(string family, FontStyle style, int size) = picker.Chosen;
					using FontFamily picked = new FontFamily(family);
					chosen(new Font(family, size, MainForm.StyleOf(picked.IsStyleAvailable, style), GraphicsUnit.Point));
				}
				else
				{
					this.ShowPreviewsValues();
				}
			}
		}

		// The style where the family has a face for its bold and italic, else the first face it has: new Font throws for a face it lacks
		// (an italic-only family has no bold)
		internal static FontStyle StyleOf(Func<FontStyle, bool> has, FontStyle style)
		{
			const FontStyle FaceBits = FontStyle.Bold | FontStyle.Italic;
			if (has(style & FaceBits))
			{
				return style;
			}

			foreach (FontStyle face in new[] { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic, FaceBits })
			{
				if (has(face))
				{
					return face | (style & ~FaceBits);
				}
			}

			return style;
		}

		// A font picked in the open Overlay font window, shown on its overlay row (Tab 1 and the wizard's Step 5) and raising nothing: its name
		// on the row's font button, its size on the row's Size slider
		private void ShowFontPick(string row, (string Family, FontStyle Style, int Size) pick)
		{
			foreach (PreviewsPage page in this.PreviewsSettingsPages.ToList())
			{
				page.SetFontName("btn@" + row, pick.Family);
				page.SetSlider("sl@" + row, MainForm.LabelSizeMin, MainForm.LabelSizeMax, Math.Max(MainForm.LabelSizeMin, Math.Min(MainForm.LabelSizeMax, pick.Size)));
			}
		}

		/// <summary>Test seam: answers a picker window of the page (the colour's or the font's) in place of showing it.</summary>
		internal Func<DialogWindow, System.Windows.Forms.DialogResult> PreviewsPickerSeam { get; set; }

		private System.Windows.Forms.DialogResult ShowPreviewsPicker(DialogWindow dialog)
		{
			if (this.PreviewsPickerSeam != null)
			{
				return this.PreviewsPickerSeam(dialog);
			}

			dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this);
			return dialog.Answer;
		}

		// Choose…: Windows' file picker (B18); a pick is the setting, saved with the page's other values
		private void ChoosePreventPreviewImage()
		{
			string picked = this.AskPreventPreviewImage(this.ModalWindowToOpenOver(null) ?? this, this._preventPreviewImage);
			if (picked != null && !string.Equals(picked, this._preventPreviewImage, StringComparison.Ordinal))
			{
				this.PreviewsEdited(() => this._preventPreviewImage = picked);
			}
		}

		// The file picker of an overwrite's image (the Previews page's, and the Characters page's for a character), starting at the file:
		// the file chosen, or null when the picker was cancelled or the file is on another host or a device (a load drops such a path,
		// and no preview opens it)
		internal string AskPreventPreviewImage(System.Windows.Forms.Control owner, string current)
		{
			string picked;
			if (this.PreventPreviewImageDialogSeam != null)
			{
				picked = this.PreventPreviewImageDialogSeam(current ?? string.Empty);
			}
			else
			{
				using (System.Windows.Forms.OpenFileDialog dialog = new System.Windows.Forms.OpenFileDialog())
				{
					dialog.Title = LocalizationExtensions.GetString($"{this.Name}.PreventPreviewImageDialog.Title", "Choose an image for the overwritten previews");
					dialog.Filter = LocalizationExtensions.GetString($"{this.Name}.PreventPreviewImageDialog.Filter",
						"Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.ico|All files (*.*)|*.*");
					dialog.CheckFileExists = true;
					if (!string.IsNullOrEmpty(current))
					{
						dialog.InitialDirectory = System.IO.Path.GetDirectoryName(current);
					}

					picked = (CommonDialogOfControl.Show(owner, dialog) == System.Windows.Forms.DialogResult.OK) ? dialog.FileName : null;
				}
			}

			return string.IsNullOrEmpty(picked) || Configuration.Implementation.ThumbnailConfiguration.IsNetworkImagePath(picked) ? null : picked;
		}

		public Action<string, string> CharacterPreventPreviewImageChanged { get; set; }
	}
}
