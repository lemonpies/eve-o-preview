using EveOPreview.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// One status symbol of the row as it is shown now: its cell in the overlay's coordinates, its colour and how far it has faded (0: all of its look)
	internal readonly record struct ShownSymbol(GameLogMarkerKind Kind, Rectangle Cell, Color Colour, double Fade);

	// The row of status symbols as it is shown now, worked out by the overlay (ShownSymbols) from its one layout (MarkerLayout) and drawn either
	// by the overlay itself or by the preview's symbol window (MarkerSymbolWindow)
	internal sealed class SymbolRow
	{
		// The room round the cells, for the symbols' smoothed edges
		public const int Padding = 2;

		private readonly IReadOnlyList<ShownSymbol> _symbols;
		private readonly OverlayLayout.IconRowPlan _plan;
		private readonly UiPalette _palette;

		public SymbolRow(IReadOnlyList<ShownSymbol> symbols, OverlayLayout.IconRowPlan plan, UiPalette palette, Size overlay)
		{
			this._symbols = symbols;
			this._plan = plan;
			this._palette = palette;
			Rectangle cells = Rectangle.Inflate(OverlayLayout.IconRowBounds(plan), SymbolRow.Padding, SymbolRow.Padding);
			this.Bounds = Rectangle.Intersect(cells, new Rectangle(Point.Empty, overlay));
		}

		// What the row covers in the overlay's coordinates: its cells, the "+N" one too, and the room round them, never past the overlay
		public Rectangle Bounds { get; }

		// Whether another row looks the same at the same place, so that a picture of it holds
		public bool ShowsTheSameAs(SymbolRow other)
		{
			return (other != null) && (this.Bounds == other.Bounds) && (this._plan.AsDots == other._plan.AsDots) && (this._plan.HasMore == other._plan.HasMore)
				&& (this._plan.More == other._plan.More) && (this._plan.Hidden == other._plan.Hidden) && ReferenceEquals(this._palette, other._palette)
				&& this._symbols.SequenceEqual(other._symbols);
		}

		// Draws the row where it stands on the overlay. fadeTarget: the overlay's key colour, which a fading symbol's colours blend toward;
		// null for a picture with an alpha of its own, where the symbol turns see-through instead
		public void Draw(Graphics g, Color? fadeTarget, Rectangle clip)
		{
			foreach (ShownSymbol symbol in this._symbols)
			{
				// A repaint's area the symbol doesn't meet leaves it out, as every other part (OverlayAreaPictureBox_Paint)
				if (!Rectangle.Inflate(symbol.Cell, 1, 1).IntersectsWith(clip))
				{
					continue;
				}

				if (this._plan.AsDots)
				{
					MarkerIcon.DrawDot(g, symbol.Cell, symbol.Colour, symbol.Fade, fadeTarget);
				}
				else
				{
					MarkerIcon.Draw(g, symbol.Kind, symbol.Cell, symbol.Colour, symbol.Fade, fadeTarget);
				}
			}

			// "+N" stands for live symbols only (OverlayLayout.IconRowLiveFirst), so it never fades
			if (this._plan.HasMore)
			{
				MarkerIcon.DrawMore(g, this._plan.More, this._plan.Hidden, this._palette);
			}
		}
	}

	// The status symbols' hand-over to the preview's symbol window (MarkerSymbolWindow, ThumbnailView.Symbols.cs). This window is see-through by
	// one key colour, so a faint pixel of a symbol's soft edge is either gone or opaque and near black here; the symbol window has an alpha per
	// pixel. While it is up the overlay paints no symbol, and still works out where the row stands and how far each symbol has faded
	public partial class ThumbnailOverlay
	{
		private bool _symbolsInOwnWindow;

		// The preview's symbol window is up and shows the row: set by the preview
		internal bool SymbolsInOwnWindow
		{
			get => this._symbolsInOwnWindow;
			set
			{
				if (this._symbolsInOwnWindow == value)
				{
					return;
				}

				this._symbolsInOwnWindow = value;
				if (!this.IsDisposed && !this.Disposing)
				{
					this.OverlayAreaPictureBox.Invalidate();
				}
			}
		}

		// Called at each step of the fade timer that changes the row: the preview gives its symbol window the row as it is now
		internal Action SymbolsStepped { get; set; }

		// The row as it is shown now; null when no symbol is, a row without room for one cell included
		internal SymbolRow ShownSymbols()
		{
			if (this._iconSlots.Length == 0)
			{
				return null;
			}

			OverlayLayout.IconRowPlan plan = this.GetMarkerRow();
			// A tiny preview, or one whose labels take every place, has no cell for a symbol or for "+N": nothing to draw, and no window for it
			if ((plan.Icons.Count == 0) && !plan.HasMore)
			{
				return null;
			}

			MarkerSlot[] slots = this.RowSlots();
			DateTime now = this.Clock();
			ShownSymbol[] symbols = new ShownSymbol[plan.Icons.Count];
			for (int i = 0; i < symbols.Length; i++)
			{
				MarkerSlot slot = slots[i];
				symbols[i] = new ShownSymbol(slot.Kind, plan.Icons[i], this._markerStyle.Looks.SymbolColour(slot.Kind), this.SymbolFadeOf(slot, now));
			}

			SymbolRow row = new SymbolRow(symbols, plan, Ui.CurrentPalette, this.ClientSize);
			return ((row.Bounds.Width <= 0) || (row.Bounds.Height <= 0)) ? null : row;
		}

		private void ShowMarkers(PaintEventArgs e)
		{
			this.DropEndedMarkers();
			if (!this._symbolsInOwnWindow)
			{
				this.ShownSymbols()?.Draw(e.Graphics, this.TransparencyKey, e.ClipRectangle);
			}
		}
	}
}
