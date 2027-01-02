using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The key-capture box as the mock-up draws it (06-profiles.geometry.txt "keybox.unset" and the specimen's "keybox": 164 x 22, radius 5,
	/// the input colours). With no key: the keycap and the unset words ("Click to capture") 8 px; with a key: the key 8 px in and the small "×" 8 px from
	/// the right, which clears it as Backspace does. The capture itself is EVE-O's HotkeyInputControl, hidden behind the face (an empty window region; no
	/// tooltip). While it captures, the box keeps its drawn look, set or unset, its border takes the accent colour and its words become the capturing words
	/// ("Capturing hotkey", the keycap beside them, a set box's "×" kept): no bar, no size change. Disabled it draws 00's .keybox.dis with its content (the keycap and words, or the key) in that look's text colour and its "×" greyed
	/// (05:1274), and is no Tab stop (E22). A box built from layout data takes its unset words only from an unset specimen; one built from a set specimen
	/// has no key until its page gives it (UnsetText, Hotkey: the batch-2 review's note 4), and while it has none draws the keycap with the
	/// unset words' row in its canvas's language (ShownUnsetText), as every page's unset specimen draws them. A key cell (.hk-cell) shows only
	/// its keycap while it has no key, and only its key once one is set
	/// </summary>
	public class KeyBoxElement : Element
	{
		public const float Width = 164f;
		public const float Height = 22f;
		public const float BoxRadius = 5f;
		// The 1 px border and the 7 px padding before the keycap or the key; the "×" as far from the right
		public const float Inset = 8f;
		public const float KeycapSize = 12f;
		public const float KeycapGap = 5f;

		private readonly HotkeyInputControl _box;
		private string _unsetText = string.Empty;
		private readonly KeyClearElement _clear;
		private bool _refused;

		public KeyBoxElement(string name)
			: base(name)
		{
			this._box = new HotkeyInputControl
			{
				Name = name + "Box",
				BorderStyle = BorderStyle.None,
				AutoSize = false,
				TabStop = false,
				HintShown = false,
				PaintsCaptureState = false,
			};
			this._box.Region = new Region(Rectangle.Empty);
			// The face shows each change of the box: its key, the focus, and its capturing state (started and ended by the box itself)
			this._box.GotFocus += (sender, e) => this.Invalidate();
			this._box.LostFocus += (sender, e) =>
			{
				// The key's release goes elsewhere now: a held Space or Enter is let go without starting a capture
				this._heldKey = Keys.None;
				this.Invalidate();
			};
			this._box.HotkeyChanged += (sender, e) =>
			{
				this._clear.Visible = this._box.Hotkey != Keys.None;
				this.Invalidate();
				this.TellKeyChanged();
			};
			this._box.TextChanged += (sender, e) => this.Invalidate();
			this._box.Invalidated += (sender, e) => this.Invalidate();
			// Space on the box reaches its hidden control, not the canvas (it is no dialog key): a box that doesn't capture starts a capture
			this._box.KeyDown += (sender, e) =>
			{
				if (e.KeyData == Keys.Space && this.StartCaptureByKey(Keys.Space))
				{
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
			};
			// The release of the Space or Enter that is to start a capture starts it (Enter's press reaches the canvas, its release the box)
			this._box.KeyUp += (sender, e) =>
			{
				if (this.LetGoKey(e.KeyCode))
				{
					e.Handled = true;
				}
			};
			// The "×": shown while a key is set
			this._clear = this.Add(new KeyClearElement(this) { Visible = false });
		}

		/// <summary>Raised when the key changes (also when it is cleared).</summary>
		public event EventHandler HotkeyChanged;

		/// <summary>
		/// Raised before HotkeyChanged when the box takes another key or is cleared, not for a key put back while that change is still
		/// handled: a page takes the box's old refusal line away here, and one shown by the change's own handlers stays
		/// </summary>
		internal event EventHandler KeyTaken;

		private bool _tellingKey;

		private void TellKeyChanged()
		{
			if (this._tellingKey)
			{
				this.HotkeyChanged?.Invoke(this, EventArgs.Empty);
				return;
			}

			this.KeyTaken?.Invoke(this, EventArgs.Empty);
			this._tellingKey = true;
			try
			{
				this.HotkeyChanged?.Invoke(this, EventArgs.Empty);
			}
			finally
			{
				this._tellingKey = false;
			}
		}

		public override ElementKind Kind => ElementKind.KeyBox;

		/// <summary>The capture behind the face (its time limit, its mouse buttons, the wheel).</summary>
		internal HotkeyInputControl Box => this._box;

		internal override Control HiddenControl => this._box;

		public Keys Hotkey
		{
			get => this._box.Hotkey;
			set => this._box.Hotkey = value;
		}

		/// <summary>The words of an empty box ("Click to capture").</summary>
		public string UnsetText
		{
			// A due layout runs first: it re-texts the unset words of a box built from layout data (M1, batch-2 review note 9)
			get
			{
				this.Canvas?.FlushLayout();
				return this._unsetText;
			}

			set
			{
				this._unsetText = value ?? string.Empty;
				this.Invalidate();
			}
		}

		/// <summary>
		/// Whether its unset words are its layout text (a box built from a .keybox.unset specimen); a set specimen's text is its sample key,
		/// not words
		/// </summary>
		public bool UnsetFromLayout { get; set; }

		/// <summary>The row of the words the mock-ups' unset key boxes draw beside the keycap (span:cb848de404 of .keybox.unset).</summary>
		internal const string UnsetWordsRow = "cb848de404";

		/// <summary>
		/// The words the box draws beside its keycap while it has no key: its own (an unset specimen's, or the ones its page gave), else the
		/// unset words' row in its canvas's language (a box built from a set specimen, or by a page); none in a key cell, which shows its
		/// keycap alone
		/// </summary>
		internal string ShownUnsetText
		{
			get
			{
				if (this.Cell != null || !string.IsNullOrEmpty(this._unsetText))
				{
					return this._unsetText;
				}

				return KeyBoxElement.UnsetWords(this.Canvas?.Language ?? EngineFonts.CurrentLanguage);
			}
		}

		/// <summary>The row of the words a box draws beside its keycap while it captures a key.</summary>
		internal const string CapturingWordsRow = "e8b5b4b61d";

		/// <summary>The unset words' row in a language (English's where the language has none).</summary>
		internal static string UnsetWords(string language)
		{
			return KeyBoxElement.Words(UnsetWordsRow, language);
		}

		/// <summary>The capturing words' row in a language ("Capturing hotkey"; English's where the language has none).</summary>
		internal static string CapturingWords(string language)
		{
			return KeyBoxElement.Words(CapturingWordsRow, language);
		}

		private static string Words(string key, string language)
		{
			TextAlternate row = new TextAlternate { Key = key, Locale = "Windowless.t." + key };
			return TextAlternates.Text(row, language, TextAlternates.Text(row, LayoutPass.English, string.Empty));
		}

		/// <summary>
		/// The children the canvas paints: all of them while no key is set; with a key, none of the keycap icons its record draws as parts of
		/// its own (03's .hk-cell.unset svg), so a key set in a cell built from an unset one is never drawn over its keycap
		/// </summary>
		internal IEnumerable<Element> PaintedChildren => this._box.Hotkey == Keys.None ? this.Children : this.Children.Where(child => !(child is IconElement));

		/// <summary>
		/// The fill, border and content ink (keycap, unset words, key) the record draws the box with while it is disabled (04's
		/// .keybox.unset.dis: PageFromData.TakeDisabledLook), each over 00's .keybox.dis look; null where the record names none
		/// </summary>
		public (Token? Fill, Token? Border, Token? Text) DisabledLook { get; set; }

		/// <summary>A key box in a table cell (.hk-cell), drawn as its page's grid draws it, or null.</summary>
		public GridCell Cell { get; set; }

		// Its text's inset from its sides: a cell's padding, else the key box's 8 px
		private float SideInset => this.Cell?.KeyPadding ?? Inset;

		// An unset specimen's words are its unset words; a set specimen's sample key is neither its words nor its name (the batch 1 review's
		// finding 1: a screen reader named every such box by the sample key)
		internal override void TakeLayoutText(string text)
		{
			if (this.UnsetFromLayout)
			{
				base.TakeLayoutText(text);
				this.UnsetText = text;
			}
		}

		/// <summary>
		/// Space or Enter on the focused box while it doesn't capture (after the "×" cleared its key, or after the time limit) starts a capture,
		/// as a click on it does, at the key's release; the key that started it is not recorded (coordinator, 2026-12-08, decision (a); README
		/// section 6 "Space and Enter act"). Until that release the key's repeats do nothing: a held Space isn't recorded as the key, a held
		/// Enter doesn't reach the window's accept (the coordinator's F3, 2026-12-08). True when the key was taken; while the box captures,
		/// Enter still accepts and Space is recorded as a key
		/// </summary>
		internal bool StartCaptureByKey(Keys key)
		{
			if (!ReferenceEquals(this.Canvas?.FocusedElement, this))
			{
				return false;
			}

			if (this._heldKey != Keys.None)
			{
				// A repeat while the key that is to start the capture (or that cleared the key at the "×") is still down
				return true;
			}

			if (!this._box.CaptureTimeLimitState.EndedAtTimeLimit)
			{
				return false;
			}

			this._heldKey = key;
			this._startsOnRelease = true;
			return true;
		}

		// A key let go: true when it was the held Space or Enter, whose release starts the capture it was pressed for (none for the "×"'s key)
		private bool LetGoKey(Keys key)
		{
			if (this._heldKey == Keys.None || key != this._heldKey)
			{
				return false;
			}

			this._heldKey = Keys.None;
			if (this._startsOnRelease && ReferenceEquals(this.Canvas?.FocusedElement, this) && this._box.CaptureTimeLimitState.EndedAtTimeLimit)
			{
				this._box.StartCaptureTimeLimit();
			}

			return true;
		}

		// The Space or Enter that is down on the box, its repeats taken until its release, and whether that release starts a capture (false: it
		// was the key that cleared the box at the "×")
		private Keys _heldKey;
		private bool _startsOnRelease;

		// Space through the canvas (its test seam, PressKey and ReleaseKey) does what Space on the hidden box does
		internal override bool HoldSpace(bool down)
		{
			return down ? this.StartCaptureByKey(Keys.Space) : this.LetGoKey(Keys.Space);
		}

		internal override void LetGoHeldKey()
		{
			this._heldKey = Keys.None;
		}

		// The default action (a screen reader's) starts a capture as a click does
		public override void Activate()
		{
			if (ReferenceEquals(this.Canvas?.FocusedElement, this) && this._box.CaptureTimeLimitState.EndedAtTimeLimit)
			{
				this._box.StartCaptureTimeLimit();
			}
		}

		internal override bool EnterKey()
		{
			return this.StartCaptureByKey(Keys.Enter);
		}

		/// <summary>The key's text, or none.</summary>
		public override string Value => this._box.Hotkey == Keys.None ? null : HotkeyDisplay.Format(this._box.Hotkey);

		/// <summary>
		/// Whether its key is cut now: wider at the canvas's scale than the room Paint gives it before the "×". A cut key shows whole on hover
		/// and on keyboard focus, in the cut-name tooltip (Canvas.TooltipSource). A disabled box shows it on hover too: it still draws its key
		/// cut, and the tip only reads it (it is no Tab stop, so the keyboard doesn't reach it)
		/// </summary>
		public bool IsCut
		{
			get
			{
				string key = this.Value;
				if (key == null)
				{
					return false;
				}

				Canvas canvas = this.Canvas;
				float scale = canvas?.EngineScale ?? 1f;
				string language = canvas?.Language ?? EngineFonts.CurrentLanguage;
				(FontRole font, RectangleF room) = this.KeyRoom((this.State & ElementStates.Disabled) != 0);
				// As PaintContext.Text cuts it: from the room's left in whole device px to its right
				float maxWidth = Math.Max(1f, (room.Right * scale) - PaintContext.ToDevice(room.Left, scale));
				return MockupText.IsCut(key, EngineFonts.Get(font, scale, language), maxWidth);
			}
		}

		// The key's font and room as Paint draws it, up to the "×": a cell's small font inside its padding, else (a key box, or a disabled cell
		// drawn as 00's .keybox.dis) the body font 8 px in
		private (FontRole Font, RectangleF Room) KeyRoom(bool disabled)
		{
			RectangleF b = this.Bounds;
			bool cell = this.Cell != null && !disabled;
			float inset = cell ? this.SideInset : Inset;
			RectangleF clear = this.ClearLine;
			// the key's text ends KeyTextGap before the "×" (the record's kt box, 01's refused-key excerpt-1: 6 px): a cut key's "…" ends inside it
			return (cell ? FontRole.Small : FontRole.Body, new RectangleF(b.Left + inset, b.Top, Math.Max(0f, clear.Left - b.Left - inset - KeyTextGap), b.Height));
		}

		// The room between a key's text and the "×"
		private const float KeyTextGap = 6f;

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.HotkeyField;

		// While it captures only its border takes the accent (README section 6): 00's inset ring on a capturing box is not taken
		internal override (RectangleF Bounds, float Radius)? FocusTarget => this.Capturing ? null : (this.Bounds, this.Cell != null ? GridCell.BoxRadius : BoxRadius);

		/// <summary>
		/// Whether the box's key failed to register (06 BM5): the box takes 00's refused look (.keybox.reg-err, Palette.States.cs "Refused"),
		/// its hover and pressed and its x's too; capturing it shows the accent border as any key box
		/// </summary>
		public bool Refused
		{
			get => this._refused;
			set
			{
				if (this._refused != value)
				{
					this._refused = value;
					this.Invalidate();
				}
			}
		}

		/// <summary>Whether the box is capturing a key now.</summary>
		public bool Capturing => this._box.IsCaptureShown;

		/// <summary>
		/// Named test seam (/R-66, the coordinator's of 2026-12-07): a key to the box's capture as its hidden box takes it while it has the
		/// focus (HotkeyInputControl.TakeKey), so only while the box is the canvas's focused element; true when the key was recorded. An
		/// unshown window's hidden box never gets the system focus, so no key reaches its capture: a test types through here. A capture that
		/// ended at its time limit records nothing, as in a shown window
		/// </summary>
		internal bool CaptureKey(Keys keyData)
		{
			return ReferenceEquals(this.Canvas?.FocusedElement, this) && this._box.TakeKey(keyData);
		}

		// The box shows the pointer's hover and press on its "×" too (00 2686-2687: .keybox.hov with .kx.hov, .keybox.prs with .kx.prs)
		protected override ElementStates OwnStates => (this.Capturing ? ElementStates.Capturing : ElementStates.None)
			| (this._clear.Visible ? this._clear.State & (ElementStates.Hovered | ElementStates.Pressed) : ElementStates.None);

		/// <summary>The "×" (null-free: hidden while no key is set).</summary>
		public KeyClearElement Clear => this._clear;

		/// <summary>The "×"'s screen-reader name: row 719ea396ad's text in the page's language ("Clear" in English).</summary>
		public string ClearName
		{
			get => this._clear.ScreenReaderName;
			set => this._clear.ScreenReaderName = value;
		}

		/// <summary>The "×" glyph's ink in logical px (6 x 5), where its line stands it (ClearLine, DrawnGlyph.Ink).</summary>
		public RectangleF ClearBounds => DrawnGlyph.Ink(IconName.Cross, this.CrossPx, this.ClearLine).Value;

		/// <summary>
		/// The "×"'s line box (.kx, .hx): as wide as the glyph's advance, its side inset from the box's right; as high as the layout lays it
		/// (07's .kx at the body's line height, 13.8 px), else as high as its font's size (line height 1), in the middle of the box
		/// </summary>
		public RectangleF ClearLine
		{
			get
			{
				float width = this.Cell != null ? CellCrossWidth : CrossWidth;
				RectangleF line = this.TryPlace("kx", out RectangleF laid) ? laid : DrawnGlyph.LineIn(this.Bounds, this.CrossPx);
				return new RectangleF(this.Bounds.Right - this.SideInset - width, line.Top, width, line.Height);
			}
		}

		// The "×"'s font size: 12 px in a key box (.keybox .kx), 11 px in a table's cell (.hk-cell .hx)
		private float CrossPx => this.Cell != null ? CellCrossLine : CrossLine;

		internal const float CrossLine = 12f;
		internal const float CellCrossLine = 11f;

		// Its advance at those sizes (the records' .kx and .hx boxes)
		internal const float CrossWidth = 8.22f;
		internal const float CellCrossWidth = 7.53f;

		// The "×" counts clicks on the glyph and the padding around it, to the box's right edge
		protected override void BoundsChanged()
		{
			RectangleF glyph = this.ClearLine;
			this._clear.Bounds = new RectangleF(glyph.Left - this.SideInset, this.Bounds.Top, this.Bounds.Right - glyph.Left + this.SideInset, this.Bounds.Height);
		}

		/// <summary>
		/// The "×" acted (a click, Space or Enter): the key goes; the box takes the focus back from the "×", which is gone, and doesn't capture
		/// (as after the time limit: the batch-2 review's note 5); Space or Enter on it then starts a capture (StartCaptureByKey)
		/// </summary>
		internal void ClearKey()
		{
			bool focused = ReferenceEquals(this.Canvas?.FocusedElement, this._clear);
			this._box.Hotkey = Keys.None;
			if (focused)
			{
				// The box takes the focus back without asking for a key, as after Backspace: the real focus coming to its hidden box starts
				// a capture there (HotkeyInputControl's OnGotFocus), which ends again at once, without its message; the control's own call
				// for a capture that is over (the batch 1 review's finding 2)
				this._quietFocus = true;
				this.Canvas?.FocusElement(this);
				this._quietFocus = false;
				this.EndCapture();
				// The Space or Enter that cleared it is still down: its repeats and its release start no capture (F3)
				Keys key = this.Canvas?.PressingKey ?? Keys.None;
				if (key == Keys.Space || key == Keys.Enter)
				{
					this._heldKey = key;
					this._startsOnRelease = false;
				}
			}
		}

		/// <summary>
		/// The box's capture is over, as after the time limit, without its message: the real focus its window gives back to the hidden box (a
		/// question over the page closed) starts none; a click, Space or Enter on the box does
		/// </summary>
		internal void EndCapture()
		{
			this._box.RestoreCaptureTimeLimit((null, true));
		}

		/// <summary>
		/// The box takes the focus from the box it stands for now (a table row made again: TableRows.CarryOver), its capture as it stood there:
		/// one that waited waits on to the same time, one that was over stays over. The focus alone would start a new capture nobody asked for
		/// </summary>
		internal void TakeFocusFrom(KeyBoxElement was)
		{
			if (!was._toldFocus)
			{
				// The focus was still on its way to the old box (the box it left committed a text, which made the rows again): it asks for a key
				this.Canvas?.FocusElement(this, false);
				return;
			}

			// Read first: the old box ends its wait as the focus leaves it. A box that took its key captures no more
			(long? Deadline, bool EndedAtTimeLimit) state = was.Capturing ? was._box.CaptureTimeLimitState : (null, true);
			this._quietFocus = true;
			this.Canvas?.FocusElement(this, false);
			this._quietFocus = false;
			this._box.RestoreCaptureTimeLimit(state);
		}

		// The box has the focus and was told so
		private bool _toldFocus;

		// The focus comes back from the "×", or from the row's old box: no capture starts
		private bool _quietFocus;

		internal override void JoinedCanvas(Canvas canvas)
		{
			canvas.AddHiddenControl(this, this._box);
		}

		// With a key set and a keycap icon among its children, the canvas paints the others only (PaintedChildren); else it paints them all
		internal override bool PaintChildren(PaintContext context, Rectangle clip)
		{
			Canvas canvas = this.Canvas;
			if (canvas == null || this._box.Hotkey == Keys.None || !this.Children.Any(child => child is IconElement))
			{
				return false;
			}

			foreach (Element child in this.PaintedChildren)
			{
				canvas.PaintChild(context, child, clip);
			}

			return true;
		}

		internal override void PlaceControl(Control control, Rectangle device, float scale)
		{
			Canvas canvas = this.Canvas;
			this._box.Font = EngineFonts.Get(FontRole.Body, scale, canvas?.Language ?? EngineFonts.CurrentLanguage);
			// As large as the inside, so the wheel over the box is over the capture (HotkeyInputControl.IsRecordingWheel)
			Element.PlaceAt(this._box, Rectangle.Inflate(device, -1, -1));
		}

		// The focus coming to the box (Tab, a click, the settings search) asks for a key and waits with the time limit, as WinForms' Tab did
		// (HotkeyInputControl.StartCaptureTimeLimit: nothing while the box hasn't the focus)
		public override void FocusChanged(bool focused)
		{
			this._toldFocus = focused;
			if (focused && !this._quietFocus)
			{
				this._box.StartCaptureTimeLimit();
			}
		}

		/// <summary>
		/// A press on the box (the "×" takes its own, KeyClearElement) reaches the capture as a press on the box did: the left button asks for
		/// a key, the middle and side buttons are recorded, the right button is refused and the page says so
		/// </summary>
		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			// The press that brought the focus asks for a key with the left button; the other buttons do nothing with it (the middle and side
			// buttons would be bound at once, the right one is no try at a key)
			if (button != MouseButtons.Left && (this.Canvas?.PressBroughtFocus ?? false))
			{
				return;
			}

			this._box.HandleMouseButton(button);
		}

		/// <summary>
		/// The wheel over the box while it captures is the key it takes, and scrolls nothing: Windows gives the wheel to the window under the
		/// pointer, the canvas, never to the hidden box (HotkeyInputControl.IsRecordingWheel). The rest of that turn scrolls nothing either,
		/// until the pointer leaves the box; a box that doesn't capture leaves the wheel to the page
		/// </summary>
		public override bool Wheel(int delta) => this.TakeWheel(delta, HotkeyText.WheelUp, HotkeyText.WheelDown);

		/// <summary>The wheel tilted over the box (positive: right), as Wheel.</summary>
		internal bool Tilt(int delta) => this.TakeWheel(delta, HotkeyText.WheelRight, HotkeyText.WheelLeft);

		private bool TakeWheel(int delta, Keys positive, Keys negative)
		{
			if (!this.Capturing)
			{
				return this._wheelTaken;
			}

			if (delta != 0)
			{
				this._wheelTaken = true;
				this._box.HandleWheel(delta > 0 ? positive : negative);
			}

			return true;
		}

		// The wheel was taken as the key and the pointer has stayed on the box since, its "×" included
		private bool _wheelTaken;

		internal override void HoverChanged(bool hovered)
		{
			if (!hovered)
			{
				this.PointerLeftPart();
			}
		}

		/// <summary>
		/// The pointer left the box's face or its "×" (KeyClearElement), which is an element of its own but part of the box: going from one to
		/// the other stays on the box, anywhere else the turn that was taken is over
		/// </summary>
		internal void PointerLeftPart()
		{
			Element hovered = this.Canvas?.HoveredElement;
			if (!ReferenceEquals(hovered, this) && !ReferenceEquals(hovered, this._clear))
			{
				this._wheelTaken = false;
			}
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			// Disabled: 00's .keybox.dis, its content (the keycap and the unset words, or the key) in its text colour (E22); the "×" of a set
			// box is drawn greyed (05:1274, light:1313; KeyClearElement)
			bool disabled = (states & ElementStates.Disabled) != 0;
			if (this.Cell != null && !disabled)
			{
				this.PaintCell(context, states);
				return;
			}

			StateLook refused = this._refused && !disabled ? Palette.Look(ElementKind.KeyBox, "Refused", StateSlot.Refused) : null;
			(Ink fill, Ink border, Ink text) = refused != null
				? Palette.Resolve(ElementKind.KeyBox, "Refused", states, refused.Fill.Value, refused.Border.Value, refused.Text.Value)
				: Palette.Resolve(ElementKind.KeyBox, "Plain", states, Token.InputBack, Token.InputBorder, Token.InputText);
			if (disabled)
			{
				fill = this.DisabledLook.Fill.HasValue ? this.DisabledLook.Fill.Value : fill;
				border = this.DisabledLook.Border.HasValue ? this.DisabledLook.Border.Value : border;
				text = this.DisabledLook.Text.HasValue ? this.DisabledLook.Text.Value : text;
			}

			// Capturing: the accent border and the capturing words
			context.Box(this.Bounds, BoxRadius, fill, this.Capturing ? Token.Accent : border);
			RectangleF b = this.Bounds;
			Ink unset = disabled ? text : Token.KeyBoxUnsetText;
			if (this.Capturing)
			{
				this.PaintWords(context, KeyBoxElement.CapturingWords(this.Canvas?.Language ?? EngineFonts.CurrentLanguage), this._box.Hotkey == Keys.None ? unset : text);
				return;
			}

			// The laid-out unset words of an unset specimen where the layout puts them, but where that is the middle, PaintWords places them, as in
			// a box drawn from a set specimen: the two are a hundredth of a px apart, a whole px once rounded
			if (this._box.Hotkey == Keys.None && this.LayoutLines != null && this.UnsetFromLayout && !this.LaidInTheMiddle(context))
			{
				if (this.TryPlace("svg", out RectangleF placedKeycap))
				{
					context.Icon(IconName.Keycap, placedKeycap, unset);
				}

				LayoutText.Draw(context, this.LayoutLines, unset);
				return;
			}

			if (this._box.Hotkey == Keys.None)
			{
				// The keycap and the words as one group in the middle, 5 px apart (.keybox.unset: justify-content center, gap 5px); a
				// group wider than the room starts at the inset and its words are cut. A box with no words of its own draws the unset words'
				// row (ShownUnsetText): never the keycap alone
				this.PaintWords(context, this.ShownUnsetText, unset);
				return;
			}

			// The key; the "×" is the KeyClearElement's, painted after the box. A key wider than its room is cut at its end with "…", the "×"
			// whole beside it (coordinator, 2026-12-07 11:06Z: a key's text is the user's data)
			(FontRole font, RectangleF room) = this.KeyRoom(disabled);
			context.Text(this.Value, font, text, room, true);
		}

		// The keycap and words as one group in the middle, 5 px apart; with a key set the group ends before the "×". A group wider than the room
		// starts at the inset and its words are cut. Words that fit stand at their fraction of a px, as the layout's texts do (LayoutText.Draw),
		// not on the next whole px
		private void PaintWords(PaintContext context, string shown, Ink ink)
		{
			RectangleF b = this.Bounds;
			(RectangleF keycap, float textLeft, float right, bool fits) = this.PlaceWords(context, shown);
			context.Icon(IconName.Keycap, keycap, ink);
			if (fits)
			{
				float line = context.LineBox(FontRole.Body, 1.15f);
				MockupText.DrawLine(context.Graphics, shown, context.Font(FontRole.Body), context.Palette[ink], textLeft * context.Scale, (b.Top * context.Scale) + (((b.Height * context.Scale) - line) / 2f), line);
				return;
			}

			context.Text(shown, FontRole.Body, ink, new RectangleF(textLeft, b.Top, Math.Max(0f, right - textLeft), b.Height), true);
		}

		// Where the group stands: the keycap, the words' left, the right edge of their room, and whether they fit in it on one line
		private (RectangleF Keycap, float TextLeft, float Right, bool Fits) PlaceWords(PaintContext context, string shown)
		{
			RectangleF b = this.Bounds;
			float right = this._box.Hotkey == Keys.None ? b.Right - Inset : this.ClearLine.Left - KeyTextGap;
			float words = string.IsNullOrEmpty(shown) ? 0f : KeycapGap + (MockupText.Width(shown, context.Font(FontRole.Body)) / context.Scale);
			float left = Math.Max(b.Left + Inset, b.Left + ((b.Width - KeycapSize - words) / 2f));
			RectangleF keycap = new RectangleF(left, b.Top + ((b.Height - KeycapSize) / 2f), KeycapSize, KeycapSize);
			float textLeft = keycap.Right + KeycapGap;
			return (keycap, textLeft, right, textLeft + words - KeycapGap <= right);
		}

		// Whether the layout stands the unset words where PaintWords does, but for the rounding of its records. Elsewhere it doesn't: words
		// shorter than the English ones keep the English room (04's New cycle group in Chinese, 2.4 px left of the middle)
		private bool LaidInTheMiddle(PaintContext context)
		{
			if (this.LayoutLines.Count != 1 || this.LayoutLines[0].Runs.Count != 1)
			{
				return false;
			}

			(_, float textLeft, _, bool fits) = this.PlaceWords(context, this.ShownUnsetText);
			return fits && Math.Abs(this.LayoutLines[0].Runs[0].TextLeft - textLeft) < LaidRounding;
		}

		// How far the rounded records put a laid-out place off the computed one, in logical px at most
		private const float LaidRounding = 0.05f;

		// A key cell (.hk-cell, GridCell): the key at its left in the small font, the "×" (KeyClearElement) at its right; unset, its words centred;
		// capturing, a 2 px border in the accent (00:1458-1472, light 1770-1774)
		private void PaintCell(PaintContext context, ElementStates states)
		{
			bool set = this._box.Hotkey != Keys.None;
			(Token back, Token edge, Token ink) = this.Cell.Key(set);
			(Ink fill, Ink border, Ink text) = Palette.Resolve(ElementKind.KeyBox, this.Cell.BoxVariant, states, back, edge, ink);
			RectangleF b = this.Bounds;
			if (this.Capturing)
			{
				context.Box(b, GridCell.BoxRadius, fill, null);
				Rectangle device = context.Device(b);
				int width = context.Px(CaptureBorder);
				int radius = context.Px(GridCell.BoxRadius);
				context.RingDevice(device, radius, Rectangle.Inflate(device, -width, -width), Math.Max(0, radius - width), context.Palette[Token.Accent]);
			}
			else
			{
				context.Box(b, GridCell.BoxRadius, fill, border);
			}

			if (!set)
			{
				if (this.LayoutLines != null && this.UnsetFromLayout)
				{
					LayoutText.Draw(context, this.LayoutLines, text);
					return;
				}

				// A cell built from a set one (its row's template draws a key there) has no keycap icon of its own: it draws the keycap the unset
				// cells draw (.hk-cell.unset svg, 12 px in the middle of the box), so every cell with no key shows it
				if (string.IsNullOrEmpty(this._unsetText) && !this.Children.Any(child => child is IconElement))
				{
					context.Icon(IconName.Keycap, new RectangleF(b.Left + ((b.Width - KeycapSize) / 2f), b.Top + ((b.Height - KeycapSize) / 2f), KeycapSize, KeycapSize), text);
					return;
				}

				// Centred in the box (.hk-cell.unset: justify-content center)
				float words = MockupText.Width(this._unsetText, context.Font(FontRole.Small)) / context.Scale;
				context.Text(this._unsetText, FontRole.Small, text, new RectangleF(b.Left + ((b.Width - words) / 2f), b.Top, words + 1f, b.Height));
				return;
			}

			(FontRole font, RectangleF room) = this.KeyRoom(false);
			context.Text(this.Value, font, text, room, true);
		}

		/// <summary>A key cell's border while it captures (00:1458: 2 px in the accent).</summary>
		public const float CaptureBorder = 2f;

		// .kx.hov and .kx.prs: the glyph's line box (8.22 x 12) with 3 px at the sides and a 1 px border, radius 3
		public const float ClearHoverPadding = 3f;
		public const float ClearHoverBorder = 1f;
		public const float ClearHoverRadius = 3f;
	}
}
