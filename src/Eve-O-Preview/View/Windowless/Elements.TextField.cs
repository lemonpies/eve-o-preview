using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A text box as the mock-up draws it (tokens.md "Text box": 22 high, radius 5, the input colours; its text, or its
	/// placeholder while it is empty, 8 px in (the 1 px border and 7 px padding); the 1 x 12 caret 1 px after the text while it has the focus).
	/// The engine draws all of it with MockupText; a real borderless TextBox under it, with an empty window region so nothing of it ever shows,
	/// does the typing: the caret position, the selection, the clipboard and input methods (README section 6). A plain single click puts the
	/// caret on the character boundary nearest as drawn; a drag selects from there; Shift+click extends from the anchor; a double-click selects
	/// the word as the box's own double-click does (README section 9 point 3). Selected text (all-pages-text-box-selected-text.html) stands on a
	/// band one line box and 1 px above and below it high, from its first letter to its last with nothing added at the sides, so no letter
	/// moves; its letters take the selection's colour. While the box has the focus the band is the selection's colour and the caret stays at the
	/// selection's moving end; without the focus the band is the unfocused one and there is no caret
	/// </summary>
	public class TextFieldElement : Element
	{
		public const float Height = 22f;
		public const float FieldRadius = 5f;
		// The 1 px border and the 7 px padding before the text
		public const float TextInset = 8f;
		public const float CaretWidth = 1f;
		public const float CaretHeight = 12f;
		public const float CaretGap = 1f;
		// The selection's band above and below the line box (.sel-txt's "padding: 1px"; its 1 px at the sides is not drawn)
		public const float SelectionPadding = 1f;
		// How many line boxes high a box must be for its placeholder's laid lines to be drawn as laid: a one-line box padded round its line
		// (22 px round 13.8) stays below it and keeps its one line centred
		public const float TwoLines = 1.7f;

		private readonly HiddenTextBox _box;

		// The caret's blink: made when the box first gets the focus, disposed when the field leaves its canvas (a table row made again leaves
		// none running behind it) and made again if it comes back
		private Timer _blink;
		private bool _caretOn = true;
		private int _anchor;
		private bool _dragging;
		private bool _caretAtStart;

		public TextFieldElement(string name, string value, string placeholder)
			: base(name)
		{
			this.Placeholder = placeholder ?? string.Empty;
			this._box = new HiddenTextBox
			{
				Name = name + "Box",
				BorderStyle = BorderStyle.None,
				AutoSize = false,
				TabStop = false,
				Text = value ?? string.Empty,
			};
			// The caret after the text, nothing selected: a text box whose selection was never set selects its whole text when it first gets
			// the focus
			this._box.Select(this._box.TextLength, 0);
			this._anchor = this._box.TextLength;
			this._box.TextChanged += (sender, e) =>
			{
				if (this._box.SelectionLength == 0)
				{
					this._anchor = this._box.SelectionStart;
					this._caretAtStart = false;
				}

				this.ShowCaretNow();
				this.ValueChanged?.Invoke(this, EventArgs.Empty);
			};
			// After the box handled each key-down, a held key's repeats included: the caret and the selection's direction follow at once
			this._box.KeyHandled += this.AfterKey;
			this._box.GotFocus += (sender, e) => this.StartBlink();
			this._box.LostFocus += (sender, e) => this.StopBlink();
		}

		/// <summary>Raised when the text changes.</summary>
		public event EventHandler ValueChanged;

		/// <summary>
		/// Enter in the box, for its page (03's Label cell, 04's Name box, the Add character dialog's boxes): true when the page took it, so
		/// Enter stops there and is not the window's accept; false, or none set, lets Enter go on to the accept. Enter never reaches the hidden
		/// box's own KeyDown: the canvas takes it first (ProcessDialogKey, Canvas.PressKey)
		/// </summary>
		internal Func<bool> EnterPressed { get; set; }

		public override ElementKind Kind => ElementKind.TextField;

		/// <summary>The words of an empty box; a due layout runs first, since a layout built from a mock-up's .tb.ph re-texts it (M1).</summary>
		public string Placeholder
		{
			get
			{
				this.Canvas?.FlushLayout();
				return this._placeholder;
			}

			set => this._placeholder = value;
		}

		private string _placeholder;

		/// <summary>Whether the layout's text is the box's placeholder (built from a mock-up's .tb.ph): a change of language re-texts it.</summary>
		internal bool PlaceholderFromLayout { get; init; }

		internal override void TakeLayoutText(string text)
		{
			base.TakeLayoutText(text);
			if (this.PlaceholderFromLayout && this.Placeholder != text)
			{
				this.Placeholder = text;
				this.Invalidate();
			}
		}

		public override string Value => this._box.Text;

		/// <summary>The text box's text (setting it puts the caret after it).</summary>
		public string TextValue
		{
			get => this._box.Text;
			set
			{
				this._box.Text = value ?? string.Empty;
				this._box.Select(this._box.TextLength, 0);
				this._anchor = this._box.TextLength;
			}
		}

		/// <summary>The box only shows its text: nothing typed, cut, pasted or deleted changes it, and no caret is drawn.</summary>
		internal bool ReadOnly
		{
			get => this._box.ReadOnly;
			set => this._box.ReadOnly = value;
		}

		/// <summary>The hidden box (behaviour only): its caret and selection are the field's.</summary>
		internal TextBox Box => this._box;

		/// <summary>Test seam (step 7): a key-down handed to the hidden box, as the keyboard does.</summary>
		internal void KeyDownForTest(Keys key) => this._box.KeyDownForTest(key);

		internal override Control HiddenControl => this._box;

		// Enter: the page's, where it takes it (EnterPressed)
		internal override bool EnterKey()
		{
			return this.EnterPressed?.Invoke() ?? false;
		}

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.Text;

		// Its inset ring in every focused state (all-pages-text-box-selected-text.html 165-182, 217-234)
		internal override bool RingWhenFocused => true;

		internal override (RectangleF Bounds, float Radius)? FocusTarget => (this.Bounds, this.Cell != null ? GridCell.BoxRadius : FieldRadius);

		/// <summary>A field with no label beside it is named by its placeholder for a screen reader.</summary>
		public override string AccessibleNameText => string.IsNullOrEmpty(this.ScreenReaderName) ? this.Placeholder : this.ScreenReaderName;

		/// <summary>Whether Shift is down (a test seam: a test can't hold the key).</summary>
		internal Func<bool> ShiftHeld { get; set; } = () => (Control.ModifierKeys & Keys.Shift) == Keys.Shift;

		/// <summary>Whether the caret stands at the selection's start (selected leftward).</summary>
		internal bool CaretAtStart => this._caretAtStart && this._box.SelectionLength > 0;

		internal override void JoinedCanvas(Canvas canvas)
		{
			canvas.AddHiddenControl(this, this._box);
		}

		protected override void Detached()
		{
			this._blink?.Dispose();
			this._blink = null;
		}

		internal override void PlaceControl(Control control, Rectangle device, float scale)
		{
			Canvas canvas = this.Canvas;
			this._box.Font = EngineFonts.Get(this.TextRole, scale, canvas?.Language ?? EngineFonts.CurrentLanguage);
			(float roomLeft, float roomRight) = this.TextRoom;
			int left = PaintContext.ToDevice(roomLeft, scale);
			int height = Math.Min(device.Height, this._box.PreferredHeight);
			Element.PlaceAt(this._box, new Rectangle(left, device.Top + ((device.Height - height) / 2), Math.Max(1, PaintContext.ToDevice(roomRight, scale) - left), Math.Max(1, height)));
		}

		private void ShowCaretNow()
		{
			this._caretOn = true;
			if (this._blink != null && this._blink.Enabled)
			{
				this._blink.Stop();
				this._blink.Start();
			}

			this.Invalidate();
		}

		private void StartBlink()
		{
			this._caretOn = true;
			if (SystemInformation.CaretBlinkTime > 0)
			{
				if (this._blink == null)
				{
					this._blink = new Timer { Interval = Math.Max(100, SystemInformation.CaretBlinkTime) };
					this._blink.Tick += (sender, e) =>
					{
						this._caretOn = !this._caretOn;
						this.Invalidate();
					};
				}

				this._blink.Start();
			}

			this.Invalidate();
		}

		private void StopBlink()
		{
			this._blink?.Stop();
			this.Invalidate();
		}

		// After a key the box handled: without Shift the anchor is the selection's start; with it the anchor stays and the caret is the
		// selection's other end. Shift, Ctrl and Alt alone change nothing
		private void AfterKey(Keys key)
		{
			if (key != Keys.ShiftKey && key != Keys.ControlKey && key != Keys.Menu)
			{
				if (!this.ShiftHeld())
				{
					this._anchor = this._box.SelectionStart;
					this._caretAtStart = false;
				}
				else
				{
					this._caretAtStart = this._box.SelectionLength > 0 && this._box.SelectionStart < this._anchor;
				}
			}

			this.ShowCaretNow();
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			if (button != MouseButtons.Left || this._box.TextLength == 0)
			{
				this.ShowCaretNow();
				return;
			}

			int index = this.IndexAt(point.X);
			if (!shift && !this.ShiftHeld())
			{
				this._anchor = index;
			}

			this.SelectTo(index);
			this._dragging = true;
			this.ShowCaretNow();
		}

		public override void PointerDrag(PointF point, MouseButtons button)
		{
			if (this._dragging && this._box.TextLength > 0)
			{
				this.SelectTo(this.IndexAt(point.X));
				this.ShowCaretNow();
			}
		}

		public override void Click(PointF point)
		{
			this._dragging = false;
		}

		/// <summary>A double-click: the word the box's own double-click selects around the character there, the caret at its end.</summary>
		public override void DoubleClick(PointF point)
		{
			this._dragging = false;
			int index = this.IndexAt(point.X);
			(int start, int end) = this._box.WordAround(index);
			this._anchor = start;
			this._box.SelectFromTo(start, end);
			this._caretAtStart = false;
			this.ShowCaretNow();
		}

		// The selection from the anchor to index, its direction kept: the box's caret is at index (Shift and an arrow key go on from there)
		private void SelectTo(int index)
		{
			this._box.SelectFromTo(this._anchor, index);
			this._caretAtStart = index < this._anchor;
		}

		private float Scale => this.Canvas?.EngineScale ?? 1f;

		private Font DrawFont => EngineFonts.Get(this.TextRole, this.Scale, this.Canvas?.Language ?? EngineFonts.CurrentLanguage);

		/// <summary>The font its record draws the value in where that is not the body's (03's More settings File box: 10.67 px, 03:1207), or null.</summary>
		public FontRole? DrawnRole { get; set; }

		/// <summary>
		/// A page's search box (.searchbox), whose magnifier and prompt are its record's own children: both show only while the box is empty, and
		/// come back when it is cleared
		/// </summary>
		public bool IsSearchBox { get; init; }

		/// <summary>Whether the empty box shows its placeholder also while it has the focus (the top bar's search, which always has it while open).</summary>
		protected virtual bool PlaceholderWhileFocused => false;

		// The magnifier and the prompt are left unpainted, not hidden: their places, and so the page's layout, stay as they are
		internal override bool PaintChildren(PaintContext context, Rectangle clip) => this.IsSearchBox && this._box.TextLength > 0;

		/// <summary>The font the value is drawn and typed in (a number box of 03: its 11 px; a box drawn in its own: DrawnRole).</summary>
		protected virtual FontRole TextRole => this.DrawnRole ?? FontRole.Body;

		/// <summary>Its text's place inside each side where its record draws its border and padding otherwise than TextInset (03's .tb: 1 + 6), or null.</summary>
		public float? DrawnInset { get; set; }

		/// <summary>The logical left and right of the room the text stands in (a text box: 8 px inside each side, or as drawn: DrawnInset).</summary>
		protected virtual (float Left, float Right) TextRoom => (this.Bounds.Left + (this.Cell?.FieldPadding ?? this.DrawnInset ?? TextInset), this.Bounds.Right - (this.Cell?.FieldPadding ?? this.DrawnInset ?? TextInset));

		/// <summary>A text box in a table cell (.clbl-field), drawn as its page's grid draws it, or null; an empty one shows its words in the cell's colour.</summary>
		public GridCell Cell { get; set; }

		/// <summary>
		/// The fill, border and text its record draws it in while disabled (PageFromData.TakeDisabledLook), each over 00's .tb.dis look; null
		/// where the record names none
		/// </summary>
		public (Token? Fill, Token? Border, Token? Text) DisabledLook { get; set; }

		/// <summary>The text stands at the room's right while it fits (a number box's value, .nv "justify-content: flex-end").</summary>
		protected virtual bool RightAligned => false;

		/// <summary>The device rectangle the text is clipped to: inside the border (a number box: its value's part).</summary>
		protected virtual Rectangle TextClip(PaintContext context)
		{
			return Rectangle.Inflate(context.Device(this.Bounds), -context.Hairline, -context.Hairline);
		}

		/// <summary>Draws the box (and anything of its own beside the text); returns the text's colour.</summary>
		protected virtual Ink PaintFrame(PaintContext context, ElementStates states, bool disabled)
		{
			if (this.Cell != null && !disabled)
			{
				(Token back, Token edge, Token ink) = this.Cell.Field(this._box.TextLength == 0);
				(Ink cellFill, Ink cellBorder, Ink cellText) = Palette.Resolve(ElementKind.TextField, this.Cell.BoxVariant, states, back, edge, ink);
				context.Box(this.Bounds, GridCell.BoxRadius, cellFill, cellBorder);
				return cellText;
			}

			// Disabled: 00's .tb.dis (its own colours, not the button's), with no caret (README section 6)
			(Ink fill, Ink border, Ink text) = Palette.Resolve(ElementKind.TextField, "Plain", states, Token.InputBack, Token.InputBorder, Token.InputText);
			if (disabled)
			{
				// the record's own disabled look, where it draws the field disabled (02's .tb.dis text), each over 00's
				fill = this.DisabledLook.Fill ?? fill;
				border = this.DisabledLook.Border ?? border;
				text = this.DisabledLook.Text ?? text;
			}

			context.Box(this.Bounds, FieldRadius, fill, border);
			return text;
		}

		// A text's width as the field draws it (MockupText), in device px
		private float Measure(string text)
		{
			return MockupText.Width(text, this.DrawFont);
		}

		// Where the first character stands, in device px: a text longer than the box is scrolled so the caret stays inside it
		private float TextOrigin()
		{
			float scale = this.Scale;
			(float roomLeft, float roomRight) = this.TextRoom;
			float left = PaintContext.ToDevice(roomLeft, scale);
			float room = Math.Max(1f, ((roomRight - roomLeft) * scale) - ((CaretGap + CaretWidth) * scale));
			int end = this.CaretAtStart ? this._box.SelectionStart : this._box.SelectionStart + this._box.SelectionLength;
			float caret = this.Measure(this._box.Text.Substring(0, Math.Min(end, this._box.TextLength)));
			float whole = this.Measure(this._box.Text);
			if (this.RightAligned && whole <= (roomRight - roomLeft) * scale)
			{
				return (roomRight * scale) - whole;
			}

			return left - Math.Max(0f, caret - room);
		}

		/// <summary>The character boundary nearest to a logical x, on the text as the field draws it.</summary>
		internal int IndexAt(float logicalX)
		{
			float x = logicalX * this.Scale;
			string text = this._box.Text;
			float origin = this.TextOrigin();
			int best = 0;
			float distance = float.MaxValue;
			for (int i = 0; i <= text.Length; i++)
			{
				float away = Math.Abs(origin + this.Measure(text.Substring(0, i)) - x);
				if (away < distance)
				{
					best = i;
					distance = away;
				}
			}

			return best;
		}

		// The caret's index: the selection's moving end (its start while selected leftward)
		private int CaretIndex => this.CaretAtStart || this._box.SelectionLength == 0 ? this._box.SelectionStart : this._box.SelectionStart + this._box.SelectionLength;

		/// <summary>
		/// The caret's bounds in device px (1 x 12, 1 px after the text before the caret, with a selection at its moving end; in an empty box after the
		/// placeholder while that shows, at the text's start while the live focus hides it), or empty while none shows
		/// </summary>
		internal Rectangle CaretBounds(bool focused)
		{
			if (!focused || this._box.ReadOnly)
			{
				return Rectangle.Empty;
			}

			float scale = this.Scale;
			// An empty box with the live focus has its caret at the text's start, its placeholder hidden; a box that keeps its placeholder then (the top
			// bar's search: "The 1 px caret follows the prompt placeholder") and a picture of the drawn focused state have it at the placeholder's end
			float before = this._box.TextLength == 0 && (!this.HasSystemFocus || this.PlaceholderWhileFocused)
				? this.Measure(this.Placeholder)
				: this.Measure(this._box.Text.Substring(0, Math.Min(this.CaretIndex, this._box.TextLength)));
			int x = (int)Math.Round(this.TextOrigin() + before, MidpointRounding.AwayFromZero) + PaintContext.ToDevice(CaretGap, scale);
			int height = PaintContext.ToDevice(CaretHeight, scale);
			Rectangle device = PaintContext.ToDevice(this.Bounds, scale);
			return new Rectangle(x, device.Top + ((device.Height - height) / 2), Math.Max(1, PaintContext.ToDevice(CaretWidth, scale)), height);
		}

		/// <summary>Whether the caret shows now: the box has the focus and the blink is on (held on for a test, Canvas.TestWindowFocused).</summary>
		internal bool CaretShown => this.HasSystemFocus && (this._caretOn || this.TestFocused);

		// The system focus: its hidden box's, or a test's window focus on the canvas's focused element
		private bool HasSystemFocus => this._box.Focused || this.TestFocused;

		private bool TestFocused => this.Canvas != null && this.Canvas.TestWindowFocused && ReferenceEquals(this.Canvas.FocusedElement, this);

		/// <summary>The selection's band in device px (empty with nothing selected): from its first letter to its last, as the field draws them.</summary>
		internal RectangleF SelectionBounds
		{
			get
			{
				if (this._box.SelectionLength == 0 || this._box.TextLength == 0)
				{
					return RectangleF.Empty;
				}

				string text = this._box.Text;
				int start = Math.Min(this._box.SelectionStart, text.Length);
				int end = Math.Min(start + this._box.SelectionLength, text.Length);
				float origin = this.TextOrigin();
				float left = origin + this.Measure(text.Substring(0, start));
				float right = origin + this.Measure(text.Substring(0, end));
				float scale = this.Scale;
				float height = (1.15f * EngineFonts.SizePx(this.TextRole) * scale) + (2f * SelectionPadding * scale);
				float middle = (this.Bounds.Top + (this.Bounds.Height / 2f)) * scale;
				return new RectangleF(left, middle - (height / 2f), right - left, height);
			}
		}

		public override void Paint(PaintContext context)
		{
			this.PaintField(context, this.HasSystemFocus, this.CaretShown);
		}

		/// <summary>The whole field as it is while it has the focus (focused; caret: the blink's on) or not: a picture of either state.</summary>
		internal void PaintField(PaintContext context, bool focused, bool caret)
		{
			ElementStates states = this.State;
			bool disabled = (states & ElementStates.Disabled) != 0;
			caret &= !disabled;
			Ink text = this.PaintFrame(context, states, disabled);
			Rectangle device = context.Device(this.Bounds);
			Graphics g = context.Graphics;
			PaintState state = context.Save();
			// The text stays inside the border (a long text scrolls), and inside what clips the box (a scrolling body)
			context.Clip(this.TextClip(context));
			bool empty = this._box.TextLength == 0;
			// An empty box that has the focus shows no placeholder: its caret stands at the start of the text, as in any text box
			// (the live focus only: a picture of the drawn focused state, PaintField(focused: true), keeps the mock-up's placeholder); the top
			// bar's search keeps its prompt then (PlaceholderWhileFocused)
			bool placeholderShown = empty && (this.PlaceholderWhileFocused || disabled || !this.HasSystemFocus);
			string shown = empty ? (placeholderShown ? this.Placeholder : string.Empty) : this._box.Text;
			float line = context.LineBox(this.TextRole, 1.15f);
			// Centred in the box as it is laid, not in its whole px: the browser rounds the baseline once (07's cells at .34 stood a row high)
			float lineTop = ((this.Bounds.Top + (this.Bounds.Height / 2f)) * context.Scale) - (line / 2f);
			// A cell's empty words take the cell's colour (PaintFrame), 07's in italic (07:455)
			bool cellWords = empty && this.Cell != null;
			Font font = cellWords && this.Cell.EmptyItalic ? context.Font(this.TextRole, true) : this.DrawFont;
			Color ink = context.Palette[empty && !disabled && !cellWords ? Token.Placeholder : text];
			System.Collections.Generic.IReadOnlyList<Layout.LayoutLine> laid = this.LayoutLines;
			if (placeholderShown && this.PlaceholderFromLayout && laid != null && laid.Count > 1 && device.Height >= TwoLines * line)
			{
				// A placeholder the layout laid on more than one line, in a box grown high enough for them (a language's longer words: never
				// cut): each line where the layout laid it, from where the one line starts
				foreach (Layout.LayoutLine laidLine in laid)
				{
					MockupText.DrawLine(g, string.Concat(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(laidLine.Runs, r => r.Text != null), r => r.Text)), font, ink,
						this.TextOrigin(), laidLine.Top * context.Scale, laidLine.Height * context.Scale);
				}
			}
			else
			{
				MockupText.DrawLine(g, shown, font, ink, this.TextOrigin(), lineTop, line);
			}
			RectangleF selection = disabled ? RectangleF.Empty : this.SelectionBounds;
			if (!selection.IsEmpty)
			{
				// The band, and the same line again in the selection's colour inside it only: every letter where it was
				(Token band, Token letters) = focused ? (Token.SelectionBack, Token.SelectionText) : (Token.SelectionUnfocusedBack, Token.SelectionUnfocusedText);
				PaintState inside = context.Save();
				context.Clip(selection);
				PaintTarget.FillRectangle(g, context.Palette.Brush(band), selection);
				MockupText.DrawLine(g, shown, this.DrawFont, context.Palette[letters], this.TextOrigin(), lineTop, line);
				context.Restore(inside);
			}

			Rectangle caretBounds = this.CaretBounds(focused && caret);
			if (!caretBounds.IsEmpty)
			{
				context.FillDevice(caretBounds, Token.Caret);
			}

			context.Restore(state);
		}

		/// <summary>
		/// The borderless system text box behind the field: it edits (keys, the clipboard, input methods) and never shows (an empty window
		/// region: no text, back colour, border or caret of its own reaches the screen). Its margins are none
		/// </summary>
		private sealed class HiddenTextBox : TextBox
		{
			private const int WM_KEYDOWN = 0x0100;
			private const int EM_SETSEL = 0x00B1;
			private const int EM_SETMARGINS = 0x00D3;
			private const int EM_POSFROMCHAR = 0x00D6;
			private const int WM_LBUTTONDBLCLK = 0x0203;
			private const int WM_LBUTTONUP = 0x0202;
			private const int MK_LBUTTON = 0x0001;
			private const int EC_LEFTMARGIN = 0x0001;
			private const int EC_RIGHTMARGIN = 0x0002;

			public HiddenTextBox()
			{
				this.Region = new Region(Rectangle.Empty);
			}

			/// <summary>Raised after the box's own window procedure handled a key-down, its caret and selection moved.</summary>
			internal event Action<Keys> KeyHandled;

			/// <summary>Test seam (step 7): hands a key-down to the box's message handling, as the keyboard does.</summary>
			internal void KeyDownForTest(Keys key)
			{
				Message down = Message.Create(this.Handle, WM_KEYDOWN, (IntPtr)key, IntPtr.Zero);
				this.WndProc(ref down);
			}

			protected override void WndProc(ref Message m)
			{
				base.WndProc(ref m);
				if (m.Msg == WM_KEYDOWN)
				{
					this.KeyHandled?.Invoke((Keys)(int)m.WParam);
				}
			}

			/// <summary>Selects from anchor to caret with the caret at caret (EM_SETSEL keeps the direction; Select puts the caret at the end).</summary>
			internal void SelectFromTo(int anchor, int caret)
			{
				if (!this.IsHandleCreated)
				{
					this.Select(Math.Min(anchor, caret), Math.Abs(caret - anchor));
					return;
				}

				Message select = Message.Create(this.Handle, EM_SETSEL, (IntPtr)anchor, (IntPtr)caret);
				this.DefWndProc(ref select);
			}

			/// <summary>
			/// The word around a character index as the box's own double-click selects it: the double-click is handed to the box's window
			/// procedure at the place where the box itself lays out that character (EM_POSFROMCHAR), and the box's selection is read back
			/// </summary>
			internal (int Start, int End) WordAround(int index)
			{
				string text = this.Text;
				if (!this.IsHandleCreated || text.Length == 0)
				{
					// Before the box has a window: the words between spaces, with the spaces after one, as the box's default word rule
					int start = Math.Min(index, text.Length);
					while (start > 0 && text[start - 1] != ' ')
					{
						start--;
					}

					int end = Math.Min(index, text.Length);
					while (end < text.Length && text[end] != ' ')
					{
						end++;
					}

					while (end < text.Length && text[end] == ' ')
					{
						end++;
					}

					return (start, end);
				}

				Message position = Message.Create(this.Handle, EM_POSFROMCHAR, (IntPtr)Math.Min(index, text.Length - 1), IntPtr.Zero);
				this.DefWndProc(ref position);
				long packed = (long)position.Result;
				int x = (short)(packed & 0xFFFF) + 1;
				int y = (short)((packed >> 16) & 0xFFFF) + 1;
				IntPtr point = (IntPtr)((y << 16) | (x & 0xFFFF));
				Message down = Message.Create(this.Handle, WM_LBUTTONDBLCLK, (IntPtr)MK_LBUTTON, point);
				this.DefWndProc(ref down);
				Message up = Message.Create(this.Handle, WM_LBUTTONUP, IntPtr.Zero, point);
				this.DefWndProc(ref up);
				return (this.SelectionStart, this.SelectionStart + this.SelectionLength);
			}

			protected override void OnHandleCreated(EventArgs e)
			{
				base.OnHandleCreated(e);
				// No margins (the box's own default, through its window procedure): its characters start at its left edge
				Message margins = Message.Create(this.Handle, EM_SETMARGINS, (IntPtr)(EC_LEFTMARGIN | EC_RIGHTMARGIN), IntPtr.Zero);
				this.DefWndProc(ref margins);
			}
		}
	}
}
