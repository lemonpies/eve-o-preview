using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Dummy preview window's own rules (the hand half of page_code_gen.py's PreviewsDummyWindow, README 9.15): it is built from the view it
	/// is given (each drawn state from its own view), and shows its chips' states through its own behaviour: a chip on shows its status's
	/// symbol in the symbol block, in priority order (E1i), and the canvas shows the bleed of the highest-priority chip on that has one; a chip
	/// off hides its symbol. A chip shows its symbol whatever the status's Symbol box says, as drawn. A symbol the view doesn't draw is put in the block from the drawing that does (a Dummy view of the record, else
	/// Tab 2's slot of its status at the Dummy's slot size) the first time its chip goes on. The window keeps no setting: the page gives it the
	/// chips and the places of the parts, and the window the live look of each status's bleed (BleedLookOf), whose pulse the canvas shows while
	/// the window is shown. Its Active client border box, unticked in every window opened, shows the look the page gives of the profile's
	/// border (SetBorderLook) on the canvas while it is ticked, a Flow one's comets moving by the same timer; it is the window's alone and
	/// writes no setting
	/// </summary>
	internal sealed partial class PreviewsDummyWindow
	{
		// Each chip by its text's key in priority order, with the symbol it shows (an icon by its name or a CCP symbol by its class) and the
		// status whose bleed it shows (while that status's Bleed box is ticked), and the marker whose place in the player's priority
		// order it takes (a status's markers share one place)
		private static readonly (string Chip, string Symbol, GameLogMarkerKind Bleed, GameLogMarkerKind Kind)[] Chips =
		{
			("1d2b5c4ff2", "ccp-scram", GameLogMarkerKind.WarpScramble, GameLogMarkerKind.WarpScramble),
			("7d298e7944", "ccp-disr", GameLogMarkerKind.WarpDisruption, GameLogMarkerKind.WarpDisruption),
			("b3cb1542ab", nameof(IconName.MarkerDidntWarp), GameLogMarkerKind.DidntWarp, GameLogMarkerKind.DidntWarp),
			("ea9f7453aa", nameof(IconName.MarkerUnderFire), GameLogMarkerKind.UnderFire, GameLogMarkerKind.UnderFire),
			("b3e6fa724f", nameof(IconName.MarkerDisconnected), GameLogMarkerKind.Disconnected, GameLogMarkerKind.Disconnected),
			("c6022ba752", "ccp-ecm", GameLogMarkerKind.EcmJammed, GameLogMarkerKind.EcmJammed),
			("1d7fc8967e", "ccp-neut", GameLogMarkerKind.NeutralizerOnYou, GameLogMarkerKind.NeutralizerOnYou),
			("cc2a60b906", "ccp-nosf", GameLogMarkerKind.NosferatuOnYou, GameLogMarkerKind.NosferatuOnYou),
			("b6f3d207e9", nameof(IconName.MarkerDecloak), GameLogMarkerKind.DecloakEffect, GameLogMarkerKind.Decloak),
			("6ce8d5e9ac", nameof(IconName.MarkerAmmo), GameLogMarkerKind.OutOfAmmo, GameLogMarkerKind.OutOfAmmo),
		};

		// The empty symbol block's placeholder text (.dprev-syms-ph: "No symbols"), shown while no symbol is
		private const string PlaceholderClass = "dprev-syms-ph";

		// The Active client border box between the canvas and the chips (#dprev-ac)
		private const string BorderBoxKey = "dprev-ac";

		// A symbol put in the block, by its chip: the slot it is taken from, at the Dummy's slot size (null: no drawing has it). Shared by every
		// window, and locked: EVE-O fills it on its one UI thread, but each test builds its windows on a thread of its own
		private static readonly Dictionary<string, ElementData> SymbolDonors = new Dictionary<string, ElementData>(StringComparer.Ordinal);

		// The symbols in the symbol block, by the chip whose symbol each is, and each one's key in the build
		private readonly Dictionary<string, Element> _symbols = new Dictionary<string, Element>();
		private readonly Dictionary<string, string> _symbolKeys = new Dictionary<string, string>(StringComparer.Ordinal);
		// Original (100%) recorded box/spec sizes for each marker slot node by key so repeated size-slider edits never drift
		private readonly Dictionary<string, (float[] Box, string SpecW, string SpecH)> _baseMarkerNodes = new Dictionary<string, (float[], string, string)>(StringComparer.Ordinal);
		// The height of the placeholder a view without one is given: a symbol's (22 px), so the empty block is as high as one with a symbol
		private const float PlaceholderHeight = 22f;
		private int _markerSizePercent = OverlayLayout.DefaultSizePercent;
		private NineCellElement _canvas;
		private ElementData _block;
		private Element _placeholder;
		private (Color Colour, int Thickness, OutlineStyle Style)? _borderLook;
		private Timer _pulse;

		/// <summary>
		/// The most symbols the symbol block shows at once (the cap GameLogMaxSimultaneousSymbols, once its box is ticked; else every status's
		/// one, ThumbnailLimits.SymbolCapOf): chips on beyond it, in priority order, show no symbol, as the row of a live preview leaves them
		/// out; the next ShowChips applies it
		/// </summary>
		internal int MaxSymbols { get; set; } = EveOPreview.Configuration.Implementation.ThumbnailLimits.GameLogMaxSymbolsMax;

		/// <summary>The chips by their text's key, in priority order.</summary>
		internal IReadOnlyList<ChipElement> ChipElements => PreviewsDummyWindow.Chips.Select(c => this.Find<ChipElement>("chip:" + c.Chip)).ToList();

		/// <summary>The Dummy canvas (the preview's stand-in, its parts dragged onto its nine cells).</summary>
		internal NineCellElement DummyCanvas => this._canvas;

		/// <summary>
		/// The size of the player's previews (the profile's ThumbnailSize) the canvas shows itself at, in the middle of the box the record draws
		/// it in, or of a larger one the window grows for (FitStage), and scaled down where that is still smaller (NineCellElement.PreviewSize),
		/// its symbols and the DPS meter's lines as large as a live preview of that size draws them; null (a drawn state built alone): the box,
		/// its symbols and those lines as drawn. A shown window takes sizes set in quick succession at most one every ResizeMilliseconds, the
		/// last one always (AskSize); this is the one last set
		/// </summary>
		internal Size? ThumbnailSize
		{
			get => this._askedSize;
			set => this.AskSize(value);
		}

		/// <summary>The Active client border box, or null in a drawn state whose record draws none.</summary>
		internal CheckBoxElement BorderBox { get; private set; }

		/// <summary>
		/// The live look of a status's bleed, the window's (the profile's bleed colour, reach and strength, and whether the bleeds pulse), or
		/// null where the status bleeds nothing; while none is given (a drawn state built alone), the fresh profile's still look at its pulse's top
		/// </summary>
		internal Func<GameLogMarkerKind, (BleedLook Look, bool Pulse)?> BleedLookOf { get; set; }

		/// <summary>
		/// A marker's symbol colour (StatusLooks.SymbolColour), the window's: each chip's dot shows in it, and each symbol's corner marks and
		/// glyph, an official CCP picture in its own colours; the next ShowChips applies it. While none is given (a drawn state built alone),
		/// the symbols keep the drawn colours and the dots the colour they were given
		/// </summary>
		internal Func<GameLogMarkerKind, Color> SymbolColourOf { get; set; }

		/// <summary>
		/// A marker's place in the player's priority order (StatusLooks.RankOf), the window's: the symbols' cap and the bleed take the chips
		/// by it, the drawn order breaking a tie; while none is given (a drawn state built alone), the drawn order alone
		/// </summary>
		internal Func<GameLogMarkerKind, int> RankOf { get; set; }

		// The chips in priority order: by the window's rank, the drawn order breaking a tie (a stable sort)
		private IEnumerable<(string Chip, string Symbol, GameLogMarkerKind Bleed, GameLogMarkerKind Kind)> RankedChips()
		{
			Func<GameLogMarkerKind, int> rank = this.RankOf;
			return rank == null ? PreviewsDummyWindow.Chips : PreviewsDummyWindow.Chips.OrderBy(c => rank(c.Kind));
		}

		/// <summary>Whether the symbols pulse (GameLogStatusSymbolPulse): each shown one dims and returns at its full size, as a live preview's does; the next ShowChips applies it.</summary>
		internal bool PulseSymbol { get; set; }

		/// <summary>Test seam: the steady clock the pulse's level is read from (milliseconds), in place of Environment.TickCount64.</summary>
		internal Func<long> PulseClock { get; set; } = () => Environment.TickCount64;

		/// <summary>Whether the pulse's timer runs: a pulsing bleed, a pulsing symbol or a Flow border shows on a shown window.</summary>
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
			foreach ((string chip, _, GameLogMarkerKind bleed, _) in this.RankedChips())
			{
				if (this.Find<ChipElement>("chip:" + chip).On && this.LookOf(bleed).HasValue)
				{
					return bleed;
				}
			}

			return null;
		}

		/// <summary>
		/// Scales the Dummy preview's status marker symbols to the given size percentage (75–600%): of the size a live preview as large as
		/// ThumbnailSize gives them, or of their drawn size while none is set. The percentage they have already lays nothing out: the page gives
		/// it again with each of its edits
		/// </summary>
		internal void SetMarkerSizePercent(int percent)
		{
			int clamped = Math.Max(OverlayLayout.MinSizePercent, Math.Min(OverlayLayout.MaxSizePercent, percent));
			if (this._markerSizePercent != clamped)
			{
				this._markerSizePercent = clamped;
				this.ApplyMarkerScale();
			}
		}

		/// <summary>The DPS meter's lines in the player's colours: the incoming line (.dps-in) and the outgoing one (.dps-out), in either theme.</summary>
		internal void SetDamageColors(Color incoming, Color outgoing)
		{
			foreach ((string line, Color color) in new[] { (PreviewsDummyWindow.DamageInLine, incoming), (PreviewsDummyWindow.DamageOutLine, outgoing) })
			{
				LabelElement label = (LabelElement)this.Built.Elements[line];
				label.LiveInk = Ink.State(color, color);
				label.Invalidate();
			}
		}

		/// <summary>The look of the profile's active client border: its colour, its thickness and its style, shown while the window's box is ticked.</summary>
		internal void SetBorderLook(Color colour, int thickness, OutlineStyle style)
		{
			this._borderLook = (colour, thickness, style);
			this.ShowBorder();
		}

		// The border on the canvas while the window's box is ticked, none otherwise; the pulse's timer runs while it is a Flow one
		private void ShowBorder()
		{
			bool shown = this._borderLook.HasValue && (this.BorderBox?.Checked ?? false);
			if (this._canvas == null || (!shown && !this._canvas.ActiveBorder.HasValue))
			{
				return;
			}

			if (shown)
			{
				(Color colour, int thickness, OutlineStyle style) = this._borderLook.Value;
				this._canvas.ActiveBorder = (colour, thickness, style, style == OutlineStyle.DualComet ? DualCometBorder.LapAt(this.PulseClock()) : 0.0);
			}
			else
			{
				this._canvas.ActiveBorder = null;
			}

			this._canvas.Invalidate();
			this.ShowPulse();
		}

		// Whether a Flow border shows now
		private bool CometsShown => this._canvas?.ActiveBorder?.Style == OutlineStyle.DualComet;

		// The DPS meter block's two lines (.dprev-dps .dps-in, .dps-out)
		internal const string DamageInLine = "dps-in";
		internal const string DamageOutLine = "dps-out";

		/// <summary>
		/// Updates a Dummy preview label's live font, colour, outline colour and outline size, resizing its box to fit. The look it has already
		/// lays nothing out: the page gives it again with each of its edits
		/// </summary>
		internal void SetLabelLook(string partName, Font font, Color fore, Color outline, int outlineSize)
		{
			if (font == null || !this.Built.Elements.TryGetValue(partName, out Element element) || !(element is LabelElement label))
			{
				return;
			}

			// The same font object, not an equal one: the label paints with the one it holds
			if (label.OverlayLook is LabelElement.LabelOverlayLook shown && ReferenceEquals(shown.Font, font) && shown.Fore == fore
				&& shown.Outline == outline && shown.OutlineSize == outlineSize)
			{
				return;
			}

			label.OverlayLook = new LabelElement.LabelOverlayLook(font, fore, outline, outlineSize);
			ViewData view = this.EnsureOwnLayoutView();
			ElementData node = view?.Elements.FirstOrDefault(e => e.Key == partName);
			if (node != null && !string.IsNullOrEmpty(label.Text))
			{
				float sizePx = Math.Max(1f, font.SizeInPoints * (96f / 72f));
				using (Font measure = new Font(font.FontFamily, sizePx, font.Style, GraphicsUnit.Pixel))
				{
					float padX = (node.Pad != null && node.Pad.Length >= 4) ? node.Pad[1] + node.Pad[3] : 8f;
					float padY = (node.Pad != null && node.Pad.Length >= 4) ? node.Pad[0] + node.Pad[2] : 4f;
					float edge = Math.Max(0, outlineSize) * 2f;
					float w = (float)Math.Ceiling(MockupText.Width(label.Text, measure) + padX + edge + 2f);
					float h = (float)Math.Ceiling(Math.Max(measure.GetHeight(96f), sizePx * 1.25f) + padY + edge);
					RectangleF box = node.Box;
					node.BoxValues = new[] { box.X, box.Y, w, h };
					node.SpecW = PreviewsDummyWindow.PxOf(w);
					node.SpecH = PreviewsDummyWindow.PxOf(h);
				}

				this.Canvas.UseLayout(view, this.Canvas.LayoutTexts, this.Built.Links);
			}
			else
			{
				this.Canvas.LayOut();
			}

			label.Invalidate();
		}

		// Gives this Dummy canvas its own mutable copy of the layout view so live size edits never touch the shared LayoutData record
		private ViewData EnsureOwnLayoutView()
		{
			ViewData current = this.Canvas.LayoutView;
			if (current == null)
			{
				return null;
			}

			if (ReferenceEquals(current, this.View))
			{
				ViewData copy = ViewStates.Copy(current);
				copy.Root.Link(null);
				this.Canvas.UseLayout(copy, this.Canvas.LayoutTexts, this.Built.Links);
				return copy;
			}

			return current;
		}

		// The symbols' share of their recorded size (22 px): what a live preview of ThumbnailSize gives them at _markerSizePercent
		// (OverlayLayout.IconSize, the preview's height capping it), or that percentage of the recorded size while no size is set. The canvas
		// scales both down with a preview larger than its stage
		private float MarkerScale => this._canvas?.ShownPreview is Size preview
			? OverlayLayout.IconSize(preview.Height, this._markerSizePercent) / MarkerSlotElement.DrawnSide
			: this._markerSizePercent / 100f;

		// The DPS meter's block at the em a live preview of ThumbnailSize gives its lines (its border at rest, 1 px), or as recorded while no
		// size is set; a drawn state without the block (no texts: DamageTexts) has nothing to scale
		private void ApplyDamageScale(List<string> texts)
		{
			if (texts.Count == 0)
			{
				return;
			}

			LabelElement incoming = (LabelElement)this.Built.Elements[DamageInLine];
			float scale = this._canvas.ShownPreview is Size preview
				? ThumbnailOverlay.FitDamage(texts, preview, 1).Em / EngineFonts.SizePx(incoming.Font)
				: 1f;
			this._canvas.SetOwnScale(incoming.Parent, scale);
		}

		// The texts of the DPS meter's two lines; none in a drawn state without the block
		private List<string> DamageTexts()
		{
			return this.Built.Elements.TryGetValue(DamageInLine, out Element incoming) && this.Built.Elements.TryGetValue(DamageOutLine, out Element outgoing)
				? new List<string> { incoming.Text, outgoing.Text }
				: new List<string>();
		}

		// Scales every marker slot in the symbol block (and its inner icon) from its recorded size by MarkerScale
		private void ApplyMarkerScale()
		{
			if (this._block == null)
			{
				return;
			}

			ViewData view = this.EnsureOwnLayoutView();
			ElementData block = view?.Elements.FirstOrDefault(e => e.Key == this._block.Key);
			if (block == null)
			{
				return;
			}

			float scale = this.MarkerScale;
			foreach (ElementData slot in block.Children)
			{
				if (slot.Kind != nameof(ElementKind.MarkerSlot))
				{
					continue;
				}

				if (!this._baseMarkerNodes.TryGetValue(slot.Key, out (float[] Box, string SpecW, string SpecH) slotBase))
				{
					RectangleF sb = slot.Box;
					slotBase = (new[] { sb.X, sb.Y, sb.Width, sb.Height }, slot.SpecW, slot.SpecH);
					this._baseMarkerNodes[slot.Key] = slotBase;
				}

				float baseLeft = slotBase.Box[0];
				float baseTop = slotBase.Box[1];
				foreach (ElementData node in slot.Descendants())
				{
					if (!this._baseMarkerNodes.TryGetValue(node.Key, out (float[] Box, string SpecW, string SpecH) nodeBase))
					{
						RectangleF nb = node.Box;
						nodeBase = (new[] { nb.X, nb.Y, nb.Width, nb.Height }, node.SpecW, node.SpecH);
						this._baseMarkerNodes[node.Key] = nodeBase;
					}

					float w = nodeBase.Box[2] * scale;
					float h = nodeBase.Box[3] * scale;
					node.BoxValues = new[] { baseLeft + ((nodeBase.Box[0] - baseLeft) * scale), baseTop + ((nodeBase.Box[1] - baseTop) * scale), w, h };
					if (ReferenceEquals(node, slot) || node.Kind == nameof(ElementKind.Icon) || ElementData.Px(nodeBase.SpecW).HasValue)
					{
						node.SpecW = PreviewsDummyWindow.PxOf(w);
					}

					if (ReferenceEquals(node, slot) || node.Kind == nameof(ElementKind.Icon) || ElementData.Px(nodeBase.SpecH).HasValue)
					{
						node.SpecH = PreviewsDummyWindow.PxOf(h);
					}
				}
			}

			this.Canvas.UseLayout(view, this.Canvas.LayoutTexts, this.Built.Links);
		}

		/// <summary>
		/// Shows what the chips on show: each chip's dot in its marker's symbol colour, on or off, its symbol while it is on and within
		/// MaxSymbols (put in the block the first time where the view draws none), and the bleed of the highest-priority one with a bleed, in
		/// its live look; the pulse runs while that bleed pulses and the window shows
		/// </summary>
		internal void ShowChips()
		{
			int shown = 0;
			foreach ((string chip, _, _, GameLogMarkerKind marker) in this.RankedChips())
			{
				ChipElement element = this.Find<ChipElement>("chip:" + chip);
				if (this.SymbolColourOf != null)
				{
					element.DotColor = this.SymbolColourOf(marker);
				}

				bool on = element.On;
				if (on && !this._symbols.ContainsKey(chip))
				{
					this.PutSymbol(chip);
				}

				if (this._symbols.TryGetValue(chip, out Element symbol))
				{
					bool room = on && (shown < this.MaxSymbols);
					symbol.Visible = room;
					if (this.SymbolColourOf != null && symbol is MarkerSlotElement slot)
					{
						slot.ShowIn(this.SymbolColourOf(marker));
					}

					if (room)
					{
						shown++;
					}
				}
			}

			if (this._placeholder == null)
			{
				this.PutPlaceholder();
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

			this.ShowSymbolPulse();
			this.ShowPulse();
			this.Canvas.LayOut();
		}

		// A view that draws the block with a symbol and no placeholder (the page's own) would leave it a few pixels wide while no symbol shows: it
		// is given the empty block's placeholder, from the view that draws it, as a symbol is put in the block; the label is held to a symbol's
		// height so the block is as high as one with a symbol is, a handle that is easy to grab
		private void PutPlaceholder()
		{
			ElementData donor = this._block != null ? PreviewsDummyWindow.PlaceholderDonor() : null;
			if (donor == null)
			{
				return;
			}

			Element made = PageFromData.Attach(this.Canvas, this.Built, donor, this._block.Key, null);
			this._placeholder = made;
		}

		// The empty block's placeholder as the Dummy's own view draws it, at a symbol's height; null where no view draws one
		private static ElementData PlaceholderDonor()
		{
			ElementData block = PreviewsDummyWindow.Data.Views
				.SelectMany(v => v.Elements.Where(e => NineCellElement.PartOf(e) == NinePart.Markers))
				.FirstOrDefault(b => b.Children.Any(c => PreviewsDummyWindow.HasClass(c, PreviewsDummyWindow.PlaceholderClass)));
			ElementData drawn = block?.Children.First(c => PreviewsDummyWindow.HasClass(c, PreviewsDummyWindow.PlaceholderClass));
			if (drawn == null)
			{
				return null;
			}

			ElementData copy = ViewStates.Copy(drawn);
			RectangleF box = copy.Box;
			copy.BoxValues = new[] { box.X, box.Y, box.Width, PreviewsDummyWindow.PlaceholderHeight };
			copy.SpecH = PreviewsDummyWindow.PxOf(PreviewsDummyWindow.PlaceholderHeight);
			copy.Link(null);
			return copy;
		}

		/// <summary>One step of the pulse: the bleed shown at the clock's level (the live previews' pulse, OverlayLayout.GlowPulseLevel), the comets where they are now.</summary>
		internal void PulseTick()
		{
			this.ShowSymbolPulse();
			if (this.CometsShown)
			{
				(Color colour, int thickness, OutlineStyle style, _) = this._canvas.ActiveBorder.Value;
				this._canvas.ActiveBorder = (colour, thickness, style, DualCometBorder.LapAt(this.PulseClock()));
				this._canvas.Invalidate();
			}

			(BleedLook Look, bool Pulse, double Level)? bleed = this._canvas?.Bleed;
			if (bleed.HasValue && bleed.Value.Pulse && this.BleedLookOf != null)
			{
				this._canvas.Bleed = (bleed.Value.Look, true, this.LevelOf(true));
				this._canvas.Invalidate();
			}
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

			if (this.Built.Elements.TryGetValue(PreviewsDummyWindow.BorderBoxKey, out Element box))
			{
				this.BorderBox = (CheckBoxElement)box;
				this.BorderBox.CheckedChanged += (sender, e) => this.ShowBorder();
			}

			// The "×" is icon-only: named for a screen reader in the window's language (row bbfa773e5a, the names for icon-only elements,
			// 2026-12-07), as the page's other dialogs name theirs (PreviewsDialog)
			this._closeXButton.ScreenReaderName = ProfilesPage.Row("bbfa773e5a", this.Canvas.Language);

			// On a screen of another scale the window has another room for the canvas; it opens at the scale of the window beside it (PreviewsTabs.ShowDummyBeside)
			this.Canvas.ScaleChanged += (sender, e) => this.FitStage();

			// the pulse runs only while the window shows, and goes with it
			this.Canvas.VisibleChanged += (sender, e) => this.ShowPulse();
			this.Canvas.Disposed += (sender, e) => this.StopPulse();
			this.Canvas.Disposed += (sender, e) => this.StopResize();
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

		// Whether a symbol shows and pulses now
		private bool SymbolsPulse => this.PulseSymbol && this._symbols.Values.Any(s => s.Visible);

		// Each shown symbol at the pulse's opacity now (all of it while the symbols do not pulse), at its full size, as the live previews' row
		private void ShowSymbolPulse()
		{
			float opacity = this.SymbolsPulse ? (float)(1.0 - OverlayLayout.SymbolPulseFade(this.PulseClock())) : 1f;
			foreach (Element symbol in this._symbols.Values)
			{
				if (symbol.Opacity.Dark != opacity)
				{
					symbol.Opacity = (opacity, opacity);
				}
			}
		}

		// The pulse's timer on while a live pulsing bleed, a pulsing symbol or a comet border shows on a shown window (the live previews' step,
		// BleedGlowPulse.TickMilliseconds), off otherwise
		private void ShowPulse()
		{
			(BleedLook Look, bool Pulse, double Level)? bleed = this._canvas?.Bleed;
			bool run = ((this.BleedLookOf != null && bleed.HasValue && bleed.Value.Pulse) || this.SymbolsPulse || this.CometsShown) && !this.Canvas.IsDisposed && this.Canvas.Visible;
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

			string after = this.RankedChips().Select(c => c.Chip).TakeWhile(c => c != chip).Reverse()
				.Select(c => this._symbolKeys.TryGetValue(c, out string key) ? key : null).FirstOrDefault(key => key != null);
			Element made = PageFromData.Attach(this.Canvas, this.Built, donor, this._block.Key, after);
			this._symbols[chip] = made;
			this._symbolKeys[chip] = this.Built.Elements.First(e => ReferenceEquals(e.Value, made)).Key;
			this.ApplyMarkerScale();
		}

		// The slot a chip's symbol is put in the block as: a Dummy view's drawn slot of that symbol, else Tab 2's slot of its status scaled to
		// the Dummy's drawn slot size; null where neither is drawn
		private static ElementData SymbolDonor(string chip)
		{
			lock (PreviewsDummyWindow.SymbolDonors)
			{
				if (!PreviewsDummyWindow.SymbolDonors.TryGetValue(chip, out ElementData donor))
				{
					donor = PreviewsDummyWindow.FindSymbolDonor(chip);
					PreviewsDummyWindow.SymbolDonors[chip] = donor;
				}

				return donor;
			}
		}

		private static ElementData FindSymbolDonor(string chip)
		{
			IEnumerable<ViewData> dummies = PreviewsDummyWindow.Data.Views.Concat(new[] { PreviewsPage.Data.View(PreviewsTabs.DummyView) });
			List<ElementData> drawn = dummies
				.SelectMany(v => v.Elements.Where(e => NineCellElement.PartOf(e) == NinePart.Markers))
				.SelectMany(block => block.Children.Where(PreviewsDummyWindow.IsPlainSlot))
				.ToList();
			ElementData own = drawn.FirstOrDefault(s => PreviewsDummyWindow.IsSymbolOf(PreviewsDummyWindow.IconIn(s), chip));
			ElementData size = own ?? drawn.FirstOrDefault();
			// the page view draws the first rows only, the 1280 x 800 stand-in all of them
			ElementData from = own ?? new[] { PreviewsTabs.MarkersView, "standin" }.SelectMany(name => PreviewsPage.Data.View(name).Elements)
				.FirstOrDefault(e => PreviewsDummyWindow.IsPlainSlot(e) && PreviewsDummyWindow.IsSymbolOf(PreviewsDummyWindow.IconIn(e), chip));
			return from != null && size != null ? PreviewsDummyWindow.SlotAt(from, size) : null;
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
