using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>A toggle's look: Small 02's (.tgl 236-252: 26 x 14, radius 7, a 10 px knob), Large 07's (292-304: 28 x 15, radius 8, an 11 px knob).</summary>
	public enum ToggleStyle
	{
		Small,
		Large,
	}

	/// <summary>
	/// A toggle switch and its label (02 236-252, 07 292-304; mockup-v14): the track with its 1 px border, the round knob 1 px below its top
	/// border, at 1 px (02) or 2 px (07) from its left border while Off and 13 px while On, and the label 6 px after the track (.tgl-wrap). A
	/// click on it or its label, Space or Enter flips it. Disabled (02-previews-greyed-states-and-picked-file.html 105-120 and 300-310) the track,
	/// knob and label take their disabled colours, Off or On, and it doesn't flip. Its hover, pressed and focus looks are 00 10.2's
	/// </summary>
	public class ToggleElement : Element
	{
		public const float SmallWidth = 26f;
		public const float SmallHeight = 14f;
		public const float SmallKnob = 10f;
		public const float LargeWidth = 28f;
		public const float LargeHeight = 15f;
		public const float LargeKnob = 11f;
		public const float KnobTop = 1f;
		public const float OnLeft = 13f;
		public const float Gap = 6f;

		private bool _on;

		public ToggleElement(string name, string text, ToggleStyle style = ToggleStyle.Small)
			: base(name)
		{
			this.Text = text;
			this.Style = style;
		}

		/// <summary>Raised when the toggle is flipped (by the user or by the page).</summary>
		public event EventHandler Toggled;

		public override ElementKind Kind => ElementKind.Toggle;

		public ToggleStyle Style { get; }

		public bool On
		{
			get => this._on;
			set
			{
				if (this._on == value)
				{
					return;
				}

				this._on = value;
				this.Invalidate();
				this.Toggled?.Invoke(this, EventArgs.Empty);
			}
		}

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.CheckButton;

		protected override bool NamedByContent => true;

		protected override ElementStates OwnStates => this._on ? ElementStates.Checked : ElementStates.None;

		private SizeF TrackSize => this.Style == ToggleStyle.Large ? new SizeF(LargeWidth, LargeHeight) : new SizeF(SmallWidth, SmallHeight);

		// 00 4732, 4746: the outer ring round the track, at its radius
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.TrackBounds, this.TrackBounds.Height / 2f);

		/// <summary>The track's bounds in logical px: at the element's left, centred on its height.</summary>
		public RectangleF TrackBounds
		{
			get
			{
				SizeF size = this.TrackSize;
				return new RectangleF(this.Bounds.Left, this.Bounds.Top + ((this.Bounds.Height - size.Height) / 2f), size.Width, size.Height);
			}
		}

		/// <summary>The knob's bounds in logical px (its place is from the track's padding box, inside the 1 px border).</summary>
		public RectangleF KnobBounds
		{
			get
			{
				RectangleF track = this.TrackBounds;
				float knob = this.Style == ToggleStyle.Large ? LargeKnob : SmallKnob;
				float left = this._on ? OnLeft : this.Style == ToggleStyle.Large ? 2f : 1f;
				return new RectangleF(track.Left + 1f + left, track.Top + 1f + KnobTop, knob, knob);
			}
		}

		/// <summary>The toggle's width with its label in a language, in logical px.</summary>
		public float WidthFor(string language)
		{
			return this.TrackSize.Width + (string.IsNullOrEmpty(this.Text) ? 0f : Gap + EngineFonts.TextWidth(this.Text, FontRole.Body, language));
		}

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.On = !this._on;
			}
		}

		public override void Paint(PaintContext context)
		{
			bool large = this.Style == ToggleStyle.Large;
			bool disabled = (this.State & ElementStates.Disabled) != 0;
			(Ink back, Ink border, Ink knob) = disabled
				? this._on ? (Token.ToggleDisabledOnBack, Token.ToggleDisabledOnBorder, Token.ToggleDisabledOnKnob) : (Token.ToggleDisabledBack, Token.ToggleDisabledBorder, Token.ToggleDisabledKnob)
				: this._on
					? (Token.ToggleOnBack, Token.ToggleOnBorder, Token.ToggleOnKnob)
					: large ? (Token.LargeToggleOffBack, Token.LargeToggleOffBorder, Token.LargeToggleKnob) : (Token.ToggleOffBack, Token.ToggleOffBorder, Token.ToggleKnob);
			// Hover and pressed change the track (00 10.2, 4730-4752)
			(back, border, knob) = Palette.Resolve(ElementKind.Toggle, this.Style + (this.On ? ".On" : ".Off"), this.State, back, border, knob);
			RectangleF track = this.TrackBounds;
			context.Box(track, track.Height / 2f, back, border);
			RectangleF k = this.KnobBounds;
			context.Box(k, k.Width / 2f, knob, null);
			if (!string.IsNullOrEmpty(this.Text))
			{
				float left = track.Right + Gap;
				context.Text(this.Text, FontRole.Body, disabled ? Token.ToggleDisabledText : Token.Text, new RectangleF(left, this.Bounds.Top, Math.Max(0f, this.Bounds.Right - left), this.Bounds.Height));
			}
		}
	}

	/// <summary>A radio's look: Plain 03's (.rb .rad: centred on its 20 px row, 6 px to its label), Card 07's (.rad .o: the choice cards', top-aligned, 7 px).</summary>
	public enum RadioStyle
	{
		Plain,
		Card,
	}

	/// <summary>
	/// A radio button and its label (03 206-216, 07 277-290; mockup-v14): a 13 px circle with a 1 px border; selected, its border takes the
	/// accent (07 also fills it) and a 5 px dot stands in its middle. Radios of one Group (a page's name) choose one of them: a click, Space or
	/// Enter selects it; the arrow keys select the previous or next live one of its group, in reading order, and take the focus there. A
	/// group is one Tab stop: its selected radio (its first live one while none is). The disabled look is drawn nowhere: an empty slot
	/// </summary>
	public class RadioElement : Element
	{
		public const float Circle = 13f;
		public const float Dot = 5f;
		public const float PlainGap = 6f;
		public const float CardGap = 7f;
		public const float CardTop = 1f;

		private bool _selected;

		public RadioElement(string name, string text, string group, RadioStyle style = RadioStyle.Plain)
			: base(name)
		{
			this.Text = text;
			this.Group = group ?? string.Empty;
			this.Style = style;
		}

		/// <summary>Raised when this radio becomes the selected one of its group.</summary>
		public event EventHandler SelectedChanged;

		public override ElementKind Kind => ElementKind.Radio;

		public RadioStyle Style { get; }

		/// <summary>The group's name; a page whose radios stand in a box each gives them one name (07's Step 4).</summary>
		public string Group { get; internal set; }

		/// <summary>The label in bold (07's choice cards draw it in &lt;b&gt;).</summary>
		public bool Bold { get; set; }

		public bool Selected
		{
			get => this._selected;
			set
			{
				if (this._selected == value)
				{
					return;
				}

				this._selected = value;
				if (value)
				{
					foreach (RadioElement other in this.GroupMembers().Where(r => !ReferenceEquals(r, this)))
					{
						other.Selected = false;
					}
				}

				this.Invalidate();
				if (value)
				{
					// Only the radio that becomes the selected one, as its summary says (the others raised it too)
					this.SelectedChanged?.Invoke(this, EventArgs.Empty);
				}
			}
		}

		public override bool Focusable
		{
			get
			{
				RadioElement[] live = this.GroupMembers().Where(r => r.IsLive).ToArray();
				RadioElement selected = live.FirstOrDefault(r => r._selected);
				return ReferenceEquals(selected ?? live.FirstOrDefault(), this);
			}
		}

		public override bool TakesPointer => true;

		public override AccessibleRole Role => AccessibleRole.RadioButton;

		protected override bool NamedByContent => true;

		protected override ElementStates OwnStates => this._selected ? ElementStates.Checked : ElementStates.None;

		private float Gap => this.Style == RadioStyle.Card ? CardGap : PlainGap;

		private FontRole Font => this.Bold ? FontRole.BodyBold : FontRole.Body;

		// 00 4760, 4767: the outer ring round the radio and its label, square (03's .rb03.foc-out); 07's choice card takes it round the card
		internal override (RectangleF Bounds, float Radius)? FocusTarget =>
			this.Style == RadioStyle.Card && this.Parent is BoxElement card ? (card.Bounds, card.Radius) : (this.Bounds, 0f);

		internal override RectangleF RepaintBounds => this.FocusTarget.Value.Bounds;

		/// <summary>The circle's bounds in logical px: centred on the row (Plain) or 1 px below the label's top (Card).</summary>
		public RectangleF CircleBounds
		{
			get
			{
				float top = this.Style == RadioStyle.Card ? this.Bounds.Top + CardTop : this.Bounds.Top + ((this.Bounds.Height - Circle) / 2f);
				return new RectangleF(this.Bounds.Left, top, Circle, Circle);
			}
		}

		/// <summary>The radio's width with its one-line label in a language, in logical px.</summary>
		public float WidthFor(string language)
		{
			return Circle + this.Gap + EngineFonts.TextWidth(this.Text, this.Font, language);
		}

		// The radios of this one's group on its canvas (or under its parent before it is on one), in reading order
		private RadioElement[] GroupMembers()
		{
			Element root = this;
			while (root.Parent != null)
			{
				root = root.Parent;
			}

			return root.Descendants().OfType<RadioElement>().Where(r => r.Group == this.Group).ToArray();
		}

		/// <summary>A click selects it and gives it the focus (its group's Tab stop is now this radio).</summary>
		public override void Click(PointF point)
		{
			this.Activate();
			if (this.IsLive)
			{
				this.Canvas?.FocusElement(this);
			}
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Selected = true;
			}
		}

		public override bool Arrow(Keys key)
		{
			int step = key == Keys.Up || key == Keys.Left ? -1 : key == Keys.Down || key == Keys.Right ? 1 : 0;
			if (step == 0)
			{
				return false;
			}

			RadioElement[] live = this.GroupMembers().Where(r => r.IsLive).ToArray();
			int at = Array.IndexOf(live, this);
			int next = at + step;
			if (at >= 0 && next >= 0 && next < live.Length)
			{
				live[next].Selected = true;
				this.Canvas?.FocusElement(live[next]);
			}

			return true;
		}

		public override void Paint(PaintContext context)
		{
			bool card = this.Style == RadioStyle.Card;
			Ink back = card && this._selected ? Token.CardRadioOnBack : Token.RadioBack;
			Ink border = this._selected ? Token.RadioOn : card ? Token.CardRadioBorder : Token.RadioBorder;
			// Hover and pressed change the circle (00 10.2, 4758-4766; 03's radio; 07's choice cards are page layout)
			(back, border, Ink label) = Palette.Resolve(ElementKind.Radio, this.Style + (this._selected ? ".On" : ".Off"), this.State, back, border, Token.Text);
			RectangleF circle = this.CircleBounds;
			context.Box(circle, Circle / 2f, back, border);
			if (this._selected)
			{
				RectangleF dot = new RectangleF(circle.Left + ((Circle - Dot) / 2f), circle.Top + ((Circle - Dot) / 2f), Dot, Dot);
				context.Box(dot, Dot / 2f, card ? Token.CardRadioDot : Token.RadioOn, null);
			}

			float left = circle.Right + this.Gap;
			RectangleF room = new RectangleF(left, this.Bounds.Top, Math.Max(0f, this.Bounds.Right - left), this.Bounds.Height);
			if (card)
			{
				// 07's .rad: top-aligned, its lines 1.25 high
				context.Wrapped(this.Text, this.Font, label, room, 1.25f);
				return;
			}

			context.Text(this.Text, this.Font, label, room);
		}
	}
}
