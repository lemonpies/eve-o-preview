using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// The key-capture box as the mock-up draws it (carriedbox; 06-profiles.geometry.txt "keybox.unset" and the specimen's "keybox": 164 x 22, radius 5,
	/// the input colours). With no key: the keycap and the unset words ("Click to capture") 8 px; with a key: the key 8 px in and the small "×" 8 px from
	/// the right, which clears it as Backspace does. The capture itself is EVE-O's HotkeyInputControl, hidden behind the face (an empty window region; no
	/// tooltip). While it captures, the box keeps its drawn look, set or unset, and only its border takes the accent colour: no other text, no bar, no
	/// size change. Drawn disabled it is empty in the disabled colours and no Tab stop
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
		private bool _clearHot;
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
			this._box.LostFocus += (sender, e) => this.Invalidate();
			this._box.HotkeyChanged += (sender, e) =>
			{
				this.Invalidate();
				this.HotkeyChanged?.Invoke(this, EventArgs.Empty);
			};
			this._box.TextChanged += (sender, e) => this.Invalidate();
			this._box.Invalidated += (sender, e) => this.Invalidate();
		}

		/// <summary>Raised when the key changes (also when it is cleared).</summary>
		public event EventHandler HotkeyChanged;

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
			get => this._unsetText;
			set
			{
				this._unsetText = value ?? string.Empty;
				this.Invalidate();
			}
		}

		internal override void TakeLayoutText(string text)
		{
			base.TakeLayoutText(text);
			this.UnsetText = text;
		}

		/// <summary>The key's text, or none.</summary>
		public override string Value => this._box.Hotkey == Keys.None ? null : HotkeyText.Format(this._box.Hotkey);

		public override bool Focusable => true;

		public override AccessibleRole Role => AccessibleRole.HotkeyField;

		// While it captures only its border takes the accent (README section 6): 00's inset ring on a capturing box is not taken
		internal override (RectangleF Bounds, float Radius)? FocusTarget => this.Capturing ? null : (this.Bounds, BoxRadius);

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

		protected override ElementStates OwnStates => this.Capturing ? ElementStates.Capturing : ElementStates.None;

		/// <summary>Whether the "×" shows: a key is set and the box is live.</summary>
		public bool ClearShown => this._box.Hotkey != Keys.None && this.IsLive;

		/// <summary>The "×" glyph's place in logical px (6 x 5, 8 px from the right, in the middle).</summary>
		public RectangleF ClearBounds => new RectangleF(this.Bounds.Right - Inset - IconRegistry.CrossWidth, this.Bounds.Top + ((this.Bounds.Height - IconRegistry.CrossHeight) / 2f), IconRegistry.CrossWidth, IconRegistry.CrossHeight);

		// A click on the "×" counts on the glyph and the padding around it, to the box's right edge
		private bool OnClear(PointF point)
		{
			RectangleF glyph = this.ClearBounds;
			return this.ClearShown && point.X >= glyph.Left - Inset && point.X <= this.Bounds.Right;
		}

		internal override void JoinedCanvas(Canvas canvas)
		{
			canvas.AddHiddenControl(this, this._box);
		}

		internal override void PlaceControl(Control control, Rectangle device, float scale)
		{
			Canvas canvas = this.Canvas;
			this._box.Font = EngineFonts.Get(FontRole.Body, scale, canvas?.Language ?? EngineFonts.CurrentLanguage);
			// As large as the inside, so the wheel over the box is over the capture (HotkeyInputControl.IsRecordingWheel)
			this._box.Bounds = Rectangle.Inflate(device, -1, -1);
		}

		// The focus coming to the box (Tab, a click, the settings search) asks for a key and waits with the time limit, as WinForms' Tab did
		// (HotkeyInputControl.StartCaptureTimeLimit: nothing while the box hasn't the focus)
		public override void FocusChanged(bool focused)
		{
			if (focused)
			{
				this._box.StartCaptureTimeLimit();
			}
		}

		/// <summary>The pointer over the "×" gives it its hover look (00 2686, .kx.hov).</summary>
		public override void PointerHover(PointF point)
		{
			bool hot = this.ClearShown && this.OnClear(point);
			if (hot != this._clearHot)
			{
				this._clearHot = hot;
				this.Invalidate();
			}
		}

		/// <summary>
		/// A press on the box: on the "×" the key goes; the right button is not taken and changes nothing, so a capture goes on and its running
		/// out at the time limit is the only sign (a capturing box shows no other text); any other press reaches the capture as a press on the
		/// box did (the left button asks for a key, the middle and side buttons are recorded)
		/// </summary>
		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			if (button == MouseButtons.Left && this.OnClear(point))
			{
				this._box.Hotkey = Keys.None;
				return;
			}

			if (button == MouseButtons.Right)
			{
				return;
			}

			this._box.HandleMouseButton(button);
		}

		public override void Paint(PaintContext context)
		{
			ElementStates states = this.State;
			if ((states & ElementStates.Disabled) != 0)
			{
				context.Box(this.Bounds, BoxRadius, Token.DisabledBack, Token.DisabledBorder);
				return;
			}

			StateLook refused = this._refused ? Palette.Look(ElementKind.KeyBox, "Refused", StateSlot.Refused) : null;
			(Ink fill, Ink border, Ink text) = refused != null
				? Palette.Resolve(ElementKind.KeyBox, "Refused", states, refused.Fill.Value, refused.Border.Value, refused.Text.Value)
				: Palette.Resolve(ElementKind.KeyBox, "Plain", states, Token.InputBack, Token.InputBorder, Token.InputText);
			// Capturing: the accent border only
			context.Box(this.Bounds, BoxRadius, fill, this.Capturing ? Token.Accent : border);
			RectangleF b = this.Bounds;
			if (this._box.Hotkey == Keys.None && this.LayoutLines != null)
			{
				if (this.TryPlace("svg", out RectangleF placedKeycap))
				{
					context.Icon(IconName.Keycap, placedKeycap, Token.KeyBoxUnsetText);
				}

				LayoutText.Draw(context, this.LayoutLines, Token.KeyBoxUnsetText);
				return;
			}

			if (this._box.Hotkey == Keys.None)
			{
				RectangleF keycap = new RectangleF(b.Left + Inset, b.Top + ((b.Height - KeycapSize) / 2f), KeycapSize, KeycapSize);
				context.Icon(IconName.Keycap, keycap, Token.KeyBoxUnsetText);
				context.Text(this._unsetText, FontRole.Body, Token.KeyBoxUnsetText, new RectangleF(keycap.Right + KeycapGap, b.Top, Math.Max(0f, b.Right - Inset - keycap.Right - KeycapGap), b.Height));
				return;
			}

			RectangleF clear = this.ClearBounds;
			context.Text(this.Value, FontRole.Body, text, new RectangleF(b.Left + Inset, b.Top, Math.Max(0f, clear.Left - b.Left - Inset), b.Height));
			string clearVariant = refused != null ? "RefusedClear" : "Clear";
			Ink glyph = refused != null ? Palette.Look(ElementKind.KeyBox, clearVariant, StateSlot.Refused).Text.Value : Token.KeyClear;
			StateLook hover = this._clearHot && (states & ElementStates.Hovered) != 0 ? Palette.Look(ElementKind.KeyBox, clearVariant, StateSlot.Hover) : null;
			if (hover != null)
			{
				// .kx.hov: the glyph's box (7.02 x 12) with 3 px at the sides and a 1 px border, 15.02 x 14, radius 3, centred on the glyph
				PointF middle = new PointF(clear.Left + (clear.Width / 2f), clear.Top + (clear.Height / 2f));
				context.Box(new RectangleF(middle.X - (ClearHoverWidth / 2f), middle.Y - (ClearHoverHeight / 2f), ClearHoverWidth, ClearHoverHeight), ClearHoverRadius, hover.Fill, hover.Border);
				glyph = hover.Text ?? glyph;
			}

			context.Icon(IconName.Cross, clear, glyph);
		}

		public const float ClearHoverWidth = 15.02f;
		public const float ClearHoverHeight = 14f;
		public const float ClearHoverRadius = 3f;
	}
}
