using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Dummy preview window's own rules (the hand half of page_code_gen.py's PreviewsDummyWindow, README 9.15): it is built from the view it
	/// is given (each drawn state from its own view), and shows its chips' states through its own behaviour: a chip on shows its status's
	/// symbol in the symbol block, in priority order (E1i), and the canvas shows the bleed of the highest-priority chip on that has one; a chip
	/// off hides its symbol. The window keeps no setting: the page gives it the chips and the places of the parts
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

		private const string SymbolsKey = "dprev-syms";

		// The cycle group record's Dummy view that draws the mark beside the status markers in the middle cell, and the mark's key
		private const string CycleRecord = "02-previews-dummy-preview-and-cycle-group-indicator";
		private const string CycleView = "dialog-dummy-preview-darkcenter-40-px-mark-side-by-side-with-";
		private const string CycleMarkKey = "dprev-cyc";

		// The symbols the given view draws in its symbol block, by the chip whose symbol each is
		private readonly Dictionary<string, Element> _symbols = new Dictionary<string, Element>();
		private NineCellElement _canvas;

		/// <summary>The chips by their text's key, in priority order.</summary>
		internal IReadOnlyList<ChipElement> ChipElements => PreviewsDummyWindow.Chips.Select(c => this.Find<ChipElement>("chip:" + c.Chip)).ToList();

		/// <summary>The Dummy canvas (the preview's stand-in, its parts dragged onto its nine cells).</summary>
		internal NineCellElement DummyCanvas => this._canvas;

		/// <summary>Whether the symbol of a chip (its text's key) shows in the symbol block.</summary>
		internal bool SymbolShown(string chip)
		{
			return this._symbols.TryGetValue(chip, out Element symbol) && symbol.Visible;
		}

		/// <summary>The status whose bleed the canvas shows: the highest-priority chip on that has one, or null.</summary>
		internal GameLogMarkerKind? BleedShown()
		{
			foreach ((string chip, _, GameLogMarkerKind? bleed) in PreviewsDummyWindow.Chips)
			{
				if (bleed.HasValue && this.Find<ChipElement>("chip:" + chip).On)
				{
					return bleed;
				}
			}

			return null;
		}

		/// <summary>Shows what the chips on show: each chip's symbol while it is on, and the bleed of the highest-priority one with a bleed.</summary>
		internal void ShowChips()
		{
			foreach ((string chip, _, _) in PreviewsDummyWindow.Chips)
			{
				if (this._symbols.TryGetValue(chip, out Element symbol))
				{
					symbol.Visible = this.Find<ChipElement>("chip:" + chip).On;
				}
			}

			if (this._canvas != null)
			{
				GameLogMarkerKind? kind = this.BleedShown();
				BleedLook? look = kind.HasValue ? StatusLooks.Default.BleedOf(kind.Value) : null;
				this._canvas.Bleed = look.HasValue ? (look.Value, true, 1.0) : ((BleedLook, bool, double)?)null;
			}

			this.Canvas.LayOut();
		}

		/// <summary>
		/// The cycle group mark on the Dummy (D9), shown: the view's own where it draws one, else the one the cycle group record draws beside
		/// the status markers, put on the canvas (PageFromData.Attach) as a part of its own; null where the window has no Dummy canvas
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
				ElementData donor = LayoutData.Load(PreviewsDummyWindow.CycleRecord).View(PreviewsDummyWindow.CycleView).Elements.First(e => e.Key == PreviewsDummyWindow.CycleMarkKey);
				string canvas = this.View.Elements.First(e => NineCellElement.PartOf(e) == null && (" " + e.Classes + " ").Contains(" " + NineCellElement.CanvasClass + " ", StringComparison.Ordinal)).Key;
				mark = PageFromData.Attach(this.Canvas, this.Built, donor, canvas, PreviewsDummyWindow.SymbolsKey);
			}

			mark.Visible = true;
			this.Canvas.LayOut();
			return mark;
		}

		private partial void Bound()
		{
			this._canvas = this.Built.Elements.Values.OfType<NineCellElement>().FirstOrDefault();
			ElementData block = this.View.Elements.FirstOrDefault(e => e.Key == PreviewsDummyWindow.SymbolsKey);
			foreach (ElementData slot in block?.Children ?? new List<ElementData>())
			{
				ElementData icon = slot.Descendants().FirstOrDefault(d => d.Kind == nameof(ElementKind.Icon));
				string chip = PreviewsDummyWindow.Chips.Select(c => c.Chip).FirstOrDefault(c => PreviewsDummyWindow.IsSymbolOf(icon, c));
				if (chip != null && this.Built.Elements.TryGetValue(slot.Key, out Element built))
				{
					this._symbols[chip] = built;
				}
			}

			foreach (ChipElement chip in this.ChipElements)
			{
				chip.Toggled += (sender, e) => this.ShowChips();
			}
		}

		// Whether a drawn symbol's icon is a chip's: its icon's name, or its CCP symbol's class
		private static bool IsSymbolOf(ElementData icon, string chip)
		{
			string symbol = PreviewsDummyWindow.Chips.First(c => c.Chip == chip).Symbol;
			return icon != null && (string.Equals(icon.Icon, symbol, StringComparison.Ordinal)
				|| (" " + (icon.Classes ?? string.Empty) + " ").Contains(" " + symbol + " ", StringComparison.Ordinal));
		}
	}
}
