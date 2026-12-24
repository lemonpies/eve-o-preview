using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// What an element paints with: the Graphics, the window's scale and palette and language, and the drawing helpers every element uses so
	/// the mock-up's rules hold everywhere (README section 9): a logical px times the scale, rounded to a whole device px; a hairline is 1 device
	/// px at every scale; lines and bands filled without smoothing, only curves smoothed; a box's border drawn inside its box, as the browser
	/// draws it; text by MockupText. A window's paint on Windows draws on its Direct2D surface: the Graphics is then the surface's stand-in,
	/// and what is drawn on it goes to the GPU (PaintTarget, PaintContext.Layers.cs)
	/// </summary>
	public sealed partial class PaintContext
	{
		public PaintContext(Graphics graphics, float scale, Palette palette, string language)
		{
			this.Graphics = graphics;
			this.Scale = scale;
			this.Palette = palette;
			this.Language = language;
		}

		public Graphics Graphics { get; }

		public float Scale { get; }

		public Palette Palette { get; }

		public string Language { get; }

		/// <summary>A logical length in device px, rounded (a half away from zero).</summary>
		public int Px(float logical)
		{
			return PaintContext.ToDevice(logical, this.Scale);
		}

		public static int ToDevice(float logical, float scale)
		{
			return (int)Math.Round(logical * scale, MidpointRounding.AwayFromZero);
		}

		/// <summary>A logical rectangle in device px: each edge rounded on its own, so neighbours meet without a gap.</summary>
		public Rectangle Device(RectangleF logical)
		{
			return PaintContext.ToDevice(logical, this.Scale);
		}

		public static Rectangle ToDevice(RectangleF logical, float scale)
		{
			int left = PaintContext.ToDevice(logical.Left, scale);
			int top = PaintContext.ToDevice(logical.Top, scale);
			return Rectangle.FromLTRB(left, top, Math.Max(left, PaintContext.ToDevice(logical.Right, scale)), Math.Max(top, PaintContext.ToDevice(logical.Bottom, scale)));
		}

		/// <summary>A hairline's width: 1 device px at every scale (tokens.md).</summary>
		public int Hairline => 1;

		public Font Font(FontRole role)
		{
			return EngineFonts.Get(role, this.Scale, this.Language);
		}

		/// <summary>The font a text run is drawn: its role's, or Edge's fallback for a run of symbols only (EngineFonts.RunFont, E2).</summary>
		public Font RunFont(string text, FontRole role, bool italic = false)
		{
			return EngineFonts.RunFont(text, role, this.Scale, this.Language, italic);
		}

		/// <summary>The font of a role, italic where asked (text.italic).</summary>
		public Font Font(FontRole role, bool italic)
		{
			return italic ? EngineFonts.Italic(role, this.Scale, this.Language) : EngineFonts.Get(role, this.Scale, this.Language);
		}

		/// <summary>A band or a square: filled on whole device px without smoothing.</summary>
		public void FillRect(RectangleF logical, Ink token)
		{
			this.FillDevice(this.Device(logical), token);
		}

		public void FillDevice(Rectangle device, Ink token)
		{
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			this.Graphics.SmoothingMode = SmoothingMode.None;
			PaintTarget.FillRectangle(this.Graphics, this.Palette.Brush(token), device);
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A 1 px line across a device rectangle's top (top true) or bottom row.</summary>
		public void HorizontalHairline(Rectangle device, bool top, Ink token)
		{
			this.FillDevice(new Rectangle(device.Left, top ? device.Top : device.Bottom - this.Hairline, device.Width, this.Hairline), token);
		}

		/// <summary>A 1 px line down a device rectangle's left (left true) or right column.</summary>
		public void VerticalHairline(Rectangle device, bool left, Ink token)
		{
			this.FillDevice(new Rectangle(left ? device.Left : device.Right - this.Hairline, device.Top, this.Hairline, device.Height), token);
		}

		/// <summary>
		/// A box with rounded corners (a logical radius), filled, and its 1 px border laid over the box's own edge (border null: none), as the
		/// browser draws a border inside its box (rule). Edges on whole px (PixelOffsetMode.Half), the corners smoothed; a box with no radius
		/// is filled without smoothing
		/// </summary>
		public void Box(RectangleF logical, float radius, Ink? fill, Ink? border)
		{
			Rectangle device = this.Device(logical);
			if (device.Width <= 0 || device.Height <= 0)
			{
				return;
			}

			int r = this.Px(radius);
			if (r <= 0)
			{
				if (fill.HasValue)
				{
					this.FillDevice(device, fill.Value);
				}

				if (border.HasValue)
				{
					this.HorizontalHairline(device, true, border.Value);
					this.HorizontalHairline(device, false, border.Value);
					this.VerticalHairline(device, true, border.Value);
					this.VerticalHairline(device, false, border.Value);
				}

				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath outer = PaintContext.RoundedPath(device, r))
			{
				// On the GPU the fill is Direct2D's own rounded rectangle, as the path lays its arcs (PaintContext.Layers.cs)
				if (fill.HasValue && !this.FillRoundedOnGpu(device, r, this.Palette[fill.Value]))
				{
					PaintTarget.FillPath(this.Graphics, this.Palette.Brush(fill.Value), outer);
				}

				// and its border Direct2D's own stroke
				if (border.HasValue && !this.BorderRoundedOnGpu(device, r, this.Palette[border.Value]))
				{
					using (GraphicsPath ring = this.Ring(device, r))
					{
						PaintTarget.FillPath(this.Graphics, this.Palette.Brush(border.Value), ring);
					}
				}
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// A rounded window's edge (<see cref="Canvas.WindowRadius"/>): all of the device rectangle outside its rounded inside, a hairline in and
		/// with the radius less a hairline, as the browser draws a 1 px border with border-radius and cuts what is inside to it
		/// </summary>
		public void WindowEdge(Rectangle device, float radius, Ink token)
		{
			Rectangle inside = Rectangle.Inflate(device, -this.Hairline, -this.Hairline);
			if (inside.Width <= 0 || inside.Height <= 0)
			{
				this.FillDevice(device, token);
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath edge = new GraphicsPath(FillMode.Alternate))
			{
				edge.AddRectangle(device);
				using (GraphicsPath insidePath = PaintContext.RoundedPath(inside, Math.Max(0, this.Px(radius) - this.Hairline)))
				{
					edge.AddPath(insidePath, false);
				}

				PaintTarget.FillPath(this.Graphics, this.Palette.Brush(token), edge);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// The keyboard focus's mark round a logical rectangle whose corners have a logical radius (00-shared-states-and-pickers.html 259-262):
		/// Outer 2 px from 1 px outside it, Inset its 2 px inside edge (the 1 px border and the 1 px shadow within it), Row the 2 px inside a
		/// row's edge, all in the accent colour; Thumb 2 px from 2 px outside a slider's thumb, in the slider's focus colour. An outline follows
		/// the corner radius grown by its distance from the edge, as the browser draws it
		/// </summary>
		public void FocusRing(FocusRing ring, RectangleF logical, float radius)
		{
			Rectangle device = this.Device(logical);
			int r = this.Px(radius);
			(int from, int to, Token token) = ring switch
			{
				Windowless.FocusRing.Outer => (this.Px(1f), this.Px(3f), Token.Accent),
				Windowless.FocusRing.Thumb => (this.Px(2f), this.Px(4f), Token.SliderFocusRing),
				_ => (-this.Px(2f), 0, Token.Accent),
			};
			Rectangle outer = Rectangle.Inflate(device, to, to);
			Rectangle inner = Rectangle.Inflate(device, from, from);
			int outerRadius = r > 0 ? Math.Max(0, r + to) : 0;
			int innerRadius = r > 0 ? Math.Max(0, r + from) : 0;
			this.RingDevice(outer, outerRadius, inner, innerRadius, this.Palette[token]);
		}

		/// <summary>The band between two rounded device rectangles (the inner one inside the outer), in a colour; corners smoothed.</summary>
		public void RingDevice(Rectangle outer, int outerRadius, Rectangle inner, int innerRadius, Color color)
		{
			if (outer.Width <= 0 || outer.Height <= 0)
			{
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = outerRadius > 0 || innerRadius > 0 ? SmoothingMode.AntiAlias : SmoothingMode.None;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			SolidBrush brush = this.Palette.Brush(Ink.State(color, color));
			using (GraphicsPath ring = PaintContext.RoundedPath(outer, outerRadius))
			{
				if (inner.Width > 0 && inner.Height > 0)
				{
					using (GraphicsPath hole = PaintContext.RoundedPath(inner, innerRadius))
					{
						ring.AddPath(hole, false);
					}
				}

				ring.FillMode = FillMode.Alternate;
				PaintTarget.FillPath(this.Graphics, brush, ring);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A rounded device rectangle filled in a colour (user data: a colour tile's, a chip's dot), corners smoothed.</summary>
		public void FillRoundedDevice(Rectangle device, int radius, Color color)
		{
			this.RingDevice(device, radius, Rectangle.Empty, 0, color);
		}

		/// <summary>
		/// A disc filling a device rectangle (a "radius 50 %" box, 06's pill dot), each px laid over at the part of it the ellipse covers (16 x 16
		/// samples a px): the same mirrored left to right and top to bottom, as the browser draws it. GDI+'s smoothed ellipse leant one step right
		/// and low (06's dot at 467,172 had 52 and 56 on its top row where its mirror has the same)
		/// </summary>
		public void Disc(Rectangle device, Color color)
		{
			// On the GPU Direct2D's own ellipse, whose coverage is exact and so mirrored too (PaintContext.Layers.cs)
			if (this.DiscOnGpu(device, color))
			{
				return;
			}

			const int samples = 16;
			float rx = device.Width / 2f, ry = device.Height / 2f;
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			this.Graphics.SmoothingMode = SmoothingMode.None;
			using SolidBrush brush = new SolidBrush(color);
			for (int y = 0; y < device.Height; y++)
			{
				for (int x = 0; x < device.Width; x++)
				{
					int inside = 0;
					for (int j = 0; j < samples; j++)
					{
						float dy = (y + ((j + 0.5f) / samples) - ry) / ry;
						for (int i = 0; i < samples; i++)
						{
							float dx = (x + ((i + 0.5f) / samples) - rx) / rx;
							inside += (dx * dx) + (dy * dy) <= 1f ? 1 : 0;
						}
					}

					if (inside > 0)
					{
						brush.Color = Palette.WithOpacity(color, inside / (float)(samples * samples));
						this.Graphics.FillRectangle(brush, device.Left + x, device.Top + y, 1, 1);
					}
				}
			}

			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>A box rounded at its top corners only (a raised tab, CSS "radius r r 0 0"), filled.</summary>
		public void TopRoundedBox(RectangleF logical, float radius, Ink fill)
		{
			Rectangle r = this.Device(logical);
			int d = Math.Min(2 * this.Px(radius), Math.Min(r.Width, 2 * r.Height));
			if (r.Width <= 0 || r.Height <= 0)
			{
				return;
			}

			if (d <= 0)
			{
				this.FillDevice(r, fill);
				return;
			}

			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			{
				path.AddArc(r.Left, r.Top, d, d, 180, 90);
				path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
				path.AddLine(r.Right, r.Bottom, r.Left, r.Bottom);
				path.CloseFigure();
				PaintTarget.FillPath(this.Graphics, this.Palette.Brush(fill), path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		/// <summary>
		/// A symbol glyph in Segoe UI Symbol (a check box's tick "✓", a number box's "▲" and "▼") centred in a logical rectangle, at a px size
		/// with the CSS line height 1. The mock-ups' font has no "✓", and the browser draws it in Segoe UI Symbol, so the engine does too
		/// </summary>
		public void Glyph(string glyph, float sizePx, bool bold, Ink color, RectangleF logical)
		{
			this.Glyph(glyph, EngineFonts.Symbol(sizePx, bold, this.Scale), sizePx, color, logical);
		}

		/// <summary>
		/// A glyph of the glyph rule (a symbols-only text no kind draws) centred in a logical rectangle, in its font (EngineFonts.GlyphFont); a regular
		/// one in a fallback font (Segoe UI Symbol; Cambria Math, the grips "⋮⋮") on its line's baseline (RegularSymbol)
		/// </summary>
		public void GlyphText(string glyph, float sizePx, bool bold, Ink color, RectangleF logical, float spacing = 0f)
		{
			Font font = EngineFonts.GlyphFont(glyph, sizePx, bold, this.Scale);
			if (!font.Bold && (string.Equals(font.FontFamily.Name, EngineFonts.SymbolFamily, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(font.FontFamily.Name, EngineFonts.MathFamily, StringComparison.OrdinalIgnoreCase)))
			{
				this.RegularSymbol(glyph, font, sizePx, color, logical, spacing);
				return;
			}

			this.Glyph(glyph, font, sizePx, color, logical, spacing);
		}

		/// <summary>
		/// A regular symbol of the glyph rule in a fallback font (Segoe UI Symbol; the grips' Cambria Math) where Edge draws it (ruling (5), round 3):
		/// centred on its advance as Glyph centres it, and on the baseline of its box's own line, laid out in the mock-ups' font with the
		/// fallback glyph standing on it (MockupText.FallbackBaseline), as BoldSymbol stands the bold tick. The line is the box where the box is
		/// one line high (a grip, 10 px on 11.5: its own font's centred line stood it a row high), else the line Glyph centres (CSS line height 1).
		/// Context.Glyph's callers (the drop-down and tray ticks, the number box arrows, the accordion mark) keep Glyph's centred line
		/// </summary>
		private void RegularSymbol(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing)
		{
			float width = MockupText.Width(glyph, font, spacing * this.Scale);
			float line = (logical.Height >= sizePx - 0.01f && logical.Height <= LineBoxHeight * sizePx ? logical.Height : sizePx) * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			MockupText.DrawGlyphs(this.Graphics, glyph, font, this.Palette[color], left, baseline, spacing * this.Scale);
		}

		// The most a glyph's own line box is high, in its font sizes: the mock-ups' line heights run from 1 to 1.35
		private const float LineBoxHeight = 1.35f;

		// Centred with its letter-spacing (logical px after each character: 02's grips "⋮⋮", glyphSpacing -1)
		private void Glyph(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing = 0f)
		{
			if (glyph == EngineFonts.Square)
			{
				this.Square(font, sizePx, color, logical);
				return;
			}

			if (font.Bold && string.Equals(font.FontFamily.Name, EngineFonts.SymbolFamily, StringComparison.OrdinalIgnoreCase))
			{
				this.BoldSymbol(glyph, font, sizePx, color, logical, spacing);
				return;
			}

			// Centred on its ink: a synthetic bold's ink is its advance and the bold offset (takes the offset off the advance; the tick
			// trace's 8 x 8 px "✓" stands where Edge's does)
			float width = MockupText.Width(glyph, font, spacing * this.Scale) + (MockupText.SyntheticBold(font) ? MockupText.BoldOffset(font, this.Graphics) : 0f);
			float line = sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			MockupText.DrawSpaced(this.Graphics, glyph, font, this.Palette[color], left, top, line, spacing * this.Scale);
		}

		/// <summary>
		/// A bold symbol (a ticked box's bold "✓", synthetic bold in Segoe UI Symbol) where Edge draws it: centred on its regular advance, as
		/// the browser centres a synthetic bold, whose ink grows half the bold offset on every side (MockupText.DrawBoldGlyphs); and on the
		/// baseline of its box's own line: the browser lays that line out in the element's font, the mock-ups' own, at the line height the box
		/// inherits from the body (1.15), and the fallback glyph stands on it (MockupText.FallbackBaseline). Every ticked box of 00, 03 and 06
		/// in Edge's renders: its ink centre within 0.26 px of Edge's
		/// </summary>
		private void BoldSymbol(string glyph, Font font, float sizePx, Ink color, RectangleF logical, float spacing)
		{
			float width = this.LayoutWidth(MockupText.Width(glyph, font, spacing * this.Scale));
			float line = InheritedLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			MockupText.DrawBoldGlyphs(this.Graphics, glyph, font, this.Palette[color], left, baseline, spacing * this.Scale);
		}

		/// <summary>
		/// The glyph check box's regular "✓" (.ck .g.on of 01, 02 and 07, 9.5 px) as Edge draws it in the mock-ups' renders: Segoe UI Symbol's
		/// outline, unhinted (GDI+'s hinted text drew it smaller and less than half as heavy), as large as Edge's ink (GlyphTickGrowth) and filled
		/// twice with smoothing, which gives its edges Edge's coverage (its weight within 3 % of Edge's in every ticked .ck of 01, 02 and 07, dark
		/// and light); centred on its advance as the browser lays it out (LayoutWidth), GlyphTickRight to the right, on the baseline of its box's
		/// own line in the mock-ups' font (an icon box's line, as high as its px): its ink centre within 0.2 px of Edge's
		/// (Engine1236GlyphTickTests)
		/// </summary>
		public void GlyphTick(string glyph, float sizePx, Ink color, RectangleF logical)
		{
			Font font = EngineFonts.Symbol(sizePx * GlyphTickGrowth, false, this.Scale);
			float width = this.LayoutWidth(MockupText.Width(glyph, font));
			float line = GlyphTickLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f) + (GlyphTickRight * this.Scale);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			float px = MockupText.Px(font, this.Graphics);
			float ascent = px * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style);
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (SolidBrush brush = new SolidBrush(this.Palette[color]))
			{
				path.AddString(glyph, font.FontFamily, (int)font.Style, px, new PointF(left, baseline - ascent), StringFormat.GenericTypographic);
				PaintTarget.FillPath(this.Graphics, brush, path);
				PaintTarget.FillPath(this.Graphics, brush, path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		// The line of the glyph check box's tick box (.g, an icon box: line-height 1); the .ck's 1.25 puts its baseline a px off Edge's where
		// the box stands 0.75 px or more below a whole px (07's wizard-4 boxes at 154.75 and 195.91, 01's at 274.86)
		private const float GlyphTickLine = 1f;

		// Edge's ink of the 9.5 px "✓" (.ck .g.on in 01's, 02's and 07's renders) is 1.15 times Segoe UI Symbol's outline at that size, and its
		// centre 0.25 px right of the outline's centred on its advance (measured over every ticked .ck of the three pages)
		private const float GlyphTickGrowth = 1.15f;
		private const float GlyphTickRight = 0.25f;

		/// <summary>
		/// 00's mixed-state square "■" where Edge draws it: filled from the outline of the face the browser draws it in (the mock-ups' font,
		/// Segoe UI Semibold for 00's bold square: MockupText.FaceOf), its pen at the box's middle less half its advance as the browser lays
		/// the advance out (whole 1/64 px, rounded up: Blink's LayoutUnit), on the baseline of the box's own line, as the bold tick's
		/// (BoldSymbol). GDI+'s DrawString put its ink 0.154 px left of that place
		/// </summary>
		private void Square(Font font, float sizePx, Ink color, RectangleF logical)
		{
			Font face = MockupText.FaceOf(font);
			float width = this.LayoutWidth(MockupText.Width(EngineFonts.Square, font));
			float line = InheritedLine * sizePx * this.Scale;
			float left = (((logical.Left + logical.Right) / 2f) * this.Scale) - (width / 2f);
			float top = (((logical.Top + logical.Bottom) / 2f) * this.Scale) - (line / 2f);
			float baseline = MockupText.FallbackBaseline(EngineFonts.MockupFace(sizePx, this.Scale), this.Graphics, top, line);
			float px = MockupText.Px(face, this.Graphics);
			float ascent = px * face.FontFamily.GetCellAscent(face.Style) / face.FontFamily.GetEmHeight(face.Style);
			SmoothingMode smoothing = this.Graphics.SmoothingMode;
			PixelOffsetMode offset = this.Graphics.PixelOffsetMode;
			this.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			this.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (SolidBrush brush = new SolidBrush(this.Palette[color]))
			{
				path.AddString(EngineFonts.Square, face.FontFamily, (int)face.Style, px, new PointF(left, baseline - ascent), StringFormat.GenericTypographic);
				PaintTarget.FillPath(this.Graphics, brush, path);
			}

			this.Graphics.PixelOffsetMode = offset;
			this.Graphics.SmoothingMode = smoothing;
		}

		// A glyph's advance (device px) as the browser lays it out: in whole 1/64 logical px, rounded up (Blink's LayoutUnit; Edge's 9 px "✓"
		// is 6.75 px wide where its advance is 6.7412, its 8 px "■" 4.84375 where it is 4.8320)
		private float LayoutWidth(float device)
		{
			return (float)Math.Ceiling(device / this.Scale * 64f) / 64f * this.Scale;
		}

		// The mock-ups' body line height (html, body { line-height: 1.15 } in 00, 03 and 06), which a ticked box's line inherits
		private const float InheritedLine = 1.15f;

		/// <summary>A rounded rectangle's outline on device px (radius 0: a plain rectangle).</summary>
		public static GraphicsPath RoundedPath(Rectangle r, int radius)
		{
			GraphicsPath path = new GraphicsPath();
			int d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
			if (d <= 0)
			{
				path.AddRectangle(r);
				return path;
			}

			path.AddArc(r.Left, r.Top, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}

		/// <summary>The CSS line box of a role's font at a line-height factor, in device px.</summary>
		public float LineBox(FontRole role, float factor)
		{
			return factor * EngineFonts.SizePx(role) * this.Scale;
		}

		/// <summary>
		/// One line of text by MockupText: its left at a logical x, its CSS line box (factor times the font's size, 1.15 by default) centred on
		/// the logical rectangle's middle; cut with "…" at the rectangle's right only when cut is true (user data, README section 2)
		/// </summary>
		public void Text(string text, FontRole role, Ink color, RectangleF logical, bool cut = false, float factor = 1.15f)
		{
			this.Text(text, role, this.Palette[color], logical, cut, factor);
		}

		/// <summary>One line of text in a colour between two of the palette's (a side-menu item while its press animation runs).</summary>
		public void Text(string text, FontRole role, Color color, RectangleF logical, bool cut = false, float factor = 1.15f)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			float line = this.LineBox(role, factor);
			float left = this.Px(logical.Left);
			float top = (logical.Top * this.Scale) + (((logical.Height * this.Scale) - line) / 2f);
			float maxWidth = cut ? Math.Max(1f, (logical.Right * this.Scale) - left) : 0f;
			MockupText.DrawLine(this.Graphics, text, this.Font(role), color, left, top, line, maxWidth);
		}

		/// <summary>A wrapped text from a logical top-left, each line one CSS line box (factor times the font's size) high.</summary>
		public void Wrapped(string text, FontRole role, Ink color, RectangleF logical, float factor)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			float line = this.LineBox(role, factor);
			MockupText.DrawWrapped(this.Graphics, text, this.Font(role), this.Palette[color], this.Px(logical.Left), logical.Top * this.Scale, logical.Width * this.Scale, line);
		}

		/// <summary>An icon of the registry, in a token's colour, into a logical square.</summary>
		public void Icon(IconName icon, RectangleF logical, Ink color)
		{
			IconRegistry.Draw(this.Graphics, icon, this.Device(logical), this.Palette[color]);
		}
	}
}
