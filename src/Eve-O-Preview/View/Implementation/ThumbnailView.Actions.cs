using EveOPreview.Services;
using EveOPreview.UI.Hotkeys;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView
	{
		public void ZoomIn(ViewZoomAnchor anchor, int zoomFactor)
		{
			Rectangle workArea = this.WindowManager != null
				? this.WindowManager.GetNearestWorkArea(new Rectangle(this.Location, this.Size))
				: Screen.FromControl(this).WorkingArea;

			var (newLocation, newSize, _) = MonitorClamping.CalculateZoomedPreview(
				new Rectangle(this.Location, this.Size),
				this.ClientSize,
				anchor,
				zoomFactor,
				workArea);

			// First change size, THEN move the window
			// Otherwise there is a chance to fail in a loop
			// Zoom required -> Moved the windows 1st -> Focus is lost -> Window is moved back -> Focus is back on -> Zoom required -> ...
			this.MaximumSize = new Size(0, 0);
			this.Size = newSize;
			this.Location = newLocation;
		}

		public void ZoomOut()
		{
			this.RestoreWindowSizeAndLocation();
		}

		public bool RegisterHotkey(Keys hotkey)
		{
			if (this._hotkeyHandler != null)
			{
				this.UnregisterHotkey();
			}

			if (hotkey == Keys.None)
			{
				return false;
			}

			this._hotkeyHandler = new HotkeyHandler(hotkey) { Name = "client " + this.Title };
			this._hotkeyHandler.Pressed += HotkeyPressed_Handler;
			if (!this._hotkeyHandler.Register())
			{
				string keyName = new KeysConverter().ConvertToInvariantString(hotkey);
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for {this._hotkeyHandler.Name}"));
				this._hotkeyHandler.Pressed -= HotkeyPressed_Handler;
				this._hotkeyHandler.Dispose();
				this._hotkeyHandler = null;
			}

			return this._hotkeyHandler != null;
		}

		public void UnregisterHotkey()
		{
			if (this._hotkeyHandler == null)
			{
				return;
			}

			this._hotkeyHandler.Unregister();
			this._hotkeyHandler.Pressed -= HotkeyPressed_Handler;
			this._hotkeyHandler.Dispose();
			this._hotkeyHandler = null;
		}

		#region GUI events
		// Shown without taking the foreground: a preview or its overlay that appears (at EVE-O's start, a login, the end of a
		// hover over the login screens' pile) never takes the keys from the client in front. A click still activates it
		// (the suite's login-storm, r035: the overlay of the last login held the foreground until the next hotkey)
		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				var Params = base.CreateParams;
				Params.ExStyle |= (int)InteropConstants.WS_EX_TOOLWINDOW;
				if (this._windowTopMost)
				{
					Params.ExStyle |= (int)InteropConstants.WS_EX_TOPMOST;
				}
				return Params;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}
			if (m.Msg == InteropConstants.WM_DWMCOMPOSITIONCHANGED)
			{
				// Sent to every top-level window of EVE-O: DWM was restarted or composition changed, so the DWM thumbnails
				// of the previews are new ones next refresh (a call from each window is the same as one)
				this._thumbnailManager?.RequestFullRefresh();
			}
			if (this._config?.LockThumbnailLocation == true)
			{
				if (m.Msg == InteropConstants.WM_SYSCOMMAND)
				{
					int command = (int)(m.WParam.ToInt64() & 0xFFF0);
					if (command == 0xF000) // SC_SIZE
					{
						return;
					}
				}
				else if (m.Msg == 0x0084) // WM_NCHITTEST
				{
					base.WndProc(ref m);
					int hit = m.Result.ToInt32();
					if ((hit >= 10) && (hit <= 17)) // HTLEFT..HTBOTTOMRIGHT
					{
						m.Result = (IntPtr)18; // HTBORDER
					}
					return;
				}
			}
			base.WndProc(ref m);
		}


		private void Move_Handler(object sender, EventArgs e)
		{
			this._isLocationChanged = true;
			this.ThumbnailMoved?.Invoke(this.Id);
		}

		private void Resize_Handler(object sender, EventArgs e)
		{
			if (DateTime.UtcNow < this._suppressResizeEventsTimestamp)
			{
				return;
			}

			if (this._config?.LockThumbnailLocation == true)
			{
				return;
			}

			this._isSizeChanged = true;

			this.ThumbnailResized?.Invoke(this.Id);
		}

		private void ResizeEnd_Handler(object sender, EventArgs e)
		{
			if (this._config?.LockThumbnailLocation == true)
			{
				return;
			}

			this.ThumbnailResizeEnded?.Invoke(this.Id);
		}

		private void MouseEnter_Handler(object sender, EventArgs e)
		{
			this.ExitCustomMouseMode();
			this.SaveWindowSizeAndLocation();

			this.ThumbnailFocused?.Invoke(this.Id);
		}

		private void MouseLeave_Handler(object sender, EventArgs e)
		{
			this.ThumbnailLostFocus?.Invoke(this.Id);
		}

		private void MouseDown_Handler(object sender, MouseEventArgs e)
		{
			this.MouseDownEventHandler(e.Button, Control.ModifierKeys);
		}

		private void MouseMove_Handler(object sender, MouseEventArgs e)
		{
			if (this._isCustomMouseModeActive)
			{
				this.ProcessCustomMouseMode(e.Button.HasFlag(MouseButtons.Left), e.Button.HasFlag(MouseButtons.Right));
			}
		}

		private void MouseUp_Handler(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				this.ExitCustomMouseMode();

				// Snap to Grid on release of mouse (if moved)
				if (_config.ThumbnailSnapToGrid && this.WindowMoved)
				{
					var x = (int)Math.Round((double)this.Location.X / (double)_config.ThumbnailSnapToGridSizeX) * _config.ThumbnailSnapToGridSizeX;
					var y = (int)Math.Round((double)this.Location.Y / (double)_config.ThumbnailSnapToGridSizeY) * _config.ThumbnailSnapToGridSizeY;
					this.Location = new Point(x, y);
					this._baseZoomLocation = this.Location;

					this.WindowMoved = false;

				}
			}
		}

		private void HotkeyPressed_Handler(object sender, HandledEventArgs e)
		{
			this.SetHighlight();
			this.ThumbnailActivated?.Invoke(this.Id, "hotkey");

			e.Handled = true;
		}
		#endregion

		#region Custom Mouse mode
		// This pair of methods saves/restores certain window properties
		// Methods are used to remove the 'Zoom' effect (if any) when the
		// custom resize/move mode is activated
		// Methods are kept on this level because moving to the presenter
		// the code that responds to the mouse events like movement
		// seems like a huge overkill
		private void SaveWindowSizeAndLocation()
		{
			this._baseZoomSize = this.Size;
			this._baseZoomLocation = this.Location;
			this._baseZoomMaximumSize = this.MaximumSize;
		}

		private void RestoreWindowSizeAndLocation()
		{
			this.Size = this._baseZoomSize;
			this.MaximumSize = this._baseZoomMaximumSize;
			this.Location = this._baseZoomLocation;
		}

		private void EnterCustomMouseMode()
		{
			this.RestoreWindowSizeAndLocation();

			this._isCustomMouseModeActive = true;
			this._baseMousePosition = Control.MousePosition;
		}

		private void ProcessCustomMouseMode(bool leftButton, bool rightButton)
		{
			Point mousePosition = Control.MousePosition;
			int offsetX = mousePosition.X - this._baseMousePosition.X;
			int offsetY = mousePosition.Y - this._baseMousePosition.Y;
			this._baseMousePosition = mousePosition;

			if (!_config.LockThumbnailLocation)
			{
				// Left + Right buttons trigger thumbnail resize
				// Right button only trigger thumbnail movement
				if (leftButton && rightButton)
				{
					this.Size = new Size(this.Size.Width + offsetX, this.Size.Height + offsetY);
					this._baseZoomSize = this.Size;
				}
				else
				{
					this.Location = new Point(this.Location.X + offsetX, this.Location.Y + offsetY);
					this._baseZoomLocation = this.Location;
					this.WindowMoved = true;
				}
			}
		}

		private void ExitCustomMouseMode()
		{
			if (this._isCustomMouseModeActive)
			{
				this._isCustomMouseModeActive = false;
				if (this._isSizeChanged)
				{
					this._isSizeChanged = false;
					this.ThumbnailResizeEnded?.Invoke(this.Id);
				}
			}
		}
		#endregion

		#region Custom GUI events
		protected virtual void MouseDownEventHandler(MouseButtons mouseButtons, Keys modifierKeys)
		{
			switch (mouseButtons)
			{
				case MouseButtons.Left when modifierKeys == Keys.Control:
					this.ThumbnailDeactivated?.Invoke(this.Id, false);
					break;
				case MouseButtons.Left when modifierKeys == Keys.Shift:
					this.ThumbnailToggleCycleGroup?.Invoke(this.Id);
					break;
				case MouseButtons.Left when modifierKeys == (Keys.Control | Keys.Shift):
					this.ThumbnailDeactivated?.Invoke(this.Id, true);
					break;
				case MouseButtons.Left:
					var oldWindow = this._thumbnailManager.GetActiveClient();
					this.ThumbnailActivated?.Invoke(this.Id, "thumbnail");
					this.SetHighlight();
					this.Refresh(false);

					// Not the preview that was clicked: it is the client in front already, and its highlight stays
					if ((oldWindow != null) && (oldWindow.Id != this.Id))
					{
						oldWindow.ClearBorder();
					}
					break;
				case MouseButtons.Right:
				case MouseButtons.Left | MouseButtons.Right:
					this.EnterCustomMouseMode();
					break;
			}
		}
		#endregion
	}
}
