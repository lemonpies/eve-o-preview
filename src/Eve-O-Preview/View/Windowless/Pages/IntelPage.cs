using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// A card's mode on its segmented bar (05 D9, D20): Off is the feature off with its hide setting kept, On is the feature on and drawn,
	/// Hotkey only is the feature on and not drawn; the bar's options in this order
	/// </summary>
	internal enum IntelMode
	{
		Off = 0,
		On = 1,
		HotkeyOnly = 2,
	}

	/// <summary>
	/// The 05 Intel page's own rules (the hand half of page_code_gen.py's IntelPage, README 9.15): each card's mode on its bar and the states
	/// the mode draws (Off: every row greyed, the Button size row with it, excerpt-1, D29; Hotkey only: the Button size row greyed, excerpt-2;
	/// On: the empty spawn slot beside Button size, 1263e), the shared bar under both cards (1263e: its box and Reset positions greyed while
	/// neither card is On), the Page list's three entries (D21), the refusal lines under the key boxes (T7, D44, D45: at most one per card),
	/// the bars' screen-reader names (D55)
	/// </summary>
	internal sealed partial class IntelPage
	{
		/// <summary>
		/// The record of 01's capture-refusal line (its excerpt-3: the kmsg.err line in its padded box), the General page's own
		/// </summary>
		internal const string DonorRecord = GeneralPage.DataName;

		// The rows of D44's family: what holds a refused key, and the line for a key another program holds (D45) and a refused mouse button
		internal const string HeldRow = "d73c85b6a1";
		internal const string MouseRow = "fedf310e14";

		// The page's Off option (opt:e3de5ab0ca), drawn in its Off look while chosen (excerpt-1's .opt.sel-off)
		private const int OffOption = (int)IntelMode.Off;

		// The rows 4a9fccb92f, e0ec711451 and a636f5a846 of the Page list, in DotlanTargets.Pages' order (D21)
		internal static readonly string[] PageRows = { "4a9fccb92f", "e0ec711451", "a636f5a846" };

		private Card _intel;
		private Card _dotlan;

		/// <summary>The Intel card's mode, as its bar shows it.</summary>
		internal IntelMode IntelMode => (IntelMode)this._intelModeSegmented.SelectedIndex;

		/// <summary>The Dotlan card's mode, as its bar shows it.</summary>
		internal IntelMode DotlanMode => (IntelMode)this._dotlanModeSegmented.SelectedIndex;

		/// <summary>The Page list's page (D21: System 0, Region 1, Constellation 7).</summary>
		internal DotlanPage DotlanPage => IntelPage.PageAt(this._dotlanPageDropDown.SelectedIndex);

		/// <summary>The page of a Page list row, in DotlanTargets.Pages' order (System for none).</summary>
		internal static DotlanPage PageAt(int index)
		{
			return index >= 0 && index < DotlanTargets.Pages.Count ? DotlanTargets.Pages[index] : DotlanPage.System;
		}

		/// <summary>The Page list's row of a page (-1 for a page it doesn't list).</summary>
		internal static int IndexOfPage(DotlanPage page)
		{
			return DotlanTargets.Pages.ToList().IndexOf(page);
		}

		/// <summary>The Intel card's values, as the presenter has them, without raising the page's Actions.</summary>
		internal void ShowIntel(IntelMode mode, Keys paste, int sizePercent)
		{
			this.Quietly(() =>
			{
				this._intelModeSegmented.SelectedIndex = (int)mode;
				this._intelHotkeyKeyBox.Hotkey = paste;
				this._intelSizeSlider.Position = sizePercent;
			});
			this.ShowStates();
		}

		/// <summary>The Dotlan card's values, as the presenter has them, without raising the page's Actions.</summary>
		internal void ShowDotlan(IntelMode mode, DotlanPage page, Keys system, Keys clipboard, int sizePercent)
		{
			this.Quietly(() =>
			{
				this._dotlanModeSegmented.SelectedIndex = (int)mode;
				this._dotlanPageDropDown.SelectedIndex = IntelPage.IndexOfPage(page);
				this._dotlanSystemHotkeyKeyBox.Hotkey = system;
				this._dotlanClipboardHotkeyKeyBox.Hotkey = clipboard;
				this._dotlanSizeSlider.Position = sizePercent;
			});
			this.ShowStates();
		}

		/// <summary>The shared bar's box (1263e), as the presenter has it, without raising the page's Actions.</summary>
		internal void SetOnlyShowWhenFocused(bool value)
		{
			this.Quietly(() => this._onlyShowWhenFocusedCheckBox.Checked = value);
		}

		/// <summary>
		/// The spawn slots as the live window draws them: empty (C2: the 22 px icon in the slot is the pictures' sample; the button is its
		/// own window, put on the slot)
		/// </summary>
		internal void DrawSlotsEmpty()
		{
			this._intel.SlotIcon.Visible = false;
			this._dotlan.SlotIcon.Visible = false;
		}

		/// <summary>A card's spawn slot in logical px while the page shows it (On), or null (D13, D26).</summary>
		internal System.Drawing.RectangleF? SlotBounds(bool dotlan)
		{
			this.Canvas.FlushLayout();
			Element slot = (dotlan ? this._dotlan : this._intel).Slot;
			return slot.IsShown ? slot.Bounds : (System.Drawing.RectangleF?)null;
		}

		/// <summary>
		/// A key refused at its capture (D44): the reason line under its box, the card's only line (an earlier one on the card goes). It stays
		/// until a capture starts on a box of the card, the page is left or the profile switches (ClearRefusals)
		/// </summary>
		internal void ShowRefusal(IntelHotkeyBox box, string text)
		{
			Card card = this.CardOf(box);
			card.Refusal = (box, text);
			this.ShowLines(card);
		}

		/// <summary>Every capture refusal line goes (the page left, the profile switched); a held key's line stays while it is held.</summary>
		internal void ClearRefusals()
		{
			foreach (Card card in new[] { this._intel, this._dotlan })
			{
				card.Refusal = null;
				this.ShowLines(card);
			}
		}

		/// <summary>
		/// The keys another program holds at the last registration (D45): each held box takes the refused look, and its card one reason line
		/// under its first held box while no capture refusal shows there
		/// </summary>
		internal void SetHeld(IReadOnlyCollection<IntelHotkeyBox> held)
		{
			foreach (Card card in new[] { this._intel, this._dotlan })
			{
				foreach (KeyRow row in card.Keys)
				{
					row.Held = held.Contains(row.Box);
					row.Key.Refused = row.Held;
				}

				this.ShowLines(card);
			}
		}

		/// <summary>The text of the refusal line under a key box shown now, or null.</summary>
		internal string LineShown(IntelHotkeyBox box)
		{
			KeyRow row = this.CardOf(box).Keys.First(k => k.Box == box);
			return row.Line.Visible ? row.Shown : null;
		}

		/// <summary>A refusal line came, went or took another text (the window gives back the height it grew by for one, D45b).</summary>
		internal Action LinesChanged { get; set; }

		/// <summary>A settings-search hit (D48): the control of the setting takes the keyboard focus.</summary>
		internal void FocusSearchHit(string controlName)
		{
			Element hit = this.Built.Elements.TryGetValue(controlName, out Element found) ? found : null;
			if (hit != null)
			{
				this.Canvas.FocusElement(hit);
			}
		}

		/// <summary>
		/// An approved row in the canvas's language, its slots filled (ProfilesPage.Row: English's stands in where the language's is missing)
		/// </summary>
		internal string Row(string key, params string[] args)
		{
			return ProfilesPage.Row(key, this.Canvas.Language, args);
		}

		/// <summary>
		/// The states the cards' bars show now (ShowModes). The window calls it before it hands a mode on, so the slot's place is the new mode's
		/// </summary>
		internal void ShowStates()
		{
			this.ShowModes(this.IntelMode, this.DotlanMode);
		}

		/// <summary>
		/// The states each card's mode draws: Off greys every row, the Button size row and its slider included (excerpt-1, D29); Hotkey only
		/// greys the Button size row (excerpt-2); On shows the spawn slot beside Button size, which Off and Hotkey only hide (1263e). The shared
		/// bar's box and Reset positions are greyed while neither card is On, and take the clicks while either is (1263e)
		/// </summary>
		internal void ShowModes(IntelMode intel, IntelMode dotlan)
		{
			foreach ((Card card, IntelMode mode) in new[] { (this._intel, intel), (this._dotlan, dotlan) })
			{
				foreach (string row in card.Rows)
				{
					bool enabled = mode == IntelMode.On || (mode == IntelMode.HotkeyOnly && row != card.SizeRow);
					this.EnableRow(row, enabled);
				}

				card.Slot.Visible = mode == IntelMode.On;
			}

			bool anyOn = intel == IntelMode.On || dotlan == IntelMode.On;
			this._onlyShowWhenFocusedCheckBox.Enabled = anyOn;
			this._resetPositionsButton.Enabled = anyOn;
		}

		private partial void Bound()
		{
			this._intel = new Card(new[] { "frow#0", "frow#1" }, "frow#1")
			{
				Slot = this.Find<Element>("spawn-slot#0"),
				SlotIcon = this.Find<Element>("svg#10"),
			};
			this._dotlan = new Card(new[] { "frow#2", "frow#3", "frow#4", "frow#5" }, "frow#5")
			{
				Slot = this.Find<Element>("spawn-slot#1"),
				SlotIcon = this.Find<Element>("svg#12"),
			};

			// The bars: Off in its Off look while chosen (excerpt-1), named for a screen reader by their approved rows (D55)
			this._intelModeSegmented.OffIndex = IntelPage.OffOption;
			this._dotlanModeSegmented.OffIndex = IntelPage.OffOption;
			this._intelModeSegmented.ScreenReaderName = this.Row("ea2d343692");
			this._dotlanModeSegmented.ScreenReaderName = this.Row("92ad6ab3be");
			// The key boxes, the sliders and the Page list, named by the labels beside them (README 6): Paste hotkey, Current system hotkey,
			// Copied name hotkey, Button size and Page
			this._intelHotkeyKeyBox.ScreenReaderName = this.Row("e659cdd9f0");
			this._dotlanSystemHotkeyKeyBox.ScreenReaderName = this.Row("cb16d2ed81");
			this._dotlanClipboardHotkeyKeyBox.ScreenReaderName = this.Row("f9d6c5cfc6");
			this._intelSizeSlider.ScreenReaderName = this.Row("6779b6807d");
			this._dotlanSizeSlider.ScreenReaderName = this.Row("6779b6807d");
			this._dotlanPageDropDown.ScreenReaderName = this.Row("fb06270f7c");

			// The sizes: 50 to 300 in steps of 10, an arrow key a step (D17, D28, D43, D51)
			foreach (SliderElement slider in new[] { this._intelSizeSlider, this._dotlanSizeSlider })
			{
				this.Quietly(() =>
				{
					slider.Maximum = ThumbnailLimits.IntelButtonScalePercentMax;
					slider.Minimum = ThumbnailLimits.IntelButtonScalePercentMin;
					slider.SmallStep = ThumbnailLimits.IntelButtonScalePercentStep;
				});
			}

			// The Page list: its three entries in the canvas's language (D21)
			this.Quietly(() =>
			{
				int drawn = this._dotlanPageDropDown.SelectedIndex;
				this._dotlanPageDropDown.SetItems(IntelPage.PageRows.Select(row => new DropDownItem(this.Row(row))));
				this._dotlanPageDropDown.SelectedIndex = Math.Max(0, drawn);
			});

			this.AttachStateLines();
			this.TakeDisabledLooks();
			this._intelModeSegmented.SelectionChanged += (sender, e) => this.ShowStates();
			this._dotlanModeSegmented.SelectionChanged += (sender, e) => this.ShowStates();
			this.ShowStates();
		}

		// The refusal lines under the key boxes (01's excerpt-3, T7): put on the page hidden (PageFromData.Attach), shown by the states that
		// draw them
		private void AttachStateLines()
		{
			this._intel.Keys.Add(this.NewKeyRow(IntelHotkeyBox.Paste, this._intelHotkeyKeyBox, this.AttachLine("ctrl-col#0", "frow#0")));
			this._dotlan.Keys.Add(this.NewKeyRow(IntelHotkeyBox.CurrentSystem, this._dotlanSystemHotkeyKeyBox, this.AttachLine("ctrl-col#1", "frow#3")));
			this._dotlan.Keys.Add(this.NewKeyRow(IntelHotkeyBox.CopiedName, this._dotlanClipboardHotkeyKeyBox, this.AttachLine("ctrl-col#1", "frow#4")));
		}

		// The line after a row of a card's column, in the room every page gives one (the wizard's column has a smaller gap than the page's)
		private Element AttachLine(string column, string row)
		{
			ElementData field = this.View.Elements.First(e => e.Key == row);
			ElementData line = ViewStates.Copy(IntelPage.RefusalLine);
			line.Margin = GlobalKeyLines.MarginsAfter(field, field.Parent);
			return PageFromData.Attach(this.Canvas, this.Built, line, column, row);
		}

		// A key box with its line: a capture started on it clears its card's capture refusal (D44), and a refused left or right mouse
		// button shows fedf310e14 under it
		private KeyRow NewKeyRow(IntelHotkeyBox box, KeyBoxElement key, Element line)
		{
			key.Box.CaptureStarted += (sender, e) =>
			{
				Card card = this.CardOf(box);
				if (card.Refusal != null)
				{
					card.Refusal = null;
					this.ShowLines(card);
				}
			};
			key.KeyTaken += (sender, e) =>
			{
				Card card = this.CardOf(box);
				if (card.Refusal?.Box == box)
				{
					card.Refusal = null;
					this.ShowLines(card);
				}
			};
			key.Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(box, this.Row(IntelPage.MouseRow));
			return new KeyRow(box, key, line);
		}

		// The disabled looks the states draw: the rows' labels in .frow.dis .fl's colour (excerpt-1, the same on every row of both cards, as
		// item 30 approved for the Dotlan card), and Reset positions in the specimen's btn.dis
		private void TakeDisabledLooks()
		{
			PageFromData.TakeDisabledLooks(this.Canvas, this.Built, IntelPage.Data.View("excerpt-1"));
			Token? ink = ((LabelElement)this.Built.Elements["fl:e659cdd9f0#0"]).DisabledInk;
			foreach (LabelElement label in this._intel.Rows.Concat(this._dotlan.Rows).SelectMany(this.RowElements).OfType<LabelElement>()
				.Where(l => l.Name.StartsWith("fl:", StringComparison.Ordinal)))
			{
				label.DisabledInk = ink;
			}

			ViewData specimen = IntelPage.Data.View("specimen");
			ElementData greyed = specimen.Elements.First(e => e.Kind == nameof(ElementKind.Button) && e.State == nameof(ElementStates.Disabled));
			PageFromData.TakeDisabledLook(this._resetPositionsButton, greyed);

			// the Page list greyed in the specimen's .cmb.dis look (the page wins over 00-shared)
			ElementData greyedList = specimen.Elements.First(e => e.Kind == nameof(ElementKind.DropDown) && e.State == nameof(ElementStates.Disabled));
			PageFromData.TakeDisabledLook(this._dotlanPageDropDown, greyedList);
		}

		// Every element built in a form row (its label, its controls, the "Hidden" put in it), enabled or greyed as one (.frow.dis)
		private void EnableRow(string row, bool enabled)
		{
			foreach (Element element in this.RowElements(row))
			{
				element.Enabled = enabled;
			}
		}

		private IEnumerable<Element> RowElements(string row)
		{
			ViewData laid = this.Canvas.LayoutView;
			foreach (ElementData node in laid.Elements.First(e => e.Key == row).Descendants().Skip(1))
			{
				if (this.Built.Elements.TryGetValue(node.Key, out Element element))
				{
					yield return element;
				}
			}
		}

		// A card's one line: its capture refusal under the box refused, else the first held box's reason; the rest hidden
		private void ShowLines(Card card)
		{
			KeyRow shown = null;
			string text = null;
			if (card.Refusal is (IntelHotkeyBox box, string refusal))
			{
				shown = card.Keys.First(k => k.Box == box);
				text = refusal;
			}
			else if (card.Keys.FirstOrDefault(k => k.Held) is KeyRow held)
			{
				shown = held;
				text = this.Row(IntelPage.HeldRow, HotkeyDisplay.Format(held.Key.Hotkey));
			}

			bool changed = false;
			foreach (KeyRow row in card.Keys)
			{
				string now = (row == shown) ? text : null;
				if (now != null && now != row.Shown)
				{
					this.Canvas.SetNodeText(row.Line.Children[0].Name, now);
				}

				changed |= now != row.Shown;
				row.Shown = now;
				row.Line.Visible = now != null;
			}

			if (changed)
			{
				this.LinesChanged?.Invoke();
			}
		}

		private Card CardOf(IntelHotkeyBox box)
		{
			return box == IntelHotkeyBox.Paste ? this._intel : this._dotlan;
		}

		// 01's capture-refusal line: excerpt-3's padded box round its kmsg.err line, from the General page's shared record (not a second read
		// of it beside the page's; no static copy, which would keep that record past its release)
		private static ElementData RefusalLine
		{
			get
			{
				ViewData excerpt3 = LayoutData.Load(IntelPage.DonorRecord).View("excerpt-3");
				return excerpt3.Elements.First(e => e.Children.Count == 1 && e.Children[0].Key == "kmsg.err:" + IntelPage.HeldRow);
			}
		}

		// A card's parts the states change
		private sealed class Card
		{
			internal Card(string[] rows, string sizeRow)
			{
				this.Rows = rows;
				this.SizeRow = sizeRow;
			}

			internal string[] Rows { get; }

			// The Button size row, which Hotkey only greys (excerpt-2)
			internal string SizeRow { get; }

			internal Element Slot { get; set; }

			internal Element SlotIcon { get; set; }

			internal List<KeyRow> Keys { get; } = new List<KeyRow>();

			internal (IntelHotkeyBox Box, string Text)? Refusal { get; set; }
		}

		// A key box, its refusal line and whether another program holds its key
		private sealed class KeyRow
		{
			internal KeyRow(IntelHotkeyBox box, KeyBoxElement key, Element line)
			{
				this.Box = box;
				this.Key = key;
				this.Line = line;
			}

			internal IntelHotkeyBox Box { get; }

			internal KeyBoxElement Key { get; }

			internal Element Line { get; }

			internal bool Held { get; set; }

			// The text of its line shown now, or null
			internal string Shown { get; set; }
		}
	}
}
