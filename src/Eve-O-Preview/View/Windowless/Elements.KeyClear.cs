using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A set key box's "×" (point 1): its own Tab stop right after its box while a key is set (00 3005, .kx.foc-out: the outer ring round
	/// the glyph's box); Space or Enter on it, or a click on its release, clears the key, so its pressed look (00 2687, .kx.prs) shows
	/// while it is held; under the pointer its hover look (00 2686). The box takes the focus back once the key is cleared. It counts clicks
	/// on the glyph and the padding around it, to the box's right edge
	/// </summary>
	public sealed class KeyClearElement : Element
	{
		// The glyph's box (.kx: the × at 12 px with line-height 1) and its radius
		public const float GlyphBoxHeight = 12f;
		public const float GlyphBoxRadius = 3f;

		private readonly KeyBoxElement _box;

		public KeyClearElement(KeyBoxElement box)
			: base(box.Name + "Clear")
		{
			this._box = box;
			// Its screen-reader name: "Clear", row 719ea396ad (the names for icon-only elements, 2026-12-07); the page gives the row's
			// text in its language (KeyBoxElement.ClearName)
			this.ScreenReaderName = KeyClearElement.EnglishName;
		}

		internal const string EnglishName = "Clear";

		// The row of its name (the names for icon-only elements, 2026-12-07)
		internal const string NameRow = "719ea396ad";

		/// <summary>
		/// The page's name for it (KeyBoxElement.ClearName), else row 719ea396ad in its canvas's language, so a page that names no "×" of its
		/// own never leaves it English in another language
		/// </summary>
		public override string AccessibleNameText => (this.Canvas != null && string.Equals(this.ScreenReaderName, KeyClearElement.EnglishName, System.StringComparison.Ordinal))
			? TextAlternates.Text(new TextAlternate { Key = KeyClearElement.NameRow, Locale = "Windowless.t." + KeyClearElement.NameRow }, this.Canvas.Language, KeyClearElement.EnglishName)
			: base.AccessibleNameText;

		public override ElementKind Kind => ElementKind.Button;

		public override bool Focusable => true;

		public override bool TakesPointer => true;

		internal override bool TakesEnter => true;

		public override AccessibleRole Role => AccessibleRole.PushButton;

		/// <summary>The glyph's box, centred on the glyph (.kx: the glyph's width, 12 px high).</summary>
		public RectangleF GlyphBox
		{
			get
			{
				RectangleF glyph = this._box.ClearBounds;
				float width = KeyBoxElement.ClearHoverWidth - (2f * KeyBoxElement.ClearHoverPadding) - 2f;
				PointF middle = new PointF(glyph.Left + (glyph.Width / 2f), glyph.Top + (glyph.Height / 2f));
				return new RectangleF(middle.X - (width / 2f), middle.Y - (GlyphBoxHeight / 2f), width, GlyphBoxHeight);
			}
		}

		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.GlyphBox, GlyphBoxRadius);

		public override void Click(PointF point)
		{
			this._box.ClearKey();
		}

		public override void Activate()
		{
			this._box.ClearKey();
		}

		public override void Paint(PaintContext context)
		{
			// A disabled set key box draws its "×" greyed and acting on nothing (05:1274, light:1313; the coordinator's correction of
			// 2026-12-07)
			if (!this.IsLive)
			{
				context.Icon(IconName.Cross, this._box.ClearBounds, Palette.Look(ElementKind.KeyBox, "Clear", StateSlot.Disabled).Text.Value);
				return;
			}

			ElementStates states = this.State;
			if (this._box.Cell != null)
			{
				this.PaintInCell(context, states);
				return;
			}

			string variant = this._box.Refused ? "RefusedClear" : "Clear";
			Ink glyph = this._box.Refused ? Palette.Look(ElementKind.KeyBox, variant, StateSlot.Refused).Text.Value : Token.KeyClear;
			StateSlot? slot = (states & ElementStates.Pressed) != 0 ? StateSlot.Pressed : (states & ElementStates.Hovered) != 0 ? StateSlot.Hover : (StateSlot?)null;
			StateLook look = slot.HasValue ? Palette.Look(ElementKind.KeyBox, variant, slot.Value) : null;
			RectangleF clear = this._box.ClearBounds;
			if (look != null)
			{
				// .kx.hov / .kx.prs: the glyph's box with 3 px at the sides and a 1 px border, 15.02 x 14, radius 3, centred on the glyph
				PointF middle = new PointF(clear.Left + (clear.Width / 2f), clear.Top + (clear.Height / 2f));
				context.Box(new RectangleF(middle.X - (KeyBoxElement.ClearHoverWidth / 2f), middle.Y - (KeyBoxElement.ClearHoverHeight / 2f), KeyBoxElement.ClearHoverWidth, KeyBoxElement.ClearHoverHeight), KeyBoxElement.ClearHoverRadius, look.Fill, look.Border);
				glyph = look.Text ?? glyph;
			}

			context.Icon(IconName.Cross, clear, glyph);
		}

		// A key cell's "×" (.hk-cell .hx): its row's colour; hovered or held, the glyph's box with 2 px at its sides, radius 2, no border
		// (00:1473-1474, light 1783-1784)
		private void PaintInCell(PaintContext context, ElementStates states)
		{
			RectangleF clear = this._box.ClearBounds;
			Ink glyph = this._box.Cell.KeyClear;
			StateSlot? slot = (states & ElementStates.Pressed) != 0 ? StateSlot.Pressed : (states & ElementStates.Hovered) != 0 ? StateSlot.Hover : (StateSlot?)null;
			StateLook look = slot.HasValue ? Palette.Look(ElementKind.KeyBox, "CellClear", slot.Value) : null;
			if (look != null)
			{
				context.Box(RectangleF.Inflate(clear, CellHoverPadding, 0f), CellHoverRadius, look.Fill, null);
				glyph = look.Text ?? glyph;
			}

			context.Icon(IconName.Cross, clear, glyph);
		}

		// .hk-cell .hx.hov: padding 0 2 px, radius 2
		public const float CellHoverPadding = 2f;
		public const float CellHoverRadius = 2f;
	}
}
