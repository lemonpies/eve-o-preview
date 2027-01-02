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
	/// over it, while it captures, instead of letting the user type free text. It exposes the captured
	/// combination as a <see cref="Keys"/> value, which round-trips cleanly through
	/// <c>ThumbnailConfiguration.SetClientHotkey</c> / <c>StringToKey</c> (both go through
	/// <see cref="HotkeyText"/>: <see cref="KeysConverter"/>'s text for keys and buttons, plus
	/// EVE-O's own names for the wheel) — so the GUI is just the *write* side
	/// of the same canonical string contract the config loader reads. This removes the
	/// hand-edited-JSON workflow that produces the lowercase-keybind crash (issue #15).
	///
	/// Drop-in: subclass of TextBox, so no .Designer.cs entry is required — add it in code,
	/// or promote a TextBox to this type in the designer.
	/// The focus alone starts no capture, however it comes (Tab, the settings search, its window): one asked for (a click; Space or Enter on
	/// the drawn key box) waits <see cref="CaptureTimeLimitMs"/> for its first key, button or wheel, then ends with a message
	/// (HotkeyInputControl.TimeLimit.cs). The first one taken ends it (HotkeyInputControl.CaptureState.cs).
	/// </summary>
	public sealed partial class HotkeyInputControl : TextBox
	{
		private Keys _hotkey = Keys.None;
		private bool _suppressChangeEvent;
		private bool _capturing;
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

		// Shows the hotkey again, in the window's language: an empty box is worded in it
		public void RefreshText()
		{
			this.Text = FormatHotkey(this._hotkey);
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
		// recording the rest would take the key without Win in every program. The box keeps its key and goes on capturing (the refused right
		// button ends the capture, HandleMouseButton); no page draws a reason line for it
		private static bool IsWinHeld()
		{
			return (ModifierKeysSource() & Keys.KeyCode) == Keys.LWin;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				// Release any active capture so a disposed box never leaves EVE-O's hotkeys held
				this.SetCapturing(false);
				this._captureTimer?.Dispose();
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
				if (!this._suppressChangeEvent)
				{
					this.HotkeyChanged?.Invoke(this, EventArgs.Empty);
				}
			}
		}

		/// <summary>
		/// The one place for the rule of the keys a capture doesn't record (HP-01): a plain Enter goes to the dialog's accept button and a
		/// plain Escape ends the capture (it takes a pending prefix back, and goes to the dialog's cancel button when nothing is pending).
		/// With Ctrl, Alt or Shift held they are recorded like any other key. Alt+F4 is not recorded either: it closes the window, as
		/// everywhere. Tab and Shift+Tab are recorded: they move the focus only while the box doesn't capture.
		/// </summary>
		internal static bool IsNavigationKey(Keys keyData, Keys heldModifiers)
		{
			Keys keyCode = keyData & Keys.KeyCode;
			switch (keyCode)
			{
				case Keys.Enter:
				case Keys.Escape:
					return heldModifiers == Keys.None;
				case Keys.F4:
					return heldModifiers == Keys.Alt;
				default:
					return false;
			}
		}

		// The key the last capture took, while it may still be down
		private Keys _takenKey;

		// The key a capture took repeats its key-down while it is held (bit 30 of lParam: it was down before). The capture is over, so a held
		// Tab would move the focus on and a held Space start a capture again: the repeats do nothing until the key is let go
		private bool IsTakenKeyHeld(Message msg, Keys keyData)
		{
			if ((msg.LParam.ToInt64() & (1L << 30)) == 0)
			{
				this._takenKey = Keys.None;
				return false;
			}

			return this._takenKey != Keys.None && (keyData & Keys.KeyCode) == this._takenKey;
		}

		// Capture the keys here so that Tab, arrows and function keys aren't swallowed by the dialog instead of being recorded as part of
		// the combo; the navigation keys (IsNavigationKey) are the exception. The keyboard isn't trapped in the box: a capture ends with its
		// first key, and a box that doesn't capture leaves every key to what it does elsewhere
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (this.IsTakenKeyHeld(msg, keyData))
			{
				return true;
			}

			this.EnterEndedCapture = false;
			if (this._captureShown)
			{
				// Any key the box gets, a navigation key too, is a key detected: the time limit has done its job. A lone modifier isn't:
				// it may be held for a mouse button that sends nothing yet, so the wait goes on
				if (!IsLoneModifier(keyData))
				{
					this.StopCaptureTimeLimit();
				}

				if (IsNavigationKey(keyData, HeldModifiers()))
				{
					// Escape, Enter or Alt+F4: the capture is cancelled, so the capturing state ends. The same Enter reaches the canvas next
					this.ShowCaptureState(false);
					this.EnterEndedCapture = (keyData & Keys.KeyCode) == Keys.Enter;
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
			if (!this._captureShown)
			{
				// Not capturing: nothing is recorded until a capture is asked for
				return false;
			}

			// As in ProcessCmdKey: a lone modifier leaves the wait running
			if (!IsLoneModifier(keyData))
			{
				this.StopCaptureTimeLimit();
			}

			if (IsNavigationKey(keyData, HeldModifiers()))
			{
				// Not recorded; the accept or cancel was done by ProcessCmdKey
				this.ShowCaptureState(false);
				return false;
			}

			HandleKey(keyData);
			return true;
		}

		// The focus coming to the box starts no capture, whatever moved it (Tab, the search, its window getting the focus back): Tab would
		// otherwise be recorded as the key instead of moving on
		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this._hasFocus = true;
		}

		protected override void OnLostFocus(EventArgs e)
		{
			this._hasFocus = false;
			this._takenKey = Keys.None;
			this._tookKey = false;
			this.EnterEndedCapture = false;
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
			// The capturing state (HotkeyInputControl.CaptureState.cs) follows the capture, also when the hook's state is unchanged
			this.ShowCaptureState(capturing);
			if (this._capturing == capturing)
			{
				return;
			}

			this._capturing = capturing;
			// EVE-O's own hotkeys, keys and mouse buttons alike, stand aside while the box captures, so a key already bound reaches it. After a
			// key was taken (ShowCaptureState alone ended the state) they stand aside until the focus leaves: the key, still held, mustn't
			// act as the hotkey it has just become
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
				// The click that asks for a key, also on a box that has the focus already
				this.StartCaptureTimeLimit();
				return;
			}

			if (!this._captureShown)
			{
				// Not capturing: nothing is recorded until a capture is asked for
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

		// With "Scroll inactive windows when hovering over them" off, Windows hands the wheel to the control that has the focus,
		// wherever the pointer is: it is recorded only while the pointer is over the box, and anywhere else it scrolls as usual (also
		// while the box isn't capturing). With it on (Windows' default) the window under the pointer gets the
		// wheel: never this box, whose window region is empty behind a drawn key box, but the canvas (KeyBoxElement.Wheel and Tilt)
		private bool IsRecordingWheel()
		{
			return this.Focused && this._captureShown && this.ClientRectangle.Contains(this.PointToClient(Control.MousePosition));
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
		}

		// The wheel turned or tilted over the capturing box (the windowless key box hands the canvas's here too)
		internal void HandleWheel(Keys wheel)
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
				this._takenKey = keyCode;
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

			this._takenKey = keyCode;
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
			// A key, button or wheel taken: the capture ends at once
			this.ShowCaptureState(false);
			this._tookKey = hotkey != Keys.None;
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