using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The game log's choices as the window keeps them (GameLogChoices: the two doors, the Status markers row's size, place and most
	// symbols, the log folder, the DPS meter's switch, place and colours, and Tab 2's 19 statuses (Excluded from cycle group among them) in
	// their priority order with their boxes and colours, the two Bleed sliders, the two Static | Pulse choices and the opt-in cap on
	// simultaneous symbols).
	// Pushed by the presenter at every load; every edit, on either tab, the Dummy preview or the Custom log folder dialog, goes to the
	// presenter as the whole set (GameLogChoicesChanged), which asks first where a door opens the game log features (G18)
	public partial class MainForm
	{
		// The Whole preview slider's (X) steps: the reach in thousandths of the shorter side, over the range the bleeds take (U3)
		internal const int BleedReachScale = 1000;
		internal static int BleedReachMinimum => (int)Math.Ceiling(ThumbnailLimits.BleedReachMin * MainForm.BleedReachScale);
		internal static int BleedReachMaximum => (int)Math.Round(ThumbnailLimits.BleedReachMax * MainForm.BleedReachScale);

		private GameLogChoices _gameLogChoices = new GameLogChoices();

		public Action<GameLogChoices> GameLogChoicesChanged { get; set; }


		public GameLogChoices GameLogChoices
		{
			get => this._gameLogChoices.Copy();
			set
			{
				this._gameLogChoices = (value ?? new GameLogChoices()).Copy();
				this.ShowPreviewsValues();
				this.ShowPreviewsMarkers();
				this.ShowDummyPlaces(this._previewsTabs?.Dummy);
				this.ShowDummyPlaces(this._wizardDummy);
				this.ShowDummyChips();
			}
		}

		// A change of the choices by the player: the window's copy takes it, the open Dummy shows its bleeds in their new look, and the
		// presenter gets the whole set
		internal void GameLogChoicesEdited(Action<GameLogChoices> change)
		{
			GameLogChoices edited = this._gameLogChoices.Copy();
			edited.Statuses = this.OrderedStatuses().Select(status => status.Copy()).ToList();
			change(edited);
			this._gameLogChoices = edited;
			this.ShowPreviewsValues();
			this.ShowPreviewsMarkers();
			this.ShowDummyChips();
			this.GameLogChoicesChanged?.Invoke(edited.Copy());
		}

		// The statuses in the window's order, each by its name row on Tab 2
		private static string NameRowOf(string status) => PreviewsMarkersPage.StatusRows[StatusOrder.DefaultNames.ToList().IndexOf(status)];

		private static string StatusOfRow(string nameRow) => StatusOrder.DefaultNames[Array.IndexOf(PreviewsMarkersPage.StatusRows, nameRow)];

		// Tab 2 shows the choices, raising nothing, and the setup wizard's Step 5's second tab while it shows
		private void ShowPreviewsMarkers()
		{
			foreach (PreviewsMarkersPage page in new[] { this._previewsTabs?.Markers, this._wizardMarkers }.Where(page => page != null))
			{
				this.ShowPreviewsMarkers(page);
			}
		}

		private void ShowPreviewsMarkers(PreviewsMarkersPage page)
		{
			List<StatusEntry> entries = this.OrderedStatuses().Select(status =>
				new StatusEntry(MainForm.NameRowOf(status.Name), status.Symbol, StatusMarkerRows.Named(status.Name).HasSymbol ? status.SymbolColor : null, status.Bleed, status.BleedColor ?? StatusMarkerRows.OwnBleedOf(status.Name))).ToList();
			string selected = page.SelectedStatus;
			page.SetStatuses(entries, selected);
			page.SetSlider("sl@eafcd7e727", MainForm.BleedReachMinimum, MainForm.BleedReachMaximum,
				Math.Max(MainForm.BleedReachMinimum, Math.Min(MainForm.BleedReachMaximum, (int)Math.Round(this._gameLogChoices.BleedReach * MainForm.BleedReachScale))));
			page.SetSlider("sl@5d10d3f421", 1, ThumbnailLimits.BleedStrengthCells,
				Math.Max(1, Math.Min(ThumbnailLimits.BleedStrengthCells, ThumbnailLimits.BleedEdgeCells(this._gameLogChoices.BleedStrength))));
			page.SetPulse("seg#1", this._gameLogChoices.StatusSymbolPulse);
			page.SetPulse("seg#0", this._gameLogChoices.StatusBleedPulse);
			page.SetLimit(this._gameLogChoices.LimitSymbols, this._gameLogChoices.MaxSymbols);
			page.SetMarkersOn(this._gameLogChoices.Enabled);
		}

		// The 19 statuses in the order the window keeps (every status once; one the choices lack in its default place's turn)
		private IReadOnlyList<StatusChoice> OrderedStatuses()
		{
			List<StatusChoice> statuses = (this._gameLogChoices.Statuses ?? new List<StatusChoice>()).Where(s => StatusMarkerRows.Named(s.Name) != null).ToList();
			foreach (string name in StatusOrder.DefaultNames.Where(name => statuses.All(s => s.Name != name)))
			{
				StatusMarkerRow row = StatusMarkerRows.Named(name);
				statuses.Add(new StatusChoice { Name = name, SymbolColor = row.Drawn, BleedColor = null });
			}

			return statuses;
		}

		// Tab 2's edits as the window's own
		private void BindPreviewsMarkers(PreviewsMarkersPage page)
		{
			page.StatusSymbolChanged = (nameRow, value) => this.GameLogChoicesEdited(choices => choices.Status(MainForm.StatusOfRow(nameRow)).Symbol = value);
			page.StatusBleedChanged = (nameRow, value) => this.GameLogChoicesEdited(choices => choices.Status(MainForm.StatusOfRow(nameRow)).Bleed = value);
			page.StatusSymbolColorClicked = nameRow => this.RunAfterClick(() => this.PickSymbolColor(nameRow));
			page.StatusBleedColorClicked = nameRow => this.RunAfterClick(() => this.PickBleedColor(nameRow));
			page.StatusMoved = (nameRow, place) => this.GameLogChoicesEdited(choices =>
			{
				List<string> order = StatusOrder.MovedTo(this.OrderedStatuses().Select(s => s.Name).ToList(), MainForm.StatusOfRow(nameRow), place).ToList();
				choices.Statuses = order.Select(name => choices.Status(name)).ToList();
			});
			page.StrengthXChanged = value => this.GameLogChoicesEdited(choices => choices.BleedReach = ThumbnailLimits.BleedReachOf((double)value / MainForm.BleedReachScale));
			page.StrengthYChanged = cells => this.GameLogChoicesEdited(choices => choices.BleedStrength = ThumbnailLimits.BleedStrengthOf((double)cells / ThumbnailLimits.BleedStrengthCells));
			page.PulseSymbolChanged = index => this.GameLogChoicesEdited(choices => choices.StatusSymbolPulse = index == PreviewsMarkersPage.PulsingIndex);
			page.PulseBleedChanged = index => this.GameLogChoicesEdited(choices => choices.StatusBleedPulse = index == PreviewsMarkersPage.PulsingIndex);
			page.LimitSymbolsChanged = value => this.GameLogChoicesEdited(choices => choices.LimitSymbols = value);
			page.MaxSymbolsChanged = value => this.GameLogChoicesEdited(choices => choices.MaxSymbols = (int)Math.Max(ThumbnailLimits.GameLogMaxSymbolsMin, Math.Min(ThumbnailLimits.GameLogMaxSymbolsMax, value)));
		}

		// A status's Symbol color tile: the drawn Select colour window on the colour the tile shows; OK keeps the colour (the profile leaves the
		// status's own out: StatusMarkerRow.SetSymbolColor)
		private void PickSymbolColor(string nameRow)
		{
			string status = MainForm.StatusOfRow(nameRow);
			this.PickColor(this.OrderedStatuses().First(s => s.Name == status).SymbolColor,
				color => this.GameLogChoicesEdited(choices => choices.Status(status).SymbolColor = color));
		}

		// A status's Bleed color tile: the drawn Select colour window on the colour the tile shows (the status's own unless one was picked);
		// OK keeps the colour, the status's own kept as none, so a reset or the own colour picked again leaves the key out
		private void PickBleedColor(string nameRow)
		{
			string status = MainForm.StatusOfRow(nameRow);
			Color own = StatusMarkerRows.OwnBleedOf(status);
			Color shown = this.OrderedStatuses().First(s => s.Name == status).BleedColor ?? own;
			this.PickColor(shown, color => this.GameLogChoicesEdited(choices =>
				choices.Status(status).BleedColor = (color.ToArgb() == own.ToArgb()) ? (Color?)null : color));
		}
	}
}
