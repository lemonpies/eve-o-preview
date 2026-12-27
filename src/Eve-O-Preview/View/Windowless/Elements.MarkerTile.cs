using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The Status markers table's Symbol color tile (02 and 07 .msw, 24 x 24, radius 4): a dark box round the status's symbol as a preview shows
	/// it, four corner marks and the symbol in them (its MarkerSlotElement), both in the status's symbol colour; an official CCP picture keeps
	/// its own colours in the coloured marks. A click, Space or Enter opens the colour picker, as on every colour tile. Its hover and pressed
	/// looks are 00's (.msw.hov, .msw.prs: a border and a ring), and the pointer is a hand over it while it is live
	/// </summary>
	public sealed class MarkerTileElement : ColorTileElement
	{
		/// <summary>How opaque the tile is while its status's Symbol box is unticked, in the dark and the light theme (02 .msw.dim).</summary>
		public static readonly (float Dark, float Light) OffOpacity = (0.68f, 0.65f);

		/// <summary>How opaque the tile is while Status markers is off, its Symbol box ticked (02's greyed states, .msw.dis).</summary>
		public static readonly (float Dark, float Light) GreyedOpacity = (0.38f, 0.58f);

		/// <summary>How opaque the tile is while Status markers is off, its Symbol box unticked (02's greyed states, .msw.dim.dis).</summary>
		public static readonly (float Dark, float Light) GreyedOffOpacity = (0.28f, 0.50f);

		private readonly Token _back;
		private Token _border;

		public MarkerTileElement(string name, Token back, Token border)
			: base(name, Color.Empty, TileStyle.Marker)
		{
			this._back = back;
			this._border = border;
		}

		internal override Cursor PointerCursor => this.IsLive ? Cursors.Hand : null;

		/// <summary>
		/// Shows the tile for its row: live only while the status's Symbol box is ticked and the row is live, and as see-through and bordered as
		/// the drawings show each of the four
		/// </summary>
		internal void ShowFor(bool symbol, bool live)
		{
			this.Enabled = symbol && live;
			this._border = !live ? Token.PreviewsGreyedStatesAndPickedFileCScMswDisabledBorder : symbol ? Token.PreviewsCNmMswBorder : Token.PreviewsCScMswDimBorder;
			this.Opacity = live ? (symbol ? (1f, 1f) : OffOpacity) : (symbol ? GreyedOpacity : GreyedOffOpacity);
		}

		// The symbol in the tile shows the tile's colour
		protected override void ColorChanged()
		{
			foreach (MarkerSlotElement slot in this.Children.OfType<MarkerSlotElement>())
			{
				slot.ShowIn(this.Color);
			}
		}

		public override void Paint(PaintContext context)
		{
			Ink rest = this._border;
			// A tile that isn't live shows no hover: a click on it does nothing
			Ink border = rest;
			if (this.IsLive)
			{
				(_, border, _) = Palette.Resolve(ElementKind.ColorTile, this.Style.ToString(), this.State, rest, rest, rest);
			}

			context.Box(this.Bounds, TileRadius, this._back, border);
			if (this.IsLive)
			{
				this.PaintStateOutline(context);
			}
		}
	}
}
