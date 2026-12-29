using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView
	{
		public void ZoomIn(ViewZoomAnchor anchor, int zoomFactor)
		{
			// No zoom under the dragging pointer, as no hover starts then (MouseEnter_Handler): the release gives the zoom back
			// (MouseUp_Handler)
			if (this._isCustomMouseModeActive)
			{
				return;
			}

			// Already zoomed: a zoom is never computed from a zoomed rectangle
			if (this._isZoomed)
			{
				return;
			}

			// The preview's own place is where it stands as the zoom starts: the manager may have moved it since the hover
			// began (the snap of its drag's move), and the zoom's end puts the preview back to its place
			this.SaveWindowSizeAndLocation();

			Rectangle workArea = this.WindowManager != null
				? this.WindowManager.GetNearestWorkArea(new Rectangle(this.Location, this.Size))
				: Screen.FromControl(this).WorkingArea;

			// Not zoomed when the zoomed preview, shifted into the work area, would not be under the pointer (see
			// MonitorClamping.CalculateZoomedPreviewUnderPointer): the zoom would start and end in a loop
			var zoomed = MonitorClamping.CalculateZoomedPreviewUnderPointer(
				new Rectangle(this.Location, this.Size),
				this.ClientSize,
				anchor,
				zoomFactor,
				workArea,
				this.ReadMousePosition());
			if (zoomed == null)
			{
				return;
			}

			// First change size, THEN move the window
			// Otherwise there is a chance to fail in a loop
			// Zoom required -> Moved the windows 1st -> Focus is lost -> Window is moved back -> Focus is back on -> Zoom required -> ...
			this.MaximumSize = new Size(0, 0);
			this.Size = zoomed.Value.Size;
			this.Location = zoomed.Value.Location;
			this._isZoomed = true;
			this._hasLeftZoomFootprint = false;
		}

		public void ZoomOut()
		{
			if (!this._isZoomed)
			{
				return;
			}

			this.RestoreWindowSizeAndLocation();
		}

		public bool IsZoomed => this._isZoomed;

		#region Zoom footprint
		// The hover zoom is on: the window is bigger than the preview's own place (_baseZoomLocation, _baseZoomSize), its
		// footprint. Cleared wherever that place is put back (RestoreWindowSizeAndLocation: the zoom's end, a drag's start)
		private bool _isZoomed;
		// The hover was ended because the pointer went off the footprint, and the pointer hasn't come back in since: a click
		// already on its way to the zoomed window (Windows routes it to the window under the pointer when it comes in, so
		// before the move that shrinks the window is handled) is not for this preview
		private bool _hasLeftZoomFootprint;

		// A point on the screen (the pointer, or where a click was) is off the preview's own place
		private bool IsOffZoomFootprint(Point screenPoint)
		{
			return !new Rectangle(this._baseZoomLocation, this._baseZoomSize).Contains(screenPoint);
		}

		// A click on what only the hover zoom covered: a neighbour's place, which the zoomed preview hid. Judged by where the
		// click was, not where the pointer is when it is handled: under a busy UI thread the pointer may have gone on (off the
		// own place after a click on it, or back on it after a click on the enlarged area)
		private bool IsClickOffZoomFootprint(Point clickPoint)
		{
			return (this._isZoomed || this._hasLeftZoomFootprint) && this.IsOffZoomFootprint(clickPoint);
		}

		// The hover ends as when the pointer leaves the preview: the manager undoes the zoom, and the preview under the
		// pointer gets the hover with its next move
		private void EndHoverOffZoomFootprint()
		{
			this._hasLeftZoomFootprint = true;
			this.ThumbnailLostFocus?.Invoke(this.Id);
		}
		#endregion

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
				// NOACTIVATE: a click or a drag on the preview never makes it the active window, so EVE-O's UI thread
				// doesn't take the foreground from the client in front at the button down
				Params.ExStyle |= (int)(InteropConstants.WS_EX_TOOLWINDOW | InteropConstants.WS_EX_NOACTIVATE);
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
			this.TrackSizeMove(m.Msg);
			if (m.Msg == InteropConstants.WM_DWMCOMPOSITIONCHANGED)
			{
				// Sent to every top-level window of EVE-O: DWM was restarted or composition changed, so the DWM thumbnails
				// of the previews are new ones next refresh (a call from each window is the same as one)
				this._thumbnailManager?.RequestFullRefresh();
			}
			if ((m.Msg == InteropConstants.WM_SYSCOMMAND) && this.IsSysCommandRefused(m.WParam))
			{
				return;
			}
			base.WndProc(ref m);
		}

		private const int SC_SIZE = 0xF000;
		private const int SC_MOVE = 0xF010;

		// Lock preview positions: a Size or Move command (its low bits can hold a hit-test code) would resize or move the preview,
		// which the lock holds in place. WndProc drops them. A preview has no frame that sends one, but another program's window
		// tool can
		internal bool IsSysCommandRefused(IntPtr wParam)
		{
			if (this._config?.LockThumbnailLocation != true)
			{
				return false;
			}

			int command = (int)(wParam.ToInt64() & 0xFFF0);
			return (command == ThumbnailView.SC_SIZE) || (command == ThumbnailView.SC_MOVE);
		}

		// A preview is sized in physical pixels (ThumbnailSize, the saved sizes, the DWM destination): a move onto a monitor of
		// another scaling must not resize it to Windows' suggested rectangle, which the resize events then gave every preview
		// and saved (review bin 3, p06, finding 2). Cancelled, the form still learns the new DPI
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			e.Cancel = true;
			base.OnDpiChanged(e);
		}

		private const int WM_ENTERSIZEMOVE = 0x0231;
		private const int WM_EXITSIZEMOVE = 0x0232;
		// Windows' own move or size loop runs: a Move or Size command came in (IsSysCommandRefused says from where)
		private bool _isInSizeMove;
		// The release's grid snap, a move the player's drag asked for, runs
		private bool _isPlayerSnap;

		// Called with every message the preview gets (WndProc); a test passes the two messages itself
		internal void TrackSizeMove(int msg)
		{
			if (msg == ThumbnailView.WM_ENTERSIZEMOVE)
			{
				this._isInSizeMove = true;
			}
			else if (msg == ThumbnailView.WM_EXITSIZEMOVE)
			{
				this._isInSizeMove = false;
			}
		}

		private void Move_Handler(object sender, EventArgs e)
		{
			this._isLocationChanged = true;

			// A zoomed preview's size and place are the hover's own, never the player's: not saved
			if (this._isZoomed)
			{
				return;
			}

			// Dragged with every other preview (Ctrl + right button): not saved as a single move, which would save it alone and
			// dock it to another preview's edge after the drag; the manager saves them all together at the end (EndMoveAll).
			// Its overlay follows now, as the manager's refresh makes it follow a single drag
			if (this._isMoveAllRaised)
			{
				this.Refresh(false);
				return;
			}

			// Only a move the player makes is saved: a right-button drag, its release's grid snap, or Windows' move loop. A move
			// Windows makes (a monitor gone, a DPI change) is not, so the preview goes back to its saved place when the monitor
			// comes back ("The clamped position is not saved back"); EVE-O's own moves run with the manager's view events off,
			// and the undo of the hover zoom at a press needs no save
			if (!this._isCustomMouseModeActive && !this._isPlayerSnap && !this._isInSizeMove)
			{
				return;
			}

			this.ThumbnailMoved?.Invoke(this.Id);
		}

		private void Resize_Handler(object sender, EventArgs e)
		{
			// Every size change repaints the preview (its destination rectangle follows the window), also while the resize
			// timeout runs and with Lock preview positions on: a smaller or zoomed window must still show the whole
			// client. Only the manager's notification (the size save) stays suppressed
			this._isSizeChanged = true;

			// A zoomed preview's size is the hover's own, never the player's: not saved. The thumbnail follows it at once: a window
			// made smaller (Windows' size loop, the zoom's end) would else show only part of the client until the next refresh
			if (this._isZoomed)
			{
				this.FollowWindowSize();
				return;
			}

			if (DateTime.UtcNow < this._suppressResizeEventsTimestamp)
			{
				return;
			}

			// Only a size the player gives is told to the manager, which sets every preview to it and saves it: a left +
			// right button drag or Windows' size loop. A size change Windows or the form's own life cycle makes
			// (a size limit, a new window) is no resize by the player, as in Move_Handler. The size loop's end
			// (ResizeEnd) is raised by WinForms from WM_EXITSIZEMOVE, which WndProc has already handled by then, so
			// _isInSizeMove is clear there: ResizeEnd_Handler needs no check, as the loop's own message is its cause
			if (!this._isCustomMouseModeActive && !this._isInSizeMove)
			{
				return;
			}

			if (this._config?.LockThumbnailLocation == true)
			{
				return;
			}

			this.ThumbnailResized?.Invoke(this.Id);
		}

		private void ResizeEnd_Handler(object sender, EventArgs e)
		{
			if (this._isZoomed)
			{
				return;
			}

			if (this._config?.LockThumbnailLocation == true)
			{
				return;
			}

			this.ThumbnailResizeEnded?.Invoke(this.Id);
		}

		private void MouseEnter_Handler(object sender, EventArgs e)
		{
			// The pointer crosses back in (or from the picture box onto a label) while the drag's button is still held: the drag
			// goes on. Its release gives the hover back (MouseUp_Handler); a hover now would zoom under the dragging pointer. Only
			// a drag whose release never reached the preview ends here: its button is up by now
			if (this._isCustomMouseModeActive && ((this.ReadMouseButtons() & MouseButtons.Right) != 0))
			{
				this._isEnteredDuringDrag = true;
				return;
			}

			this._isEnteredDuringDrag = false;
			this.ExitCustomMouseMode();
			this.SaveWindowSizeAndLocation();
			// The pointer is over the preview again: a click is its own once more
			this._hasLeftZoomFootprint = false;

			this.ThumbnailFocused?.Invoke(this.Id);
		}

		private void MouseLeave_Handler(object sender, EventArgs e)
		{
			// The overlay is a window of its own and forwards its mouse enter and leave here, so crossing from the preview onto its
			// overlay makes two windows report at once. WM_MOUSELEAVE is posted, so between two top-level windows it can arrive
			// after the other window's first move: the order cannot be relied on. The hover ends only when the pointer is outside
			// both windows; the leave of the window the pointer is really leaving then comes from the overlay or the preview
			Point pointer = this.ReadMousePosition();
			if (new Rectangle(this.Location, this.Size).Contains(pointer) || this._overlay.Bounds.Contains(pointer))
			{
				return;
			}

			this.ThumbnailLostFocus?.Invoke(this.Id);
		}

		// sender: the window that got the press, the preview form or a part of its overlay (ThumbnailOverlay passes the
		// part), as e.Location is in its client coordinates; turned into the click's own point on the screen
		private void MouseDown_Handler(object sender, MouseEventArgs e)
		{
			this.MouseDownEventHandler(e.Button, Control.ModifierKeys, ((Control)sender).PointToScreen(e.Location));
		}

		private void MouseMove_Handler(object sender, MouseEventArgs e)
		{
			if (this._isCustomMouseModeActive)
			{
				this.ProcessCustomMouseMode(e.Button.HasFlag(MouseButtons.Left), e.Button.HasFlag(MouseButtons.Right));
			}
			else if (this._isZoomed && this.IsOffZoomFootprint(this.ReadMousePosition()))
			{
				// Zoomed, the preview covers its neighbours: the hover lasts only while the pointer is over the preview's own
				// place, so a move on to the next preview and a click there reach that preview
				this.EndHoverOffZoomFootprint();
			}
		}

		private void MouseUp_Handler(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				// A drag that went past the threshold, not a slipped click (nothing moved, and the click leaves the preview as the
				// press did)
				bool isDragEnd = this._isCustomMouseModeActive && this._isDragStarted;
				this.ExitCustomMouseMode();

				// Snap to Grid on release of mouse (if moved), on the grid of the monitor the preview is dropped on (its lines start at that
				// monitor's top-left: PreviewMoveAll.SnapToGrid). Not after a drag of every preview: the manager has snapped them
				// all by the dragged one's snap (EndMoveAll clears WindowMoved)
				if (_config.ThumbnailSnapToGrid && this.WindowMoved)
				{
					Rectangle dropped = new Rectangle(this.Location, this.Size);
					Rectangle monitor = this.WindowManager != null
						? this.WindowManager.GetNearestMonitor(dropped).MonitorBounds
						: Screen.FromRectangle(dropped).Bounds;
					this._isPlayerSnap = true;
					this.Location = PreviewMoveAll.SnapToGrid(this.Location, ThumbnailLimits.SnapToGridDistanceX, ThumbnailLimits.SnapToGridDistanceY, monitor.Location);
					this._isPlayerSnap = false;
					this._baseZoomLocation = this.Location;

					this.WindowMoved = false;

				}

				// The drag ends with the pointer over the preview: the hover starts now, as an enter would, and no enter comes while
				// the pointer rests inside. It came back in during the drag (the leave ended the hover, and the hover it skipped
				// then starts); or it never left, and the manager still has the hover, which this side undid at the press (the zoom):
				// it ends and starts again, so the zoom comes back, and the drag's own move is applied at the hover
				// (ThumbnailManager.RefreshThumbnails) instead of waiting for the pointer to leave
				bool isEnteredDuringDrag = this._isEnteredDuringDrag;
				this._isEnteredDuringDrag = false;
				if ((isEnteredDuringDrag || isDragEnd) && new Rectangle(this.Location, this.Size).Contains(this.ReadMousePosition()))
				{
					this.SaveWindowSizeAndLocation();
					this._hasLeftZoomFootprint = false;
					if (!isEnteredDuringDrag)
					{
						this.ThumbnailLostFocus?.Invoke(this.Id);
					}

					this.ThumbnailFocused?.Invoke(this.Id);
				}
			}
		}

		private void HotkeyPressed_Handler(object sender, HandledEventArgs e)
		{
			// The border is the manager's to move, once the switch is made (ThumbnailManager.UpdateHighlightAfterSwitch): set here, it stood on
			// this preview while the pick waited for a mouse release, and stayed on it when a later pick cancelled that one
			this.ThumbnailActivated?.Invoke(this.Id, "hotkey");

			e.Handled = true;
		}
		#endregion

		#region Custom Mouse mode
		// A drag that moves every preview (Ctrl + right button): asked for when the button went down; the manager told of it
		// (from the first move to the end); and where this preview was when the drag began
		private bool _isMoveAll;
		private bool _isMoveAllRaised;
		private Point _moveAllStart;

		// Where the pointer is (Control.MousePosition). Test seam: ThumbnailViewMoveAllTests drags a preview without a mouse
		internal Func<Point> ReadMousePosition = () => Control.MousePosition;
		// Which mouse buttons are down (Control.MouseButtons), read when the pointer comes in during a drag. Test seam: a test
		// that enters during a drag sets it, so it never reads the real mouse
		internal Func<MouseButtons> ReadMouseButtons = () => Control.MouseButtons;
		// The pointer came in while the drag's button was held: the release gives the hover back
		private bool _isEnteredDuringDrag;

		// How far the pointer must go from the press point, either way, before a right-button drag moves or resizes anything:
		// 4 px, the Windows default drag rectangle (SM_CXDRAG, SM_CYDRAG). A constant, as SystemInformation.DragSize is a
		// per-user setting
		internal const int DRAG_THRESHOLD = 4;
		// The pointer has gone past DRAG_THRESHOLD since the press: the drag moves the preview
		private bool _isDragStarted;
		// This drag has resized the preview (left + right buttons): its release ends a resize. Not the size flag
		// (_isSizeChanged): a refresh during the drag clears that, and a size change that is no resize by the user sets it
		private bool _isCustomMouseResized;
		// Where the drag's resize began: the preview's size, the pointer and the ratio every step keeps
		private Size _resizeStartSize;
		private Point _resizeStartMouse;
		private double _resizeRatio;

		// The monitors a preview's shape can be of, read as a resize begins. Test seam: a test gives its own, so none reads the PC's
		internal Func<IReadOnlyList<PreviewMonitor>> ReadMonitors = () => Screen.AllScreens.Select(screen => new PreviewMonitor(screen.DeviceName, screen.Bounds.Size, screen.Primary)).ToList();

		// The pointer's shape while a drag moves or resizes the preview; null when none does, and each window shows its own:
		// the overlay's picture box the Hand, the preview form and the overlay's labels the arrow
		private Cursor _dragCursor;
		// The drag cursor is set on the overlay's parts as well: its window was shown over the preview when the drag began
		private bool _isDragCursorOnOverlay;

		// This pair of methods saves/restores certain window properties
		// Methods are used to remove the 'Zoom' effect (if any) when the
		// custom resize/move mode is activated
		// Methods are kept on this level because moving to the presenter
		// the code that responds to the mouse events like movement
		// seems like a huge overkill
		// Not while zoomed: the window is then the hover's, and its size and place must never become the preview's own
		private void SaveWindowSizeAndLocation()
		{
			if (this._isZoomed)
			{
				return;
			}

			this._baseZoomSize = this.Size;
			this._baseZoomLocation = this.Location;
			this._baseZoomMaximumSize = this.MaximumSize;
		}

		// Still zoomed while the size goes back, so the thumbnail follows it at once (Resize_Handler), with Lock preview positions
		// on too
		private void RestoreWindowSizeAndLocation()
		{
			this.Size = this._baseZoomSize;
			this.MaximumSize = this._baseZoomMaximumSize;
			this.Location = this._baseZoomLocation;
			this._isZoomed = false;
		}

		// moveAll: Ctrl + right button, a drag that moves every preview of the layout with this one (see ThumbnailMoveAll)
		private void EnterCustomMouseMode(bool moveAll = false)
		{
			// Only a hover zoom is undone: without one, the place kept at the last enter may be none (a preview that appeared
			// under a resting pointer: (0,0)) or stale (a profile switch moved the preview since), and putting it back would
			// move the preview there and save it
			if (this._isZoomed)
			{
				this.RestoreWindowSizeAndLocation();
			}

			this._isEnteredDuringDrag = false;
			this._isCustomMouseModeActive = true;
			this._baseMousePosition = this.ReadMousePosition();
			this._isDragStarted = false;
			this._isCustomMouseResized = false;
			// Only this drag's moves count at its release: a move an earlier drag left (with grid snap off, or a drag whose
			// release never came) doesn't snap and save a later click
			this.WindowMoved = false;

			// Measured from where this preview is once the hover zoom is undone; the manager hears of it with the first move
			this._isMoveAll = moveAll;
			this._isMoveAllRaised = false;
			this._moveAllStart = this.Location;
		}

		// The pointer has left the drag rectangle around the press point
		internal static bool IsPastDragThreshold(Point press, Point pointer)
		{
			return (Math.Abs(pointer.X - press.X) > ThumbnailView.DRAG_THRESHOLD) || (Math.Abs(pointer.Y - press.Y) > ThumbnailView.DRAG_THRESHOLD);
		}

		// The ratio a resize keeps: the exact one of the monitor the previews' size was chosen for, so the Shape list still shows that
		// monitor at the new size; for a Custom shape or a size of the client's own, the size's
		private double ResizeRatio()
		{
			if (!this._config.PerClientThumbnailSize.ContainsKey(this.Title))
			{
				IReadOnlyList<PreviewShape> monitors = PreviewShapes.MonitorShapes(this.ReadMonitors(), null);
				int chosen = PreviewShapes.ChosenMonitor(this.Size, monitors, this._config.ThumbnailSizeMonitor);
				if (chosen >= 0)
				{
					return monitors[chosen].Ratio;
				}
			}

			return (this.Size.Height > 0) ? (double)this.Size.Width / this.Size.Height : 0D;
		}

		// A step of the left + right drag: the size scaled in its shape by the pointer's way since the resize began
		private void ResizeKeepingShape(Point mousePosition)
		{
			// The form's limits, where 0 is none
			Size minimum = new Size(Math.Max(1, this.MinimumSize.Width), Math.Max(1, this.MinimumSize.Height));
			Size maximum = new Size(
				this.MaximumSize.Width > 0 ? this.MaximumSize.Width : int.MaxValue,
				this.MaximumSize.Height > 0 ? this.MaximumSize.Height : int.MaxValue);
			this.Size = PreviewShapes.ScaleKeepingRatio(this._resizeStartSize, this._resizeRatio,
				mousePosition.X - this._resizeStartMouse.X, mousePosition.Y - this._resizeStartMouse.Y, minimum, maximum);
			this._baseZoomSize = this.Size;
			this._isCustomMouseResized = true;
		}

		private void ProcessCustomMouseMode(bool leftButton, bool rightButton)
		{
			Point mousePosition = this.ReadMousePosition();

			// Until the pointer has left the drag rectangle around the press point, nothing moves or resizes, the manager hears
			// nothing and WindowMoved stays false (EnterCustomMouseMode cleared it): a slipped right click (Ctrl + right click)
			// snaps, shifts and saves nothing. The press point stays the base, so the first step carries the whole offset from
			// it
			if (!this._isDragStarted)
			{
				if (!ThumbnailView.IsPastDragThreshold(this._baseMousePosition, mousePosition))
				{
					return;
				}

				this._isDragStarted = true;
			}

			int offsetX = mousePosition.X - this._baseMousePosition.X;
			int offsetY = mousePosition.Y - this._baseMousePosition.Y;
			bool isResize = leftButton && rightButton && !_config.LockThumbnailLocation;
			if (isResize && !this._isCustomMouseResized)
			{
				this._resizeStartSize = this.Size;
				this._resizeStartMouse = this._baseMousePosition;
				this._resizeRatio = this.ResizeRatio();
			}
			else if (!isResize)
			{
				// The pointer's way while nothing resizes (the left button up for a while, the lock on) is no part of the resize: it
				// goes on from where the pointer is when both buttons are down again
				this._resizeStartMouse.Offset(offsetX, offsetY);
			}

			this._baseMousePosition = mousePosition;

			if (_config.LockThumbnailLocation)
			{
				// Nothing moves, and the pointer keeps its shape (a lock turned on during the drag gives it back)
				this.ShowDragCursor(null);
			}
			else
			{
				// The pointer shows what the drag does, chosen on each move: the buttons held can change during the drag. A
				// drag that has resized stays a resize until every button is up
				this.ShowDragCursor((leftButton && rightButton) || this._isCustomMouseResized ? Cursors.SizeNWSE : Cursors.SizeAll);

				// Left + Right buttons trigger thumbnail resize, in the preview's own shape
				// Right button only trigger thumbnail movement, but not once this drag has resized: letting go of the left
				// button a frame before the right one must not turn the end of the resize into a move
				if (isResize)
				{
					this.ResizeKeepingShape(mousePosition);
				}
				else if (!this._isCustomMouseResized)
				{
					Point location = new Point(this.Location.X + offsetX, this.Location.Y + offsetY);
					if (this._isMoveAll && ((offsetX != 0) || (offsetY != 0)))
					{
						// Every preview of the layout moves by this one's offset. The manager hears of it before this one moves, so
						// the drag's first step finds every preview where it began
						MoveAllStep step = this._isMoveAllRaised ? MoveAllStep.Move : MoveAllStep.Begin;
						this._isMoveAllRaised = true;
						this.ThumbnailMoveAll?.Invoke(this.Id, new Point(location.X - this._moveAllStart.X, location.Y - this._moveAllStart.Y), step);
					}

					this.Location = location;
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
				this.ShowDragCursor(null);
				this.EndMoveAll();
				// Only a drag that resized the preview, and not with Lock preview positions on: the lock keeps the size from
				// being saved. The size flag stays for the next refresh, which repaints the preview at its new size
				if (this._isCustomMouseResized && (this._config?.LockThumbnailLocation != true))
				{
					this._isCustomMouseResized = false;
					this.ThumbnailResizeEnded?.Invoke(this.Id);
				}
			}
		}

		// The end of a drag that moved every preview (on release, or when the pointer comes back in after a release this
		// preview never got): the manager snaps them to the grid by this one's snap, keeps them on a monitor and saves them
		// all, this one included. So the single drag's snap on release is not done again (WindowMoved)
		private void EndMoveAll()
		{
			bool raised = this._isMoveAllRaised;
			this._isMoveAll = false;
			this._isMoveAllRaised = false;
			if (!raised)
			{
				return;
			}

			this.ThumbnailMoveAll?.Invoke(this.Id, new Point(this.Location.X - this._moveAllStart.X, this.Location.Y - this._moveAllStart.Y), MoveAllStep.End);
			this._baseZoomLocation = this.Location;
			this.WindowMoved = false;
		}

		// The drag cursor (null: each window's own again), on the preview form and, when its window was shown as the drag
		// began, on the overlay's parts. On the preview form also then: the overlay's see-through pixels (its
		// TransparencyKey) pass the pointer to the preview form under them
		private void ShowDragCursor(Cursor cursor)
		{
			if (this._dragCursor == cursor)
			{
				return;
			}

			if (this._dragCursor == null)
			{
				this._isDragCursorOnOverlay = this._isOverlayVisible;
			}

			this._dragCursor = cursor;
			this.Cursor = cursor;
			if (this._isDragCursorOnOverlay)
			{
				this._overlay.SetDragCursor(cursor);
			}
		}
		#endregion

		#region Custom GUI events
		// clickPoint: where the press was, on the screen (MouseDown_Handler); the right-button drags read the pointer as before
		protected virtual void MouseDownEventHandler(MouseButtons mouseButtons, Keys modifierKeys, Point clickPoint)
		{
			// A press carries only the button that went down, never both: a left press while the right button holds a drag is
			// the start of the resize (left + right), and nothing else, with or without Ctrl or Shift: it switched to the client
			// (and with Ctrl held minimized it). Only while the right button is down now, so a drag whose release never came
			// doesn't swallow a plain click (review bin 3, p06, finding 8)
			if ((mouseButtons == MouseButtons.Left) && this._isCustomMouseModeActive && ((this.ReadMouseButtons() & MouseButtons.Right) != 0))
			{
				return;
			}

			// A left click on what only the hover zoom covers (covered, when the click came in before the move off the
			// preview's own place was handled) is meant for the preview the zoom hid: it ends the zoom and does nothing else,
			// with or without Ctrl or Shift: no activation, no minimize, no cycle group change, no switch-out
			if ((mouseButtons == MouseButtons.Left) && this.IsClickOffZoomFootprint(clickPoint))
			{
				this.EndHoverOffZoomFootprint();
				return;
			}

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
					// The manager moves the border and refreshes both previews (ThumbnailManager.UpdateHighlightAfterSwitch): a switch Windows
					// refused leaves it on the client still in front
					this.ThumbnailActivated?.Invoke(this.Id, "thumbnail");
					break;
				// Every preview of the layout moves with this one. Ctrl + right button is free: the mouse-button hotkeys never take
				// the left or the right button (HotkeyText.RefusalReason), and a right button with Ctrl was a single move before
				case MouseButtons.Right when modifierKeys == Keys.Control:
					this.EnterCustomMouseMode(true);
					break;
				case MouseButtons.Right:
					this.EnterCustomMouseMode();
					break;
			}
		}
		#endregion
	}
}
