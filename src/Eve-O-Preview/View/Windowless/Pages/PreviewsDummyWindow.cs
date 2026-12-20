using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Services;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Dummy preview window's own rules (the hand half of page_code_gen.py's PreviewsDummyWindow, README 9.15): it is built from the view it
	/// is given (each drawn state from its own view), and shows its chips' states through its own behaviour: a chip on shows its status's
	/// symbol in the symbol block, in priority order (E1i), and the canvas shows the bleed of the highest-priority chip on that has one; a chip
	/// off hides its symbol. A symbol the view doesn't draw is put in the block from the drawing that does (a Dummy view of the record, else
	/// Tab 2's slot of its status at the Dummy's slot size) the first time its chip goes on. The window keeps no setting: the page gives it the
	/// chips and the places of the parts, and the window the live look of each status's bleed (BleedLookOf), whose pulse the canvas shows while
	/// the window is shown
	/// </summary>
	internal sealed partial class PreviewsDummyWindow
	{
		// Each chip by its text's key in priority order, with the symbol it shows (an icon by its name or a CCP symbol by its class) and the
		// status whose bleed it shows (none: Disconnected and Out of ammo bleed nothing)
		private static readonly (string Chip, string Symbol, GameLogMarkerKind? Bleed)[] Chips =
		{
			("1d2b5c4ff2", "ccp-scram", GameLogMarkerKind.WarpScramble),
			("7d298e7944", "ccp-disr", GameLogMarkerKind.WarpDisruption),
			("b3cb1542ab", nameof(IconName.MarkerDidntWarp), GameLogMarkerKind.DidntWarp),
			("f42130df00", nameof(IconName.MarkerUnderFire), GameLogMarkerKind.UnderFire),
			("b3e6fa724f", nameof(IconName.MarkerDisconnected), null),
			("3fde844c29", "ccp-neut", GameLogMarkerKind.NeutralizerOnYou),
			("b6f3d207e9", nameof(IconName.MarkerDecloak), GameLogMarkerKind.DecloakEffect),
			("6ce8d5e9ac", nameof(IconName.MarkerAmmo), null),
		};

		// The empty symbol block's placeholder text (.dprev-syms-ph: "No symbols"), shown while no symbol is
		private const string PlaceholderClass = "dprev-syms-ph";

		// The cycle group record's Dummy view that draws the mark beside the status markers in the middle cell, and the mark's key
		private const string CycleRecord = "02-previews-dummy-preview-and-cycle-group-indicator";
		private const string CycleView = "dialog-dummy-preview-darkcenter-40-px-mark-side-by-side-with-";
		private const string CycleMarkKey = "dprev-cyc";

		// A symbol put in the block, by its chip: the slot it is taken from, at the Dummy's slot size (null: no drawing has it)
		private static readonly Dictionary<string, ElementData> SymbolDonors = new Dictionary<string, ElementData>(StringComparer.Ordinal);

		// The symbols in the symbol block, by the chip whose symbol each is, and each one's key in the build
		private readonly Dictionary<string, Element> _symbols = new Dictionary<string, Element>();
		private readonly Dictionary<string, string> _symbolKeys = new Dictionary<string, string>(StringComparer.Ordinal);
		private NineCellElement _canvas;
		private ElementData _block;
		private Element _placeholder;
		private Timer _pulse;

		/// <summary>The chips by their text's key, in priority order.</summary>
		internal IReadOnlyList<ChipElement> ChipElements => PreviewsDummyWindow.Chips.Select(c => this.Find<ChipElement>("chip:" + c.Chip)).ToList();

		/// <summary>The Dummy canvas (the preview's stand-in, its parts dragged onto its nine cells).</summary>
		internal NineCellElement DummyCanvas => this._canvas;

		/// <summary>
		/// The live look of a status's bleed, the window's (the profile's bleed colour, reach and strength, and whether the bleeds pulse), or
		/// null where the status bleeds nothing; while none is given (a drawn state built alone), the fresh profile's still look at its pulse's top
		/// </summary>
		internal Func<GameLogMarkerKind, (BleedLook Look, bool Pulse)?> BleedLookOf { get; set; }

		/// <summary>Test seam: the steady clock the pulse's level is read from (milliseconds), in place of Environment.TickCount64.</summary>
		internal Func<long> PulseClock { get; set; } = () => Environment.TickCount64;

		/// <summary>Whether the pulse's timer runs: a pulsing bleed shows on a shown window.</summary>
		internal bool Pulsing => this._pulse != null && this._pulse.Enabled;

		/// <summary>Whether the symbol of a chip (its text's key) shows in the symbol block.</summary>
		internal bool SymbolShown(string chip)
		{
			return this._symbols.TryGetValue(chip, out Element symbol) && symbol.Visible;
		}

		/// <summary>The symbol of a chip (its text's key) in the symbol block, or null while it has none.</summary>
		internal Element SymbolOf(string chip)
		{
			return this._symbols.TryGetValue(chip, out Element symbol) ? symbol : null;
		}

		/// <summary>The status whose bleed the canvas shows: the highest-priority chip on whose status bleeds, or null.</summary>
		internal GameLogMarkerKind? BleedShown()
		{
			foreach ((string chip, _, GameLogMarkerKind? bleed) in PreviewsDummyWindow.Chips)
			{
				if (bleed.HasValue && this.Find<ChipElement>("chip:" + chip).On && this.LookOf(bleed.Value).HasValue)
				{
					return bleed;
				}
			}

			return null;
		}

		/// <summary>
		/// Shows what the chips on show: each chip's symbol while it is on (put in the block the first time where the view draws none), and the
		/// bleed of the highest-priority one with a bleed, in its live look; the pulse runs while that bleed pulses and the window shows
		/// </summary>
		internal void ShowChips()
		{
			foreach ((string chip, _, _) in PreviewsDummyWindow.Chips)
			{
				bool on = this.Find<ChipElement>("chip:" + chip).On;
				if (on && !this._symbols.ContainsKey(chip))
				{
					this.PutSymbol(chip);
				}

				if (this._symbols.TryGetValue(chip, out Element symbol))
				{
					symbol.Visible = on;
				}
			}

			if (this._placeholder != null)
			{
				this._placeholder.Visible = !this._symbols.Values.Any(s => s.Visible);
			}

			if (this._canvas != null)
			{
				GameLogMarkerKind? kind = this.BleedShown();
				(BleedLook Look, bool Pulse)? look = kind.HasValue ? this.LookOf(kind.Value) : null;
				this._canvas.Bleed = look.HasValue ? (look.Value.Look, look.Value.Pulse, this.LevelOf(look.Value.Pulse)) : ((BleedLook, bool, double)?)null;
			}

			this.ShowPulse();
			this.Canvas.LayOut();
		}

		/// <summary>One step of the pulse: the bleed shown at the clock's level (the live previews' pulse, OverlayLayout.GlowPulseLevel).</summary>
		internal void PulseTick()
		{
			(BleedLook Look, bool Pulse, double Level)? bleed = this._canvas?.Bleed;
			if (bleed.HasValue && bleed.Value.Pulse && this.BleedLookOf != null)
			{
				this._canvas.Bleed = (bleed.Value.Look, true, this.LevelOf(true));
				this._canvas.Invalidate();
			}
		}

		/// <summary>
		/// The cycle group mark on the Dummy (D9), shown: the view's own where it draws one, else the one the cycle group record draws beside
		/// the status markers, put on the canvas (PageFromData.Attach) as a part of its own, as wide as it is drawn (one cell, not the canvas's
		/// column width its flow would stretch it to); null where the window has no Dummy canvas
		/// </summary>
		internal Element ShowCycleMark()
		{
			if (this._canvas == null)
			{
				return null;
			}

			Element mark = this._canvas.Parts.FirstOrDefault(p => this._canvas.KindOf(p) == NinePart.CycleMark);
			if (mark == null)
			{
				ElementData drawn = LayoutData.Load(PreviewsDummyWindow.CycleRecord).View(PreviewsDummyWindow.CycleView).Elements.First(e => e.Key == PreviewsDummyWindow.CycleMarkKey);
				ElementData donor = ViewStates.Copy(drawn);
				donor.SpecW = PreviewsDummyWindow.PxOf(drawn.Box.Width);
				donor.Link(null);
				ElementData canvas = this.View.Elements.First(e => NineCellElement.PartOf(e) == null && (" " + e.Classes + " ").Contains(" " + NineCellElement.CanvasClass + " ", StringComparison.Ordinal));
				string after = this._block != null && ReferenceEquals(this._block.Parent, canvas) ? this._block.Key : null;
				mark = PageFromData.Attach(this.Canvas, this.Built, donor, canvas.Key, after);
			}

			mark.Visible = true;
			this.Canvas.LayOut();
			return mark;
		}

		private partial void Bound()
		{
			this._canvas = this.Built.Elements.Values.OfType<NineCellElement>().FirstOrDefault();
			this._block = this.View.Elements.FirstOrDefault(e => NineCellElement.PartOf(e) == NinePart.Markers);
			foreach (ElementData slot in this._block?.Children ?? new List<ElementData>())
			{
				if (PreviewsDummyWindow.HasClass(slot, PreviewsDummyWindow.PlaceholderClass))
				{
					this._placeholder = this.Built.Elements.TryGetValue(slot.Key, out Element placeholder) ? placeholder : null;
					continue;
				}

				ElementData icon = PreviewsDummyWindow.IconIn(slot);
				string chip = PreviewsDummyWindow.Chips.Select(c => c.Chip).FirstOrDefault(c => PreviewsDummyWindow.IsSymbolOf(icon, c));
				if (chip != null && this.Built.Elements.TryGetValue(slot.Key, out Element built))
				{
					this._symbols[chip] = built;
					this._symbolKeys[chip] = slot.Key;
				}
			}

			foreach (ChipElement chip in this.ChipElements)
			{
				chip.Toggled += (sender, e) => this.ShowChips();
			}

			// The "×" is icon-only: named for a screen reader in the window's language (row bbfa773e5a, the names for icon-only elements,
			// 2026-12-07), as the page's other dialogs name theirs (PreviewsDialog)
			this._closeXButton.ScreenReaderName = ProfilesPage.Row("bbfa773e5a", this.Canvas.Language);

			// the pulse runs only while the window shows, and goes with it
			this.Canvas.VisibleChanged += (sender, e) => this.ShowPulse();
			this.Canvas.Disposed += (sender, e) => this.StopPulse();
		}

		// A status's bleed look and pulse: the window's live one, else the fresh profile's at its pulse's top (the drawn states')
		private (BleedLook Look, bool Pulse)? LookOf(GameLogMarkerKind kind)
		{
			if (this.BleedLookOf != null)
			{
				return this.BleedLookOf(kind);
			}

			BleedLook? look = StatusLooks.Default.BleedOf(kind);
			return look.HasValue ? (look.Value, true) : ((BleedLook, bool)?)null;
		}

		// The share of the glow's alpha a bleed shows: the pulse's level now for a live pulsing bleed, all of it for a still one or a drawn state
		private double LevelOf(bool pulse)
		{
			return pulse && this.BleedLookOf != null ? OverlayLayout.GlowPulseLevel(this.PulseClock()) : 1.0;
		}

		// The pulse's timer on while a live pulsing bleed shows on a shown window (the live previews' step, BleedGlowPulse.TickMilliseconds),
		// off otherwise
		private void ShowPulse()
		{
			(BleedLook Look, bool Pulse, double Level)? bleed = this._canvas?.Bleed;
			bool run = this.BleedLookOf != null && bleed.HasValue && bleed.Value.Pulse && !this.Canvas.IsDisposed && this.Canvas.Visible;
			if (!run)
			{
				this._pulse?.Stop();
				return;
			}

			if (this._pulse == null)
			{
				this._pulse = new Timer { Interval = BleedGlowPulse.TickMilliseconds };
				this._pulse.Tick += (sender, e) => this.PulseTick();
			}

			this._pulse.Start();
		}

		private void StopPulse()
		{
			this._pulse?.Stop();
			this._pulse?.Dispose();
			this._pulse = null;
		}

		// A chip's symbol put in the symbol block after the symbol of the chip before it that has one (priority order), hidden until shown
		private void PutSymbol(string chip)
		{
			ElementData donor = this._block != null ? PreviewsDummyWindow.SymbolDonor(chip) : null;
			if (donor == null)
			{
				return;
			}

			string after = PreviewsDummyWindow.Chips.Select(c => c.Chip).TakeWhile(c => c != chip).Reverse()
				.Select(c => this._symbolKeys.TryGetValue(c, out string key) ? key : null).FirstOrDefault(key => key != null);
			Element made = PageFromData.Attach(this.Canvas, this.Built, donor, this._block.Key, after);
			this._symbols[chip] = made;
			this._symbolKeys[chip] = this.Built.Elements.First(e => ReferenceEquals(e.Value, made)).Key;
		}

		// The slot a chip's symbol is put in the block as: a Dummy view's drawn slot of that symbol, else Tab 2's slot of its status scaled to
		// the Dummy's drawn slot size; null where neither is drawn
		private static ElementData SymbolDonor(string chip)
		{
			if (PreviewsDummyWindow.SymbolDonors.TryGetValue(chip, out ElementData known))
			{
				return known;
			}

			IEnumerable<ViewData> dummies = PreviewsDummyWindow.Data.Views.Concat(new[] { PreviewsPage.Data.View(PreviewsTabs.DummyView) });
			List<ElementData> drawn = dummies
				.SelectMany(v => v.Elements.Where(e => NineCellElement.PartOf(e) == NinePart.Markers))
				.SelectMany(block => block.Children.Where(PreviewsDummyWindow.IsPlainSlot))
				.ToList();
			ElementData own = drawn.FirstOrDefault(s => PreviewsDummyWindow.IsSymbolOf(PreviewsDummyWindow.IconIn(s), chip));
			ElementData size = own ?? drawn.FirstOrDefault();
			ElementData from = own ?? PreviewsPage.Data.View(PreviewsTabs.MarkersView).Elements
				.FirstOrDefault(e => PreviewsDummyWindow.IsPlainSlot(e) && PreviewsDummyWindow.IsSymbolOf(PreviewsDummyWindow.IconIn(e), chip));
			ElementData donor = from != null && size != null ? PreviewsDummyWindow.SlotAt(from, size) : null;
			PreviewsDummyWindow.SymbolDonors[chip] = donor;
			return donor;
		}

		// A slot's copy at another slot's size (scaled about its top left, so its symbol stays centred) and with its probes, without the box
		// the slot draws itself (its ::before, out of the flow: MarkerSlotElement draws its corner marks)
		private static ElementData SlotAt(ElementData slot, ElementData size)
		{
			ElementData copy = ViewStates.Copy(slot);
			copy.Children.RemoveAll(c => c.DrawnBy != null && c.IsAbsolute);
			float scale = size.Box.Width / copy.Box.Width;
			float left = copy.Box.X;
			float top = copy.Box.Y;
			foreach (ElementData node in copy.Descendants())
			{
				RectangleF b = node.Box;
				node.BoxValues = new[] { left + ((b.X - left) * scale), top + ((b.Y - top) * scale), b.Width * scale, b.Height * scale };
				node.ProbeW = size.ProbeW?.ToArray();
				node.ProbeH = size.ProbeH?.ToArray();
			}

			copy.SpecW = size.SpecW;
			copy.SpecH = size.SpecH;
			copy.Link(null);
			return copy;
		}

		// A marker slot a box can be taken from (PageFromData.Attach): nothing in it drawn see-through, scrolled or collapsed
		private static bool IsPlainSlot(ElementData slot)
		{
			return slot.Kind == nameof(ElementKind.MarkerSlot) && PreviewsDummyWindow.IconIn(slot) != null
				&& !slot.Descendants().Any(d => d.Opacity != null || d.Scrolled.HasValue || d.Collapse);
		}

		private static ElementData IconIn(ElementData slot)
		{
			return slot.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.Icon));
		}

		private static bool HasClass(ElementData node, string name)
		{
			return (" " + (node.Classes ?? string.Empty) + " ").Contains(" " + name + " ", StringComparison.Ordinal);
		}

		private static string PxOf(float value)
		{
			return Math.Round(value, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "px";
		}

		// Whether a drawn symbol's icon is a chip's: its icon's name, or its CCP symbol's class
		private static bool IsSymbolOf(ElementData icon, string chip)
		{
			string symbol = PreviewsDummyWindow.Chips.First(c => c.Chip == chip).Symbol;
			return icon != null && (string.Equals(icon.Icon, symbol, StringComparison.Ordinal) || PreviewsDummyWindow.HasClass(icon, symbol));
		}
	}
}
