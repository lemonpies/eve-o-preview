using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Client layouts, monitor clamping, and display, power and session events
	sealed partial class ThumbnailManager
	{
		private string GetLocationKey(string viewTitle, string activeTitle)
		{
			return $"{viewTitle}::{(this._configuration.EnablePerClientThumbnailLayouts ? activeTitle : string.Empty)}";
		}

		public void ReclampAllThumbnailLocations()
		{
			// A drag of every preview (Ctrl + right button) held across a profile switch, a reload or a monitor change goes,
			// unsaved: its starts are the old layout's, and its end would save them, plus the offset, into the new one
			this.ClearMoveAll();
			// Before the events go off: the zoom's end turns them on
			this.UnzoomAll(null);
			this.DropQueuedSnap();
			this._clampedThumbnailLocations.Clear();
			this.DisableViewEvents();
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;
				if (this.IsManageableThumbnail(view))
				{
					Size size = this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize);
					Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
					Point clamped = this.GetClampedThumbnailLocation(savedLocation, size);
					this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
					view.ThumbnailLocation = clamped;
					view.ThumbnailSize = size;
					// The picture and the overlay follow now, not at the next refresh. A hidden preview waits for its Show: a
					// refresh would show its overlay
					if (view.IsActive)
					{
						view.Refresh(false);
					}
				}
			}
			this.EnableViewEvents();
		}

		// The cached places of this client's preview, and of the previews while it is in front, are read from the profile again
		public void ForgetCachedThumbnailLocations(string title)
		{
			// A key is "preview::client in front" (GetLocationKey)
			foreach (string key in this._clampedThumbnailLocations.Keys
				.Where(key => key.StartsWith(title + "::", StringComparison.Ordinal) || key.EndsWith("::" + title, StringComparison.Ordinal)).ToList())
			{
				this._clampedThumbnailLocations.Remove(key);
			}
		}

		private void OnDisplaySettingsChanged(object sender, EventArgs e)
		{
			this._platform.Post(this.ReclampAllThumbnailLocations);
			this._platform.Post(this.RequestFullRefresh);
		}

		// Raised on the thread of the framework's hidden window (WM_POWERBROADCAST: PBT_APMRESUMEAUTOMATIC and
		// PBT_APMRESUMESUSPEND are both Resume): the previews may be blank after a sleep
		private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
		{
			if (e.Mode == Microsoft.Win32.PowerModes.Resume)
			{
				this._platform.Post(this.RequestFullRefresh);
			}
		}

		// Raised on that thread too (WM_WTSSESSION_CHANGE): the previews may be blank after the desktop comes back
		private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
		{
			switch (e.Reason)
			{
				case Microsoft.Win32.SessionSwitchReason.SessionUnlock:
				case Microsoft.Win32.SessionSwitchReason.SessionLogon:
				case Microsoft.Win32.SessionSwitchReason.ConsoleConnect:
				case Microsoft.Win32.SessionSwitchReason.RemoteConnect:
					this._platform.Post(this.RequestFullRefresh);
					break;
			}
		}

		// The next thumbnail refresh takes new DWM thumbnails for every preview, and once more shortly after (see
		// ForcedRefreshSchedule). Also what a preview's window asks for on WM_DWMCOMPOSITIONCHANGED
		public void RequestFullRefresh()
		{
			this._forcedRefresh.RequestRecovery();
		}

		// size is the preview's picture (ThumbnailSize); with frames on its window is larger (PreviewFrameSize), and the
		// window is what is kept on a monitor, as the placement counts it (review bin 3, p06, finding 1). A window wholly on
		// the monitors stays where it is saved, over the taskbar too; one off them goes inside its nearest work area
		private Point GetClampedThumbnailLocation(Point savedLocation, Size size)
		{
			Rectangle window = new Rectangle(savedLocation, size + this.PreviewFrameSize());
			Rectangle workArea = this._windowManager.GetNearestWorkArea(window);
			return MonitorClamping.KeepPreviewOnMonitor(window, this._windowManager.GetAllMonitorBounds(), workArea);
		}

		// The place a client's saved layout was clamped to (GetEffectiveClientLayout), by its title, while the saved place is
		// off every monitor: a client still at it is not recorded (RecordClientLayout), so the saved place comes back with its
		// monitor, as a preview's does (review matrix bin 2, p01)
		private readonly Dictionary<string, ClientLayout> _clampedClientLayouts = new Dictionary<string, ClientLayout>(StringComparer.Ordinal);

		private ClientLayout GetEffectiveClientLayout(string title)
		{
			ClientLayout layout = this._configuration.GetClientLayout(title);
			// A layout of no size (a hand-edited or damaged profile) is none: applied, it would shrink the client to nothing
			if ((layout == null) || (layout.Width <= 0) || (layout.Height <= 0))
			{
				this._clampedClientLayouts.Remove(title);
				return null;
			}

			// A client's visible part is counted over every monitor, so a window that spans several monitors is left as it is
			// (the nearest monitor alone would see only a part of it and shrink it)
			var (_, workArea) = this._windowManager.GetNearestMonitor(new Rectangle(layout.X, layout.Y, layout.Width, layout.Height));
			Rectangle clamped = MonitorClamping.EnsureClientLayoutOnMonitor(
				new Rectangle(layout.X, layout.Y, layout.Width, layout.Height),
				this._windowManager.GetAllMonitorBounds(),
				workArea);

			if (clamped.X == layout.X && clamped.Y == layout.Y && clamped.Width == layout.Width && clamped.Height == layout.Height)
			{
				this._clampedClientLayouts.Remove(title);
				return layout;
			}

			ClientLayout effective = new ClientLayout(clamped.X, clamped.Y, clamped.Width, clamped.Height, layout.IsMaximized);
			this._clampedClientLayouts[title] = effective;
			return effective;
		}

		// A client's place, recorded as its layout: not while it is still at the place its saved layout was clamped to
		// (_clampedClientLayouts), which would write the clamp over the saved place. A place of the user's own is recorded,
		// and the clamp forgotten, so a later move back onto the clamped place is recorded too
		private void RecordClientLayout(string title, ClientLayout layout)
		{
			if (this._clampedClientLayouts.TryGetValue(title, out ClientLayout clamped))
			{
				if ((clamped.X == layout.X) && (clamped.Y == layout.Y) && (clamped.Width == layout.Width) && (clamped.Height == layout.Height)
					&& (clamped.IsMaximized == layout.IsMaximized))
				{
					return;
				}
				this._clampedClientLayouts.Remove(title);
			}

			this._configuration.SetClientLayout(title, layout);
		}

		private void ApplyClientLayout(IThumbnailView view)
		{
			IntPtr clientHandle = view.Id;
			string clientTitle = view.Title;

			if (!this._configuration.EnableClientLayoutTracking)
			{
				return;
			}

			// No need to apply layout for not yet logged-in clients
			if (clientTitle == ThumbnailManager.DEFAULT_CLIENT_TITLE)
			{
				return;
			}

			// Window positions are for EVE clients only (see UpdateClientLayouts), and for another program's window whose
			// entry asks for it (see RestoresPosition), applied only when the window appears
			if (this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
			{
				return;
			}

			ClientLayout clientLayout = this.GetEffectiveClientLayout(clientTitle);

			if (clientLayout == null)
			{
				return;
			}

			view.Title = clientTitle;
			view.SetHighlight(true); // force set of colour
			this.EnqueueOrApplyClientLayout(view, clientLayout);
		}
		public void ApplyAllCoreAffinities()
		{
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				this.ApplyCoreAffinity(entry.Value);
			}
		}
		// After a profile switch or a reset (the only caller): the profile's client layouts, with "Track client locations"
		// on. A switch can come from a profile hotkey mid-fight, so no client is restored, activated or minimized for it.
		// This used to bring every client to the front in turn and then activate the one in front again,
		// even with tracking off, when there is nothing to apply.
		public void ApplyAllClientLayouts()
		{
			// The profile's own priority class for EVE-O first (C4)
			this.ApplyEveOPriority();
			// The profile's other programs' settings first: their windows' names (and so their layouts) may change
			this.RefreshOtherPrograms();
			this.ReclampAllThumbnailLocations();

			this._layoutsPending.Clear();
			this._layoutShowTries.Clear();
			this._layoutMoveFrom.Clear();
			this._clampedClientLayouts.Clear();

			// The new profile's highlight width and style on the client in front (a refresh only sets them when it changes)
			this.GetActiveClient()?.SetHighlight(true);

			if (!this._configuration.EnableClientLayoutTracking)
			{
				return;
			}

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				this.ApplyClientLayoutInPlace(entry.Value);
			}
		}

		// A client's layout, as it is. A minimized client gets its place for its next restore and stays minimized. A client
		// that is up is moved (not activated). Left pending (_layoutsPending) instead:
		// - a client whose maximized state, or maximized monitor, differs from the layout: maximizing or un-maximizing it
		//   would activate it
		// - the client in front while still minimized: its restore is in flight (a cycle key just before the profile
		//   hotkey), and setting its placement minimized could minimize it again as the restore is carried out
		// - a client the move to its place is posted to: a busy client carries it out late, and until it has, a pick would
		//   record its old place over the layout (issue #364)
		private void ApplyClientLayoutInPlace(IThumbnailView view)
		{
			if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsOtherProgramWindow(view))
			{
				return;
			}

			ClientLayout clientLayout = this.GetEffectiveClientLayout(view.Title);
			if (clientLayout == null)
			{
				return;
			}

			this.EnqueueOrApplyClientLayout(view, clientLayout);
		}

		private void EnqueueOrApplyClientLayout(IThumbnailView view, ClientLayout clientLayout)
		{
			// A client the prewarm restored ahead (or keeps in its grace period) may be busy with its first frame, or have
			// its restore still in flight: pending, like the client in front below
			if (this.IsKeptByPrewarm(view.Id))
			{
				this._layoutsPending.Add(view.Title);
				return;
			}

			if (this._windowManager.IsWindowMinimized(view.Id))
			{
				if (view.Id == this._activeClient.Handle)
				{
					this._layoutsPending.Add(view.Title);
					return;
				}
				this._windowManager.SetRestoredPlacement(view.Id, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height, clientLayout.IsMaximized);
				return;
			}

			if (clientLayout.IsMaximized || this._windowManager.IsWindowMaximized(view.Id))
			{
				if (!this.MatchesLayout(view.Id, clientLayout))
				{
					this._layoutsPending.Add(view.Title);
				}
				return;
			}

			var position = this._windowManager.GetWindowPosition(view.Id);
			if ((position.Left != clientLayout.X) || (position.Top != clientLayout.Y)
				|| (position.Right - position.Left != clientLayout.Width) || (position.Bottom - position.Top != clientLayout.Height))
			{
				this._windowManager.MoveWindowNoActivateAsync(view.Id, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height);
				this._layoutsPending.Add(view.Title);
				this._layoutMoveFrom[view.Title] = position;
			}
		}

		// A window a move to its layout was posted to (ApplyClientLayoutInPlace) that has left the place it was at then: the
		// move landed, or the window was moved since. What it is at is recorded as usual
		private bool LayoutMoveSettled(IntPtr handle, string title)
		{
			return this._layoutMoveFrom.TryGetValue(title, out var from) && !this._windowManager.IsWindowMinimized(handle)
				&& (this._windowManager.GetWindowPosition(handle) != from);
		}

		// A window as the layout has it: maximized on the layout's monitor, or normal at the layout's place
		private bool MatchesLayout(IntPtr handle, ClientLayout clientLayout)
		{
			bool maximized = this._windowManager.IsWindowMaximized(handle);
			if (maximized != clientLayout.IsMaximized)
			{
				return false;
			}

			if (maximized)
			{
				return this._windowManager.IsOnMonitorOf(handle, new System.Drawing.Rectangle(clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height));
			}

			var position = this._windowManager.GetWindowPosition(handle);
			return (position.Left == clientLayout.X) && (position.Top == clientLayout.Y)
				&& (position.Right - position.Left == clientLayout.Width) && (position.Bottom - position.Top == clientLayout.Height);
		}

		private void UpdateClientLayouts(IntPtr showTarget)
		{
			if (!this._configuration.EnableClientLayoutTracking)
			{
				return;
			}

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;

				// No need to save layout for not yet logged-in clients: nor for a logged-off one, which goes by its character
				if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.ShowsLoginTitle(view))
				{
					continue;
				}

				// Nor for another program's window (such as a browser): its title changes with every tab or page, and each
				// pick recorded it under whatever title it had, keys never read again. Its position isn't applied either
				// (ApplyClientLayout, ApplyClientLayoutInPlace), so it stays where the player puts it. Except a window
				// bound to an entry with "Restore this window's position" on: recorded under the entry's name
				if (this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
				{
					continue;
				}

				// A layout a profile switch left pending is not recorded over. It is dropped (and the window recorded as
				// usual) once the window matches it, or when there is no layout left to keep. Until then:
				// - minimized and not in front: its place for the next restore is set (SetRestoredPlacement), with no
				//   activation, and it is dropped
				// - minimized and in front: its restore may still be in flight; it waits
				// - up, and just picked while up (showTarget): the layout is shown on it (ShowPlaced; activating it
				//   again changes nothing then), at most LAYOUT_SHOW_TRIES times, then given up
				// - up otherwise: it waits (a client picked while minimized may be busy with its first frame, and a
				//   placement posted to it could be carried out after the player has moved on)
				if (this._layoutsPending.Contains(view.Title))
				{
					ClientLayout pending = this.GetEffectiveClientLayout(view.Title);
					bool minimized = this._windowManager.IsWindowMinimized(view.Id);
					bool inFront = view.Id == this._activeClient.Handle;
					bool showHere = inFront && (view.Id == showTarget);
					if ((pending != null) && minimized && !inFront && !this.IsKeptByPrewarm(view.Id))
					{
						this._windowManager.SetRestoredPlacement(view.Id, pending.X, pending.Y, pending.Width, pending.Height, pending.IsMaximized);
						this._layoutsPending.Remove(view.Title);
						this._layoutMoveFrom.Remove(view.Title);
						continue;
					}
					// A posted move is waited for (not shown again: it is on its way) while the window is where it was
					bool movePosted = this._layoutMoveFrom.ContainsKey(view.Title);
					if ((pending != null) && !this.LayoutMoveSettled(view.Id, view.Title) && (minimized || !this.MatchesLayout(view.Id, pending)))
					{
						if (!minimized && showHere && !movePosted)
						{
							this._layoutShowTries.TryGetValue(view.Title, out int tries);
							if (tries < ThumbnailManager.LAYOUT_SHOW_TRIES)
							{
								this._windowManager.ShowPlaced(view.Id, pending.X, pending.Y, pending.Width, pending.Height, pending.IsMaximized);
								this._layoutShowTries[view.Title] = tries + 1;
								continue;
							}
							// Given up (EVE may keep the window from that size): recorded as it is from now on
						}
						else
						{
							continue;
						}
					}
					this._layoutsPending.Remove(view.Title);
					this._layoutShowTries.Remove(view.Title);
					this._layoutMoveFrom.Remove(view.Title);
				}

				(int Left, int Top, int Right, int Bottom) position = this._windowManager.GetWindowPosition(view.Id);
				int width = Math.Abs(position.Right - position.Left);
				int height = Math.Abs(position.Bottom - position.Top);

				var isMaximized = this._windowManager.IsWindowMaximized(view.Id);

				if (!(isMaximized || this.IsValidWindowPosition(position.Left, position.Top, width, height)))
				{
					continue;
				}

				this.RecordClientLayout(view.Title, new ClientLayout(position.Left, position.Top, width, height, isMaximized));
			}
		}

		private void SaveForegroundClientLayout(IntPtr handle, string title)
		{
			if (!this._configuration.EnableClientLayoutTracking)
			{
				return;
			}

			if (string.IsNullOrEmpty(title) || (title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || (handle == IntPtr.Zero))
			{
				return;
			}

			if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) && this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
			{
				return;
			}

			// Only while logged in: a logged-off window that goes by its character is at the character selection screen
			if (view != null && this.ShowsLoginTitle(view))
			{
				return;
			}

			if (this._layoutsPending.Contains(title))
			{
				ClientLayout pending = this._configuration.GetClientLayout(title);
				if (pending != null && !this.MatchesLayout(handle, pending) && !this.LayoutMoveSettled(handle, title))
				{
					return;
				}
				this._layoutsPending.Remove(title);
				this._layoutShowTries.Remove(title);
				this._layoutMoveFrom.Remove(title);
			}

			if (this._windowManager.GetWindowPlacement(handle, out var position, out bool isMaximized))
			{
				// A window that is up and not maximized is recorded where it is, by its window rectangle as UpdateClientLayouts
				// and MatchesLayout read it: for a snapped window the placement still holds the place from before the snap. A
				// minimized one keeps the placement's restore place, the only place it has
				if (!isMaximized && !this._windowManager.IsWindowMinimized(handle))
				{
					position = this._windowManager.GetWindowPosition(handle);
				}

				int width = Math.Abs(position.Right - position.Left);
				int height = Math.Abs(position.Bottom - position.Top);

				if (isMaximized || this.IsValidWindowPosition(position.Left, position.Top, width, height))
				{
					this.RecordClientLayout(title, new ClientLayout(position.Left, position.Top, width, height, isMaximized));
				}
			}
		}

	}
}
