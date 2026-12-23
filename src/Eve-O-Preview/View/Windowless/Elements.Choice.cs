using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A segmented bar's look: Fill 05's (.seg 162-180: as wide as the page makes it, 24 high, 2 px padding and gap, its options sharing the
	/// width), Inline 07's Theme bar (.seg 200-217: 22 high, 1 px padding and gap, each option its text and 9 px each side)
	/// </summary>
	public enum SegmentedStyle
	{
		Fill,
		Inline,
	}

	/// <summary>
	/// A segmented choice (05 162-180, 07 200-217): a bar, radius 5 with a 1 px border, of options, radius 3 with a 1 px border clear at rest;
	/// the chosen one takes the accent's colours in bold, or the "off" look (.sel-off) when it is the option that turns the feature off
	/// (OffIndex). One Tab stop: a click on an option chooses it, the arrow keys, Home and End move the choice (README section 6). An Inline
	/// bar's width follows its options, the chosen one bold, as the browser lays it out: it sets its own width when the choice changes.
	/// Disabled, the bar, its options and the chosen one take the greyed look (02-previews-greyed-states-and-picked-file.html, .seg.dis)
	/// </summary>
	public class SegmentedElement : Element
	{
		public const float BarRadius = 5f;
		public const float OptionRadius = 3f;
		public const float BorderWidth = 1f;
		public const float FillPadding = 2f;
		public const float InlinePadding = 1f;
		public const float InlineOptionPadding = 9f;

		private readonly List<string> _options;
		private int _selected;

		public SegmentedElement(string name, IEnumerable<string> options, SegmentedStyle style = SegmentedStyle.Fill)
			: base(name)
		{
			this._options = options.ToList();
			this.Style = style;
		}

		/// <summary>Raised when the chosen option changes.</summary>
		public event EventHandler SelectionChanged;

		public override ElementKind Kind => ElementKind.Segmented;

		public SegmentedStyle Style { get; }

		public IReadOnlyList<string> Options => this._options;

		/// <summary>The option that turns the feature off ("Off"): chosen, it is drawn in the .sel-off look; -1: none.</summary>
		public int OffIndex { get; set; } = -1;

		public int SelectedIndex
		{
			get => this._selected;
			set
			{
				int index = Math.Max(0, Math.Min(this._options.Count - 1, value));
				if (index == this._selected)
				{
					return;
				}

				this._selected = index;
				if (this.Style == SegmentedStyle.Inline)
				{
					this.Bounds = new RectangleF(this.Bounds.Location, new SizeF(this.WidthFor(this.Canvas?.Language ?? EngineFonts.CurrentLanguage), this.Bounds.Height));
				}

				this.Invalidate();
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override string Value => this._selected >= 0 && this._selected < this._options.Count ? this._options[this._selected] : null;

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.Grouping;

		private float Padding => this.Style == SegmentedStyle.Fill ? FillPadding : InlinePadding;

		// An option's one-line width as drawn: as the layout lays it (PartBoxes: a language whose text is narrower keeps English's width, 07's
		// "深色" in zh-CN, as a tab does), else its text (bold while chosen), its side padding and its 1 px border
		private float OptionWidth(int index, string language)
		{
			IReadOnlyList<RectangleF> laid = this.PartBoxes;
			if (laid != null && laid.Count == this._options.Count && laid[index].Width > 0f)
			{
				return laid[index].Width;
			}

			FontRole font = index == this._selected ? FontRole.BodyBold : FontRole.Body;
			return EngineFonts.TextWidth(this._options[index], font, language) + (2f * (InlineOptionPadding + BorderWidth));
		}

		/// <summary>An Inline bar's width in a language with its current choice; a Fill bar's is the page's.</summary>
		public float WidthFor(string language)
		{
			float options = Enumerable.Range(0, this._options.Count).Sum(i => this.OptionWidth(i, language));
			return options + (Math.Max(0, this._options.Count - 1) * this.Padding) + (2f * (BorderWidth + this.Padding));
		}

		/// <summary>An option's bounds in logical px.</summary>
		public RectangleF OptionBounds(int index)
		{
			RectangleF inner = RectangleF.Inflate(this.Bounds, -(BorderWidth + this.Padding), -(BorderWidth + this.Padding));
			float gap = this.Padding;
			if (this.Style == SegmentedStyle.Fill)
			{
				float width = (inner.Width - (gap * (this._options.Count - 1))) / Math.Max(1, this._options.Count);
				return new RectangleF(inner.Left + (index * (width + gap)), inner.Top, width, inner.Height);
			}

			string language = this.Canvas?.Language ?? EngineFonts.CurrentLanguage;
			float left = inner.Left;
			for (int i = 0; i < index; i++)
			{
				left += this.OptionWidth(i, language) + gap;
			}

			return new RectangleF(left, inner.Top, this.OptionWidth(index, language), inner.Height);
		}

		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, BarRadius);

		public override void Click(PointF point)
		{
			for (int i = 0; i < this._options.Count; i++)
			{
				if (this.OptionBounds(i).Contains(point))
				{
					this.SelectedIndex = i;
					return;
				}
			}
		}

		/// <summary>
		/// The arrows move the choice: the bar counts as a radio group, whose arrows move the focus with the choice (coordinator, 2026-12-07,
		/// review F3), though its mark is the whole bar
		/// </summary>
		internal override int? FocusMarkIndex => this.SelectedIndex;

		public override bool Arrow(Keys key)
		{
			int next = ChoiceKeys.Target(this._selected, this._options.Count, key);
			if (next < 0)
			{
				return false;
			}

			this.SelectedIndex = next;
			return true;
		}

		// The option under the pointer and the one held (-1: none): their hover and pressed looks (00 2654-2658, 2666-2667)
		private int _hot = -1;
		private int _down = -1;

		private int OptionAt(PointF point)
		{
			for (int i = 0; i < this._options.Count; i++)
			{
				if (this.OptionBounds(i).Contains(point))
				{
					return i;
				}
			}

			return -1;
		}

		public override void PointerHover(PointF point)
		{
			int hot = this.OptionAt(point);
			if (hot != this._hot)
			{
				this._hot = hot;
				this.Invalidate();
			}
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			this._down = button == MouseButtons.Left ? this.OptionAt(point) : -1;
		}

		public override void PointerReleased()
		{
			this._down = -1;
			this.Invalidate();
		}

		// An option's state look: held (pressed), else under the pointer (hover); by the bar's style and the option's kind
		private StateLook OptionLook(int index, bool chosen)
		{
			ElementStates states = this.State;
			StateSlot? slot = index == this._down && (states & ElementStates.Pressed) != 0 ? StateSlot.Pressed
				: index == this._hot && (states & ElementStates.Hovered) != 0 ? StateSlot.Hover : (StateSlot?)null;
			string kind = !chosen ? "Option" : index == this.OffIndex ? "Off" : "Selected";
			return slot.HasValue ? Palette.Look(ElementKind.Segmented, this.Style + "." + kind, slot.Value) : null;
		}

		public override void Paint(PaintContext context)
		{
			bool inline = this.Style == SegmentedStyle.Inline;
			(Ink back, Ink border, Ink text) = inline
				? (Token.InlineSegmentBack, Token.InlineSegmentBorder, Token.InlineSegmentText)
				: (Token.SegmentBack, Token.SegmentBorder, Token.SegmentText);
			bool disabled = !this.IsLive;
			if (disabled)
			{
				(back, border, text) = (Token.SegmentDisabledBack, Token.SegmentDisabledBorder, Token.SegmentDisabledText);
			}

			(back, border, text) = Palette.Resolve(ElementKind.Segmented, this.State, back, border, text);
			context.Box(this.Bounds, BarRadius, back, border);
			for (int i = 0; i < this._options.Count; i++)
			{
				RectangleF option = this.OptionBounds(i);
				bool chosen = i == this._selected;
				Ink color = text;
				StateLook look = this.OptionLook(i, chosen);
				if (chosen)
				{
					(Token optionBack, Token optionBorder, Token optionText) = disabled
						? (Token.SegmentDisabledSelectedBack, Token.SegmentDisabledSelectedBorder, Token.SegmentDisabledSelectedText)
						: i != this.OffIndex
						? (Token.SegmentSelectedBack, Token.SegmentSelectedBorder, Token.SegmentSelectedText)
						: inline
							? (Token.InlineSegmentOffBack, Token.InlineSegmentOffBorder, Token.InlineSegmentOffText)
							: (Token.SegmentOffBack, Token.SegmentOffBorder, Token.SegmentOffText);
					context.Box(option, OptionRadius, look?.Fill ?? optionBack, look?.Border ?? optionBorder);
					color = look?.Text ?? optionText;
				}
				else if (look != null)
				{
					// An option not chosen has no box at rest: its hover and pressed fill one (its border stays transparent)
					context.Box(option, OptionRadius, look.Fill, look.Border);
					color = look.Text ?? color;
				}

				FontRole font = chosen ? FontRole.BodyBold : FontRole.Body;
				if (this.PartLines != null && i < this.PartLines.Count)
				{
					LayoutText.DrawCentred(context, this.PartLines[i], color, font);
					continue;
				}

				float width = MockupText.Width(this._options[i], context.Font(font)) / context.Scale;
				context.Text(this._options[i], font, color, new RectangleF(option.Left + ((option.Width - width) / 2f), option.Top, width, option.Height));
			}
		}
	}

	/// <summary>The arrow keys, Home and End in a row of choices (a segmented bar, a tab strip).</summary>
	internal static class ChoiceKeys
	{
		/// <summary>The choice a key goes to from the current one, kept in the row; -1 for a key that is not one of them.</summary>
		public static int Target(int current, int count, Keys key)
		{
			if (count == 0)
			{
				return -1;
			}

			switch (key)
			{
				case Keys.Left:
				case Keys.Up:
					return Math.Max(0, current - 1);
				case Keys.Right:
				case Keys.Down:
					return Math.Min(count - 1, current + 1);
				case Keys.Home:
					return 0;
				case Keys.End:
					return count - 1;
				default:
					return -1;
			}
		}
	}

	/// <summary>
	/// A tab strip's look: Raised 02's (.tabstrip 117-135: 28 high, 4 px gap, 12 px padding, the chosen tab filled with its top corners
	/// rounded and a 2 px line 6 px in), Underline 03's and 04's (.tabs: 24 high, 4 px gap, 10 px padding, a 2 px line under the whole chosen
	/// tab), Line 07's (.tabstrip 336-355: 26 high, 2 px gap, 11 px padding, a 2 px line 4 px in, and a tab's count badge)
	/// </summary>
	public enum TabStyle
	{
		Raised,
		Underline,
		Line,
	}

	/// <summary>One tab: its text and, on 07's strip, an optional count badge.</summary>
	public sealed class TabItem
	{
		public TabItem(string text, string badge = null)
		{
			this.Text = text;
			this.Badge = badge;
		}

		public string Text { get; }

		public string Badge { get; set; }
	}

	/// <summary>
	/// A tab strip: its tabs from its left, each its text (bold while chosen) and padding, over a 1 px line across the strip's bottom; the
	/// chosen tab's 2 px accent line lies over that line. One Tab stop: a click on a tab chooses it, the arrow keys, Home and End move the
	/// choice. Its tabs' hover and pressed looks and its focus ring are 00's
	/// </summary>
	public class TabStripElement : Element
	{
		public const float LineHeight = 26f;
		public const float MarkHeight = 2f;
		public const float RaisedRadius = 5f;
		public const float BadgeGap = 6f;
		public const float BadgePadding = 5f;
		public const float BadgeVerticalPadding = 1f;
		public const float BadgeRadius = 8f;

		private readonly List<TabItem> _tabs;
		private int _selected;

		public TabStripElement(string name, IEnumerable<TabItem> tabs, TabStyle style)
			: base(name)
		{
			this._tabs = tabs.ToList();
			this.Style = style;
		}

		/// <summary>Raised when the chosen tab changes.</summary>
		public event EventHandler SelectionChanged;

		public override ElementKind Kind => ElementKind.TabStrip;

		public TabStyle Style { get; }

		public IReadOnlyList<TabItem> Tabs => this._tabs;

		public int SelectedIndex
		{
			get => this._selected;
			set
			{
				int index = Math.Max(0, Math.Min(this._tabs.Count - 1, value));
				if (index == this._selected)
				{
					return;
				}

				this._selected = index;
				this.Invalidate();
				this.SelectionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override string Value => this._selected >= 0 && this._selected < this._tabs.Count ? this._tabs[this._selected].Text : null;

		public override bool Focusable => true;

		// 00 3009: the outer ring round the chosen tab (.tab.foc-out), at the tab's radius (02's 5, square elsewhere)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => this._selected >= 0 && this._selected < this._tabs.Count ? (this.TabBounds(this._selected), this.Style == TabStyle.Raised ? RaisedRadius : 0f) : null;

		public override AccessibleRole Role => AccessibleRole.PageTabList;

		private float Gap => this.Style == TabStyle.Line ? 2f : 4f;

		private float Padding => this.Style switch
		{
			TabStyle.Raised => 12f,
			TabStyle.Underline => 10f,
			_ => 11f,
		};

		// How far in from the tab's sides its accent line starts (Underline: the tab's whole bottom border)
		private float MarkInset => this.Style switch
		{
			TabStyle.Raised => 6f,
			TabStyle.Line => 4f,
			_ => 0f,
		};

		private static float BadgeWidth(string badge, string language)
		{
			return EngineFonts.TextWidth(badge, FontRole.Pill, language) + (2f * BadgePadding);
		}

		// A tab's width: as the layout lays it (PartBoxes, where it draws the tab's text: a language whose text is narrower keeps English's
		// width, 06's tabs in fr-FR and zh-CN; English's selected tab 104.11 as recorded, where the own measure gives 105.09), else its
		// text's, bold where it is selected
		private float TabWidth(int index, string language)
		{
			IReadOnlyList<RectangleF> laid = this.PartBoxes;
			TabItem tab = this._tabs[index];
			if (laid != null && index < laid.Count && laid[index].Width > 0f)
			{
				// a tab with a badge is laid as its text alone (07's .tab holds its span and its badge): its padding and badge beside it
				return string.IsNullOrEmpty(tab.Badge) ? laid[index].Width
					: laid[index].Width + (2f * this.Padding) + BadgeGap + TabStripElement.BadgeWidth(tab.Badge, language);
			}

			float width = EngineFonts.TextWidth(tab.Text, index == this._selected ? FontRole.BodyBold : FontRole.Body, language) + (2f * this.Padding);
			return string.IsNullOrEmpty(tab.Badge) ? width : width + BadgeGap + TabStripElement.BadgeWidth(tab.Badge, language);
		}

		/// <summary>A tab's bounds in logical px: Raised and Line tabs stand above the strip's line, an Underline tab reaches over it.</summary>
		public RectangleF TabBounds(int index)
		{
			string language = this.Canvas?.Language ?? EngineFonts.CurrentLanguage;
			float left = this.Bounds.Left;
			for (int i = 0; i < index; i++)
			{
				left += this.TabWidth(i, language) + this.Gap;
			}

			float height = this.Style == TabStyle.Underline ? this.Bounds.Height : this.Bounds.Height - 1f;
			return new RectangleF(left, this.Bounds.Top, this.TabWidth(index, language), height);
		}

		public override void Click(PointF point)
		{
			for (int i = 0; i < this._tabs.Count; i++)
			{
				if (this.TabBounds(i).Contains(point))
				{
					this.SelectedIndex = i;
					return;
				}
			}
		}

		/// <summary>The arrows move the chosen tab, which draws the focus.</summary>
		internal override int? FocusMarkIndex => this.SelectedIndex;

		public override bool Arrow(Keys key)
		{
			int next = ChoiceKeys.Target(this._selected, this._tabs.Count, key);
			if (next < 0)
			{
				return false;
			}

			this.SelectedIndex = next;
			return true;
		}

		// The tab under the pointer and the one held (-1: none): their hover and pressed looks (00 2625-2644)
		private int _hot = -1;
		private int _down = -1;

		private int TabAt(PointF point)
		{
			for (int i = 0; i < this._tabs.Count; i++)
			{
				if (this.TabBounds(i).Contains(point))
				{
					return i;
				}
			}

			return -1;
		}

		public override void PointerHover(PointF point)
		{
			int hot = this.TabAt(point);
			if (hot != this._hot)
			{
				this._hot = hot;
				this.Invalidate();
			}
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			this._down = button == MouseButtons.Left ? this.TabAt(point) : -1;
		}

		public override void PointerReleased()
		{
			this._down = -1;
			this.Invalidate();
		}

		public override void Paint(PaintContext context)
		{
			(Ink line, Ink text, Ink chosenText) = this.Style switch
			{
				TabStyle.Raised => (Token.RaisedTabLine, Token.RaisedTabText, Token.RaisedTabSelectedText),
				TabStyle.Underline => (Token.UnderlineTabLine, Token.UnderlineTabText, Token.Text),
				_ => (Token.LineTabLine, Token.LineTabText, Token.Text),
			};
			(Ink _, line, text) = Palette.Resolve(ElementKind.TabStrip, this.State, line, line, text);
			context.HorizontalHairline(context.Device(this.Bounds), false, line);
			for (int i = 0; i < this._tabs.Count; i++)
			{
				this.PaintTab(context, i, i == this._selected ? chosenText : text);
			}
		}

		private void PaintTab(PaintContext context, int index, Ink color)
		{
			TabItem tab = this._tabs[index];
			bool chosen = index == this._selected;
			RectangleF bounds = this.TabBounds(index);
			ElementStates states = this.State;
			StateSlot? slot = index == this._down && (states & ElementStates.Pressed) != 0 ? StateSlot.Pressed
				: index == this._hot && (states & ElementStates.Hovered) != 0 ? StateSlot.Hover : (StateSlot?)null;
			StateLook look = slot.HasValue ? Palette.Look(ElementKind.TabStrip, this.Style + (chosen ? ".Selected" : ".Tab"), slot.Value) : null;
			color = look?.Text ?? color;
			if (chosen && this.Style == TabStyle.Raised)
			{
				context.TopRoundedBox(bounds, RaisedRadius, look?.Fill ?? Token.RaisedTabSelectedBack);
			}
			else if (look?.Fill is Ink fill)
			{
				// 02's tabs round their top corners (5 px); 03/04's and 07's are square (00 217-249)
				if (this.Style == TabStyle.Raised)
				{
					context.TopRoundedBox(bounds, RaisedRadius, fill);
				}
				else
				{
					context.FillRect(bounds, fill);
				}
			}

			// The text's room: an Underline tab's 2 px bottom border is under it
			RectangleF room = this.Style == TabStyle.Underline ? new RectangleF(bounds.Left, bounds.Top, bounds.Width, bounds.Height - MarkHeight) : bounds;
			FontRole font = chosen ? FontRole.BodyBold : FontRole.Body;
			float textWidth = MockupText.Width(tab.Text, context.Font(font)) / context.Scale;
			float left = bounds.Left + this.Padding;
			if (this.PartLines != null && index < this.PartLines.Count)
			{
				LayoutText.Draw(context, this.PartLines[index], color, font);
			}
			else
			{
				context.Text(tab.Text, font, color, new RectangleF(left, room.Top, textWidth, room.Height));
			}
			if (!string.IsNullOrEmpty(tab.Badge))
			{
				float badgeWidth = TabStripElement.BadgeWidth(tab.Badge, context.Language);
				float badgeHeight = (1.15f * EngineFonts.SizePx(FontRole.Pill)) + (2f * BadgeVerticalPadding);
				// beside the text where the layout laid it, else where the tab draws it
				float textRight = this.PartBoxes != null && index < this.PartBoxes.Count && this.PartBoxes[index].Width > 0f ? this.PartBoxes[index].Right : left + textWidth;
				RectangleF badge = new RectangleF(textRight + BadgeGap, room.Top + ((room.Height - badgeHeight) / 2f), badgeWidth, badgeHeight);
				context.Box(badge, BadgeRadius, chosen ? Token.TabBadgeSelectedBack : Token.TabBadgeBack, null);
				context.Text(tab.Badge, FontRole.Pill, chosen ? Token.TabBadgeSelectedText : Token.TabBadgeText, RectangleF.Inflate(badge, -BadgePadding, 0f));
			}

			if (chosen)
			{
				// The accent line over the strip's own line (the mock-up's "bottom: -1px" or "margin-bottom: -1px"): the strip's two bottom rows
				RectangleF mark = new RectangleF(bounds.Left + this.MarkInset, this.Bounds.Bottom - MarkHeight, bounds.Width - (2f * this.MarkInset), MarkHeight);
				context.Box(mark, this.Style == TabStyle.Underline ? 0f : MarkHeight, Token.Accent, null);
			}
		}
	}
}
