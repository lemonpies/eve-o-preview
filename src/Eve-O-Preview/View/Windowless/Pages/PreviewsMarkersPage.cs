using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>A status as Tab 2's priority table shows it: its name row, whether its Symbol and Bleed boxes are ticked, the colours its Symbol color and Bleed color tiles show.</summary>
	internal sealed class StatusEntry
	{
		internal StatusEntry(string nameRow, bool symbol, Color? symbolColor, bool bleed, Color bleedColor)
		{
			this.NameRow = nameRow ?? throw new ArgumentNullException(nameof(nameRow));
			this.Symbol = symbol;
			this.SymbolColor = symbolColor;
			this.Bleed = bleed;
			this.BleedColor = bleedColor;
		}

		/// <summary>The row of the status's name: its key in the page (Status, G5).</summary>
		internal string NameRow { get; }

		internal bool Symbol { get; }

		/// <summary>The colour the Symbol color tile shows its marks and symbol in; null for the ISK counter, which draws no symbol.</summary>
		internal Color? SymbolColor { get; }

		internal bool Bleed { get; }

		/// <summary>The colour the Bleed color tile shows: the status's own unless one was picked (G11).</summary>
		internal Color BleedColor { get; }
	}

	/// <summary>
	/// The 02 Previews page's Tab 2, Status markers (the hand half of page_code_gen.py's PreviewsMarkersPage, README 9.15): the 19 statuses in one priority order (G5),
	/// each row built from its status's own drawn row (its symbol tile as drawn; ISK counter and Ratting idle are drawn by the 1280 x 800 stand-in only; the two
	/// statuses no drawing draws, the fleet warp and the fleet regroup, in a drawn row's copy: Undrawn), shaded by its place, with its rank, its Symbol and Bleed boxes
	/// and its Symbol color and Bleed color tiles (G11), moved by a drag or Alt+Up / Alt+Down. The last of them is Excluded from cycle group, a symbol only (its row is
	/// the stand-in's drawn one, which has no Bleed box or colour), moved like the others; and the statuses greyed while Status markers is off (G17), the box of
	/// Excluded from cycle group and its symbol tile staying usable (its mark is no game log marker: it shows with Status markers off too). The page keeps no setting:
	/// the window gives it the statuses and hands its edits on
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		// The Bleed color tile's screen-reader name after the row's status name: "Bleed color" (G11)
		internal const string BleedColorRow = "02b4a1a16e";

		// The Symbol color tile's, likewise: "Symbol color"
		internal const string SymbolColorRow = "6236cae17e";

		// The Bleed effects card's title: it names the card's Static | Pulse bar and its two sliders for a screen reader
		private const string BleedEffectsRow = "c86797cc6c";

		// The Status symbols card's title: it names the card's Static | Pulse bar
		private const string StatusSymbolsRow = "7e2c235cab";

		/// <summary>The Static | Pulse bars' options: Static, still; Pulse, the glow or the symbols pulse.</summary>
		internal const int StaticIndex = 0;
		internal const int PulsingIndex = 1;

		// The view whose drawn rows stand for the rows the page view doesn't reach (all 16 drawn statuses and the pinned row show at 1280 x 800)
		private const string AllRowsView = "standin";
		private const string ListKey = "st-rows";

		/// <summary>The scroll bar the record draws as boxes beside the rows (.st-body .sb), the list drawing its own in its place.</summary>
		internal const string DrawnBarKey = "sb";

		private ListBoxElement _list;
		private List<StatusEntry> _entries = new List<StatusEntry>();
		private bool _markersOn = true;

		/// <summary>A status's Symbol box changed: its name row and the box's value.</summary>
		internal Action<string, bool> StatusSymbolChanged { get; set; }

		/// <summary>A status's Bleed box changed.</summary>
		internal Action<string, bool> StatusBleedChanged { get; set; }

		/// <summary>A status's Symbol color tile was clicked (it opens Select colour): its name row.</summary>
		internal Action<string> StatusSymbolColorClicked { get; set; }

		/// <summary>A status's Bleed color tile was clicked (it opens Select colour): its name row.</summary>
		internal Action<string> StatusBleedColorClicked { get; set; }

		/// <summary>A status moved in the priority order by a drag or Alt+Up / Alt+Down: its name row and its new place.</summary>
		internal Action<string, int> StatusMoved { get; set; }

		/// <summary>A row was selected (its status's name row, or null).</summary>

		/// <summary>The statuses shown, in their order.</summary>
		internal IReadOnlyList<StatusEntry> Entries => this._entries;

		/// <summary>The table's rows, in the statuses' order.</summary>
		internal IReadOnlyList<TemplateRowElement> Rows => this._list.Rows.OfType<TemplateRowElement>().ToList();

		/// <summary>An approved row in the canvas's language, its slots filled and its markers gone (PreviewsPage.Row).</summary>
		internal string Row(string key, params string[] args) => ProfilesPage.PlainRow(key, this.Canvas.Language, args);

		/// <summary>An element of the page by its id, as its kind.</summary>
		internal T Element<T>(string key)
			where T : Element
		{
			return this.Find<T>(key);
		}

		/// <summary>Shows the statuses in their order, the selected one (its name row, or null: none is selected when the page opens, G14).</summary>
		internal void SetStatuses(IReadOnlyList<StatusEntry> entries, string selected = null)
		{
			this._entries = entries.ToList();
			// The rows are made again in place: the scroll, the selection and a box's keyboard focus stay (ListBoxElement.Refill)
			this.Quietly(() => this._list.Refill(Enumerable.Range(0, this._entries.Count).Select(i => (ListRowElement)this.MakeRow(i)).ToList(),
				this._entries.FindIndex(e => e.NameRow == selected)));
		}

		/// <summary>
		/// A search hit on a status: its row is selected and brought into view. A greyed row is only brought into view (G17: none is
		/// selected there). A name row that is no status's (a card's title) does nothing
		/// </summary>
		internal void ShowStatus(string nameRow)
		{
			int index = this._entries.FindIndex(e => e.NameRow == nameRow);
			if (index < 0)
			{
				return;
			}

			this._list.SelectedIndex = this._list.Rows[index].Enabled ? index : -1;
			this._list.ShowRow(index);
		}

		/// <summary>
		/// The statuses in their default order, each box as the drawn rows tick it and each colour tile in its status's own colour, the colour
		/// the drawn rows show it in (the pictures' sample, README 8.8)
		/// </summary>
		internal static IReadOnlyList<StatusEntry> DrawnStatuses()
		{
			ViewData view = PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView);
			return PreviewsMarkersPage.StatusRows.Select((name, i) =>
			{
				ElementData row = PreviewsMarkersPage.DrawnRow(view, name);
				EveOPreview.Configuration.StatusMarkerRow status = EveOPreview.Configuration.StatusMarkerRows.Named(EveOPreview.Configuration.StatusOrder.DefaultNames[i]);
				return new StatusEntry(name, PreviewsMarkersPage.Ticked(row, "c-sy"), status.HasSymbol ? status.Drawn : null, PreviewsMarkersPage.Ticked(row, "c-bl"),
					EveOPreview.Configuration.StatusMarkerRows.OwnBleedOf(EveOPreview.Configuration.StatusOrder.DefaultNames[i]));
			}).ToList();
		}

		/// <summary>
		/// The tab greyed while Status markers (Tab 1) is unticked (G17): both cards' controls and the statuses' rows, no row selected, the
		/// row of Excluded from cycle group kept live for its Symbol box and its symbol tile (not dragged); Open dummy preview stays usable.
		/// A line at the bottom says where to switch Status markers on (OffHint)
		/// </summary>
		internal void SetMarkersOn(bool on)
		{
			this._markersOn = on;
			this.ShowOffHint();
			// Not the list itself: it stays live (a part is live only while all its parents are: Element.IsLive), so the Excluded from cycle group
			// row's box and tile take a click; the statuses' rows are greyed one by one (MakeRow)
			foreach (Element control in new Element[] { this._strengthXSlider, this._strengthYSlider, this._pulseSymbolSegmented, this._pulseBleedSegmented, this._limitSymbolsCheckBox })
			{
				control.Enabled = on;
			}

			this._maxSymbolsNumberBox.Enabled = on && this._limitSymbolsCheckBox.Checked;

			if (!on)
			{
				this.Quietly(() => this._list.SelectedIndex = -1);
			}

			this.SetStatuses(this._entries, on ? this.SelectedStatus : null);
		}

		/// <summary>Sets a Strength slider by its id: its range and its value, without raising its Action.</summary>
		internal void SetSlider(string key, int minimum, int maximum, int position)
		{
			SliderElement slider = this.Find<SliderElement>(key);
			this.Quietly(() =>
			{
				slider.Minimum = minimum;
				slider.Maximum = maximum;
				slider.Position = position;
			});
		}

		/// <summary>
		/// Shows the cap on simultaneous symbols (the Status symbols card's "Only show N symbols simultaneously per preview"): its box ticked
		/// or not and its N, without raising an Action; N is live only while the box is ticked and Status markers is on
		/// </summary>
		internal void SetLimit(bool limited, int most)
		{
			this.Quietly(() =>
			{
				this._maxSymbolsNumberBox.Minimum = ThumbnailLimits.GameLogMaxSymbolsMin;
				this._maxSymbolsNumberBox.Maximum = ThumbnailLimits.GameLogMaxSymbolsMax;
				this._maxSymbolsNumberBox.Number = Math.Max(ThumbnailLimits.GameLogMaxSymbolsMin, Math.Min(ThumbnailLimits.GameLogMaxSymbolsMax, most));
				this._limitSymbolsCheckBox.Checked = limited;
			});
			this._maxSymbolsNumberBox.Enabled = this._markersOn && limited;
		}

		/// <summary>Chooses Pulse (on) or Static on a Static | Pulse bar by its id, without raising its Action.</summary>
		internal void SetPulse(string key, bool on)
		{
			SegmentedElement bar = this.Find<SegmentedElement>(key);
			this.Quietly(() => bar.SelectedIndex = on ? PreviewsMarkersPage.PulsingIndex : PreviewsMarkersPage.StaticIndex);
		}

		/// <summary>
		/// The selected status's name row, or null. Read from the selected row itself: after a drag the list has moved the row, while the
		/// entries keep the old order until the window shows the new one
		/// </summary>
		internal string SelectedStatus
		{
			get
			{
				int index = this._list.SelectedIndex;
				string prefix = PreviewsMarkersPage.ListKey + ":";
				return index >= 0 && index < this._list.Rows.Count && this._list.Rows[index].Name.StartsWith(prefix, StringComparison.Ordinal)
					? this._list.Rows[index].Name.Substring(prefix.Length)
					: null;
			}
		}

		/// <summary>Moves the selected status one place up (-1) or down (1) among the statuses (G15: Alt+Up / Alt+Down).</summary>
		internal void MoveSelected(int offset)
		{
			int index = this._list.SelectedIndex;
			int to = index + offset;
			if (index < 0 || index >= this._entries.Count)
			{
				return;
			}

			if (to >= 0 && to < this._entries.Count)
			{
				this.Raise(() => this.StatusMoved?.Invoke(this._entries[index].NameRow, to));
			}
		}

		private partial void Bound()
		{
			this._list = this.Find<ListBoxElement>(PreviewsMarkersPage.ListKey);
			this._list.ReorderByDrag = true;
			this._list.RowMoved += (sender, moved) => this.StatusRowMoved(moved.From, moved.To);
			// The scroll bar drawn beside the rows (.st-body .sb: the 930 x 560 page and the wizard's step) is the list's own, which it draws
			// in its right edge: the drawn boxes give up their room (Visible false: FloorFlow), so the rows fill the body and the one live bar
			// stands where the drawn one does, under the header's 12 px gutter; it stays while the list has rows, as drawn (DrawnGutter)
			if (this.Built.Elements.TryGetValue(PreviewsMarkersPage.DrawnBarKey, out Element drawnBar))
			{
				drawnBar.Visible = false;
				this._list.DrawnGutter = true;
			}

			// Named for a screen reader by the labels beside them (README 6): the list by its card's title, each Static | Pulse bar by its card's
			// title, the two Bleed sliders by the card's title and their own label, the cap's box and its number by the sentence they stand in
			// (the number after the Status symbols card's title)
			this._list.ScreenReaderName = this.Row("4c9670c18c");
			this._pulseBleedSegmented.ScreenReaderName = this.Row(PreviewsMarkersPage.BleedEffectsRow);
			this._pulseSymbolSegmented.ScreenReaderName = this.Row(PreviewsMarkersPage.StatusSymbolsRow);
			this._strengthXSlider.ScreenReaderName = this.Row(PreviewsMarkersPage.BleedEffectsRow) + " " + this.Row("eafcd7e727");
			this._strengthYSlider.ScreenReaderName = this.Row(PreviewsMarkersPage.BleedEffectsRow) + " " + this.Row("5d10d3f421");
			string cap = this.Row("d1853f014e") + " " + this.Row("a659a53370");
			this._limitSymbolsCheckBox.ScreenReaderName = cap;
			this._maxSymbolsNumberBox.ScreenReaderName = this.Row(PreviewsMarkersPage.StatusSymbolsRow) + " " + cap;
			this._maxSymbolsNumberBox.Minimum = ThumbnailLimits.GameLogMaxSymbolsMin;
			this._maxSymbolsNumberBox.Maximum = ThumbnailLimits.GameLogMaxSymbolsMax;
			// the number is live only while the cap's box is ticked
			this._limitSymbolsCheckBox.CheckedChanged += (sender, e) => this._maxSymbolsNumberBox.Enabled = this._markersOn && this._limitSymbolsCheckBox.Checked;
			this.AttachOffHint();
			this.Canvas.KeyDown += this.CanvasKeyDown;
			this.SetStatuses(PreviewsMarkersPage.DrawnStatuses());
		}

		// A status row dropped by a drag (the list has moved it already): the window takes the status to its new place in the order
		private void StatusRowMoved(int from, int to)
		{
			int place = Math.Min(to, this._entries.Count - 1);
			if (from < this._entries.Count && place != from)
			{
				this.Raise(() => this.StatusMoved?.Invoke(this._entries[from].NameRow, place));
			}
		}

		/// <summary>Takes the page's handler off its canvas, before the window builds the page again on the same canvas (a language change).</summary>
		internal void Detach()
		{
			this.Canvas.KeyDown -= this.CanvasKeyDown;
		}

		// Alt+Up / Alt+Down move the selected row once one is selected (G15); the rows are held in place while Status markers is off
		private void CanvasKeyDown(object sender, System.Windows.Forms.KeyEventArgs e)
		{
			if (e.Alt && (e.KeyCode == System.Windows.Forms.Keys.Up || e.KeyCode == System.Windows.Forms.Keys.Down) && this._markersOn && this._list.SelectedIndex >= 0)
			{
				this.MoveSelected(e.KeyCode == System.Windows.Forms.Keys.Up ? -1 : 1);
				e.Handled = true;
			}
		}

		// A status's row: its own drawn row's look, shaded by its place, its rank, its boxes and its Bleed color; greyed, held in place and
		// not selectable while Status markers is off
		private TemplateRowElement MakeRow(int index)
		{
			StatusEntry entry = this._entries[index];
			string rank = (index + 1).ToString(CultureInfo.CurrentCulture);
			RowTemplate template = RowTemplate.OfRow(this.RowAt(entry.NameRow, rank));
			string name = this.Row(entry.NameRow);
			// the mark of Excluded from cycle group is no game log marker: its row stays live while Status markers is off, for its Symbol box and tile
			bool live = this._markersOn || (entry.NameRow == PreviewsMarkersPage.CycleRow);
			TemplateRowElement row = new TemplateRowElement(PreviewsMarkersPage.ListKey + ":" + entry.NameRow, name, template, 0, this._texts, this.Canvas.Language)
			{
				Alternate = index % 2 == 1,
				Draggable = this._markersOn,
				Enabled = live,
			};
			row.SetText("c-rk/span", rank);
			PreviewsMarkersPage.NameUndrawn(row, template, entry.NameRow, name);
			CheckBoxElement symbol = PreviewsMarkersPage.BoxIn(row, "c-sy");
			CheckBoxElement bleed = PreviewsMarkersPage.BoxIn(row, "c-bl");
			ColorTileElement colour = row.Parts.OfType<ColorTileElement>().FirstOrDefault(tile => tile.Style != TileStyle.Marker);
			MarkerTileElement marker = row.Parts.OfType<MarkerTileElement>().FirstOrDefault();
			// The Symbol color tile: live only while the row's Symbol box is ticked, its marks and symbol in the status's symbol colour
			if ((marker != null) && (entry.SymbolColor is Color symbolColor))
			{
				marker.Color = symbolColor;
				marker.ShowFor(entry.Symbol, live);
				marker.ScreenReaderName = name + " " + this.Row(PreviewsMarkersPage.SymbolColorRow);
				marker.Clicked += (sender, e) => this.Raise(() => this.StatusSymbolColorClicked?.Invoke(entry.NameRow));
			}

			if (symbol != null)
			{
				symbol.Checked = entry.Symbol;
				symbol.Enabled = live;
				symbol.ScreenReaderName = name + " " + this.Row("3f84ef531f");
				symbol.CheckedChanged += (sender, e) =>
				{
					marker?.ShowFor(symbol.Checked, live);
					this.Raise(() => this.StatusSymbolChanged?.Invoke(entry.NameRow, symbol.Checked));
				};
			}

			if (bleed != null)
			{
				bleed.Checked = entry.Bleed;
				bleed.Enabled = this._markersOn;
				bleed.ScreenReaderName = name + " " + this.Row("311524bb82");
				bleed.CheckedChanged += (sender, e) =>
				{
					if (colour != null)
					{
						colour.Enabled = this._markersOn && bleed.Checked;
					}

					this.Raise(() => this.StatusBleedChanged?.Invoke(entry.NameRow, bleed.Checked));
				};
			}

			// The Bleed color tile: live only while the row's Bleed box is ticked and Status markers is on (the greyed states draw it greyed
			// beside a ticked Bleed box while Status markers is off)
			if (colour != null)
			{
				colour.Color = entry.BleedColor;
				colour.Enabled = this._markersOn && entry.Bleed;
				colour.ScreenReaderName = name + " " + this.Row(PreviewsMarkersPage.BleedColorRow);
				colour.Clicked += (sender, e) => this.Raise(() => this.StatusBleedColorClicked?.Invoke(entry.NameRow));
			}

			return row;
		}

		// A row's check box in a column (c-sy, c-bl), or null where its drawn row has none: the page's drawings name it ck, the setup wizard's
		// step ck.nw
		private static CheckBoxElement BoxIn(TemplateRowElement row, string column)
		{
			return (row.Part(column + "/ck") ?? row.Part(column + "/ck.nw")) as CheckBoxElement;
		}

		// The drawn row of a status in a view (its name's text key), a status no drawing draws in the copy of the drawn row it is shown in
		// (UndrawnRow), or null where the view draws none
		private static ElementData DrawnRow(ViewData view, string nameRow)
		{
			return PreviewsMarkersPage.RowsOf(view).FirstOrDefault(row => row.Descendants().Any(p => p.Text != null && p.Text.Key == nameRow))
				?? PreviewsMarkersPage.UndrawnRow(view, nameRow);
		}

		// Whether a drawn row's box in a column (c-sy, c-bl) is drawn ticked
		private static bool Ticked(ElementData row, string column)
		{
			ElementData cell = row?.Descendants().FirstOrDefault(d => d.Key.StartsWith(column, StringComparison.Ordinal));
			return cell != null && cell.Descendants().Any(d => d.State != null && d.State.Contains("Checked", StringComparison.Ordinal));
		}
	}
}
