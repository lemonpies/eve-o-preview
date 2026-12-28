using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The Previews item shows the drawn page (02-previews.layout.json): its two tabs each on a canvas of its own (PreviewsTabs), each the
	// record's whole window with the shell round it, the tab strip showing one at a time. Tab 1 shows the window's values (MainForm.
	// PreviewsValues.cs, .PreviewsSize.cs), Tab 2 the game log's choices (MainForm.PreviewsMarkers.cs). Other settings…, Mouse actions on previews…
	// and Custom log folder… open their dialogs over the window with the values the window keeps; Open dummy preview opens the Dummy preview
	// beside it, its parts in the places the window keeps (the labels', the status markers' and the cycle group mark's: D9), and a part
	// dragged there moves the place on the page too. The Dummy closes when the window leaves the page, hides or closes
	public partial class MainForm
	{
		private Canvas _previewsSettingsCanvas;
		private Canvas _previewsMarkersCanvas;
		private PreviewsTabs _previewsTabs;
		private int _previewsTab;
		private GameLogReport _gameLogReport = GameLogReport.NotReading;

		// The Dummy canvas's labels by their keys: the character name, the label and the system name (the status markers and the cycle group
		// mark are known by their kind: the views name the markers block "dprev-syms" or, empty, "dprev-syms.empty")
		private const string DummyNamePart = "dprev-lbl:afe22d96f6";
		private const string DummyLabelPart = "dprev-lbl#0";
		private const string DummySystemPart = "dprev-lbl#1";
		// The DPS meter's two lines, one block
		private const string DummyDamagePart = "dprev-dps";
		// The wormhole class, drawn as the sample "C5"
		private const string DummyWormholePart = "dprev-wh";
		private const int DummyWormholeClass = 5;

		// The game log choices the looks of the Dummy's bleeds were last made from, and those looks (LiveStatusLooks)
		private (GameLogChoices From, StatusLooks Looks) _liveLooks;

		/// <summary>The Previews page's two tabs (test seam): built on the window's first show (M2), or here for a window never shown.</summary>
		internal PreviewsTabs PreviewsTabs
		{
			get
			{
				this.EnsureShell();
				return this._previewsTabs;
			}
		}

		// A number typed in a box of the page and not yet taken (the box takes it when it loses the focus) is taken before the window saves,
		// switches the profile, closes or is minimized, as the old page's number boxes were; the setup wizard's Step 5's with them
		private void CommitPreviewsNumbers()
		{
			foreach (Canvas canvas in new[] { this._previewsSettingsCanvas, this._previewsMarkersCanvas, this._wizard?.Canvas })
			{
				(canvas?.FocusedElement as NumberBoxElement)?.Commit();
			}
		}

		// The two canvases, made with the window (MainForm.WindowlessShell.cs)
		private void InitPreviewsCanvases()
		{
			this._previewsSettingsCanvas = this.NewWindowCanvas("PreviewsCanvas");
			this._previewsSettingsCanvas.Visible = false;
			this._previewsMarkersCanvas = this.NewWindowCanvas("PreviewsMarkersCanvas");
			this._previewsMarkersCanvas.Visible = false;
		}

		// The canvas of the tab shown (Tab 1 before the page is built)
		private Canvas PreviewsCanvas => this._previewsTabs?.ShownCanvas ?? this._previewsSettingsCanvas;

		// Builds the two tabs with the shell round each, as BuildIntelCanvas builds 05, in the window's language
		private void BuildPreviewsCanvas()
		{
			this._previewsTabs?.CloseDummy();
			this._previewsTabs?.Markers.Detach();
			foreach (Canvas canvas in new[] { this._previewsSettingsCanvas, this._previewsMarkersCanvas })
			{
				foreach (Element child in canvas.Root.Children.ToList())
				{
					canvas.Root.Remove(child);
				}

				canvas.Language = LocalizationExtensions.CurrentLanguage;
			}

			this._previewsSettingsCanvas.WideForm = FormBlend.WideFormOf(PreviewsPage.Data, PreviewsPage.Data.View(PreviewsTabs.SettingsView));
			this._previewsMarkersCanvas.WideForm = FormBlend.WideFormOf(PreviewsPage.Data, PreviewsPage.Data.View(PreviewsTabs.MarkersView));
			this._previewsTabs = PreviewsTabs.Build(this._previewsSettingsCanvas, this._previewsMarkersCanvas);
			this._previewsTabs.Owner = this;
			foreach (SettingsShell shell in new[] { this._previewsTabs.SettingsShell, this._previewsTabs.MarkersShell })
			{
				shell.PageChosen = this.MenuItemChosen;
				shell.MinimizeRequested = this.ClickMinimizeButton;
				shell.CloseRequested = this.ClickCloseButton;
				this.BindSearch(shell);
				if (this._shownMenuItem >= 0)
				{
					shell.ShowItem(this._shownMenuItem);
				}

				shell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			}

			if (this._previewsTab > 0)
			{
				this._previewsTabs.ShowTab(this._previewsTab);
			}

			this._previewsTabs.TabShown = tab =>
			{
				this._previewsTab = tab;
				this.ShowItemCanvas();
			};
			this._previewsTabs.DialogOpening = this.PreviewsDialogOpening;
			this._previewsTabs.DummyOpening = this.DummyOpening;
			this.BindPreviewsSettings(this._previewsTabs.Settings);
			this.BindPreviewsMarkers(this._previewsTabs.Markers);
			this.ShowPreviewsValues();
			this.ShowPreviewsMarkers();
			this.ShowItemCanvas();
		}

		// The window leaves the page, hides or closes: the Dummy preview closes
		internal void CloseDummyPreviewWindow()
		{
			this._previewsTabs?.CloseDummy();
		}

		// A search hit on the page: its tab shows (an element of Status markers carries that tab's mark) and the element takes the focus. A
		// status's setting names its status by its context row, whose row of the table is selected and brought into view
		private void ShowPreviewsSearchHit(string element, string contextKey)
		{
			this.ShowMenuItem(SettingsShell.PreviewsItem);
			if (this._previewsTabs == null)
			{
				return;
			}

			bool markers = element.StartsWith(SettingControls.MarkersTabPrefix, StringComparison.Ordinal);
			this._previewsTabs.ShowTab(markers ? 1 : 0);
			string key = markers ? element.Substring(SettingControls.MarkersTabPrefix.Length) : element;
			PageFromData.Built built = markers ? this._previewsTabs.Markers.Built : this._previewsTabs.Settings.Built;
			if (built.Elements.TryGetValue(key, out Element hit))
			{
				// the hit's mark shows, as a focus the keyboard moved
				this._previewsTabs.ShownCanvas.KeyboardUsed();
				string status = markers && contextKey != null ? contextKey.Substring(contextKey.LastIndexOf('.') + 1) : null;
				if (status != null)
				{
					// the list needs its height before a row can be scrolled to, and the row is selected before the focus is announced
					this._previewsTabs.ShownCanvas.FlushLayout();
					this._previewsTabs.Markers.ShowStatus(status);
				}

				this._previewsTabs.ShownCanvas.FocusElement(hit);
			}
		}

		// A dialog of the page opens: it shows the values the window keeps, and its edits are the window's
		private void PreviewsDialogOpening(PreviewsDialog dialog)
		{
			switch (dialog.ViewName)
			{
				case PreviewsDialog.OtherSettingsView:
					NumberBoxElement refresh = dialog.Find<NumberBoxElement>(PreviewsDialog.RefreshPeriodKey);
					NumberBoxElement resize = dialog.Find<NumberBoxElement>(PreviewsDialog.ResizeTimeoutKey);
					refresh.Minimum = Configuration.Implementation.ThumbnailLimits.RefreshPeriodMin;
					refresh.Maximum = Configuration.Implementation.ThumbnailLimits.RefreshPeriodMax;
					refresh.Number = this._thumbnailRefreshPeriod;
					resize.Minimum = Configuration.Implementation.ThumbnailLimits.ResizeTimeoutPeriodMin;
					resize.Maximum = Configuration.Implementation.ThumbnailLimits.ResizeTimeoutPeriodMax;
					resize.Number = this._thumbnailResizeTimeoutPeriod;
					dialog.Find<CheckBoxElement>(PreviewsDialog.WineKey).Checked = this._enableWineCompatibilityMode;
					dialog.RefreshPeriodChanged = value =>
					{
						this._thumbnailRefreshPeriod = (int)value;
						this.ThumbnailRefreshPeriodChanged?.Invoke((int)value);
					};
					dialog.ResizeTimeoutChanged = value =>
					{
						this._thumbnailResizeTimeoutPeriod = (int)value;
						this.ThumbnailResizeTimeoutPeriodChanged?.Invoke((int)value);
					};
					dialog.WineChanged = value =>
					{
						this._enableWineCompatibilityMode = value;
						this.EnableWineCompatibilityModeChanged?.Invoke(value);
					};
					break;
				case PreviewsDialog.LogFolderView:
					dialog.ShowFolder(this._gameLogChoices.Folder);
					this.ShowGameLogStatus(dialog);
					// the status line follows the reader's reports while the dialog is open (ShowGameLogReport)
					this._logFolderDialog = dialog;
					dialog.Dialog.Disposed += (sender, e) =>
					{
						if (ReferenceEquals(this._logFolderDialog, dialog))
						{
							this._logFolderDialog = null;
						}
					};
					dialog.AlternativeChanged = on =>
					{
						if (!on)
						{
							this.GameLogFolderEdited(dialog, string.Empty);
						}
					};
					dialog.FolderChanged = text => this.GameLogFolderEdited(dialog, text);
					dialog.BrowseClicked = () => this.BrowseGameLogFolder(dialog);
					break;
			}
		}

		// The reader's state in the Custom log folder dialog: whether the folder is found and how many clients are bound, or that no log is read
		private void ShowGameLogStatus(PreviewsDialog dialog)
		{
			string language = dialog.Dialog.DialogCanvas.Language;
			string text;
			if (!this._gameLogReport.Reading)
			{
				text = ProfilesPage.Row("b6d4bc96aa", language);
			}
			else
			{
				string found = ProfilesPage.Row(this._gameLogReport.FolderFound ? "5397e0583f" : "816c52fd2b", language);
				string clients = this._gameLogReport.ClientsBound.ToString(System.Globalization.CultureInfo.CurrentCulture);
				text = ProfilesPage.Row(this._gameLogReport.ClientsBound == 1 ? "4a240a9e39" : "da99391574", language, found, clients);
			}

			dialog.Dialog.DialogCanvas.SetNodeText("dlg-note:da99391574", text);
		}

		/// <summary>Test seam: the folder Browse… answers (null: cancelled), in place of Windows' folder picker.</summary>
		internal Func<string, string> GameLogFolderDialogSeam { get; set; }

		// Browse…: Windows' folder picker, starting at the folder the box holds
		private void BrowseGameLogFolder(PreviewsDialog dialog)
		{
			string current = this._gameLogChoices.Folder ?? string.Empty;
			string picked;
			if (this.GameLogFolderDialogSeam != null)
			{
				picked = this.GameLogFolderDialogSeam(current);
			}
			else
			{
				using (System.Windows.Forms.FolderBrowserDialog picker = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = current })
				{
					picked = (picker.ShowDialog(dialog.Dialog) == System.Windows.Forms.DialogResult.OK) ? picker.SelectedPath : null;
				}
			}

			if (!string.IsNullOrEmpty(picked))
			{
				// one edit, one save: the box takes the folder and hands it on once (FolderChanged)
				dialog.PickFolder(picked);
			}
		}

		// The Custom log folder dialog now open, or null: its status line follows the reader's reports
		private PreviewsDialog _logFolderDialog;

		// The folder the Custom log folder dialog took (a typed one done, a picked one, the box ticked again, or none when unticked): saved
		// with the game log choices, and the dialog's status line shown again at once (the reader's next report shows it once more)
		private void GameLogFolderEdited(PreviewsDialog dialog, string folder)
		{
			this.GameLogChoicesEdited(choices => choices.Folder = folder ?? string.Empty);
			if (!dialog.Dialog.IsDisposed)
			{
				this.ShowGameLogStatus(dialog);
			}
		}

		public void ShowGameLogReport(GameLogReport report)
		{
			this._gameLogReport = report ?? GameLogReport.NotReading;
			if (this._logFolderDialog != null && !this._logFolderDialog.Dialog.IsDisposed)
			{
				this.ShowGameLogStatus(this._logFolderDialog);
			}
		}

		// The Dummy preview opens: its parts where the window keeps their places and shown while their components are ticked, its bleeds in
		// the profile's live look, its symbols up to the most the row shows, and a part dragged moves its place
		private void DummyOpening(PreviewsDummyWindow dummy)
		{
			dummy.BleedLookOf = this.DummyBleedLookOf;
			dummy.RankOf = kind => this.LiveStatusLooks().RankOf(kind);
			dummy.SymbolColourOf = kind => this.LiveStatusLooks().SymbolColour(kind);
			this.ShowDummyLooks(dummy);
			this.ShowDummyPlaces(dummy);
			this.ShowDummyParts(dummy);
			dummy.MaxSymbols = ThumbnailLimits.SymbolCapOf(this._gameLogChoices.LimitSymbols, this._gameLogChoices.MaxSymbols);
			dummy.PulseSymbol = this._gameLogChoices.StatusSymbolPulse;
			dummy.ShowChips();
			if (dummy.DummyCanvas != null)
			{
				dummy.DummyCanvas.PartMoved += (sender, moved) => this.DummyPartMoved(dummy, moved.Part, moved.Place);
			}
		}

		// The open Dummies: the Previews page's and the setup wizard's Step 5's
		private IEnumerable<PreviewsDummyWindow> OpenDummies => new[] { this._previewsTabs?.Dummy, this._wizardDummy }.Where(dummy => dummy != null);

		// Each open Dummy's parts shown while their components are ticked (Character name, Character label, System name, Wormhole class
		// while System name is ticked too, Status markers, DPS meter)
		private void ShowDummyParts()
		{
			foreach (PreviewsDummyWindow dummy in this.OpenDummies)
			{
				this.ShowDummyLooks(dummy);
				this.ShowDummyParts(dummy);
			}
		}

		// Preview settings' Width and Height as they show now (Step 5's suggestion too, before it is taken), live status marker size, label
		// font/colour/outline, the DPS meter's colours and the active client border's look on an open Dummy preview. The Dummy's own box alone
		// says whether it shows that border: whether the profile's border is on plays no part
		private void ShowDummyLooks(PreviewsDummyWindow dummy)
		{
			if (dummy == null)
			{
				return;
			}

			dummy.ThumbnailSize = this._thumbnailSize;
			dummy.SetMarkerSizePercent(this._gameLogChoices.IconSizePercent);
			dummy.SetLabelLook(MainForm.DummyNamePart, this._overlayLabel.Font, this._overlayLabel.Fore, this._overlayLabel.Outline, this._overlayLabel.OutlineSize);
			dummy.SetLabelLook(MainForm.DummyLabelPart, this._clientLabel.Font, this._clientLabel.Fore, this._clientLabel.Outline, this._clientLabel.OutlineSize);
			dummy.SetLabelLook(MainForm.DummySystemPart, this._systemNameLabel.Font, this._systemNameLabel.Fore, this._systemNameLabel.Outline, this._systemNameLabel.OutlineSize);
			dummy.SetLabelLook(MainForm.DummyWormholePart, this._gameLogChoices.WormholeClassFont, WormholeClasses.ColourOf(MainForm.DummyWormholeClass), Color.Black, 1);
			dummy.SetDamageColors(this._gameLogChoices.DamageIncomingColor, this._gameLogChoices.DamageOutgoingColor);
			dummy.SetBorderLook(this._activeClientHighlightColor, this._activeClientHighlightThickness, (OutlineStyle)this._activeClientOutlineStyle);
		}

		private void ShowDummyParts(PreviewsDummyWindow dummy)
		{
			NineCellElement canvas = dummy?.DummyCanvas;
			if (canvas == null)
			{
				return;
			}

			foreach (Element part in canvas.Parts.ToList())
			{
				bool? shown = this.DummyPartShown(canvas, part);
				if (shown.HasValue)
				{
					part.Visible = shown.Value;
				}
			}
		}

		// Whether a Dummy part's component is ticked; null for a part no setting shows (a drawn sample: the ISK counter)
		private bool? DummyPartShown(NineCellElement canvas, Element part)
		{
			switch (canvas.KindOf(part))
			{
				case NinePart.Markers:
					return this._gameLogChoices.Enabled;
			}

			switch (part.Name)
			{
				case MainForm.DummyNamePart:
					return this._showThumbnailOverlays;
				case MainForm.DummyLabelPart:
					return this._clientLabel.Enabled;
				case MainForm.DummySystemPart:
					return this._gameLogChoices.SystemName;
				case MainForm.DummyWormholePart:
					return this._gameLogChoices.SystemName && this._gameLogChoices.WormholeClass;
				case MainForm.DummyDamagePart:
					return this._gameLogChoices.DamageMeter;
				default:
					return null;
			}
		}

		// Each open Dummy's chips shown again: its symbols up to the most the row shows, its bleed in the look the Status markers tab's
		// settings give now
		private void ShowDummyChips()
		{
			foreach (PreviewsDummyWindow dummy in this.OpenDummies)
			{
				dummy.MaxSymbols = ThumbnailLimits.SymbolCapOf(this._gameLogChoices.LimitSymbols, this._gameLogChoices.MaxSymbols);
				dummy.PulseSymbol = this._gameLogChoices.StatusSymbolPulse;
				dummy.ShowChips();
			}
		}

		// The live look of a status's bleed on the Dummy: the bleed colour, reach and strength the window keeps, as a preview draws them
		// (StatusLooks), and whether the bleeds pulse; null where the status's Bleed box is unticked
		private (BleedLook Look, bool Pulse)? DummyBleedLookOf(GameLogMarkerKind kind)
		{
			BleedLook? look = this.LiveStatusLooks().BleedOf(kind);
			return look.HasValue ? (look.Value, this._gameLogChoices.StatusBleedPulse) : ((BleedLook, bool)?)null;
		}

		// The looks the window's game log choices give a preview: the choices written on a fresh profile as the presenter saves them, made
		// again only when the choices change
		private StatusLooks LiveStatusLooks()
		{
			if (!ReferenceEquals(this._liveLooks.From, this._gameLogChoices) || this._liveLooks.Looks == null)
			{
				ThumbnailConfiguration profile = new ThumbnailConfiguration();
				IReadOnlyList<StatusChoice> statuses = this.OrderedStatuses();
				foreach (StatusChoice status in statuses)
				{
					StatusMarkerRow row = StatusMarkerRows.Named(status.Name);
					row.SetSymbol(profile, status.Symbol);
					row.SetBleed(profile, status.Bleed);
					row.SetSymbolColor(profile, status.SymbolColor);
					row.SetBleedColor(profile, status.BleedColor);
				}

				profile.GameLogStatusOrder = StatusOrder.SettingOf(statuses.Select(status => status.Name));
				profile.GameLogBleedReach = ThumbnailLimits.BleedReachOf(this._gameLogChoices.BleedReach);
				profile.GameLogBleedStrength = ThumbnailLimits.BleedStrengthOf(this._gameLogChoices.BleedStrength);
				profile.GameLogStatusBleedPulse = this._gameLogChoices.StatusBleedPulse;
				this._liveLooks = (this._gameLogChoices, StatusLooks.Of(profile));
			}

			return this._liveLooks.Looks;
		}

		// Every part of the open Dummy at its place
		private void ShowDummyPlaces(PreviewsDummyWindow dummy)
		{
			NineCellElement canvas = dummy?.DummyCanvas;
			if (canvas == null)
			{
				return;
			}

			foreach (Element part in canvas.Parts.ToList())
			{
				PartPlace? place = this.PlaceOfDummyPart(canvas, part);
				if (place.HasValue)
				{
					canvas.Place(part, place.Value);
				}
			}
		}

		// The place a Dummy part shows: the label's, the status markers', the DPS meter's; null for a part no setting places
		private PartPlace? PlaceOfDummyPart(NineCellElement canvas, Element part)
		{
			switch (canvas.KindOf(part))
			{
				case NinePart.Markers:
					return this._gameLogChoices.IconPlace;
			}

			switch (part.Name)
			{
				case MainForm.DummyNamePart:
					return this._overlayLabelPlace;
				case MainForm.DummyLabelPart:
					return this._clientLabel.Place;
				case MainForm.DummySystemPart:
					return this._systemNameLabel.Place;
				case MainForm.DummyWormholePart:
					return this._gameLogChoices.WormholeClassPlace;
				case MainForm.DummyDamagePart:
					return this._gameLogChoices.DamagePlace;
				default:
					return null;
			}
		}

		// A part dropped at another place on the Dummy: the window keeps it as the part's place, its row's Position shows the anchor nearest it
		private void DummyPartMoved(PreviewsDummyWindow dummy, Element part, PartPlace place)
		{
			switch (dummy.DummyCanvas.KindOf(part))
			{
				case NinePart.Markers:
					this.GameLogChoicesEdited(choices => choices.IconPlace = place);
					this.ShowPreviewsValues();
					return;
			}

			switch (part.Name)
			{
				case MainForm.DummyNamePart:
					this.PreviewsEdited(() => this._overlayLabelPlace = place);
					break;
				case MainForm.DummyLabelPart:
					this.LabelEdited(ref this._clientLabel.Place, place, this.ClientLabelPlaceChanged);
					break;
				case MainForm.DummySystemPart:
					this.LabelEdited(ref this._systemNameLabel.Place, place, this.SystemNameLabelPlaceChanged);
					break;
				case MainForm.DummyWormholePart:
					this.GameLogChoicesEdited(choices => choices.WormholeClassPlace = place);
					break;
				case MainForm.DummyDamagePart:
					this.GameLogChoicesEdited(choices => choices.DamagePlace = place);
					break;
			}

			this.ShowPreviewsValues();
		}
	}
}
