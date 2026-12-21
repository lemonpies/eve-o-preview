using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>A status as Tab 2's priority table shows it: its name row, whether its Symbol and Bleed boxes are ticked, the colour its Bleed color tile shows.</summary>
	internal sealed class StatusEntry
	{
		internal StatusEntry(string nameRow, bool symbol, bool bleed, Color bleedColor)
		{
			this.NameRow = nameRow ?? throw new ArgumentNullException(nameof(nameRow));
			this.Symbol = symbol;
			this.Bleed = bleed;
			this.BleedColor = bleedColor;
		}

		/// <summary>The row of the status's name: its key in the page (Status, G5).</summary>
		internal string NameRow { get; }

		internal bool Symbol { get; }

		internal bool Bleed { get; }

		/// <summary>The colour the Bleed color tile shows: the status's own unless one was picked (G11).</summary>
		internal Color BleedColor { get; }
	}

	/// <summary>
	/// The 02 Previews page's Tab 2, Status markers (the hand half of page_code_gen.py's PreviewsMarkersPage, README 9.15): the 17 statuses in
	/// one priority order (G5), each row built from its status's own drawn row (its symbol tile as drawn; ISK counter and Ratting idle are drawn
	/// by the 1280 x 800 stand-in only; the three statuses no drawing draws, after the drawn ones, in a drawn row's copy: Undrawn), shaded by
	/// its place, with its rank, its Symbol and Bleed boxes and its Bleed color tile (G11), moved by a drag or Alt+Up / Alt+Down; below them
	/// the pinned Cycle group indicator row (no status: never moved, its Symbol box the cycle group mark's switch); and the statuses greyed
	/// while Status markers is off (G17), the pinned row's box staying usable. The page keeps no setting: the window gives it the statuses and
	/// hands its edits on
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		/// <summary>The 17 statuses' name rows in their default priority order (G5; StatusOrder.DefaultNames), the three no drawing draws last (Undrawn).</summary>
		internal static readonly string[] StatusRows =
		{
			"f040e709aa", "1709e7228d", "184b9c0287", "55e113ba2d", "771e05f27b", "a3dedcfe24", "8d9a24985e", "8fe618ad85", "8c90653a4e", "dd139a3416",
			"1bc3efed07", "aa475bd2db", "43089e2985", "2bffb3b67c", "31c2c85cef", "553e29a5fd", "94e315662b",
		};

		/// <summary>The ISK counter's name row: its row has no symbol tile ("—", G9).</summary>
		internal const string IskCounterRow = "43089e2985";

		// The Bleed color tile's screen-reader name after the row's status name: "Bleed color" (G11)
		internal const string BleedColorRow = "02b4a1a16e";

		/// <summary>The pinned Cycle group indicator row's name row: the table's last row, below the 17 statuses.</summary>
		internal const string CycleRow = "6463020d7a";

		// The view whose drawn rows stand for the rows the page view doesn't reach (all 14 drawn statuses and the pinned row show at 1280 x 800)
		private const string AllRowsView = "standin";
		private const string ListKey = "st-rows";

		/// <summary>The scroll bar the record draws as boxes beside the rows (.st-body .sb), the list drawing its own in its place.</summary>
		internal const string DrawnBarKey = "sb";

		private ListBoxElement _list;
		private List<StatusEntry> _entries = new List<StatusEntry>();
		private bool _markersOn = true;
		private bool _cycleGroupShown = true;
		private TemplateRowElement _cycleRow;
		private CheckBoxElement _cycleSymbol;

		/// <summary>The pinned Cycle group indicator row's Symbol box changed: the cycle group mark on or off.</summary>
		internal Action<bool> CycleGroupShownChanged { get; set; }

		/// <summary>Whether the pinned Cycle group indicator row's Symbol box is ticked.</summary>
		internal bool CycleGroupShown => this._cycleGroupShown;

		/// <summary>Ticks or unticks the pinned Cycle group indicator row's Symbol box, without raising its Action.</summary>
		internal void SetCycleGroupShown(bool shown)
		{
			this._cycleGroupShown = shown;
			if (this._cycleSymbol != null)
			{
				this.Quietly(() => this._cycleSymbol.Checked = shown);
			}
		}

		/// <summary>A status's Symbol box changed: its name row and the box's value.</summary>
		internal Action<string, bool> StatusSymbolChanged { get; set; }

		/// <summary>A status's Bleed box changed.</summary>
		internal Action<string, bool> StatusBleedChanged { get; set; }

		/// <summary>A status's Bleed color tile was clicked (it opens Select colour): its name row.</summary>
		internal Action<string> StatusBleedColorClicked { get; set; }

		/// <summary>A status moved in the priority order by a drag or Alt+Up / Alt+Down: its name row and its new place.</summary>
		internal Action<string, int> StatusMoved { get; set; }

		/// <summary>A row was selected (its status's name row, or null).</summary>
		internal Action<string> StatusSelected { get; set; }

		/// <summary>The statuses shown, in their order.</summary>
		internal IReadOnlyList<StatusEntry> Entries => this._entries;

		/// <summary>The table's rows, in the statuses' order, the pinned Cycle group indicator row last.</summary>
		internal IReadOnlyList<TemplateRowElement> Rows => this._list.Rows.OfType<TemplateRowElement>().ToList();

		/// <summary>An approved row in the canvas's language, its slots filled and its markers gone (PreviewsPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return TextRuns.StripMarkers(ProfilesPage.Row(key, this.Canvas.Language, args));
		}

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
			// The rows are made again, so a row's box or tile that had the keyboard focus (a Space on it is the edit that brought the rows
			// here) loses it with its row: the same part of the row of the same status takes it again, so the next Tab goes on from there
			(string Row, int Part)? focused = this.FocusedRowPart();
			this.Quietly(() =>
			{
				foreach (ListRowElement row in this._list.Rows.ToList())
				{
					this._list.Remove(row);
				}

				for (int i = 0; i < this._entries.Count; i++)
				{
					this._list.Add(this.MakeRow(i));
				}

				this._list.Add(this.MakeCycleRow());
				this._list.LayoutRows();
				this._list.SelectedIndex = this._entries.FindIndex(e => e.NameRow == selected);
			});

			if (focused is (string rowName, int part))
			{
				Element again = this._list.Rows.FirstOrDefault(row => row.Name == rowName)?.Descendants().ElementAtOrDefault(part);
				if (again != null)
				{
					this.Canvas.FocusElement(again);
				}
			}
		}

		// The row (by its name, which a status keeps) and the place among the row's elements of the element with the keyboard focus, or null
		// when no row's element has it
		private (string Row, int Part)? FocusedRowPart()
		{
			Element focused = this.Canvas.FocusedElement;
			ListRowElement row = focused == null ? null : this._list.Rows.FirstOrDefault(r => r.Descendants().Contains(focused));
			return row == null ? null : (row.Name, row.Descendants().ToList().IndexOf(focused));
		}

		/// <summary>
		/// The statuses in their default order, each box as the drawn rows tick it and each Bleed color tile in its status's own colour, the colour
		/// the drawn rows fill it with (the pictures' sample, README 8.8)
		/// </summary>
		internal static IReadOnlyList<StatusEntry> DrawnStatuses()
		{
			ViewData view = PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView);
			return PreviewsMarkersPage.StatusRows.Select((name, i) =>
			{
				ElementData row = PreviewsMarkersPage.DrawnRow(view, name);
				return new StatusEntry(name, PreviewsMarkersPage.Ticked(row, "c-sy"), PreviewsMarkersPage.Ticked(row, "c-bl"),
					EveOPreview.Configuration.StatusMarkerRows.OwnBleedOf(EveOPreview.Configuration.StatusOrder.DefaultNames[i]));
			}).ToList();
		}

		/// <summary>
		/// The tab greyed while Status markers (Tab 1) is unticked (G17): both cards' controls and the statuses' rows, no row selected; Open
		/// dummy preview and the pinned Cycle group indicator row's Symbol box stay usable
		/// </summary>
		internal void SetMarkersOn(bool on)
		{
			this._markersOn = on;
			// Not the list itself: it stays live (a part is live only while all its parents are: Element.IsLive), so the pinned row's box
			// takes a click; the statuses' rows are greyed one by one (MakeRow)
			foreach (Element control in new Element[] { this._strengthXSlider, this._strengthYSlider, this._pulseSymbolToggle, this._pulseBleedToggle })
			{
				control.Enabled = on;
			}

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

		/// <summary>Turns a Pulse switch on or off by its id, without raising its Action.</summary>
		internal void SetToggle(string key, bool on)
		{
			ToggleElement toggle = this.Find<ToggleElement>(key);
			this.Quietly(() => toggle.On = on);
		}

		/// <summary>The selected status's name row, or null.</summary>
		internal string SelectedStatus => this._list.SelectedIndex >= 0 && this._list.SelectedIndex < this._entries.Count ? this._entries[this._list.SelectedIndex].NameRow : null;

		/// <summary>Moves the selected status one place up (-1) or down (1) among the statuses (G15: Alt+Up / Alt+Down); never the pinned row.</summary>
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
			this._list.SelectionChanged += (sender, e) => this.Raise(() => this.StatusSelected?.Invoke(this.SelectedStatus));
			this._list.RowMoved += (sender, moved) => this.StatusRowMoved(moved.From, moved.To);
			// The scroll bar drawn beside the rows (.st-body .sb: the 930 x 560 page and the wizard's step) is the list's own, which it draws
			// in its right edge: the drawn boxes give up their room (Visible false: FloorFlow), so the rows fill the body and the one live bar
			// stands where the drawn one does, under the header's 12 px gutter; it stays while the list has rows, as drawn (DrawnGutter)
			if (this.Built.Elements.TryGetValue(PreviewsMarkersPage.DrawnBarKey, out Element drawnBar))
			{
				drawnBar.Visible = false;
				this._list.DrawnGutter = true;
			}

			// Named for a screen reader by the labels beside them (README 6): the list by its card's title, the Strength sliders by the card's
			// title and their own X or Y
			this._list.ScreenReaderName = this.Row("886cabafe8");
			this._strengthXSlider.ScreenReaderName = this.Row("724bcbdae1") + " " + this.Row("c032adc1ff");
			this._strengthYSlider.ScreenReaderName = this.Row("724bcbdae1") + " " + this.Row("23eb4d3f41");
			this.Canvas.KeyDown += this.CanvasKeyDown;
			this.SetStatuses(PreviewsMarkersPage.DrawnStatuses());
		}

		// A status row dropped by a drag (the list has moved it already): a drop onto the pinned row takes the last status place, so the
		// pinned row stays last; a drop that leaves the pinned row out of its place (no window rebuilt the rows) shows the rows again
		private void StatusRowMoved(int from, int to)
		{
			int place = Math.Min(to, this._entries.Count - 1);
			if (from < this._entries.Count && place != from)
			{
				this.Raise(() => this.StatusMoved?.Invoke(this._entries[from].NameRow, place));
			}

			if (!ReferenceEquals(this._list.Rows.LastOrDefault(), this._cycleRow))
			{
				ListRowElement selected = this._list.SelectedIndex >= 0 && this._list.SelectedIndex < this._list.Rows.Count ? this._list.Rows[this._list.SelectedIndex] : null;
				string name = selected?.Name.StartsWith(PreviewsMarkersPage.ListKey + ":", StringComparison.Ordinal) == true
					? selected.Name.Substring(PreviewsMarkersPage.ListKey.Length + 1) : null;
				this.SetStatuses(this._entries, name);
			}
		}

		/// <summary>Takes the page's handler off its canvas, before the window builds the page again on the same canvas (a language change).</summary>
		internal void Detach()
		{
			this.Canvas.KeyDown -= this.CanvasKeyDown;
		}

		// Alt+Up / Alt+Down move the selected row once one is selected (G15)
		private void CanvasKeyDown(object sender, System.Windows.Forms.KeyEventArgs e)
		{
			if (e.Alt && (e.KeyCode == System.Windows.Forms.Keys.Up || e.KeyCode == System.Windows.Forms.Keys.Down) && this._list.SelectedIndex >= 0)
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
			ElementData drawn = PreviewsMarkersPage.DrawnRow(this.View, entry.NameRow) ?? PreviewsMarkersPage.DrawnRow(PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView), entry.NameRow);
			RowTemplate template = RowTemplate.OfRow(drawn);
			string name = this.Row(entry.NameRow);
			TemplateRowElement row = new TemplateRowElement(PreviewsMarkersPage.ListKey + ":" + entry.NameRow, name, template, 0, this._texts, this.Canvas.Language)
			{
				Alternate = index % 2 == 1,
				Draggable = this._markersOn,
				Enabled = this._markersOn,
			};
			row.SetText("c-rk/span", (index + 1).ToString(CultureInfo.CurrentCulture));
			PreviewsMarkersPage.NameUndrawn(row, template, entry.NameRow, name);
			CheckBoxElement symbol = row.Part("c-sy/ck") as CheckBoxElement;
			CheckBoxElement bleed = row.Part("c-bl/ck") as CheckBoxElement;
			ColorTileElement colour = row.Parts.OfType<ColorTileElement>().FirstOrDefault();
			if (symbol != null)
			{
				symbol.Checked = entry.Symbol;
				symbol.Enabled = this._markersOn;
				symbol.ScreenReaderName = name + " " + this.Row("3f84ef531f");
				symbol.CheckedChanged += (sender, e) => this.Raise(() => this.StatusSymbolChanged?.Invoke(entry.NameRow, symbol.Checked));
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

		// The pinned Cycle group indicator row below the statuses, as the 1280 x 800 stand-in draws it ("—" for its rank, Bleed and Bleed
		// color): never dragged, shaded by its place after the statuses, its Symbol box the cycle group mark's switch, usable also while
		// Status markers is off (the mark is no status marker)
		private TemplateRowElement MakeCycleRow()
		{
			ElementData drawn = PreviewsMarkersPage.DrawnRow(this.View, PreviewsMarkersPage.CycleRow) ?? PreviewsMarkersPage.DrawnRow(PreviewsMarkersPage.Data.View(PreviewsMarkersPage.AllRowsView), PreviewsMarkersPage.CycleRow);
			string name = this.Row(PreviewsMarkersPage.CycleRow);
			this._cycleRow = new TemplateRowElement(PreviewsMarkersPage.ListKey + ":" + PreviewsMarkersPage.CycleRow, name, RowTemplate.OfRow(drawn), 0, this._texts, this.Canvas.Language)
			{
				Alternate = this._entries.Count % 2 == 1,
				Draggable = false,
			};
			this._cycleSymbol = this._cycleRow.Part("c-sy/ck") as CheckBoxElement;
			CheckBoxElement symbol = this._cycleSymbol;
			if (symbol != null)
			{
				symbol.Checked = this._cycleGroupShown;
				symbol.Enabled = true;
				symbol.ScreenReaderName = name + " " + this.Row("3f84ef531f");
				symbol.CheckedChanged += (sender, e) => this.Raise(() =>
				{
					this._cycleGroupShown = symbol.Checked;
					this.CycleGroupShownChanged?.Invoke(symbol.Checked);
				});
			}

			return this._cycleRow;
		}

		// The drawn row of a status in a view (its name's text key), a status no drawing draws in the copy of the drawn row it is shown in
		// (UndrawnRow), or null where the view draws none
		private static ElementData DrawnRow(ViewData view, string nameRow)
		{
			ElementData list = view.Elements.FirstOrDefault(e => e.Key == PreviewsMarkersPage.ListKey);
			return list?.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.ListRow)
				&& d.Descendants().Any(p => p.Text != null && p.Text.Key == nameRow)) ?? PreviewsMarkersPage.UndrawnRow(view, nameRow);
		}

		// Whether a drawn row's box in a column (c-sy, c-bl) is drawn ticked
		private static bool Ticked(ElementData row, string column)
		{
			ElementData cell = row?.Descendants().FirstOrDefault(d => d.Key.StartsWith(column, StringComparison.Ordinal));
			return cell != null && cell.Descendants().Any(d => d.State != null && d.State.Contains("Checked", StringComparison.Ordinal));
		}
	}
}
