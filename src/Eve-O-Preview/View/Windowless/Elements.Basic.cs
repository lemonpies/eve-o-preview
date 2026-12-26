using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A drawn box: a window band, a card, a list's frame, a body. Its fill and 1 px border (inside the box) by token, its corner radius in
	/// logical px, and 1 px lines along any of its edges (the top bar's bottom line, the footer's top line, the side menu's right line). A box
	/// the mock-up writes a text in (06's footer) draws its laid-out text in its text token
	/// </summary>
	public class BoxElement : Element
	{
		public BoxElement(string name)
			: base(name)
		{
		}

		public override ElementKind Kind => ElementKind.Box;

		public Token? Fill { get; set; }

		public Token? Border { get; set; }

		public float Radius { get; set; }

		public Token? TopLine { get; set; }

		public Token? BottomLine { get; set; }

		public Token? RightLine { get; set; }

		/// <summary>
		/// Its border side by side (top, right, bottom, left; null or a width of 0: none) where the drawn sides differ (E24): a 1 px side is a
		/// hairline on whole device px, a wider one a band of its width, inside the box
		/// </summary>
		public (float Width, Token Ink)?[] Sides { get; set; }

		/// <summary>
		/// A collapsed table's cell borders (the record's collapse, border-collapse: collapse), taken from its cells: each side centred on its
		/// cell's edge and painted after all the cells, as the browser paints them (00's add-character table: the head's bottom line at
		/// 144.92-145.92, pixel 145, where the cell's own line inside it stood at 144). Null: the cells paint their own
		/// </summary>
		internal List<(Element Element, (float Width, Token Ink)?[] Sides)> CollapsedBorders { get; set; }

		/// <summary>The colour of the box's own text (its LayoutLines), or null for a box without text.</summary>
		public Token? TextInk { get; set; }

		/// <summary>
		/// A glyph of the glyph rule the box draws itself (04's "#" header cell .c: E3), in GlyphInk over its own fill and borders, centred
		/// in its content box (GlyphInsets inside its bounds); null: none
		/// </summary>
		public string Glyph { get; set; }

		public float GlyphPx { get; set; }

		public bool GlyphBold { get; set; }

		public Token GlyphInk { get; set; } = Token.Text;

		/// <summary>The content box's insets inside the bounds (padding and border: top, right, bottom, left), where the glyph is centred.</summary>
		public float[] GlyphInsets { get; set; }

		/// <summary>
		/// The glyph stands at its content box's start, not centred in it, where the box is wider than the glyph (07's "#" header cell: a
		/// label 36 px wide that its record lays out from its 7 px padding, text-align start)
		/// </summary>
		public bool GlyphAtStart { get; set; }

		/// <summary>
		/// The box's text is user data (a name, a key) the record draws cut with "…": it is cut where the box's room for text ends, this far
		/// inside its right edge (padding and border), the end mark inside it. Null: never cut
		/// </summary>
		public float? TextCutInset { get; set; }

		/// <summary>The part of the box's text that is names: only it is cut, the words around it stay whole (a).</summary>
		public string TextNamePart { get; set; }

		/// <summary>Whether the box's user-data text is cut now (TextCutInset), as Paint cuts it.</summary>
		public bool IsCut => this.CutText() != null;

		/// <summary>
		/// The cut-name tooltip's text while the box's user-data text is cut: its names (TextNamePart) where it has them, else its whole text;
		/// null while it is whole or never cut
		/// </summary>
		internal string CutText()
		{
			Canvas canvas = this.Canvas;
			if (!this.TextCutInset.HasValue || this.LayoutLines == null || canvas == null)
			{
				return null;
			}

			float scale = canvas.EngineScale;
			string language = canvas.Language ?? EngineFonts.CurrentLanguage;
			float cutAt = this.Bounds.Right - this.TextCutInset.Value;
			foreach (LayoutRun run in this.LayoutLines.SelectMany(l => l.Runs).Where(r => r.Text != null))
			{
				if (MockupText.IsCut(run.Text, EngineFonts.Get(run.Role, scale, language), (cutAt - run.TextLeft) * scale))
				{
					return !string.IsNullOrEmpty(this.TextNamePart) && run.Text.Contains(this.TextNamePart, StringComparison.Ordinal) ? this.TextNamePart : run.Text;
				}
			}

			return null;
		}

		/// <summary>The box's text is struck through, as the record's text.strike says (a forgotten row's name).</summary>
		public bool TextStrike { get; set; }

		/// <summary>Its 1 px border, and its 1 px sides, are dashed (the record's borderStyle; 02's Dummy canvas, PaintContext.Dashes.cs).</summary>
		public bool Dashed { get; set; }

		/// <summary>A press on the box and a drag move the borderless window (its background: the top bar, the window's empty parts).</summary>
		public bool MovesWindowOnDrag { get; set; }

		public override bool MovesWindow => this.MovesWindowOnDrag;

		/// <summary>What a click on the box does (a reached step of the setup wizard's bar): a button with a hand cursor, no Tab stop; null: none.</summary>
		internal Action ClickAction { get; set; }
		public override bool TakesPointer => this.ClickAction != null || base.TakesPointer;
		internal override Cursor PointerCursor => this.ClickAction != null ? Cursors.Hand : null;
		protected override bool NamedByContent => this.ClickAction != null;
		public override void Click(PointF point) => this.ClickAction?.Invoke();
		public override void Activate() => this.ClickAction?.Invoke();

		/// <summary>A body that scrolls past the ceiling: its children are painted inside it only.</summary>
		public bool Clips { get; set; }

		public override bool ClipsChildren => this.Clips;

		/// <summary>The radius its children are clipped at inside its border, while it clips (a list's frame round a table: radius 6); 0: square.</summary>
		public float ClipCorner { get; set; }

		internal override float ClipRadius => this.Clips ? this.ClipCorner : 0f;

		/// <summary>
		/// The box is the window itself (a record's rounded root: PageFromData.Build): in a live paint of a window DWM rounds it is square, its
		/// corners cut by DWM alone, whose radius is its own at each scale (PaintContext.SquareWindow)
		/// </summary>
		internal bool IsWindowBox { get; set; }

		private bool SquareIn(PaintContext context) => this.IsWindowBox && context.SquareWindow;

		internal override float ClipRadiusIn(PaintContext context) => this.SquareIn(context) ? 0f : this.ClipRadius;

		// A box clips inside its border, as CSS's overflow: hidden clips at the padding box; one with no border clips at its edge (06's import
		// preview table body, .tscroll in the .tbox's 1 px border: its head row's fill met the border). A collapsed table's own border, taken into
		// its cells' (CollapsedBorders), is still its border: it clips inside it, so its outer collapsed borders are clipped off as the browser
		// clips them (03's place-tbl, overflow hidden with its radius: no outer edge and no last row's line)
		internal override bool ClipsInsideHairline => this.Border.HasValue || (this.Sides?.Any(s => s?.Width > 0f) ?? false)
			|| (this.CollapsedBorders?.Any(b => ReferenceEquals(b.Element, this) && b.Sides.Any(s => s?.Width > 0f)) ?? false);

		public override AccessibleRole Role => this.ClickAction != null ? AccessibleRole.PushButton : this.TextInk.HasValue ? AccessibleRole.StaticText : AccessibleRole.Grouping;

		public override void Paint(PaintContext context)
		{
			// A cell of a row the pointer is on or presses, where the row takes the pointer for its tick, takes the row's hover or pressed fill
			this.PaintBox(context, this.Fill.HasValue ? TableRowElement.CellFill(this) ?? this.Fill : null, this.Border);
			if (this.TextInk.HasValue && this.LayoutLines != null)
			{
				// In a dragged row its text takes the ghost's or the lifted row's colour, as a label's does
				Ink ink = ListRowElement.DragTextOf(this, this.TextInk.Value) ?? this.TextInk.Value;
				LayoutText.Draw(context, this.LayoutLines, context.Palette[ink], null, null, this.TextCutInset.HasValue ? this.Bounds.Right - this.TextCutInset.Value : 0f, new TextStyle(false, 0f, this.TextStrike), this.TextNamePart);
			}

			Rectangle device = context.Device(this.Bounds);
			if (this.TopLine.HasValue)
			{
				context.HorizontalHairline(device, true, this.TopLine.Value);
			}

			if (this.BottomLine.HasValue)
			{
				context.HorizontalHairline(device, false, this.BottomLine.Value);
			}

			if (this.RightLine.HasValue)
			{
				context.VerticalHairline(device, false, this.RightLine.Value);
			}

			BoxElement.PaintSides(context, this.Bounds, this.Sides, this.Dashed, this.Radius);

			if (this.Glyph != null)
			{
				float[] inset = this.GlyphInsets ?? new float[4];
				RectangleF content = RectangleF.FromLTRB(this.Bounds.Left + inset[3], this.Bounds.Top + inset[0], this.Bounds.Right - inset[1], this.Bounds.Bottom - inset[2]);
				if (this.GlyphAtStart)
				{
					// centred in a box as wide as the glyph at the content's start
					content.Width = Math.Min(content.Width, MockupText.Width(this.Glyph, EngineFonts.GlyphFont(this.Glyph, this.GlyphPx, this.GlyphBold, context.Scale)) / context.Scale);
				}

				context.GlyphText(this.Glyph, this.GlyphPx, this.GlyphBold, this.GlyphInk, content);
			}
		}

		internal override void PaintAfterChildren(PaintContext context)
		{
			if (this.CollapsedBorders == null)
			{
				return;
			}

			// The browser's rule for two borders on one edge (CSS 2.1 17.6.2.1): the wider wins; at equal width a cell's wins over the table's, and
			// of two cells the one further up and left. Every side is painted, narrowest first and at equal width the table's, then the cells from
			// the last to the first, so the winner of each edge is painted last
			var order = this.CollapsedBorders.SelectMany((owner, index) => Enumerable.Range(0, Math.Min(4, owner.Sides.Length))
					.Where(side => owner.Element.IsShown && owner.Sides[side] is (float width, Token _) && width > 0f)
					.Select(side => (owner.Element, owner.Sides, Side: side, Index: index)))
				.OrderBy(s => s.Sides[s.Side].Value.Width)
				.ThenByDescending(s => s.Index);
			foreach ((Element element, (float Width, Token Ink)?[] sides, int side, int _) in order)
			{
				context.FillDevice(BoxElement.CollapsedSide(element.Bounds, sides, side, context.Scale), sides[side].Value.Ink);
			}
		}

		/// <summary>
		/// One side of a collapsed border in device px: centred on its edge, a 1 px side the one device px whose middle is nearest the edge, a
		/// wider one a band of its width; along the edge it runs on to the middle of the crossing sides it meets, so the corners join as the
		/// browser joins them (a table's outer corner included)
		/// </summary>
		internal static Rectangle CollapsedSide(RectangleF b, (float Width, Token Ink)?[] sides, int side, float scale)
		{
			float Half(int at) => at < sides.Length && sides[at] is (float width, Token _) && width > 0f ? (width == 1f ? 0.5f : width * scale / 2f) : 0f;
			int Px(float device) => (int)Math.Round(device, MidpointRounding.AwayFromZero);
			float edge = (side == 0 ? b.Top : side == 1 ? b.Right : side == 2 ? b.Bottom : b.Left) * scale;
			int from = Px(edge - Half(side));
			int to = Math.Max(from + 1, Px(edge + Half(side)));
			if (side % 2 == 0)
			{
				int left = Px((b.Left * scale) - Half(3));
				return new Rectangle(left, from, Math.Max(0, Px((b.Right * scale) + Half(1)) - left), to - from);
			}

			int top = Px((b.Top * scale) - Half(0));
			return new Rectangle(from, top, to - from, Math.Max(0, Px((b.Bottom * scale) + Half(2)) - top));
		}

		/// <summary>
		/// A border drawn side by side (top, right, bottom, left; null or a width of 0: none) inside its bounds: a 1 px side a hairline on whole
		/// device px (dashed where the border is), a wider one a band of its width. One width wider than 1 px all round in one colour on a rounded
		/// box is a ring that follows the radius outside and the radius less the width inside, as the browser draws it (02's dummy preview, 4 px
		/// at radius 3; the batch-1 review's N16). A box's and a label's own box (LabelElement.BoxSides)
		/// </summary>
		internal static void PaintSides(PaintContext context, RectangleF b, (float Width, Token Ink)?[] sides, bool dashed, float radius)
		{
			Rectangle device = context.Device(b);
			if (radius > 0f && !dashed && sides != null && sides.Length == 4 && sides[0] is (float all, Token one) && all > 1f && sides.All(s => s == sides[0]))
			{
				int width = context.Px(all);
				int outer = context.Px(radius);
				context.RingDevice(device, outer, Rectangle.Inflate(device, -width, -width), Math.Max(0, outer - width), context.Palette[one]);
				return;
			}

			for (int i = 0; sides != null && i < 4 && i < sides.Length; i++)
			{
				if (!(sides[i] is (float width, Token ink)) || width <= 0f)
				{
					continue;
				}

				if (width == 1f && dashed)
				{
					context.DashedSide(device, i, ink);
					continue;
				}

				if (width == 1f)
				{
					if (i % 2 == 0)
					{
						context.HorizontalHairline(device, i == 0, ink);
					}
					else
					{
						context.VerticalHairline(device, i == 3, ink);
					}

					continue;
				}

				context.FillRect(i == 0 ? new RectangleF(b.Left, b.Top, b.Width, width) : i == 1 ? new RectangleF(b.Right - width, b.Top, width, b.Height)
					: i == 2 ? new RectangleF(b.Left, b.Bottom - width, b.Width, width) : new RectangleF(b.Left, b.Top, width, b.Height), ink);
			}
		}

		/// <summary>The box's fill and its 1 px border in a look (its own, or a dragged part's: NineCellElement), dashed where it is.</summary>
		internal void PaintBox(PaintContext context, Ink? fill, Ink? border)
		{
			float radius = this.SquareIn(context) ? 0f : this.Radius;
			if (this.Dashed && border.HasValue)
			{
				context.DashedBox(this.Bounds, radius, fill, border.Value);
				return;
			}

			context.Box(this.Bounds, radius, fill, border);
		}
	}

	/// <summary>Where a one-line text stands in its box.</summary>
	public enum TextAlign
	{
		Left,
		Right,
		Center,
	}

	/// <summary>
	/// A drawn text (README section 9: MockupText, never a Label, TextRenderer or GDI): one line in its CSS line box in the middle of its
	/// bounds, or wrapped from its top. A mock-up text is never cut (README section 2: the layout makes room); user data (a profile, character
	/// or group name, a path) is cut with "…" at its right edge, and only while it is cut its full text shows on hover (the one tooltip allowed)
	/// </summary>
	public partial class LabelElement : Element
	{
		public LabelElement(string name, string text, FontRole font, Token color)
			: base(name)
		{
			this.Text = text;
			this.Font = font;
			this.Color = color;
		}

		public override ElementKind Kind => ElementKind.Label;

		public FontRole Font { get; set; }

		public Token Color { get; set; }

		/// <summary>The CSS line height as a factor of the font's size (1.15 the mock-ups' body text).</summary>
		public float LineFactor { get; set; } = 1.15f;

		/// <summary>The text wraps in its width (a text the mock-up wraps).</summary>
		public bool Wrap { get; set; }

		public TextAlign Align { get; set; } = TextAlign.Left;

		/// <summary>
		/// The runs (by their inline element) drawn in a colour of their own, as the layout data records each run's text token (a search
		/// result's page and separator, .srch-pg and .srch-sep, shell-top-bar-search.layout.json); null: every run in the text's colour
		/// </summary>
		public IReadOnlyDictionary<string, Token> RunInks { get; set; }

		/// <summary>The inline element whose run cuts its own text with "…" (the record's runEllipsis: 01's title name); null: none does.</summary>
		public string CutRun { get; set; }

		/// <summary>A line through the text (text-decoration line-through: 01's forgotten account name; the record's text.strike).</summary>
		public bool Strike { get; set; }

		/// <summary>The italic face (the record's text.italic).</summary>
		public bool Italic { get; set; }

		/// <summary>CSS letter-spacing in logical px after each character (the record's text.letterSpacing).</summary>
		public float LetterSpacing { get; set; }

		/// <summary>
		/// The user data inside a fixed text ("Active: {0}" with a profile's name, Canvas.SetSlot), or null: where the text passes the box's end,
		/// this part alone is cut with "…", the fixed words around it stay whole, and the tooltip shows it whole
		/// </summary>
		public string NamePart { get; set; }

		/// <summary>The text is user data, which has no length limit: it is cut with "…" where the box ends (README section 2).</summary>
		public bool UserData { get; set; }

		/// <summary>
		/// The mock-up draws this text past its room, cut with "…" (ElementData.DrawnPastRoom: 00's imp-st#2): it is cut as drawn where its
		/// content ends, this far inside the box's right edge (its padding and border); null: a mock-up text, drawn whole
		/// </summary>
		public float? DrawnCutInset { get; set; }

		/// <summary>
		/// The label's own box where its record draws one (.sbadge, .g.on, a table's header cell, 02's dashed .dprev-lbl; step 6): its fill
		/// and 1 px border all round by token (null: none), or its border side by side as a box draws it (BoxElement.Sides), its radius, and
		/// whether the border is dashed
		/// </summary>
		public Token? BoxFill { get; set; }

		public Token? BoxBorder { get; set; }

		public (float Width, Token Ink)?[] BoxSides { get; set; }

		public float BoxRadius { get; set; }

		public bool BoxDashed { get; set; }

		/// <summary>Live overlay font, colour and outline for a Dummy preview label.</summary>
		internal readonly struct LabelOverlayLook
		{
			internal LabelOverlayLook(Font font, Color fore, Color outline, int outlineSize)
			{
				this.Font = font;
				this.Fore = fore;
				this.Outline = outline;
				this.OutlineSize = outlineSize;
			}

			internal Font Font { get; }
			internal Color Fore { get; }
			internal Color Outline { get; }
			internal int OutlineSize { get; }
		}

		/// <summary>
		/// Live overlay styling for a Dummy preview label (font family/size/style, text colour, outline colour and thickness); null for every
		/// standard mockup label so its recorded font role and palette tokens paint unchanged
		/// </summary>
		internal LabelOverlayLook? OverlayLook { get; set; }

		/// <summary>
		/// The 1 px outline round the text (CSS text-shadow: -1px 0, 1px 0, 0 -1px, 0 1px in one colour; 02's .dprev-lbl, the record's
		/// tokens.outline), or null: none. The text is drawn in it at the four offsets, then itself over them
		/// </summary>
		public Token? Outline { get; set; }

		/// <summary>
		/// The text's colour while the label is disabled (Enabled false, or under a disabled element), as a record draws it disabled (a disabled
		/// form row's label, .frow.dis .fl: IntelFrowFlText), or null: its own colour in every state
		/// </summary>
		public Token? DisabledInk { get; set; }

		/// <summary>The text's colour a live setting gives it (a Dummy preview's DPS lines in the player's In and Out colours), or null: its own.</summary>
		internal Ink? LiveInk { get; set; }

		public override AccessibleRole Role => AccessibleRole.StaticText;

		/// <summary>Whether the text is cut now: user data wider than its box at the canvas's scale.</summary>
		public bool IsCut
		{
			get
			{
				if (this.CutName() != null)
				{
					return true;
				}

				if (!this.UserData || this.Wrap)
				{
					return false;
				}

				Canvas canvas = this.Canvas;
				float scale = canvas?.EngineScale ?? 1f;
				string language = canvas?.Language ?? EngineFonts.CurrentLanguage;
				return MockupText.IsCut(this.Text, EngineFonts.Get(this.Font, scale, language), this.Bounds.Width * scale, this.LetterSpacing * scale);
			}
		}

		/// <summary>The whole name when this label's name run (CutRun) is cut with "…" now, the cut name's tooltip text; else null.</summary>
		internal string CutName()
		{
			if (this.CutRun == null || this.LayoutLines == null || this.Canvas == null)
			{
				return null;
			}

			float scale = this.Canvas.EngineScale;
			string language = this.Canvas.Language ?? EngineFonts.CurrentLanguage;
			return LayoutText.CutRunName(this.LayoutLines, this.CutRun, this.Bounds.Right, role => EngineFonts.Get(role, scale, language), scale);
		}

		protected override ElementStates OwnStates => this.IsCut ? ElementStates.Cut : ElementStates.None;

		/// <summary>
		/// The label is one the record marks as taking the focus (06's cut "Source: …" line, .foc-out; its style FocusOuter, controls.tsv): while
		/// it is cut it is a Tab stop of its own, so the keyboard reaches its tooltip; it takes the outer ring on keyboard focus and shows its
		/// full path (06-profiles-import-preview-source-line-focus.html 171, 255, 422-429; 00:723, the tooltip on keyboard focus 00:4327). Any
		/// other cut name is no Tab stop: a name in a row is reached through its row's focus
		/// </summary>
		public bool TakesFocus { get; set; }

		public override bool Focusable => this.TakesFocus && this.IsCut;

		// A press on a name focuses nothing: only the keyboard brings it the focus (a dragged part's label still takes its drag)
		public override bool TakesPointer => this.Draggable;

		internal override (RectangleF Bounds, float Radius)? FocusTarget => this.Focusable ? (this.Bounds, 0f) : null;

		/// <summary>
		/// The tooltip's max-width where the drawing gives the name's tip its own (06's .tt-tip, 596 px: 06-profiles-import-preview.html 238), and
		/// where the tip stands from the name's left and bottom where the drawing puts it apart from 00's rule (06: 40 px right, 2.25 px below);
		/// null: 00's (Canvas.TooltipMaxWidth; Canvas.TooltipLeft and TooltipGap from its row)
		/// </summary>
		public float? TipMaxWidth { get; set; }

		public PointF? TipOffset { get; set; }

		public override void Paint(PaintContext context)
		{
			if (this.DrawnAs != null)
			{
				this.DrawnAs.Bounds = this.Bounds;
				this.DrawnAs.Paint(context);
				return;
			}

			HashSet<string> chips = this.ChipRuns();
			// A table cell's text of a row the pointer is on or presses, where the row takes the pointer for its tick: the row's hover or pressed fill
			this.PaintLook(context, this.BoxFill.HasValue ? TableRowElement.CellFill(this) ?? this.BoxFill : null, this.BoxBorder, this.BoxDashed, this.LiveInk, this.Outline, this.BoxSides, chips == null ? null : LabelElement.Only(this.LayoutLines, run => !chips.Contains(run.Element)));
		}

		/// <summary>
		/// A filled or bordered chip's run (05's .kbd "Click", 04's .mhl): its box is a child of the label (PageFromData.Box), painted after the
		/// label, so the run's text is painted here, over its box, in its own ink and font where the layout put it, on its line's baseline
		/// (OnBaseline). The label's other runs were painted under its children, as before
		/// </summary>
		internal override void PaintAfterChildren(PaintContext context)
		{
			HashSet<string> chips = this.ChipRuns();
			if (chips != null)
			{
				this.PaintTexts(context, null, this.Outline, this.OnBaseline(context, LabelElement.Only(this.LayoutLines, run => chips.Contains(run.Element))));
			}
		}

		// Each run on a line of its own, moved by whole device px so that its baseline is its line's, the label font's: the browser stands an
		// inline-block chip on its line's baseline, where a run in a smaller font placed in the line box by its own font stood higher (05's
		// 10 px bold "Click" in 10.67 px text 1 px up)
		private IReadOnlyList<Layout.LayoutLine> OnBaseline(PaintContext context, IReadOnlyList<Layout.LayoutLine> lines)
		{
			float scale = context.Scale;
			Font own = context.Font(this.Font);
			List<Layout.LayoutLine> placed = new List<Layout.LayoutLine>();
			foreach (Layout.LayoutLine line in lines)
			{
				float baseline = MockupText.Baseline(own, context.Graphics, line.Top * scale, line.Height * scale);
				foreach (Layout.LayoutRun run in line.Runs)
				{
					float shift = baseline - MockupText.Baseline(context.Font(run.Role), context.Graphics, line.Top * scale, line.Height * scale);
					Layout.LayoutLine one = new Layout.LayoutLine { Top = line.Top + (shift / scale), Height = line.Height, Width = line.Width };
					one.Runs.Add(run);
					placed.Add(one);
				}
			}

			return placed;
		}

		// The text runs whose inline element is a box of the label's own (a chip: an inline element with a fill or a border is built as a
		// BoxElement child, PageFromData.Box), or null where there is none
		private HashSet<string> ChipRuns()
		{
			if (this.LayoutLines == null || this.Children.Count == 0)
			{
				return null;
			}

			HashSet<string> chips = new HashSet<string>(this.Children.OfType<BoxElement>().Select(c => c.Name), StringComparer.Ordinal);
			chips.IntersectWith(this.LayoutLines.SelectMany(l => l.Runs).Where(r => r.Text != null && r.Element != null).Select(r => r.Element));
			return chips.Count > 0 ? chips : null;
		}

		/// <summary>
		/// The label in a look (its own, or a dragged part's: NineCellElement): its box's fill and border, dashed or not, and its border's
		/// sides (null: none), its text in a colour (null: its own) with an outline (null: none); lines: the laid-out lines painted (null: its own)
		/// </summary>
		internal void PaintLook(PaintContext context, Ink? fill, Ink? border, bool dashed, Ink? text, Ink? outline, (float Width, Token Ink)?[] sides = null, IReadOnlyList<Layout.LayoutLine> lines = null)
		{
			if (fill.HasValue || border.HasValue)
			{
				if (dashed && border.HasValue)
				{
					context.DashedBox(this.Bounds, this.BoxRadius, fill, border.Value);
				}
				else
				{
					context.Box(this.Bounds, this.BoxRadius, fill, border);
				}
			}

			BoxElement.PaintSides(context, this.Bounds, sides, dashed, this.BoxRadius);
			this.PaintTexts(context, text, outline, lines);
		}

		// The text with its outline (null: none) under it, in its colour or another (text), the laid-out lines given (null: its own)
		private void PaintTexts(PaintContext context, Ink? text, Ink? outline, IReadOnlyList<Layout.LayoutLine> lines)
		{
			if (this.OverlayLook is LabelOverlayLook live && live.Font != null && !string.IsNullOrEmpty(this.Text))
			{
				this.PaintOverlayLook(context, live, text);
				return;
			}

			if (outline.HasValue)
			{
				int px = context.Px(1f);
				foreach (Point offset in new[] { new Point(-px, 0), new Point(px, 0), new Point(0, -px), new Point(0, px) })
				{
					PaintState state = context.Save();
					context.Move(offset.X, offset.Y);
					this.PaintText(context, outline, lines);
					context.Restore(state);
				}
			}

			this.PaintText(context, text, lines);
		}

		// A Dummy preview label painted in its live overlay font, colour and outline thickness (centred in its box so it scales cleanly)
		private void PaintOverlayLook(PaintContext context, LabelOverlayLook live, Ink? over)
		{
			float sizePx = Math.Max(1f, live.Font.SizeInPoints * (96f / 72f) * context.Scale);
			using (Font font = new Font(live.Font.FontFamily, sizePx, live.Font.Style, GraphicsUnit.Pixel))
			{
				float line = Math.Max(sizePx * this.LineFactor, font.GetHeight(96f));
				float width = MockupText.Width(this.Text, font);
				float left = (this.Bounds.Left * context.Scale) + Math.Max(0f, ((this.Bounds.Width * context.Scale) - width) / 2f);
				float top = (this.Bounds.Top * context.Scale) + (((this.Bounds.Height * context.Scale) - line) / 2f);
				if (!over.HasValue && live.OutlineSize > 0)
				{
					int px = Math.Max(1, context.Px(live.OutlineSize));
					foreach (Point offset in new[] { new Point(-px, 0), new Point(px, 0), new Point(0, -px), new Point(0, px), new Point(-px, -px), new Point(px, -px), new Point(-px, px), new Point(px, px) })
					{
						MockupText.DrawLine(context.Graphics, this.Text, font, live.Outline, left + offset.X, top + offset.Y, line, 0f);
					}
				}

				Color fore = over.HasValue ? context.Palette[over.Value] : live.Fore;
				MockupText.DrawLine(context.Graphics, this.Text, font, fore, left, top, line, 0f);
			}
		}

		// The laid-out lines with only the runs that pass, each line's top and height and each run's place kept
		private static IReadOnlyList<Layout.LayoutLine> Only(IReadOnlyList<Layout.LayoutLine> lines, Func<Layout.LayoutRun, bool> runs)
		{
			return lines.Select(line =>
			{
				Layout.LayoutLine kept = new Layout.LayoutLine { Top = line.Top, Height = line.Height, Width = line.Width };
				kept.Runs.AddRange(line.Runs.Where(runs));
				return kept;
			}).ToList();
		}

		// The text in its colour, or in another (over: an outline, a ghost's); lines: the laid-out lines painted (null: its own)
		private void PaintText(PaintContext context, Ink? over, IReadOnlyList<Layout.LayoutLine> only)
		{
			if (this.LayoutLines != null)
			{
				IReadOnlyList<Layout.LayoutLine> lines = this.Aligned(only ?? this.LayoutLines);
				Ink laid = this.StateInk();
				laid = over ?? ListRowElement.DragTextOf(this, this.Color) ?? laid;
				if (this.CutRun != null && !over.HasValue)
				{
					// a name run that cuts itself with "…" (a title's, runEllipsis): cut where the words after it still fit (items 62 and 65)
					Color text = context.Palette[laid];
					LayoutText.DrawCutRun(context, lines, run => this.RunInk(run) is Token ink ? context.Palette[ink] : text, this.CutRun, this.Bounds.Right);
					return;
				}

				if (((this.RunInks != null && this.RunInks.Count > 0) || this.Children.OfType<LinkElement>().Any()) && !over.HasValue)
				{
					Color main = context.Palette[laid];
					// in a dragged row a run's own colour gives way as the text's does (04's grip in its ghost: ListRowElement.DragTextOf)
					LayoutText.Draw(context, lines, run => this.RunInk(run) is Token ink ? context.Palette[ListRowElement.DragTextOf(this, ink) ?? ink] : main);
					return;
				}

				float cutAt = this.UserData && !this.Wrap ? this.Bounds.Right : this.DrawnCutInset.HasValue ? this.Bounds.Right - this.DrawnCutInset.Value : 0f;
				LayoutText.Draw(context, lines, context.Palette[laid], null, null, cutAt, new TextStyle(this.Italic, this.LetterSpacing, this.Strike), this.NamePart);
				return;
			}

			if (this.Wrap)
			{
				Ink wrapped = this.StateInk();
				wrapped = over ?? ListRowElement.DragTextOf(this, this.Color) ?? wrapped;
				context.Wrapped(this.Text, this.Font, wrapped, this.Bounds, this.LineFactor);
				return;
			}

			RectangleF box = this.Align == TextAlign.Left ? this.Bounds : this.AlignedBox(MockupText.Width(this.Text, context.Font(this.Font)) / context.Scale);
			Ink color = this.StateInk();
			// In a dragged row: the ghost's or the lifted row's text (ListRowElement.DragTextOf)
			color = over ?? ListRowElement.DragTextOf(this, this.Color) ?? color;
			// Cut only where it doesn't fit (IsCut): the paint rounds the box's left edge to a device px, which left a text exactly as wide as its
			// box a fraction of a px short of room, and a rank or a count that fits showed as "1…"
			context.Text(this.Text, this.Font, color, box, this.IsCut, this.LineFactor);
		}

		/// <summary>
		/// Where a one-line text of a width stands in the label's box by Align: user data too where it fits its box; user data that doesn't fit
		/// is cut at the box's end as before (the whole box)
		/// </summary>
		internal RectangleF AlignedBox(float width)
		{
			RectangleF box = this.Bounds;
			if (this.Align == TextAlign.Left || (this.UserData && width > box.Width))
			{
				return box;
			}

			float left = this.Align == TextAlign.Right ? box.Right - width : box.Left + ((box.Width - width) / 2f);
			return new RectangleF(left, box.Top, width, box.Height);
		}

		/// <summary>
		/// The laid-out line where Align puts it in the label's box: a run-time text on one line narrower than the box its layout gave (a short
		/// group name in a card header's room, a count in its pill) at the box's right end or in its middle; a line that doesn't fit stays where
		/// it was laid (is cut as before), a wrapped text stands as laid, and Left changes nothing
		/// </summary>
		internal IReadOnlyList<Layout.LayoutLine> Aligned(IReadOnlyList<Layout.LayoutLine> lines)
		{
			if (this.Align == TextAlign.Left || lines == null)
			{
				return lines;
			}

			// a text that wraps stands as laid (as CSS lays a wrapped text in its box: from its left)
			if (lines.Count(line => line.Runs.Any(r => r.Text != null)) > 1)
			{
				return lines;
			}

			RectangleF box = this.Bounds;
			return lines.Select(line =>
			{
				List<Layout.LayoutRun> texts = line.Runs.Where(r => r.Text != null).ToList();
				if (texts.Count == 0)
				{
					return line;
				}

				float left = texts.Min(r => r.TextLeft);
				float right = texts.Max(r => r.TextRight);
				if (right - left > box.Width + 0.01f)
				{
					return line;
				}

				float dx = this.Align == TextAlign.Right ? box.Right - right : (box.Left + (box.Width / 2f)) - ((left + right) / 2f);
				if (System.Math.Abs(dx) < 0.001f)
				{
					return line;
				}

				Layout.LayoutLine moved = new Layout.LayoutLine { Top = line.Top, Height = line.Height, Width = line.Width };
				moved.Runs.AddRange(line.Runs.Select(r => new Layout.LayoutRun
				{
					Text = r.Text, Role = r.Role, Element = r.Element, X = r.X + dx, Width = r.Width, TextInset = r.TextInset, TextInsetEnd = r.TextInsetEnd, Underline = r.Underline,
				}));
				return moved;
			}).ToList();
		}

		// A run's own colour (RunInks), or null: the text's. An inline link's run takes its link's ink for its state (D5)
		private Token? RunInk(Layout.LayoutRun run)
		{
			if (run.Element == null)
			{
				return null;
			}

			Token? own = this.RunInks != null && this.RunInks.TryGetValue(run.Element, out Token ink) ? ink : (Token?)null;
			LinkElement link = this.Children.OfType<LinkElement>().FirstOrDefault(l => l.Name == run.Element);
			return link != null ? link.InkFor(own) : own;
		}

		// The text's colour in its states: its disabled colour while disabled where it has one (DisabledInk), its own else
		private Ink StateInk()
		{
			ElementStates states = this.State;
			Token drawn = this.DisabledInk.HasValue && (states & ElementStates.Disabled) != 0 ? this.DisabledInk.Value : this.Color;
			(Ink _, Ink _, Ink ink) = Palette.Resolve(ElementKind.Label, states, drawn, drawn, drawn);
			return ink;
		}
	}

	/// <summary>An icon of the registry in a token's colour; an icon-only element is named for screen readers by ScreenReaderName.</summary>
	public partial class IconElement : Element
	{
		public IconElement(string name, IconName icon, Token color)
			: base(name)
		{
			this.Icon = icon;
			this.Color = color;
		}

		public override ElementKind Kind => ElementKind.Icon;

		public IconName Icon { get; set; }

		public Token Color { get; set; }

		/// <summary>
		/// A dark halo under the icon, or null: a drawing's drop-shadow on the icon's svg (the cycle group mark's, 02 .dprev-cyc svg 173),
		/// drawn as a marker slot draws its own: the icon's shapes grown by the blur, in three rings fading outwards (MarkerSlotElement.HaloRings)
		/// </summary>
		public Token? Halo { get; set; }

		/// <summary>The halo's blur, in logical px.</summary>
		public float HaloBlur { get; set; }

		/// <summary>
		/// Whether the icon is a drawn glyph painted at the glyph's own size, where its line stands it in its bounds (GlyphBox): a text label
		/// whose one symbol the icon table names (02's "×" between a width and a height, a span drawn in the text's line box), not an icon box
		/// it fills
		/// </summary>
		public bool AtGlyphSize { get; set; }

		public override AccessibleRole Role => AccessibleRole.Graphic;

		/// <summary>
		/// A drawn glyph icon's ink box in a label's bounds (DrawnGlyph.Ink); null for a vector icon. Bounds that are the glyph's own line box (as
		/// wide as its advance: 02's and 03's "×" spans) give its size and its line; in a larger box (03's place table's cell) the body text's
		/// line stands in the middle
		/// </summary>
		internal static RectangleF? GlyphBox(IconName icon, RectangleF bounds)
		{
			float px = DrawnGlyph.PxOf(icon, bounds.Width);
			return bounds.Height >= 0.9f * px && bounds.Height <= 1.5f * px
				? DrawnGlyph.Ink(icon, px, bounds)
				: DrawnGlyph.Ink(icon, BodyPx, DrawnGlyph.LineIn(bounds, BodyPx * BodyLine));
		}

		// The mock-ups' body text: 11.67 px at line height 1.15
		private const float BodyPx = 11.67f;
		private const float BodyLine = 1.15f;

		public override void Paint(PaintContext context)
		{
			if (this._picture != null)
			{
				PictureElement.PaintFitted(context, this._picture, this.Bounds);
				return;
			}

			if (this.Halo is Token halo)
			{
				Rectangle device = context.Device(this.Bounds);
				Color haloColour = context.Palette[halo];
				foreach ((float extent, float alpha) in MarkerSlotElement.HaloRings)
				{
					IconRegistry.DrawHalo(context.Graphics, this.Icon, device, Palette.WithOpacity(haloColour, alpha), this.HaloBlur * extent * context.Scale);
				}
			}

			(Ink _, Ink _, Ink color) = Palette.Resolve(ElementKind.Icon, this.State, this.Color, this.Color, this.Color);
			context.Icon(this.Icon, (this.AtGlyphSize ? IconElement.GlyphBox(this.Icon, this.Bounds) : null) ?? this.Bounds, color);
		}
	}

	/// <summary>
	/// A glyph of the glyph rule: a symbols-only text that no IconName and no kind draws (a grip "⋮⋮", a rank "#"), drawn as text centred in its
	/// content box (Insets inside its bounds) at its CSS size and weight, in the font the browser draws it in (EngineFonts.GlyphFont)
	/// </summary>
	public class GlyphElement : Element
	{
		public GlyphElement(string name, string glyph, float sizePx, bool bold, Token color)
			: base(name)
		{
			this.Glyph = glyph;
			this.SizePx = sizePx;
			this.Bold = bold;
			this.Color = color;
		}

		public override ElementKind Kind => ElementKind.Icon;

		public string Glyph { get; }

		public float SizePx { get; }

		public bool Bold { get; }

		public Token Color { get; set; }

		/// <summary>The glyph's letter-spacing in logical px after each character (02's grips "⋮⋮": -1, the record's glyphSpacing).</summary>
		public float Spacing { get; set; }

		/// <summary>
		/// The recorded padding plus border on each side (top, right, bottom, left), logical px: the glyph is centred in the content box inside
		/// them, as the browser draws it (04's grip ".grip" with its 2 px left padding; ruling (5), round 2, as E3's BoxElement.GlyphInsets);
		/// null: none
		/// </summary>
		public float[] Insets { get; set; }

		public override AccessibleRole Role => AccessibleRole.Graphic;

		public override void Paint(PaintContext context)
		{
			(Ink _, Ink _, Ink color) = Palette.Resolve(ElementKind.Icon, this.State, this.Color, this.Color, this.Color);
			float[] inset = this.Insets ?? new float[4];
			RectangleF content = RectangleF.FromLTRB(this.Bounds.Left + inset[3], this.Bounds.Top + inset[0], this.Bounds.Right - inset[1], this.Bounds.Bottom - inset[2]);
			context.GlyphText(this.Glyph, this.SizePx, this.Bold, color, content, this.Spacing);
		}
	}

	/// <summary>The mock-up's separator: a 1 px line across its bounds' top.</summary>
	public class SeparatorElement : Element
	{
		public SeparatorElement(string name)
			: base(name)
		{
		}

		public override ElementKind Kind => ElementKind.Separator;

		public override AccessibleRole Role => AccessibleRole.Separator;

		/// <summary>The line's colour: Separator, or its record's own border (02's card separator, .sep: PreviewsCardSepBorder).</summary>
		public Token Ink { get; set; } = Token.Separator;

		public override void Paint(PaintContext context)
		{
			context.HorizontalHairline(context.Device(this.Bounds), true, this.Ink);
		}
	}

	/// <summary>A status pill (tokens.md: 17 high, a 1 px border and 7 px side padding, a 5 px dot, 4 px gap, radius 9, the 10 px font).</summary>
	public class PillElement : Element
	{
		public const float Height = 17f;
		public const float Padding = 7f;
		public const float Dot = 5f;
		public const float Gap = 4f;
		public const float PillRadius = 9f;
		public const float BorderWidth = 1f;

		public PillElement(string name, string text)
			: base(name)
		{
			this.Text = text;
		}

		public override ElementKind Kind => ElementKind.Pill;

		public override AccessibleRole Role => AccessibleRole.StaticText;

		/// <summary>The pill's width for its text in a language, in logical px.</summary>
		public static float WidthFor(string text, string language)
		{
			return (2 * (BorderWidth + Padding)) + Dot + Gap + EngineFonts.TextWidth(text, FontRole.Pill, language);
		}

		public override void Paint(PaintContext context)
		{
			RectangleF b = this.Bounds;
			(Ink back, Ink border, Ink text) = Palette.Resolve(ElementKind.Pill, this.State, Token.PillBack, Token.PillBorder, Token.PillText);
			context.Box(b, PillRadius, back, border);
			RectangleF dot = this.TryPlace("dot", out RectangleF placed) ? placed : new RectangleF(b.Left + BorderWidth + Padding, b.Top + ((b.Height - Dot) / 2f), Dot, Dot);
			// The dot in its whole device px, as the browser snaps a box's background: 06's dot at 466.7,171.78 fills 467..471 and 172..176 as
			// Edge's does, where GDI+'s ellipse, its px centred on the edges, spilled into 472 and 177
			context.Disc(context.Device(dot), context.Palette[Token.PillDot]);
			if (this.LayoutLines != null)
			{
				LayoutText.Draw(context, this.LayoutLines, text);
				return;
			}

			context.Text(this.Text, FontRole.Pill, text, new RectangleF(dot.Right + Gap, b.Top, Math.Max(0f, b.Right - BorderWidth - Padding - dot.Right - Gap), b.Height));
		}
	}

	/// <summary>
	/// A profile's colour square: its colour, and its 1 px border (white or black at 22 %) laid over its own edge. Custom is a colour the
	/// player picked (a profile's "#RRGGBB"): it takes the place of the token's colour
	/// </summary>
	public class SwatchElement : Element
	{
		public SwatchElement(string name, Token color, float radius)
			: base(name)
		{
			this.Color = color;
			this.Radius = radius;
		}

		public override ElementKind Kind => ElementKind.Swatch;

		public Token Color { get; set; }

		public float Radius { get; set; }

		/// <summary>The colour a player picked, drawn in place of Color; null draws Color.</summary>
		public System.Drawing.Color? Custom { get; set; }

		public override AccessibleRole Role => AccessibleRole.Graphic;

		public override void Paint(PaintContext context)
		{
			(Ink fill, Ink border, Ink _) = Palette.Resolve(ElementKind.Swatch, this.State, this.Color, Token.SwatchBorder, this.Color);
			if (this.Custom is System.Drawing.Color custom)
			{
				// The colour whole, then the border laid over its own edge, as Box draws a token's
				Rectangle device = context.Device(this.Bounds);
				int radius = context.Px(this.Radius);
				context.FillRoundedDevice(device, radius, custom);
				context.RingDevice(device, radius, Rectangle.Inflate(device, -context.Hairline, -context.Hairline), Math.Max(0, radius - context.Hairline), context.Palette[border]);
				return;
			}

			context.Box(this.Bounds, this.Radius, fill, border);
		}
	}
}
