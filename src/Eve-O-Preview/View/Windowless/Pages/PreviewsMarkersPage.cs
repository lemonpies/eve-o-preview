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
	/// The 02 Previews page's Tab 2, Status markers (the hand half of page_code_gen.py's PreviewsMarkersPage, README 9.15): the 14 statuses in
	/// one priority order (G5), each row built from its status's own drawn row (its symbol tile as drawn; ISK counter and Ratting idle are drawn
	/// by the 1280 x 800 stand-in only), shaded by its place, with its rank, its Symbol and Bleed boxes, its Bleed color tile (G11) and its move pair
	/// (G12: the first row's up and the last row's down greyed), and the whole tab greyed while Status markers is off (G17). The page keeps no
	/// setting: the window gives it the statuses and hands its edits on
	/// </summary>
	internal sealed partial class PreviewsMarkersPage
	{
		/// <summary>The 14 statuses' name rows in their default priority order (G5).</summary>
		internal static readonly string[] StatusRows =
		{
			"f040e709aa", "1709e7228d", "184b9c0287", "55e113ba2d", "771e05f27b", "a3dedcfe24", "8d9a24985e", "8fe618ad85", "8c90653a4e",
			"dd139a3416", "1bc3efed07", "aa475bd2db", "43089e2985", "2bffb3b67c",
		};

		/// <summary>The ISK counter's name row: its row has no symbol tile ("—", G9).</summary>
		internal const string IskCounterRow = "43089e2985";

		// The Bleed color tile's screen-reader name after the row's status name: "Bleed color" (G11)
		internal const string BleedColorRow = "02b4a1a16e";

		// The move pair's screen-reader names: "Move {0} up" / "Move {0} down" with the row's status name
		internal const string MoveUpRow = "74beb0de8d";
		internal const string MoveDownRow = "fac319ea55";

		// The view whose drawn rows stand for the two statuses the page view doesn't reach (all 14 show at 1280 x 800)
		private const string AllRowsView = "standin";
		private const string ListKey = "st-rows";

		private ListBoxElement _list;
		private List<StatusEntry> _entries = new List<StatusEntry>();
		private bool _markersOn = true;

		/// <summary>A status's Symbol box changed: its name row and the box's value.</summary>
		internal Action<string, bool> StatusSymbolChanged { get; set; }

		/// <summary>A status's Bleed box changed.</summary>
		internal Action<string, bool> StatusBleedChanged { get; set; }

		/// <summary>A status's Bleed color tile was clicked (it opens Select colour): its name row.</summary>
		internal Action<string> StatusBleedColorClicked { get; set; }

		/// <summary>A status moved in the priority order by its move pair or a drag: its name row and its new place.</summary>
		internal Action<string, int> StatusMoved { get; set; }

		/// <summary>A row was selected (its status's name row, or null).</summary>
		internal Action<string> StatusSelected { get; set; }

		/// <summary>The statuses shown, in their order.</summary>
		internal IReadOnlyList<StatusEntry> Entries => this._entries;

		/// <summary>The table's rows, in the statuses' order.</summary>
		internal IReadOnlyList<TemplateRowElement> Rows => this._list.Rows.OfType<TemplateRowElement>().ToList();

		/// <summary>An approved row in the canvas's language, its slots filled and its markers gone (PreviewsPage.Row).</summary>
		internal string Row(string key, params string[] args)
		{
			return System.Text.RegularExpressions.Regex.Replace(ProfilesPage.Row(key, this.Canvas.Language, args), @"\{/?\d+/?\}", string.Empty);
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

				this._list.LayoutRows();
				this._list.SelectedIndex = this._entries.FindIndex(e => e.NameRow == selected);
			});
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
		/// The tab greyed while Status markers (Tab 1) is unticked (G17): both cards' controls and rows, no row selected; Open dummy preview stays
		/// usable
		/// </summary>
		internal void SetMarkersOn(bool on)
		{
			this._markersOn = on;
			foreach (Element control in new Element[] { this._strengthXSlider, this._strengthYSlider, this._pulseSymbolToggle, this._pulseBleedToggle, this._list })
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

		/// <summary>Moves the selected status one place up (-1) or down (1), as its move pair does (G12, G15: Alt+Up / Alt+Down).</summary>
		internal void MoveSelected(int offset)
		{
			int index = this._list.SelectedIndex;
			int to = index + offset;
			if (index >= 0 && to >= 0 && to < this._entries.Count)
			{
				this.Raise(() => this.StatusMoved?.Invoke(this._entries[index].NameRow, to));
			}
		}

		private partial void Bound()
		{
			this._list = this.Find<ListBoxElement>(PreviewsMarkersPage.ListKey);
			this._list.ReorderByDrag = true;
			this._list.SelectionChanged += (sender, e) => this.Raise(() => this.StatusSelected?.Invoke(this.SelectedStatus));
			this._list.RowMoved += (sender, moved) => this.Raise(() => this.StatusMoved?.Invoke(this._entries[moved.From].NameRow, moved.To));
			this.Canvas.KeyDown += this.CanvasKeyDown;
			this.SetStatuses(PreviewsMarkersPage.DrawnStatuses());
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

		// A status's row: its own drawn row's look, shaded by its place, its rank, its boxes, its Bleed color and its move pair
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
			};
			row.SetText("c-rk/span", (index + 1).ToString(CultureInfo.CurrentCulture));
			CheckBoxElement symbol = row.Part("c-sy/ck") as CheckBoxElement;
			CheckBoxElement bleed = row.Part("c-bl/ck") as CheckBoxElement;
			ColorTileElement colour = row.Parts.OfType<ColorTileElement>().FirstOrDefault();
			ButtonElement[] moves = row.Parts.OfType<ButtonElement>().ToArray();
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

			if (moves.Length == 2)
			{
				moves[0].Enabled = this._markersOn && index > 0;
				moves[1].Enabled = this._markersOn && index < this._entries.Count - 1;
				moves[0].ScreenReaderName = this.Row(PreviewsMarkersPage.MoveUpRow, name);
				moves[1].ScreenReaderName = this.Row(PreviewsMarkersPage.MoveDownRow, name);
				moves[0].Clicked += (sender, e) => this.Raise(() => this.StatusMoved?.Invoke(entry.NameRow, index - 1));
				moves[1].Clicked += (sender, e) => this.Raise(() => this.StatusMoved?.Invoke(entry.NameRow, index + 1));
			}

			return row;
		}

		// The drawn row of a status in a view (its name's text key), or null where the view draws none
		private static ElementData DrawnRow(ViewData view, string nameRow)
		{
			ElementData list = view.Elements.FirstOrDefault(e => e.Key == PreviewsMarkersPage.ListKey);
			return list?.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.ListRow)
				&& d.Descendants().Any(p => p.Text != null && p.Text.Key == nameRow));
		}

		// Whether a drawn row's box in a column (c-sy, c-bl) is drawn ticked
		private static bool Ticked(ElementData row, string column)
		{
			ElementData cell = row?.Descendants().FirstOrDefault(d => d.Key.StartsWith(column, StringComparison.Ordinal));
			return cell != null && cell.Descendants().Any(d => d.State != null && d.State.Contains("Checked", StringComparison.Ordinal));
		}
	}
}
