using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>A slider's look: Flat the 4 px track with a 10 x 14 thumb of 02, 05 and 07 (.sl), Knob 03's 3 px rail with an 8 x 12 knob (.sld).</summary>
	public enum SliderStyle
	{
		Flat,
		Knob,
	}

	/// <summary>
	/// A drawn slider (02 388-408, 03 185-191): its track across its bounds, centred on their height, filled from its left to the value, and the thumb centred on the value's
	/// place (so at the ends half of it stands past the track, as the mock-up's "margin-left: -5px" puts it). A press on the bar outside the thumb puts the value at the pointer;
	/// a press on the thumb takes it where it is held, so a drag moves it with the pointer and an off-centre grab makes no jump (coordinator, 2026-12-07 19:12Z); the arrow keys
	/// step it (Right and Up up, Left and Down down), Home and End take it to its ends (README section 6). Both styles draw disabled in 02's disabled colours, and a disabled slider takes no input;
	/// both thumbs' hover, pressed and focus looks are 00's
	/// </summary>
	public class SliderElement : Element
	{
		public const float TrackHeight = 4f;
		public const float TrackRadius = 2f;
		public const float ThumbWidth = 10f;
		public const float ThumbHeight = 14f;
		public const float ThumbRadius = 3f;
		public const float RailHeight = 3f;
		public const float RailRadius = 2f;
		public const float KnobWidth = 8f;
		public const float KnobHeight = 12f;
		public const float KnobRadius = 3f;

		private int _minimum;
		private int _maximum = 100;
		private int _position;

		public SliderElement(string name, SliderStyle style = SliderStyle.Flat)
			: base(name)
		{
			this.Style = style;
		}

		/// <summary>Raised when the value changes.</summary>
		public event EventHandler PositionChanged;

		public override ElementKind Kind => ElementKind.Slider;

		public SliderStyle Style { get; }

		/// <summary>The track a Flat slider draws live where its record draws it in another colour than SliderTrack (07's wizard sliders), or null.</summary>
		public Token? LiveTrack { get; set; }

		public int Minimum
		{
			get => this._minimum;
			set
			{
				this._minimum = value;
				this._maximum = Math.Max(this._maximum, value);
				this.Position = this._position;
				this.Invalidate();
			}
		}

		public int Maximum
		{
			get => this._maximum;
			set
			{
				this._maximum = Math.Max(value, this._minimum);
				this.Position = this._position;
				this.Invalidate();
			}
		}

		/// <summary>The step of an arrow key.</summary>
		public int SmallStep { get; set; } = 1;

		/// <summary>The value, kept between Minimum and Maximum.</summary>
		public int Position
		{
			get => this._position;
			set
			{
				int clamped = Math.Max(this._minimum, Math.Min(this._maximum, value));
				if (clamped == this._position)
				{
					return;
				}

				this._position = clamped;
				this.Invalidate();
				this.PositionChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public override string Value => this._position.ToString(CultureInfo.InvariantCulture);

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.Slider;

		private float Fraction => this._maximum == this._minimum ? 0f : (this._position - this._minimum) / (float)(this._maximum - this._minimum);

		private float ValueX => this.Bounds.Left + (this.Fraction * this.Bounds.Width);

		private float MiddleY => this.Bounds.Top + (this.Bounds.Height / 2f);

		/// <summary>The track's (rail's) bounds in logical px.</summary>
		public RectangleF TrackBounds
		{
			get
			{
				float height = this.Style == SliderStyle.Flat ? TrackHeight : RailHeight;
				return new RectangleF(this.Bounds.Left, this.MiddleY - (height / 2f), this.Bounds.Width, height);
			}
		}

		/// <summary>
		/// The share of the rail a Knob slider's knob stands behind the value's place, its left edge there, as its record draws it (03's .sld: the
		/// fill 85 % wide, the knob's left at 82 %, 03:1232; the narrow one 80 % and 75 %, 03:2033), kept inside the rail; or null: centred on it
		/// </summary>
		public float? KnobLag { get; set; }

		/// <summary>The thumb's (knob's) bounds in logical px, centred on the value's place (a knob with its drawn lag: KnobLag).</summary>
		public RectangleF ThumbBounds
		{
			get
			{
				(float width, float height) = this.Style == SliderStyle.Flat ? (ThumbWidth, ThumbHeight) : (KnobWidth, KnobHeight);
				if (this.Style == SliderStyle.Knob && this.KnobLag is float lag)
				{
					float left = this.Bounds.Left + ((this.Fraction - lag) * this.Bounds.Width);
					left = Math.Max(this.Bounds.Left, Math.Min(this.Bounds.Right - width, left));
					return new RectangleF(left, this.MiddleY - (height / 2f), width, height);
				}

				return new RectangleF(this.ValueX - (width / 2f), this.MiddleY - (height / 2f), width, height);
			}
		}

		// 00 draws the focus of 02's slider only (262): a ring round its thumb
		// 00 3013: both thumbs take the slider's own ring (2 px, 2 px out), 03's knob too (.sld.foc)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.ThumbBounds, this.Style == SliderStyle.Flat ? ThumbRadius : KnobRadius);

		public override bool HitTest(PointF point)
		{
			return base.HitTest(point) || this.ThumbBounds.Contains(point);
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			if (button != MouseButtons.Left)
			{
				return;
			}

			if (this.ThumbBounds.Contains(point))
			{
				this._grab = point.X - this.ValueX;
				return;
			}

			this._grab = 0f;
			this.MoveTo(point.X);
		}

		public override void PointerDrag(PointF point, MouseButtons button)
		{
			if ((button & MouseButtons.Left) == MouseButtons.Left)
			{
				this.MoveTo(point.X - this._grab);
			}
		}

		// Where the press took the thumb, from its centre in logical px (0 after a press on the bar): a drag keeps it
		private float _grab;

		// The value whose place is nearest to a logical x
		private void MoveTo(float x)
		{
			if (!this.IsLive || this.Bounds.Width <= 0f)
			{
				return;
			}

			float fraction = Math.Max(0f, Math.Min(1f, (x - this.Bounds.Left) / this.Bounds.Width));
			this.Position = this._minimum + (int)Math.Round(fraction * (this._maximum - this._minimum), MidpointRounding.AwayFromZero);
		}

		public override bool Arrow(Keys key)
		{
			if (!this.IsLive)
			{
				return false;
			}

			switch (key)
			{
				case Keys.Right:
				case Keys.Up:
					this.Position = this._position + this.SmallStep;
					return true;
				case Keys.Left:
				case Keys.Down:
					this.Position = this._position - this.SmallStep;
					return true;
				case Keys.Home:
					this.Position = this._minimum;
					return true;
				case Keys.End:
					this.Position = this._maximum;
					return true;
				default:
					return false;
			}
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			RectangleF track = this.TrackBounds;
			RectangleF fill = new RectangleF(track.Left, track.Top, this.ValueX - track.Left, track.Height);
			if (this.Style == SliderStyle.Knob)
			{
				// No page draws this knob disabled: it takes the colours of 02's disabled slider
				(Ink rail, Ink railFill, Ink back, Ink backBorder) = disabled
					? (Token.SliderDisabledTrack, Token.SliderDisabledFill, Token.SliderDisabledThumb, Token.SliderDisabledThumbBorder)
					: (Token.KnobRail, Token.KnobFill, Token.KnobBack, Token.KnobBorder);
				// Hover and pressed change the knob (00 2710-2711, light 2867-2868); the rail stays
				(Ink knob, Ink knobBorder, Ink _) = Palette.Resolve(ElementKind.Slider, "Knob", states, back, backBorder, rail);
				context.Box(track, RailRadius, rail, null);
				context.Box(fill, RailRadius, railFill, null);
				context.Box(this.ThumbBounds, KnobRadius, knob, knobBorder);
				return;
			}

			(Ink trackToken, Ink fillToken, Ink thumb, Ink thumbBorder) = disabled
				? (Token.SliderDisabledTrack, Token.SliderDisabledFill, Token.SliderDisabledThumb, Token.SliderDisabledThumbBorder)
				: (this.LiveTrack ?? Token.SliderTrack, Token.SliderFill, Token.SliderThumb, Token.SliderThumbBorder);
			(thumb, thumbBorder, trackToken) = Palette.Resolve(ElementKind.Slider, "Flat", states, thumb, thumbBorder, trackToken);
			context.Box(track, TrackRadius, trackToken, null);
			context.Box(fill, TrackRadius, fillToken, null);
			context.Box(this.ThumbBounds, ThumbRadius, thumb, thumbBorder);
		}
	}

	/// <summary>
	/// A colour tile's look: Wide 02's (.sw, radius 4, the page gives 32 x 18), Small 03's (.swatch, radius 4, 24 x 16), Marker 02's tile round a
	/// status's symbol (.msw, 24 x 24: MarkerTileElement)
	/// </summary>
	public enum TileStyle
	{
		Wide,
		Small,
		Marker,
	}

	/// <summary>
	/// A colour tile (02 411-415, 03 182-183 with 822's radius): a user's colour with a 1 px border over its edge; disabled the whole tile is drawn see-through (02: 38 %
	/// opaque, 42 % in the light theme, 579; 03: 45 %) and 02's border takes its disabled colour. A click, Space or Enter raises Clicked (the colour picker it opens is
	/// ColorPicker.BuildColorPicker's window); its hover, pressed and focus looks are 00's
	/// </summary>
	public class ColorTileElement : Element
	{
		public const float TileRadius = 4f;
		public const float WideDisabledOpacity = 0.38f;
		public const float WideDisabledOpacityLight = 0.42f;
		public const float SmallDisabledOpacity = 0.45f;

		private Color _color;

		public ColorTileElement(string name, Color color, TileStyle style = TileStyle.Wide)
			: base(name)
		{
			this._color = color;
			this.Style = style;
		}

		/// <summary>Raised by a click, Space or Enter on the live tile.</summary>
		public event EventHandler Clicked;

		/// <summary>
		/// Its opacity disabled in the dark and the light theme where the record draws it (02's 0.38 and 0.42, 07's wizard 0.48 and 0.42), or null:
		/// the style's own (WideDisabledOpacity, WideDisabledOpacityLight, SmallDisabledOpacity)
		/// </summary>
		public (float Dark, float Light)? DisabledOpacity { get; set; }

		/// <summary>The border a Wide tile draws disabled where its record draws it in another colour than TileDisabledBorder (07's wizard tile), or null.</summary>
		public Token? DisabledBorder { get; set; }

		public override ElementKind Kind => ElementKind.ColorTile;

		public TileStyle Style { get; }

		/// <summary>The tile's colour (user data).</summary>
		public Color Color
		{
			get => this._color;
			set
			{
				this._color = value;
				this.ColorChanged();
				this.Invalidate();
			}
		}

		/// <summary>The tile's colour was set: a tile that shows it otherwise than as its fill passes it on (MarkerTileElement).</summary>
		protected virtual void ColorChanged()
		{
		}

		public override string Value => ColorPickerBody.HexOf(this._color);

		public override bool Focusable => true;

		// 00 3017: the outer ring round the tile (.sw.foc-out, .swatch.foc-out)
		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, TileRadius);

		public override AccessibleRole Role => AccessibleRole.PushButton;

		public override void Click(PointF point)
		{
			this.Activate();
		}

		public override void Activate()
		{
			if (this.IsLive)
			{
				this.Clicked?.Invoke(this, EventArgs.Empty);
			}
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			Ink border = this.Style == TileStyle.Small ? Token.SmallTileBorder : disabled ? this.DisabledBorder ?? Token.TileDisabledBorder : Token.TileBorder;
			(Ink _, border, Ink _) = Palette.Resolve(ElementKind.ColorTile, this.Style.ToString(), states, border, border, border);
			float opacity = !disabled ? 1f
				: this.DisabledOpacity is (float dark, float light) ? (context.Palette.Theme == Theme.Light ? light : dark)
				: this.Style == TileStyle.Small ? SmallDisabledOpacity
				: context.Palette.Theme == Theme.Light ? WideDisabledOpacityLight : WideDisabledOpacity;
			// The browser draws the tile whole and then lays it over at its opacity: the colour inside the border and the border are drawn
			// apart, each at that opacity, so nothing is laid over twice
			Rectangle device = context.Device(this.Bounds);
			int r = context.Px(TileRadius);
			Rectangle inside = Rectangle.Inflate(device, -context.Hairline, -context.Hairline);
			context.FillRoundedDevice(inside, Math.Max(0, r - context.Hairline), Palette.WithOpacity(this._color, opacity));
			context.RingDevice(device, r, inside, Math.Max(0, r - context.Hairline), Palette.WithOpacity(context.Palette[border], opacity));
			this.PaintStateOutline(context);
		}

		/// <summary>Hover and pressed add a 1 px outline round the tile (00 2704-2705: outline 1px, offset 0).</summary>
		protected void PaintStateOutline(PaintContext context)
		{
			ElementStates states = this.State;
			StateLook state = (states & ElementStates.Pressed) != 0 ? Palette.Look(ElementKind.ColorTile, this.Style.ToString(), StateSlot.Pressed)
				: (states & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.ColorTile, this.Style.ToString(), StateSlot.Hover) : null;
			if (state?.Outline is Ink outline)
			{
				Rectangle device = context.Device(this.Bounds);
				int r = context.Px(TileRadius);
				context.RingDevice(Rectangle.Inflate(device, context.Hairline, context.Hairline), r + context.Hairline, device, r, context.Palette[outline]);
			}
		}
	}
}
