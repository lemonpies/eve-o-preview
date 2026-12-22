using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A collapsible section (03's More settings window, .acc-item: 03 431-461, 647-656 and 752; mockup-v14): the item, radius 6 with a 1 px border, and
	/// its 26 px header at its top: 8 px in, the 12 px arrow box (the 10 px "›" closed, "⌄" open), 6 px, the title (12 px bold) and the value at the
	/// right (10.67 px; ValueSet: in the accent's light blue). Open, the item's border, the header's back, its arrow and title take the open colours, a
	/// 1 px line runs under the header, and the body's back fills the rest of the item, where its children (the page's rows, AddToBody) show; closed,
	/// they are hidden. A click on the header, Space or Enter opens and closes it. Disabled (03-characters-more-settings- window.html 273-283, "EVE
	/// clients only"): its own colours and "—" for the arrow; it can't open and is no Tab stop. The page sets the item's height for each state
	/// (OpenChanged). Its header's hover and pressed looks and its focus ring are 00 10.2's
	/// </summary>
	public class AccordionElement : Element
	{
		public const float HeaderHeight = 26f;
		public const float ItemRadius = 6f;
		public const float Padding = 8f;
		public const float ArrowBox = 12f;
		public const float ArrowSize = 10f;
		public const float Gap = 6f;
		public const float MarkSize = 10f;
		public const string DisabledMark = "—";

		private bool _open;
		// The body's children the section hid as it closed (took in closed): opening shows these, not a row the page hid itself
		private readonly HashSet<Element> _hiddenByClose = new HashSet<Element>();

		public AccordionElement(string name, string title)
			: base(name)
		{
			this.Text = title;
		}

		/// <summary>Raised when the section opens or closes.</summary>
		public event EventHandler OpenChanged;

		public override ElementKind Kind => ElementKind.Accordion;

		/// <summary>The header's right-hand text (a count or the current setting), or null.</summary>
		public string ValueText { get; set; }

		// A section built from layout data takes its value in the canvas's language at each layout (PageFromData)
		internal override void TakeLayoutParts(IReadOnlyList<string> texts)
		{
			if (texts.Count > 0)
			{
				this.ValueText = texts[0];
				this.Invalidate();
			}
		}

		/// <summary>The value is a set one (.acc-val.set: the accent's light blue).</summary>
		public bool ValueSet { get; set; }

		/// <summary>Open or closed; a disabled section stays closed, one under a hidden or disabled parent opens as asked.</summary>
		public bool Open
		{
			get => this._open;
			set
			{
				bool open = value && this.Enabled;
				if (this._open == open)
				{
					return;
				}

				this._open = open;
				if (open)
				{
					foreach (Element child in this._hiddenByClose)
					{
						child.Visible = true;
					}

					this._hiddenByClose.Clear();
				}
				else
				{
					foreach (Element child in this.Children)
					{
						if (child.Visible)
						{
							child.Visible = false;
							this._hiddenByClose.Add(child);
						}
					}
				}

				this.Canvas?.Invalidate();
				this.OpenChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.OutlineButton;

		// Enter opens and closes the section, never the window's accept
		internal override bool TakesEnter => true;

		public override string Value => this.ValueText;

		protected override ElementStates OwnStates => this._open ? ElementStates.Open : ElementStates.None;

		private bool _headerHot;

		// 00 4796, 4803: the outer ring round the whole item, at its radius
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, ItemRadius);

		/// <summary>The pointer over the header gives it its hover look.</summary>
		public override void PointerHover(PointF point)
		{
			bool hot = this.HeaderBounds.Contains(point);
			if (hot != this._headerHot)
			{
				this._headerHot = hot;
				this.Invalidate();
			}
		}

		/// <summary>The header's bounds in logical px: inside the item's 1 px border at its top.</summary>
		public RectangleF HeaderBounds => new RectangleF(this.Bounds.Left + 1f, this.Bounds.Top + 1f, Math.Max(0f, this.Bounds.Width - 2f), HeaderHeight);

		/// <summary>Adds a row of the body: shown only while the section is open.</summary>
		public T AddToBody<T>(T child) where T : Element
		{
			if (!this._open && child.Visible)
			{
				child.Visible = false;
				this._hiddenByClose.Add(child);
			}

			return this.Add(child);
		}

		// A child taken out of the body is no longer the section's to show
		protected override void ChildrenChanged()
		{
			this._hiddenByClose.RemoveWhere(child => !this.Children.Contains(child));
		}

		protected override void EnabledChanged()
		{
			if (!this.Enabled)
			{
				this.Open = false;
			}
		}

		public override void Click(PointF point)
		{
			if (this.HeaderBounds.Contains(point))
			{
				this.Activate();
			}
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Open = !this._open;
			}
		}

		public override void Paint(PaintContext context)
		{
			bool disabled = (this.State & ElementStates.Disabled) != 0;
			bool open = this._open && !disabled;
			(Ink back, Ink border, Ink header) = disabled
				? (Token.AccordionDisabledBack, Token.AccordionDisabledBorder, Token.AccordionDisabledHeader)
				: (Token.AccordionBack, open ? Token.AccordionOpenBorder : Token.AccordionBorder, open ? Token.AccordionOpenHeader : Token.AccordionHeader);
			(Ink title, Ink mark, Ink value) = disabled
				? (Token.AccordionDisabledTitle, Token.AccordionDisabledMark, Token.AccordionDisabledValue)
				: (open ? Token.AccordionOpenTitle : Token.AccordionTitle, open ? Token.AccordionOpenArrow : Token.AccordionArrow, this.ValueSet ? Token.AccordionValueSet : Token.AccordionValue);
			// Hover and pressed change the header only, while the pointer is on it (00 10.2, 4794-4802)
			ElementStates states = this.State;
			if (!this._headerHot)
			{
				states &= ~(ElementStates.Hovered | ElementStates.Pressed);
			}

			(header, border, title) = Palette.Resolve(ElementKind.Accordion, open ? "Open" : "Closed", states, header, border, title);
			context.Box(this.Bounds, ItemRadius, back, border);

			// The header and the body inside the item's rounded border ("overflow: hidden" with radius 6)
			Rectangle inside = Rectangle.Inflate(context.Device(this.Bounds), -context.Hairline, -context.Hairline);
			context.Clipped(new RoundedClip(inside, Math.Max(0, context.Px(ItemRadius) - context.Hairline), CombineMode.Intersect), inside, (c, _) =>
			{
				RectangleF h = this.HeaderBounds;
				if (open)
				{
					c.FillRect(new RectangleF(h.Left, h.Bottom, h.Width, Math.Max(0f, this.Bounds.Bottom - 1f - h.Bottom)), Token.AccordionBody);
				}

				c.FillRect(h, header);
				if (open)
				{
					c.HorizontalHairline(c.Device(h), false, Token.AccordionOpenLine);
				}

				// the arrow and the texts centred in the header above its line while open (.acc-item.open .acc-hdr: border-bottom 1 px, its content
				// 25 px high: the arrow's box 6.5 px down)
				RectangleF content = new RectangleF(h.Left, h.Top, h.Width, open ? h.Height - 1f : h.Height);
				RectangleF box = new RectangleF(h.Left + Padding, content.Top + ((content.Height - ArrowBox) / 2f), ArrowBox, ArrowBox);
				if (disabled)
				{
					// in the mock-ups' font, as the drawing's "—" is (its 10 px dash inks 6 px, Segoe UI Symbol's a whole em)
					c.GlyphText(DisabledMark, MarkSize, false, mark, box);
				}
				else
				{
					AccordionElement.PaintArrow(c, box, open, mark);
				}

				float left = box.Right + Gap;
				float valueWidth = string.IsNullOrEmpty(this.ValueText) ? 0f : MockupText.Width(this.ValueText, c.Font(FontRole.Small)) / c.Scale;
				float right = h.Right - Padding;
				if (valueWidth > 0f)
				{
					c.Text(this.ValueText, FontRole.Small, value, new RectangleF(right - valueWidth, content.Top, valueWidth, content.Height));
				}

				c.Text(this.Text, FontRole.SectionTitle, title, new RectangleF(left, content.Top, Math.Max(0f, right - valueWidth - Gap - left), content.Height));
			});
		}

		// The mock-up's #i-arr-r and #i-arr-d (viewBox 10 x 10: a 1.35 wide stroke, round ends and joins), drawn 10 px in the middle of the box
		private static void PaintArrow(PaintContext context, RectangleF box, bool open, Ink token)
		{
			float s = context.Scale;
			float x = (box.Left + ((box.Width - ArrowSize) / 2f)) * s;
			float y = (box.Top + ((box.Height - ArrowSize) / 2f)) * s;
			PointF[] points = open
				? new[] { new PointF(2.0f, 3.2f), new PointF(5.0f, 6.8f), new PointF(8.0f, 3.2f) }
				: new[] { new PointF(3.2f, 2.0f), new PointF(6.8f, 5.0f), new PointF(3.2f, 8.0f) };
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = new PointF(x + (points[i].X * s), y + (points[i].Y * s));
			}

			SmoothingMode smoothing = context.Graphics.SmoothingMode;
			context.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = new Pen(context.Palette[token], 1.35f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
			{
				PaintTarget.DrawLines(context.Graphics, pen, points);
			}

			context.Graphics.SmoothingMode = smoothing;
		}
	}
}
