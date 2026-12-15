using System;
using System.Collections.Generic;
using System.IO;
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
	/// the mode draws (Off: every row greyed, the Button size row with it, D29; Hotkey only: Reset position greyed with "Hidden" beside it,
	/// excerpt-2, D30; On: the empty spawn slot and its hint, D14, D15), the sizes' "{0}%", the Page list's three entries (D21), the refusal
	/// lines under the key boxes (T7, D44, D45: at most one per card), the bars' screen-reader names (D55)
	/// </summary>
	internal sealed partial class IntelPage
	{
		/// <summary>
		/// The record of 01's capture-refusal line (its excerpt-3: the kmsg.err line in its padded box), embedded beside the pages' layout data
		/// under a name LayoutData.Pages doesn't list, so 01 is no built page until its own task (EVE-O-Preview.csproj)
		/// </summary>
		internal const string DonorResource = "EveOPreview.Windowless.Donors.01-general.layout.json";

		// The rows of D44's family: what holds a refused key, and the line for a key another program holds (D45) and a refused mouse button
		internal const string HeldRow = "d73c85b6a1";
		internal const string MouseRow = "fedf310e14";

		// The page's Off option (opt:e3de5ab0ca), drawn in its Off look while chosen (excerpt-1's .opt.sel-off)
		private const int OffOption = (int)IntelMode.Off;

		// The rows 4a9fccb92f, e0ec711451 and a636f5a846 of the Page list, in DotlanTargets.Pages' order (D21)
		private static readonly string[] PageRows = { "4a9fccb92f", "e0ec711451", "a636f5a846" };

		private static ElementData _refusalLine;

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
			this.ShowSizes();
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
			this.ShowSizes();
			this.ShowStates();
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
		/// The states each card's mode draws (D29, D30, D15): Off greys every row, the Button size row and its slider included; Hotkey only greys
		/// Reset position and shows "Hidden" beside it; Off and Hotkey only hide the spawn slot and its hint, which On shows. The window calls it
		/// before it hands a mode on, so the slot's place is the new mode's
		/// </summary>
		internal void ShowStates()
		{
			foreach (Card card in new[] { this._intel, this._dotlan })
			{
				IntelMode mode = (IntelMode)card.Bar.SelectedIndex;
				foreach (string row in card.Rows)
				{
					bool enabled = mode == IntelMode.On || (mode == IntelMode.HotkeyOnly && row != card.ResetRow);
					this.EnableRow(row, enabled);
				}

				card.Slot.Visible = mode == IntelMode.On;
				card.Hint.Visible = mode == IntelMode.On;
				card.Hidden.Visible = mode == IntelMode.HotkeyOnly;
			}
		}

		// The sizes' "{0}%" (1200f20674) from their sliders
		private void ShowSizes()
		{
			foreach (Card card in new[] { this._intel, this._dotlan })
			{
				this.Canvas.SetNodeText(card.SizeValue, this.Row("1200f20674", card.Size.Position.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			}
		}

		private partial void Bound()
		{
			this._intel = new Card(this._intelModeSegmented, new[] { "frow#0", "frow#1", "frow#2" }, "frow#1", this._intelSizeSlider, "sl-val#0")
			{
				Slot = this.Find<Element>("spawn-slot#0"),
				SlotIcon = this.Find<Element>("svg#11"),
				Hint = this.Find<Element>("hint.mut:94a45dcf2f#0"),
			};
			this._dotlan = new Card(this._dotlanModeSegmented, new[] { "frow#3", "frow#4", "frow#5", "frow#6", "frow#7" }, "frow#6", this._dotlanSizeSlider, "sl-val#1")
			{
				Slot = this.Find<Element>("spawn-slot#1"),
				SlotIcon = this.Find<Element>("svg#14"),
				Hint = this.Find<Element>("hint.mut:94a45dcf2f#1"),
			};

			// The bars: Off in its Off look while chosen (excerpt-1), named for a screen reader by their approved rows (D55)
			this._intelModeSegmented.OffIndex = IntelPage.OffOption;
			this._dotlanModeSegmented.OffIndex = IntelPage.OffOption;
			this._intelModeSegmented.ScreenReaderName = this.Row("9de7d5f01b");
			this._dotlanModeSegmented.ScreenReaderName = this.Row("df392ef6fd");

			// The sizes: 50 to 300 in steps of 10, an arrow key a step (D17, D28, D43, D51)
			foreach (SliderElement slider in new[] { this._intelSizeSlider, this._dotlanSizeSlider })
			{
				this.Quietly(() =>
				{
					slider.Maximum = ThumbnailLimits.IntelButtonScalePercentMax;
					slider.Minimum = ThumbnailLimits.IntelButtonScalePercentMin;
					slider.SmallStep = ThumbnailLimits.IntelButtonScalePercentStep;
				});
				slider.PositionChanged += (sender, e) => this.ShowSizes();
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
			this.ShowSizes();
			this.ShowStates();
		}

		// "Hidden" beside each Reset position (excerpt-2's hint.mut:d4c2792a72, D18, D26) and the refusal lines under the key boxes (01's
		// excerpt-3, T7): put on the page hidden (PageFromData.Attach), shown by the states that draw them
		private void AttachStateLines()
		{
			ElementData hidden = IntelPage.Data.View("excerpt-2").Elements.First(e => e.Key == "hint.mut:d4c2792a72");
			this._intel.Hidden = PageFromData.Attach(this.Canvas, this.Built, hidden, "fv#1", "btn@a0756961de#0");
			this._dotlan.Hidden = PageFromData.Attach(this.Canvas, this.Built, hidden, "fv#5", "btn@a0756961de#1");

			ElementData line = IntelPage.RefusalLine;
			this._intel.Keys.Add(this.NewKeyRow(IntelHotkeyBox.Paste, this._intelHotkeyKeyBox, PageFromData.Attach(this.Canvas, this.Built, line, "ctrl-col#0", "frow#0")));
			this._dotlan.Keys.Add(this.NewKeyRow(IntelHotkeyBox.CurrentSystem, this._dotlanSystemHotkeyKeyBox, PageFromData.Attach(this.Canvas, this.Built, line, "ctrl-col#1", "frow#4")));
			this._dotlan.Keys.Add(this.NewKeyRow(IntelHotkeyBox.CopiedName, this._dotlanClipboardHotkeyKeyBox, PageFromData.Attach(this.Canvas, this.Built, line, "ctrl-col#1", "frow#5")));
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
			key.Box.MouseButtonRefused += (sender, e) => this.ShowRefusal(box, this.Row(IntelPage.MouseRow));
			return new KeyRow(box, key, line);
		}

		// The disabled looks the states draw: the rows' labels in .frow.dis .fl's colour (excerpt-1, the same on every row of both cards, as
		// item 30 approved for the Dotlan card), and both Reset position buttons in excerpt-2's btn.dis (item 30)
		private void TakeDisabledLooks()
		{
			PageFromData.TakeDisabledLooks(this.Canvas, this.Built, IntelPage.Data.View("excerpt-1"));
			Token? ink = ((LabelElement)this.Built.Elements["fl:e659cdd9f0"]).DisabledInk;
			foreach (LabelElement label in this._intel.Rows.Concat(this._dotlan.Rows).SelectMany(this.RowElements).OfType<LabelElement>()
				.Where(l => l.Name.StartsWith("fl:", StringComparison.Ordinal)))
			{
				label.DisabledInk = ink;
			}

			ElementData greyed = IntelPage.Data.View("excerpt-2").Elements.First(e => e.Key == "btn@d4c2792a72");
			PageFromData.TakeDisabledLook(this._intelResetButton, greyed);
			PageFromData.TakeDisabledLook(this._dotlanResetButton, greyed);

			// the Page list greyed in the specimen's .cmb.dis look (the page wins over 00-shared)
			ElementData greyedList = IntelPage.Data.View("specimen").Elements.First(e => e.Kind == nameof(ElementKind.DropDown) && e.State == nameof(ElementStates.Disabled));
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

		// 01's capture-refusal line: excerpt-3's padded box round its kmsg.err line, read once from the embedded record
		private static ElementData RefusalLine
		{
			get
			{
				if (IntelPage._refusalLine == null)
				{
					using (Stream stream = typeof(IntelPage).Assembly.GetManifestResourceStream(IntelPage.DonorResource)
						?? throw new InvalidOperationException("EVE-O embeds no " + IntelPage.DonorResource))
					using (StreamReader reader = new StreamReader(stream))
					{
						ViewData excerpt3 = LayoutData.Parse(reader.ReadToEnd()).View("excerpt-3");
						IntelPage._refusalLine = excerpt3.Elements.First(e => e.Children.Count == 1 && e.Children[0].Key == "kmsg.err:" + IntelPage.HeldRow);
					}
				}

				return IntelPage._refusalLine;
			}
		}

		// A card's parts the states change
		private sealed class Card
		{
			internal Card(SegmentedElement bar, string[] rows, string resetRow, SliderElement size, string sizeValue)
			{
				this.Bar = bar;
				this.Rows = rows;
				this.ResetRow = resetRow;
				this.Size = size;
				this.SizeValue = sizeValue;
			}

			internal SegmentedElement Bar { get; }

			internal string[] Rows { get; }

			internal string ResetRow { get; }

			internal SliderElement Size { get; }

			internal string SizeValue { get; }

			internal Element Slot { get; set; }

			internal Element SlotIcon { get; set; }

			internal Element Hint { get; set; }

			internal Element Hidden { get; set; }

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
