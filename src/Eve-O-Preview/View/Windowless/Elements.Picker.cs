using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>A dialog's body of its own (a picker): DialogWindow.SetCustomBody places it, and it lays its parts out in its bounds.</summary>
	public abstract class CustomBodyElement : Element
	{
		protected CustomBodyElement(string name)
			: base(name)
		{
		}

		public override ElementKind Kind => ElementKind.CustomBody;

		/// <summary>Puts every part in its place inside the body's bounds (after DialogWindow.LayoutDialog placed the body).</summary>
		public abstract void LayoutParts();

		public override void Paint(PaintContext context)
		{
			// The parts draw themselves
		}
	}

	/// <summary>The colour picker's texts (the caller's, in the current language): its title, the inputs' labels and the two buttons.</summary>
	public sealed class ColorPickerTexts
	{
		public string Title { get; init; } = "Select colour";

		public string Hex { get; init; } = "Hex";

		public string Red { get; init; } = "R";

		public string Green { get; init; } = "G";

		public string Blue { get; init; } = "B";

		public string Ok { get; init; } = "OK";

		public string Cancel { get; init; } = "Cancel";
	}

	/// <summary>
	/// The colour picker window (00-shared-states-and-pickers.html section 6, drawn at 4086-4131, light 4133-4185, CSS 874-906 and 1242-1249):
	/// 06's dialog 306 wide with the drop icon, OK first then Cancel, both at least 72 wide. Its body (284 x 248 in the 10 px padding): the
	/// saturation and value field (254 x 144, its 1 px border, radius 2) with the reticle; 8 px after it the hue bar (22 x 144) with its mark;
	/// 8 px below, the old and the new colour side by side (56 x 22, radius 4), 8 px after them "Hex" and its 80 px text box; 8 px below, R, G
	/// and B with their 64 px number boxes, spread over the width; 8 px below, the 16 preset tiles in 8 columns 4 px apart (16 high, radius 2),
	/// the one of the current colour selected (a 2 px border and the 1 px accent outline)
	/// </summary>
	public sealed class ColorPickerBody : CustomBodyElement
	{
		public const float BodyWidth = 284f;
		public const float BodyHeight = 248f;
		public const float FieldWidth = 254f;
		public const float FieldHeight = 144f;
		public const float HueWidth = 22f;
		public const float Gap = 8f;
		public const float RowHeight = 22f;
		public const float CompareWidth = 56f;
		public const float HexWidth = 80f;
		public const float NumberWidth = 64f;
		public const float LabelGap = 3f;
		public const int PresetColumns = 8;
		public const float PresetHeight = 16f;
		public const float PresetGap = 4f;

		private readonly ColorFieldElement _field;
		private readonly HueBarElement _hue;
		private readonly CompareElement _compare;
		private readonly LabelElement[] _labels;
		private readonly TextFieldElement _hex;
		private readonly NumberBoxElement[] _rgb;
		private readonly PresetElement[] _presets;
		private bool _updating;

		public ColorPickerBody(Color old, ColorPickerTexts texts)
			: base("Picker")
		{
			this.Old = old;
			this.Colour = old;
			(this.Hue, this.Saturation, this.Brightness) = Palette.ToHsv(old);
			this._field = this.Add(new ColorFieldElement(this));
			this._hue = this.Add(new HueBarElement(this));
			this._compare = this.Add(new CompareElement(this));
			this._labels = new[] { texts.Hex, texts.Red, texts.Green, texts.Blue }.Select((t, i) => this.Add(new LabelElement("Label" + i, t, FontRole.Small, Token.PickerLabel))).ToArray();
			this._hex = this.Add(new TextFieldElement("Hex", string.Empty, string.Empty) { ScreenReaderName = texts.Hex });
			this._hex.ValueChanged += (sender, e) => this.HexTyped();
			string[] names = { texts.Red, texts.Green, texts.Blue };
			this._rgb = names.Select((n, i) => this.Add(new NumberBoxElement("Rgb" + i) { Minimum = 0, Maximum = 255, ScreenReaderName = n })).ToArray();
			foreach (NumberBoxElement box in this._rgb)
			{
				box.ValueChanged += (sender, e) => this.RgbTyped(box);
			}

			this._presets = Palette.PickerPresets.Select((c, i) => this.Add(new PresetElement(this, i, c))).ToArray();
			this.ShowValue(null);
		}

		/// <summary>Raised when the chosen colour changes.</summary>
		public event EventHandler ValueChanged;

		/// <summary>The colour the picker opened with (the left half of the compare box).</summary>
		public Color Old { get; }

		/// <summary>The chosen colour (the right half; OK takes it).</summary>
		public Color Colour { get; private set; }

		/// <summary>The hue in degrees (0-360), the saturation and the value (0-1): the field's and the bar's marks.</summary>
		public float Hue { get; private set; }

		public float Saturation { get; private set; }

		public float Brightness { get; private set; }

		internal ColorFieldElement Field => this._field;

		internal HueBarElement HueBar => this._hue;

		internal TextFieldElement HexBox => this._hex;

		internal NumberBoxElement[] RgbBoxes => this._rgb;

		internal PresetElement[] Presets => this._presets;

		public override void LayoutParts()
		{
			RectangleF b = this.Bounds;
			this._field.Bounds = new RectangleF(b.Left, b.Top, FieldWidth, FieldHeight);
			this._hue.Bounds = new RectangleF(b.Left + FieldWidth + Gap, b.Top, HueWidth, FieldHeight);
			float row = b.Top + FieldHeight + Gap;
			this._compare.Bounds = new RectangleF(b.Left, row, CompareWidth, RowHeight);
			float x = b.Left + CompareWidth + Gap;
			x = this.PlaceLabel(this._labels[0], x, row);
			this._hex.Bounds = new RectangleF(x, row, HexWidth, RowHeight);

			// R, G and B: each label 3 px before its box, the three groups spread over the width (justify-content: space-between)
			row += RowHeight + Gap;
			float[] widths = Enumerable.Range(0, 3).Select(i => this.LabelWidth(this._labels[i + 1]) + LabelGap + NumberWidth).ToArray();
			float spread = Math.Max(0f, (BodyWidth - widths.Sum()) / 2f);
			x = b.Left;
			for (int i = 0; i < 3; i++)
			{
				float boxLeft = this.PlaceLabel(this._labels[i + 1], x, row);
				this._rgb[i].Bounds = new RectangleF(boxLeft, row, NumberWidth, RowHeight);
				x += widths[i] + spread;
			}

			row += RowHeight + Gap;
			float tile = (BodyWidth - ((PresetColumns - 1) * PresetGap)) / PresetColumns;
			for (int i = 0; i < this._presets.Length; i++)
			{
				int column = i % PresetColumns;
				int line = i / PresetColumns;
				this._presets[i].Bounds = new RectangleF(b.Left + (column * (tile + PresetGap)), row + (line * (PresetHeight + PresetGap)), tile, PresetHeight);
			}
		}

		private float LabelWidth(LabelElement label)
		{
			float scale = this.Canvas?.EngineScale ?? 1f;
			return MockupText.Width(label.Text, EngineFonts.Get(FontRole.Small, scale, this.Canvas?.Language ?? EngineFonts.CurrentLanguage)) / scale;
		}

		// A label at x, centred in the row's height; returns where its box starts (3 px after it)
		private float PlaceLabel(LabelElement label, float x, float row)
		{
			float width = this.LabelWidth(label);
			label.Bounds = new RectangleF(x, row, width, RowHeight);
			return x + width + LabelGap;
		}

		// How many colours were chosen since the picker was made (ColorFieldElement.DrawReticleAt: the first ends the drawn place)
		internal int Choices { get; private set; }

		/// <summary>
		/// A colour chosen by the field, the bar or a tile (the hue kept where the colour has none). by: the part that chose it, whose canvas is
		/// repainted where the picker itself stands on none (a page built from its record: PageFromData.Picker.cs)
		/// </summary>
		internal void ChooseHsv(float hue, float saturation, float brightness, Element by = null)
		{
			this.Choices++;
			this.Hue = Math.Max(0f, Math.Min(360f, hue));
			this.Saturation = Math.Max(0f, Math.Min(1f, saturation));
			this.Brightness = Math.Max(0f, Math.Min(1f, brightness));
			this.ShowValue(Palette.FromHsv(this.Hue, this.Saturation, this.Brightness), by);
		}

		/// <summary>A colour chosen whole (a preset tile, the hex, R, G or B).</summary>
		internal void ChooseColor(Color color, Element by = null)
		{
			this.Choices++;
			(float hue, float saturation, float brightness) = Palette.ToHsv(color);
			// A grey has no hue: the bar's mark stays where it was
			this.Hue = saturation > 0f && brightness > 0f ? hue : this.Hue;
			this.Saturation = saturation;
			this.Brightness = brightness;
			this.ShowValue(color, by);
		}

		private void ShowValue(Color? color, Element by = null)
		{
			if (color.HasValue)
			{
				this.Colour = Palette.Rgb(color.Value.R, color.Value.G, color.Value.B);
			}

			this._updating = true;
			string hex = ColorPickerBody.HexOf(this.Colour);
			// A value typed without "#" is this colour too, and stays as typed
			if (!string.Equals(this._hex.Value.Trim().TrimStart('#'), hex.TrimStart('#'), StringComparison.OrdinalIgnoreCase))
			{
				this._hex.Box.Text = hex;
			}

			// The box being typed in keeps what is typed (each keystroke was put back to the old value)
			int[] channels = { this.Colour.R, this.Colour.G, this.Colour.B };
			for (int i = 0; i < 3; i++)
			{
				if (!ReferenceEquals(this._rgb[i], this._typing))
				{
					this._rgb[i].Number = channels[i];
				}
			}

			this._updating = false;
			(this.Canvas ?? by?.Canvas)?.Invalidate();
			if (color.HasValue)
			{
				this.ValueChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		private void HexTyped()
		{
			if (this._updating)
			{
				return;
			}

			string text = this._hex.Value.Trim().TrimStart('#');
			if (text.Length == 6 && int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
			{
				this.ChooseColor(Palette.Rgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF));
			}
		}

		// What the three boxes show as they are typed in (their text, not their committed numbers): a colour once each is a number 0-255
		private void RgbTyped(NumberBoxElement typing)
		{
			if (this._updating)
			{
				return;
			}

			int[] channels = new int[3];
			for (int i = 0; i < 3; i++)
			{
				if (!int.TryParse(this._rgb[i].TextValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out channels[i]) || channels[i] < 0 || channels[i] > 255)
				{
					return;
				}
			}

			this._typing = typing;
			this.ChooseColor(Palette.Rgb(channels[0], channels[1], channels[2]));
			this._typing = null;
		}

		// The box typed in while the colour it gives is shown (ShowValue leaves its text alone)
		private NumberBoxElement _typing;

		/// <summary>"#RRGGBB", as the drawing writes it (4101).</summary>
		public static string HexOf(Color color) => "#" + color.R.ToString("X2", CultureInfo.InvariantCulture) + color.G.ToString("X2", CultureInfo.InvariantCulture) + color.B.ToString("X2", CultureInfo.InvariantCulture);

		/// <summary>The saturation and value field: white to the hue's colour from left to right, black from the bottom; the reticle on the colour.</summary>
		internal sealed class ColorFieldElement : Element
		{
			public const float Radius = 2f;
			public const float Reticle = 11f;

			private readonly ColorPickerBody _picker;

			public ColorFieldElement(ColorPickerBody picker, string name = "Field")
				: base(name)
			{
				this._picker = picker;
			}

			public override ElementKind Kind => ElementKind.ColorField;

			public override bool TakesPointer => true;

			// A Tab stop: the arrow keys move the reticle (README section 6: the arrows move within a choice; TF:132)
			public override bool Focusable => true;

			public override AccessibleRole Role => AccessibleRole.Graphic;

			public override string Value => ColorPickerBody.HexOf(this._picker.Colour);

			/// <summary>The arrows move the reticle 1 % (left and right the saturation, up and down the value); Home and End to the field's left and right.</summary>
			public override bool Arrow(Keys key)
			{
				float saturation = this._picker.Saturation;
				float brightness = this._picker.Brightness;
				switch (key)
				{
					case Keys.Left: saturation -= KeyStep; break;
					case Keys.Right: saturation += KeyStep; break;
					case Keys.Up: brightness += KeyStep; break;
					case Keys.Down: brightness -= KeyStep; break;
					case Keys.Home: saturation = 0f; break;
					case Keys.End: saturation = 1f; break;
					default: return false;
				}

				this._picker.ChooseHsv(this._picker.Hue, saturation, brightness, this);
				return true;
			}

			/// <summary>One arrow key's move of the reticle: 1 % of the field.</summary>
			public const float KeyStep = 0.01f;

			private RectangleF Inner => RectangleF.Inflate(this.Bounds, -1f, -1f);

			/// <summary>
			/// The reticle's middle: the colour's saturation from the left, its value from the bottom; where the drawing places it by CSS
			/// (DrawReticleAt), there until a colour is chosen (a choice of the same colour too)
			/// </summary>
			public PointF ReticleMiddle
			{
				get
				{
					PointF at = this._drawn is { } drawn && drawn.Choices == this._picker.Choices ? drawn.Place : new PointF(this._picker.Saturation, 1f - this._picker.Brightness);
					return new PointF(this.Inner.Left + (at.X * this.Inner.Width), this.Inner.Top + (at.Y * this.Inner.Height));
				}
			}

			// The reticle's drawn place in the field's inside (fractions) and the picker's choices when it was drawn
			private (PointF Place, int Choices)? _drawn;

			/// <summary>
			/// Places the reticle where the drawing does, as fractions of the field's inside, until the colour moves (00's .cp-ret stands at
			/// left 77 %, top 22 % over #38BDF8, whose value puts it at 3 %; the coordinator's 10:02:44Z answer: a specimen draws it there, a
			/// colour the user moves places it by its state). Fed with the mock-up's sample data only: a live picker never calls it (drift C11,
			/// README 8 point 8)
			/// </summary>
			public void DrawReticleAt(PointF place)
			{
				this._drawn = (place, this._picker.Choices);
			}

			/// <summary>The reticle's 11 px box round its middle (.cp-ret).</summary>
			public RectangleF ReticleBounds
			{
				get
				{
					PointF middle = this.ReticleMiddle;
					return new RectangleF(middle.X - (Reticle / 2f), middle.Y - (Reticle / 2f), Reticle, Reticle);
				}
			}

			// The keyboard's ring round the reticle, round as it is (.cp-ret.foc: outline 2 px, 2 px out)
			internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.ReticleBounds, Reticle / 2f);

			// The left button only, as the slider (coordinator, 2026-12-07 19:12Z)
			public override void PointerDown(PointF point, MouseButtons button, bool shift)
			{
				if (button == MouseButtons.Left)
				{
					this.Pick(point);
				}
			}

			public override void PointerDrag(PointF point, MouseButtons button)
			{
				if ((button & MouseButtons.Left) == MouseButtons.Left)
				{
					this.Pick(point);
				}
			}

			private void Pick(PointF point)
			{
				RectangleF inner = this.Inner;
				this._picker.ChooseHsv(this._picker.Hue, (point.X - inner.Left) / inner.Width, 1f - ((point.Y - inner.Top) / inner.Height), this);
			}

			public override void Paint(PaintContext context)
			{
				Rectangle device = context.Device(this.Bounds);
				int radius = context.Px(Radius);
				Rectangle inside = Rectangle.Inflate(device, -context.Hairline, -context.Hairline);
				Color pure = Palette.FromHsv(this._picker.Hue, 1f, 1f);
				using (GraphicsPath clip = PaintContext.RoundedPath(inside, Math.Max(0, radius - context.Hairline)))
				using (LinearGradientBrush across = new LinearGradientBrush(inside, Palette.PickerFieldWhite, pure, LinearGradientMode.Horizontal))
				using (LinearGradientBrush down = new LinearGradientBrush(inside, Palette.PickerFieldClear, Palette.PickerFieldBlack, LinearGradientMode.Vertical))
				{
					PaintTarget.FillPath(context.Graphics, across, clip);
					PaintTarget.FillPath(context.Graphics, down, clip);
				}

				context.RingDevice(device, radius, inside, Math.Max(0, radius - context.Hairline), context.Palette[Token.PickerFieldBorder]);
				// The reticle: 11 px with a 2 px white border and a 1 px black ring outside it (.cp-ret)
				Rectangle r = context.Device(this.ReticleBounds);
				int two = context.Px(2f);
				context.RingDevice(Rectangle.Inflate(r, context.Hairline, context.Hairline), (r.Width / 2) + context.Hairline, r, r.Width / 2, context.Palette[Token.PickerMarkShadow]);
				context.RingDevice(r, r.Width / 2, Rectangle.Inflate(r, -two, -two), Math.Max(0, (r.Width / 2) - two), context.Palette[Token.PickerMarkBorder]);
			}
		}

		/// <summary>The hue bar: the hues from red at the top round to red at the bottom; its mark's top edge at the hue (.cp-hmark: top N %).</summary>
		internal sealed class HueBarElement : Element
		{
			public const float MarkHeight = 4f;
			public const float MarkOverhang = 2f;

			private readonly ColorPickerBody _picker;

			public HueBarElement(ColorPickerBody picker, string name = "Hue")
				: base(name)
			{
				this._picker = picker;
			}

			public override ElementKind Kind => ElementKind.HueBar;

			public override bool TakesPointer => true;

			// A Tab stop: the arrow keys move the hue (TF:132)
			public override bool Focusable => true;

			public override AccessibleRole Role => AccessibleRole.Slider;

			/// <summary>Up and Left 1° back, Down and Right 1° on (the hue grows down the bar), Home and End to 0 and 360.</summary>
			public override bool Arrow(Keys key)
			{
				float hue = key switch
				{
					Keys.Up or Keys.Left => this._picker.Hue - 1f,
					Keys.Down or Keys.Right => this._picker.Hue + 1f,
					Keys.Home => 0f,
					Keys.End => 360f,
					_ => float.NaN,
				};
				if (float.IsNaN(hue))
				{
					return false;
				}

				this._picker.ChooseHsv(hue, this._picker.Saturation, this._picker.Brightness, this);
				return true;
			}

			public override string Value => ((int)Math.Round(this._picker.Hue)).ToString(CultureInfo.InvariantCulture);

			private RectangleF Inner => RectangleF.Inflate(this.Bounds, -1f, -1f);

			/// <summary>The mark: 2 px past the bar's inside at both sides, 4 px high, its top at the hue.</summary>
			public RectangleF MarkBounds => new RectangleF(this.Inner.Left - MarkOverhang, this.Inner.Top + (this._picker.Hue / 360f * this.Inner.Height), this.Inner.Width + (2f * MarkOverhang), MarkHeight);

			// The keyboard's ring round the mark (.cp-hmark.foc: outline 2 px, 2 px out)
			internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.MarkBounds, 0f);

			// The left button only, as the slider; a press on the mark takes it where it is held, so a drag moves it with the pointer and an
			// off-edge grab makes no jump, and a press on the bar beside it puts the hue at the pointer (coordinator, 2026-12-07 19:12Z)
			public override void PointerDown(PointF point, MouseButtons button, bool shift)
			{
				if (button != MouseButtons.Left)
				{
					return;
				}

				RectangleF mark = this.MarkBounds;
				if (mark.Contains(point))
				{
					this._grab = point.Y - mark.Top;
					return;
				}

				this._grab = 0f;
				this.Pick(point.Y);
			}

			public override void PointerDrag(PointF point, MouseButtons button)
			{
				if ((button & MouseButtons.Left) == MouseButtons.Left)
				{
					this.Pick(point.Y - this._grab);
				}
			}

			// Where the press took the mark, below its top edge in logical px (0 after a press on the bar): a drag keeps it
			private float _grab;

			// The hue whose mark's top edge is at a logical y
			private void Pick(float y)
			{
				RectangleF inner = this.Inner;
				this._picker.ChooseHsv(360f * Math.Max(0f, Math.Min(1f, (y - inner.Top) / inner.Height)), this._picker.Saturation, this._picker.Brightness, this);
			}

			public override void Paint(PaintContext context)
			{
				Rectangle device = context.Device(this.Bounds);
				int radius = context.Px(ColorFieldElement.Radius);
				Rectangle inside = Rectangle.Inflate(device, -context.Hairline, -context.Hairline);
				using (GraphicsPath clip = PaintContext.RoundedPath(inside, Math.Max(0, radius - context.Hairline)))
				using (LinearGradientBrush hues = new LinearGradientBrush(new Rectangle(inside.Left, inside.Top - 1, inside.Width, inside.Height + 2), Palette.PickerHues[0], Palette.PickerHues[0], LinearGradientMode.Vertical))
				{
					hues.InterpolationColors = new ColorBlend
					{
						Colors = Palette.PickerHues,
						Positions = new[] { 0f, 1f / 6f, 2f / 6f, 3f / 6f, 4f / 6f, 5f / 6f, 1f },
					};
					PaintTarget.FillPath(context.Graphics, hues, clip);
				}

				context.RingDevice(device, radius, inside, Math.Max(0, radius - context.Hairline), context.Palette[Token.PickerFieldBorder]);
				context.Box(this.MarkBounds, 0f, Token.PickerHueMarkBack, Token.PickerMarkBorder);
			}
		}

		/// <summary>The old colour and the new one side by side in a 1 px border, radius 4 (.cp-cmp).</summary>
		internal sealed class CompareElement : Element
		{
			public const float Radius = 4f;

			private readonly ColorPickerBody _picker;

			public CompareElement(ColorPickerBody picker)
				: base("Compare")
			{
				this._picker = picker;
			}

			public override ElementKind Kind => ElementKind.Box;

			public override void Paint(PaintContext context)
			{
				Rectangle device = context.Device(this.Bounds);
				int radius = context.Px(Radius);
				Rectangle inside = Rectangle.Inflate(device, -context.Hairline, -context.Hairline);
				using (SolidBrush old = new SolidBrush(this._picker.Old))
				using (SolidBrush now = new SolidBrush(this._picker.Colour))
				{
					context.Clipped(new RoundedClip(inside, Math.Max(0, radius - context.Hairline), CombineMode.Intersect), inside, (c, _) =>
					{
						int half = inside.Width / 2;
						PaintTarget.FillRectangle(c.Graphics, old, new Rectangle(inside.Left, inside.Top, half, inside.Height));
						PaintTarget.FillRectangle(c.Graphics, now, new Rectangle(inside.Left + half, inside.Top, inside.Width - half, inside.Height));
					});
				}

				context.RingDevice(device, radius, inside, Math.Max(0, radius - context.Hairline), context.Palette[Token.PickerCompareBorder]);
			}
		}

		/// <summary>A preset tile (.cp-sw): its colour in a 1 px border, radius 2; the current colour's tile a 2 px border and the 1 px accent outline.</summary>
		internal sealed class PresetElement : Element
		{
			public const float Radius = 2f;

			private readonly ColorPickerBody _picker;

			public PresetElement(ColorPickerBody picker, int index, Color color, string name = null)
				: base(name ?? "Preset" + index)
			{
				this._picker = picker;
				this.Color = color;
			}

			public override ElementKind Kind => ElementKind.ColorPreset;

			public override bool TakesPointer => true;

			// A Tab stop: the drawing gives a palette cell the keyboard's ring (.cp-sw.foc-out); Space chooses it (Enter answers the window)
			public override bool Focusable => true;

			internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, Radius);

			public override AccessibleRole Role => AccessibleRole.PushButton;

			public override string AccessibleNameText => ColorPickerBody.HexOf(this.Color);

			public Color Color { get; }

			public bool Chosen => this._picker.Colour.ToArgb() == this.Color.ToArgb();

			protected override ElementStates OwnStates => this.Chosen ? ElementStates.Selected : ElementStates.None;

			public override void Click(PointF point)
			{
				this.Activate();
			}

			public override void Activate()
			{
				this._picker.ChooseColor(this.Color, this);
			}

			/// <summary>
			/// A cell as the drawing gives it (all-pages-cut-name-tooltip-and-colour-palette-states.html 146-151): pressed, the accent border and a
			/// 1 px accent outline (.prs sets the border's colour only, so a chosen cell pressed keeps its 2 px width); chosen, a 2 px border and
			/// the accent outline (00 906); hovered, a neutral 1 px border and no outline, so it stays apart from the chosen one; else its faint
			/// border
			/// </summary>
			public override void Paint(PaintContext context)
			{
				ElementStates states = this.State;
				StateLook look = (states & ElementStates.Pressed) != 0 ? Palette.Look(ElementKind.ColorPreset, "Plain", StateSlot.Pressed)
					: this.Chosen ? null
					: (states & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.ColorPreset, "Plain", StateSlot.Hover) : null;
				bool chosen = look == null && this.Chosen;
				Rectangle device = context.Device(this.Bounds);
				int radius = context.Px(Radius);
				int border = context.Px(this.Chosen ? 2f : 1f);
				Rectangle inside = Rectangle.Inflate(device, -border, -border);
				Color ring = look?.Border is Ink drawn ? context.Palette[drawn] : context.Palette[chosen ? Token.PickerTileSelectedBorder : Token.PickerTileBorder];
				context.FillRoundedDevice(inside, Math.Max(0, radius - border), this.Color);
				context.RingDevice(device, radius, inside, Math.Max(0, radius - border), ring);
				Ink? outline = look != null ? look.Outline : chosen ? (Ink)Token.Accent : (Ink?)null;
				if (outline is Ink outer)
				{
					context.RingDevice(Rectangle.Inflate(device, context.Hairline, context.Hairline), radius + context.Hairline, device, radius, context.Palette[outer]);
				}
			}
		}
	}

	/// <summary>The colour picker window: 06's dialog with the picker's body (00 section 6).</summary>
	public static class ColorPicker
	{
		public const float Width = 306f;
		public const float ButtonMinWidth = 72f;

		/// <summary>The picker on a colour, with its texts; OK's answer takes body.Colour.</summary>
		public static DialogWindow BuildColorPicker(Color current, ColorPickerTexts texts, out ColorPickerBody body)
		{
			DialogWindow dialog = new DialogWindow(texts.Title, DialogKind.Message, IconName.Drop);
			body = dialog.SetCustomBody(new ColorPickerBody(current, texts), new SizeF(ColorPickerBody.BodyWidth, ColorPickerBody.BodyHeight), Width, ButtonMinWidth);
			dialog.AddButton("Ok", texts.Ok, DialogResult.OK);
			dialog.AddButton("Cancel", texts.Cancel, DialogResult.Cancel, true);
			dialog.LayoutDialog();
			return dialog;
		}
	}
}
