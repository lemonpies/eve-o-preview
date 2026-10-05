using EveOPreview.Configuration.Implementation;
using System;
using System.ComponentModel;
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
    /// </summary>
    public sealed class HotkeyInputControl : TextBox
    {
        private Keys _hotkey = Keys.None;
        private bool _suppressChangeEvent;
        private bool _capturing;
        private static string MouseRefused
        {
            get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.MouseRefused", "Left and right buttons can't be hotkeys"); }
        }

        private static string WheelRefused
        {
            get { return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.WheelRefused", "Hold Ctrl, Shift or Alt to turn the wheel"); }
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

        // Shows the hotkey again, in the window's language: an empty box is worded in it
        public void RefreshText()
        {
            this.Text = FormatHotkey(this._hotkey);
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

        // Capture everything (including Tab/arrows/Enter) while focused so navigation keys
        // don't get swallowed by the dialog instead of being recorded as part of the combo.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (this.Focused)
            {
                HandleKey(keyData);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            HandleKey(e.KeyData);
            e.SuppressKeyPress = true;
            e.Handled = true;
        }

        // While focused the mouse hotkeys let every button through (see MouseHotkeyHook), so a
        // button that is already bound reaches this control and can be recorded again.
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            this.SetCapturing(true);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.SetCapturing(false);
            if ((this.Text == MouseRefused) || (this.Text == WheelRefused))
            {
                this.Text = FormatHotkey(this._hotkey);
            }

            base.OnLostFocus(e);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            this.SetCapturing(false);
            base.OnHandleDestroyed(e);
        }

        private void SetCapturing(bool capturing)
        {
            if (this._capturing == capturing)
            {
                return;
            }

            this._capturing = capturing;
            if (capturing)
            {
                MouseHotkeyHook.BeginCapture();
            }
            else
            {
                MouseHotkeyHook.EndCapture();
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

            Keys button = e.Button == MouseButtons.Middle ? Keys.MButton
                : e.Button == MouseButtons.XButton1 ? Keys.XButton1
                : e.Button == MouseButtons.XButton2 ? Keys.XButton2
                : Keys.None;

            if (button != Keys.None)
            {
                this.Record((Control.ModifierKeys & (Keys.Control | Keys.Shift | Keys.Alt)) | button);
            }
            else if (e.Button == MouseButtons.Right)
            {
                this.Text = MouseRefused;
            }
        }

        // Windows hands the wheel to the control that has the focus, wherever the pointer is: it is recorded only
        // while the pointer is over the box, and anywhere else it scrolls as usual
        private bool IsRecordingWheel()
        {
            return this.Focused && this.ClientRectangle.Contains(this.PointToClient(Control.MousePosition));
        }

        // The wheel turned up or down needs a modifier (without one it would stop scrolling); a
        // tilt left or right may be alone. The box doesn't scroll the settings meanwhile.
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

        private void HandleWheel(Keys wheel)
        {
            Keys hotkey = (Control.ModifierKeys & (Keys.Control | Keys.Shift | Keys.Alt)) | wheel;
            if (HotkeyText.RefusalReason(hotkey) != null)
            {
                this.Text = WheelRefused;
                return;
            }

            this.Record(hotkey);
        }

        private void HandleKey(Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;     // the "real" key
            Keys modifiers = keyData & Keys.Modifiers; // Alt / Control / Shift only

            // Backspace or Delete clears the binding.
            if (keyCode == Keys.Back || keyCode == Keys.Delete)
            {
                this.Record(Keys.None);
                return;
            }

            // A lone modifier isn't a complete combo yet — show it as a pending prefix.
            // NOTE: the Win key is intentionally not supported here, because the existing
            // HotkeyHandler only registers Alt/Control/Shift via RegisterHotKey.
            if (keyCode == Keys.None
                || keyCode == Keys.ControlKey || keyCode == Keys.ShiftKey || keyCode == Keys.Menu
                || keyCode == Keys.LWin || keyCode == Keys.RWin)
            {
                this.Text = FormatHotkey(modifiers) + " ...";
                return;
            }

            this.Record(modifiers | keyCode);
        }

        // A recording always ends showing the hotkey, also when it is the one already set (the
        // setter then changes nothing) and a refusal or a pending modifier was on screen
        private void Record(Keys hotkey)
        {
            this.Hotkey = hotkey;
            this.Text = FormatHotkey(this._hotkey);
        }

        private static string FormatHotkey(Keys keys)
        {
            if (keys == Keys.None)
            {
                return LocalizationExtensions.GetString("MainForm.HotkeyInputControl.NoKey", "(click, then a key, mouse button or wheel — Backspace clears)");
            }

            // The same text the config stores (KeysConverter's, plus the wheel, see HotkeyText),
            // so what the user sees here matches what gets written to disk.
            return HotkeyText.Format(keys);
        }
    }
}