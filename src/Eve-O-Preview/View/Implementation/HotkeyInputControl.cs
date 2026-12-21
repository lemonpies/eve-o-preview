using EveOPreview.Configuration.Implementation;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.View
{
	/// <summary>
	/// A single-line control that captures a keyboard shortcut (modifier(s) + key), a middle
	/// or side mouse button (modifier(s) + button) clicked on it, or the wheel turned or tilted
	/// over it, while focused, instead of letting the user type free text. It exposes the captured
	/// combination as a <see cref="Keys"/> value, which round-trips cleanly through
	/// <c>ThumbnailConfiguration.SetClientHotkey</c> / <c>StringToKey</c> (both go through
	/// <see cref="HotkeyText"/>: <see cref="KeysConverter"/>'s text for keys and buttons, plus
	/// EVE-O's own names for the wheel) — so the GUI is just the *write* side
	/// of the same canonical string contract the config loader reads. This removes the
	/// hand-edited-JSON workflow that produces the lowercase-keybind crash (issue #15).
	///
	/// Drop-in: subclass of TextBox, so no .Designer.cs entry is required — add it in code,
	/// or promote a TextBox to this type in the designer.
	/// A capture asked for with a click, Tab or the settings search waits <see cref="CaptureTimeLimitMs"/> for its first key, button or
	/// wheel, then ends with a message (HotkeyInputControl.TimeLimit.cs).
	/// </summary>
	public sealed partial class HotkeyInputControl : TextBox
	{
		private Keys _hotkey = Keys.None;
		private bool _suppressChangeEvent;
		private bool _capturing;
		// The whole instruction, which does not fit in the box as its empty text. One ToolTip per form holds the
		// tooltips of all its boxes, found when the box is in a form
		private ToolTip _inputHint;
		private string _hintPrefix;
		private bool _hintShown = true;
		private static string MouseRefused
		{
			get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.MouseRefused", "Left and right buttons can't be hotkeys"); }
		}

		private const int WM_MOUSEHWHEEL = 0x020E;

		public HotkeyInputControl()
		{
			this.ReadOnly = true;          // capture only — no free-text typing
			this.ShortcutsEnabled = false; // no cut/paste context menu hijacking the combo
			this.Cursor = Cursors.Hand;
			this.Text = FormatHotkey(Keys.None);
		}

		/// <summary>Raised whenever the captured hotkey changes (including being cleared).</summary>
		public event EventHandler HotkeyChanged;

		/// <summary>
		/// Raised when a capture refuses the left or right mouse button (the box keeps its key): a drawn page shows its own reason line for it
		/// (05 D44, fedf310e14), as the box's own text doesn't show on a windowless key box
		/// </summary>
		internal event EventHandler MouseButtonRefused;

		// The width in logical pixels a key box has in a dialog (FitToEmptyText widens it when its words need more)
		internal const int DialogBoxWidth = 190;

		// 0: the box keeps the width its owner gave it
		private int _fitMinimumWidth;

		// Gives the box minimumWidth, and more when the words of its empty state need it to show whole in the window's language. A box with
		// a width of its own in a dialog asks for this once the dialog's texts are set; it fits again when its font changes (the dialog's
		// font reaches it after its texts are set)
		internal void FitToEmptyText(int minimumWidth)
		{
			this._fitMinimumWidth = minimumWidth;
			this.FitWidth();
		}

		protected override void OnFontChanged(EventArgs e)
		{
			base.OnFontChanged(e);
			this.FitWidth();
		}

		private void FitWidth()
		{
			if (this._fitMinimumWidth <= 0)
			{
				return;
			}

			int words = TextRenderer.MeasureText(
				FormatHotkey(Keys.None), this.Font, new System.Drawing.Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
			this.Width = Math.Max(this._fitMinimumWidth, words + this.LogicalToDeviceUnits(10));
		}

		// Shows the hotkey again, in the window's language: an empty box is worded in it
		public void RefreshText()
		{
			this.Text = FormatHotkey(this._hotkey);
			this.ApplyHint();
		}

		/// <summary>What the box says before the input instruction in its tooltip (the Toggle hotkeys box explains its job first).</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public string HintPrefix
		{
			get => this._hintPrefix;
			set
			{
				this._hintPrefix = value;
				this.ApplyHint();
			}
		}

		/// <summary>
		/// Where the box reads which of Alt, Control and Shift are held, and whether a Win key is: Keys has no Win modifier, so a held Win key
		/// comes as Keys.LWin in the key code part, which the modifiers never use. Production reads the keyboard (Control.ModifierKeys, and
		/// HotkeyCapture.IsWinDown for Win); a test replaces it, because a test thread on a hidden desktop would otherwise see the real keyboard's
		/// modifiers (WinForms also ORs them into a key message).
		/// </summary>
		internal static Func<Keys> ModifierKeysSource = () => Control.ModifierKeys | (HotkeyCapture.IsWinDown() ? Keys.LWin : Keys.None);

		private static Keys HeldModifiers()
		{
			return ModifierKeysSource() & (Keys.Control | Keys.Shift | Keys.Alt);
		}

		// A key, button or wheel with a Win key held is refused: EVE-O can't register Win (HotkeyHandler takes Alt, Control and Shift), and
		// recording the rest would take the key without Win in every program. The box keeps its key and goes on capturing, as it does for the
		// right button on a drawn page (KeyBoxElement.PointerDown); no page draws a reason line for it
		private static bool IsWinHeld()
		{
			return (ModifierKeysSource() & Keys.KeyCode) == Keys.LWin;
		}

		/// <summary>The ToolTip of the form the box is in, which holds the tooltips of all the form's boxes; null before the box is in a form.</summary>
		internal ToolTip SharedToolTip => this._inputHint;

		/// <summary>The tooltip text of the box.</summary>
		public string HintText
		{
			get
			{
				string hint = HotkeyInputControl.IsPlainMouse(this._hotkey) ? PlainMouseHintText + "\n" + InputHintText : InputHintText;
				return string.IsNullOrEmpty(this._hintPrefix) ? hint : this._hintPrefix + "\n" + hint;
			}
		}

		// A mouse button or the wheel with none of Ctrl, Shift and Alt: the mouse hook takes it in every program while the hotkeys are
		// active, also with no EVE client running, unless ContextualDisable turns them off outside EVE (default off by design). The
		// box's hint says so while it holds one
		internal static bool IsPlainMouse(Keys hotkey)
		{
			return ((hotkey & Keys.Modifiers) == Keys.None) && HotkeyText.IsMouseHotkey(hotkey & Keys.KeyCode);
		}

		private const string PlainMouseHintEnglish = "Without Ctrl, Shift or Alt this button or wheel is taken in every program, not only in EVE (a bound \"back\" button no longer works in your browser). To let it through outside EVE, turn on \"{0}\"";

		private static string PlainMouseHintText
		{
			get
			{
				string setting = LocalizationExtensions.GetString("MainForm.ContentTabControl.ProfileGeneralTabPage.ContextualDisableCheckBox",
					"Hotkeys are disabled when using other application than Eve and Eve-O-Preview");
				return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.HotkeyInputControl.PlainMouseHint", PlainMouseHintEnglish),
					PlainMouseHintEnglish, setting);
			}
		}

		// The box joins its form's one ToolTip as soon as it is inside a form; a box outside any form has no tooltip yet
		private void ApplyHint()
		{
			Form form = this.FindForm();
			if (form == null)
			{
				return;
			}

			ToolTip tip = FormToolTips.For(form);
			if (!ReferenceEquals(tip, this._inputHint))
			{
				this._inputHint?.SetToolTip(this, null);
				this._inputHint = tip;
			}

			// A box behind a windowless engine's drawn face has no tooltip (README section 6: no tooltips)
			tip.SetToolTip(this, this.HintShown ? this.HintText : null);
		}

		/// <summary>Whether the box shows its tooltip (false for the windowless engine's key box: README section 6, no tooltips).</summary>
		internal bool HintShown
		{
			get => this._hintShown;
			set
			{
				this._hintShown = value;
				this.ApplyHint();
			}
		}

		protected override void OnParentChanged(EventArgs e)
		{
			base.OnParentChanged(e);
			this.ApplyHint();
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			this.ApplyHint();
		}

		// A parent that joins a form later passes this on to its children
		protected override void OnBindingContextChanged(EventArgs e)
		{
			base.OnBindingContextChanged(e);
			this.ApplyHint();
		}

		private static string InputHintText
		{
			get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.Hint", "Click, then a key, mouse button or wheel — Backspace clears"); }
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				// Release any active capture so a disposed box never leaves EVE-O's hotkeys held
				this.SetCapturing(false);
				// The form's ToolTip outlives the box
				this._inputHint?.SetToolTip(this, null);
				this._captureTimer?.Dispose();
				this._progressTimer?.Dispose();
			}

			base.Dispose(disposing);
		}

		// Assigns the hotkey without raising HotkeyChanged. Used when the presenter pushes
		// stored values into the control so it doesn't echo back as a user edit.
		public void SetHotkeySilently(Keys hotkey)
		{
			this._suppressChangeEvent = true;
			this.Hotkey = hotkey;
			this._suppressChangeEvent = false;
		}

		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Keys Hotkey
		{
			get => _hotkey;
			set
			{
				if (_hotkey == value)
				{
					return;
				}

				_hotkey = value;
				this.Text = FormatHotkey(value);
				// The hint changes with a plain mouse button or wheel (IsPlainMouse)
				this.ApplyHint();
				if (!this._suppressChangeEvent)
				{
					this.HotkeyChanged?.Invoke(this, EventArgs.Empty);
				}
			}
		}

		/// <summary>
		/// The one place for the rule of the navigation keys (HP-01): a plain Tab or Shift+Tab moves the focus on, a plain Enter goes to
		/// the dialog's accept button and a plain Escape leaves the box (it takes a pending prefix back, and goes to the dialog's cancel
		/// button when nothing is pending). None of the three is recorded. With Ctrl or Alt held (Shift for Enter and Escape) they are
		/// recorded like any other key.
		/// </summary>
		internal static bool IsNavigationKey(Keys keyData, Keys heldModifiers)
		{
			Keys keyCode = keyData & Keys.KeyCode;
			switch (keyCode)
			{
				case Keys.Tab:
					return (heldModifiers & (Keys.Control | Keys.Alt)) == Keys.None;
				case Keys.Enter:
				case Keys.Escape:
					return heldModifiers == Keys.None;
				default:
					return false;
			}
		}

		// Capture the keys while focused so that arrows and function keys aren't swallowed by the dialog instead of being recorded as part of
		// the combo; the navigation keys (IsNavigationKey) are the exception, so the keyboard isn't trapped in the box
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			// A box whose capture ended at the time limit records nothing until it is clicked: every key does what it does elsewhere
			if (this.Focused && !this._endedAtTimeLimit)
			{
				// Any key the box gets, a navigation key too, is a key detected: the time limit has done its job. A lone modifier isn't:
				// it may be held for a mouse button that sends nothing yet, so the wait goes on
				if (!IsLoneModifier(keyData))
				{
					this.StopCaptureTimeLimit();
				}

				if (IsNavigationKey(keyData, HeldModifiers()))
				{
					// Escape, Enter or Tab: the capture is cancelled or leaves, so the capturing state ends
					this.ShowCaptureState(false);
					if (((keyData & Keys.KeyCode) == Keys.Escape) && (this.Text != FormatHotkey(this._hotkey)))
					{
						// A pending prefix or a refusal on screen: Escape takes it back and stays in the box
						this.RefreshText();
						return true;
					}

					return base.ProcessCmdKey(ref msg, keyData);
				}

				HandleKey(keyData);
				return true;
			}

			return base.ProcessCmdKey(ref msg, keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (this.TakeKey(e.KeyData))
			{
				e.SuppressKeyPress = true;
				e.Handled = true;
				return;
			}

			base.OnKeyDown(e);
		}

		// A key the box gets, as OnKeyDown takes it: true when it was recorded (the windowless key box's named test seam drives the capture
		// through here, KeyBoxElement.CaptureKey)
		internal bool TakeKey(Keys keyData)
		{
			if (this._endedAtTimeLimit)
			{
				// Not capturing since the time limit: nothing is recorded until the box is clicked again
				return false;
			}

			// As in ProcessCmdKey: a lone modifier leaves the wait running
			if (!IsLoneModifier(keyData))
			{
				this.StopCaptureTimeLimit();
			}

			if (IsNavigationKey(keyData, HeldModifiers()))
			{
				// Not recorded; the focus move, accept or cancel was done by ProcessCmdKey
				this.ShowCaptureState(false);
				return false;
			}

			HandleKey(keyData);
			return true;
		}

		// While focused the mouse hotkeys let every button through (see MouseHotkeyHook), so a
		// button that is already bound reaches this control and can be recorded again.
		// A box whose capture ended at the time limit stays out of capturing when its window gives it the focus back (after the
		// message, or another program): only a click on it (HandleMouseButton) or the focus coming to it anew (OnEnter) starts one
		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this._hasFocus = true;
			this.SetCapturing(!this._endedAtTimeLimit);
		}

		// The focus comes to the box from another control (a click, Tab, the search, the Characters grid opening it), which a window
		// getting the focus back doesn't raise: it captures again, as before the time limit. Whether it waits with the time limit is up to
		// what moved the focus (HotkeyInputControl.TimeLimit.cs)
		protected override void OnEnter(EventArgs e)
		{
			this._endedAtTimeLimit = false;
			if (this._hasFocus)
			{
				this.SetCapturing(true);
			}

			base.OnEnter(e);
		}

		protected override void OnLostFocus(EventArgs e)
		{
			this._hasFocus = false;
			// Leaving the box ends a capture without the message
			this.StopCaptureTimeLimit();
			this.SetCapturing(false);
			// A lone modifier shown as a pending prefix ("Control ...") or the refused-button text isn't a binding: the box
			// shows the hotkey again when it loses the focus, so it doesn't look as if the binding was cleared
			this.RefreshText();

			base.OnLostFocus(e);
		}

		protected override void OnHandleDestroyed(EventArgs e)
		{
			this._hasFocus = false;
			this.StopCaptureTimeLimit();
			this.SetCapturing(false);
			base.OnHandleDestroyed(e);
		}

		private void SetCapturing(bool capturing)
		{
			// The look of the capturing state (HotkeyInputControl.CaptureState.cs) follows the capture, also when the hook's state is unchanged
			this.ShowCaptureState(capturing);
			if (this._capturing == capturing)
			{
				return;
			}

			this._capturing = capturing;
			// EVE-O's own hotkeys, keys and mouse buttons alike, stand aside while the box captures, so a key already bound reaches it
			if (capturing)
			{
				HotkeyCapture.Begin();
			}
			else
			{
				HotkeyCapture.End();
			}
		}

		// The middle and side buttons are recorded with the modifiers held. The left click that
		// focuses the control is not; left and right can't be hotkeys at all.
		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);

			if (!this.Focused)
			{
				return;
			}

			this.HandleMouseButton(e.Button);
		}

		// A button pressed on the focused box (a test calls it directly: an unshown box never has the focus)
		internal void HandleMouseButton(MouseButtons pressed)
		{
			if (pressed == MouseButtons.Left)
			{
				// The click that asks for a key, also on a box that has the focus already or whose capture ended at the time limit
				this.StartCaptureTimeLimit();
				return;
			}

			if (this._endedAtTimeLimit)
			{
				// Not capturing since the time limit: nothing is recorded until the box is clicked again
				return;
			}

			// Any other button the box gets, the refused right button too, is detected: the time limit has done its job
			this.StopCaptureTimeLimit();
			Keys button = pressed == MouseButtons.Middle ? Keys.MButton
				: pressed == MouseButtons.XButton1 ? Keys.XButton1
				: pressed == MouseButtons.XButton2 ? Keys.XButton2
				: Keys.None;

			if (button != Keys.None)
			{
				if (!IsWinHeld())
				{
					this.Record(HeldModifiers() | button);
				}
			}
			else if (pressed == MouseButtons.Right)
			{
				this.Text = MouseRefused;
				this.ShowCaptureState(false);
				this.MouseButtonRefused?.Invoke(this, EventArgs.Empty);
			}
		}

		// Windows hands the wheel to the control that has the focus, wherever the pointer is: it is recorded only
		// while the pointer is over the box, and anywhere else it scrolls as usual (also while the box isn't capturing
		// since the time limit)
		private bool IsRecordingWheel()
		{
			return this.Focused && !this._endedAtTimeLimit && this.ClientRectangle.Contains(this.PointToClient(Control.MousePosition));
		}

		// Any turn or tilt of the wheel may be a hotkey, with or without modifiers. The box doesn't
		// scroll the settings meanwhile.
		protected override void OnMouseWheel(MouseEventArgs e)
		{
			if (!this.IsRecordingWheel() || e.Delta == 0)
			{
				base.OnMouseWheel(e);
				return;
			}

			this.HandleWheel(e.Delta > 0 ? HotkeyText.WheelUp : HotkeyText.WheelDown);
			if (e is HandledMouseEventArgs handled)
			{
				handled.Handled = true;
			}
		}

		protected override void WndProc(ref Message m)
		{
			// WinForms has no event for the tilt; right is positive. Answering TRUE keeps some
			// mouse drivers repeating a held tilt.
			if (m.Msg == WM_MOUSEHWHEEL && this.IsRecordingWheel())
			{
				int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
				if (delta != 0)
				{
					this.HandleWheel(delta > 0 ? HotkeyText.WheelRight : HotkeyText.WheelLeft);
				}

				m.Result = (IntPtr)1;
				return;
			}

			base.WndProc(ref m);
			this.PaintCaptureStateOver(ref m);
		}

		private void HandleWheel(Keys wheel)
		{
			this.StopCaptureTimeLimit();
			if (!IsWinHeld())
			{
				this.Record(HeldModifiers() | wheel);
			}
		}

		private void HandleKey(Keys keyData)
		{
			Keys keyCode = keyData & Keys.KeyCode;     // the "real" key
			// Alt / Control / Shift only: from the seam, not from keyData, where WinForms has folded in the real keyboard's modifiers
			Keys modifiers = HeldModifiers();

			// Backspace or Delete clears the binding.
			if (keyCode == Keys.Back || keyCode == Keys.Delete)
			{
				this.Record(Keys.None);
				return;
			}

			// A lone modifier isn't a complete combo yet — show it as a pending prefix.
			if (IsLoneModifier(keyCode))
			{
				this.Text = FormatHotkey(modifiers) + " ...";
				return;
			}

			// The Win key isn't supported: HotkeyHandler only registers Alt/Control/Shift via RegisterHotKey (IsWinHeld)
			if (IsWinHeld())
			{
				return;
			}

			this.Record(modifiers | keyCode);
		}

		// Control, Shift, Alt or a Win key pressed alone (a key message with no key of its own): the start of a combination, not a key to
		// record, and not a key detected for the time limit
		private static bool IsLoneModifier(Keys keyData)
		{
			Keys keyCode = keyData & Keys.KeyCode;
			return keyCode == Keys.None
				|| keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu
				|| keyCode == Keys.LWin || keyCode == Keys.RWin;
		}

		// A recording always ends showing the hotkey, also when it is the one already set (the
		// setter then changes nothing) and a refusal or a pending modifier was on screen
		private void Record(Keys hotkey)
		{
			// A key, button or wheel taken: the capturing state ends at once
			this.ShowCaptureState(false);
			this.Hotkey = hotkey;
			this.Text = FormatHotkey(this._hotkey);
		}

		private static string FormatHotkey(Keys keys)
		{
			if (keys == Keys.None)
			{
				return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.NoKey", "(click, key)");
			}

			// The same text the config stores (KeysConverter's, plus the wheel, see HotkeyText),
			// so what the user sees here matches what gets written to disk.
			return HotkeyText.Format(keys);
		}
	}
}