using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Thumbnail preview refresh, sizes, frames, cycle-group toggle, move, zoom, snap and positions (the resize: ThumbnailManager.Resize.cs)
	sealed partial class ThumbnailManager
	{
		// timerTick: a refresh that counts as one tick of the hide-previews delay: the refresh timer's own, and the hide-all
		// hotkey's (it counted one before, and keeps its timing). The incidental refreshes in between (a prewarm handover
		// or steal, a hover ending, a pick, the cycle group toggle, ...) leave the count as it is.
		private void RefreshThumbnails(bool timerTick = false)
		{
			// The hovered thumbnail was hidden or closed: its mouse-leave may never arrive, and until the hover effect
			// ends no thumbnail is moved or resized
			if ((this._hoveredThumbnail != IntPtr.Zero) && !(this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView hoveredView) && hoveredView.IsActive))
			{
				this.EndHoverEffect();
			}

			// No preview stays zoomed beyond the hover (and none at all with the zoom setting off)
			if (!this._configuration.ThumbnailZoomEnabled || (this._hoveredThumbnail == IntPtr.Zero))
			{
				this.UnzoomAll(null);
			}
			else if (this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView keptView))
			{
				this.UnzoomAll(keptView);
			}

			// The same for a drag of every preview: its dragged preview was hidden or closed, so its end may never arrive, and
			// until the drag ends the layout's places are not put back (below). The drag is dropped, nothing of it is saved, and
			// the previews go back to the layout's places
			if ((this._moveAllDragged != IntPtr.Zero) && !(this._thumbnailViews.TryGetValue(this._moveAllDragged, out IThumbnailView draggedView) && draggedView.IsActive))
			{
				this.ClearMoveAll();
			}

			// And for a resize drag: its preview was hidden or closed, or the lock turned on, so its end may never arrive
			this.DropVanishedResizeDrag();

			IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();

			// The foreground window can be NULL in certain circumstances, such as when a window is losing activation.
			// It is safer to just skip this refresh round than to do something while the system state is undefined
			if (foregroundWindowHandle == IntPtr.Zero)
			{
				return;
			}

			// Check if the foreground window handle is one of the known handles for client windows or their thumbnails
			bool isClientWindow = this.IsClientWindowActive(foregroundWindowHandle);
			bool isOwnWindow = this.IsOwnWindow(foregroundWindowHandle);

			if ((foregroundWindowHandle != this._activeClient.Handle) && !this._thumbnailViews.ContainsKey(foregroundWindowHandle) && !isClientWindow)
			{
				// Not EVE-O's own window (its settings, its dialogs): that is not another program (see CheckPreviewLayers)
				this._outsideWasInFront |= !isOwnWindow;
			}
			this.NoteSwitchOutTarget(foregroundWindowHandle);

			this.FollowForeground(foregroundWindowHandle);
			this.NoteEveOrOwnFocus(foregroundWindowHandle, isClientWindow, isOwnWindow);

			bool hideAllThumbnails = (this._configuration.HideThumbnailsOnLostFocus && !(isClientWindow || isOwnWindow)) || _hideAllPreviews;

			// Wait for some time before hiding all previews: ThumbnailLimits.HideThumbnailsDelayFixed refresh timer ticks
			if (hideAllThumbnails)
			{
				if (timerTick)
				{
					this._hideThumbnailsDelay--;
				}

				if (this._hideThumbnailsDelay > 0)
				{
					hideAllThumbnails = false; // Postpone the 'hide all' operation
				}
				else
				{
					this._hideThumbnailsDelay = 0; // Stop the counter
				}
			}
			else
			{
				this._hideThumbnailsDelay = ThumbnailLimits.HideThumbnailsDelayFixed; // Reset the counter
			}

			this.RequestRefreshForChangedClients();
			bool forceRefresh = this._forcedRefresh.IsDue(this._clock.Milliseconds);

			this.DisableViewEvents();

			// Snap thumbnail
			// Not while one is highlighted, except its own move (a drag's), which restarts its hover around the snap
			if (this.TryDequeueLocationChange(this._hoveredThumbnail, out var locationChange))
			{
				if ((locationChange.ActiveClient == this._activeClient.Title) && this._thumbnailViews.TryGetValue(locationChange.Handle, out var view))
				{
					IntPtr hovered = this._hoveredThumbnail;
					this.EndHoverEffect();
					// The hover's end (zoom out) turned the events on: the snap sets the place with them off, or it queues itself again
					this.DisableViewEvents();
					this.SnapThumbnailView(view);
					this.ThumbnailViewFocused(hovered);
					this.DisableViewEvents();

					this.RaiseThumbnailLocationUpdatedNotification(view.Title);
				}
				else
				{
					this.RaiseThumbnailLocationUpdatedNotification(locationChange.Title);
				}
			}

			// Where the previews stand against the client in front, read once for all of them (see CheckPreviewLayers)
			this.BeginPreviewLayerLook(foregroundWindowHandle, isClientWindow || isOwnWindow);

			// Hide, show, resize and move - update ZoomAnchor setting
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;
				// update ZoomAnchor regardless
				view.ClientZoomAnchor = this._configuration.GetZoomAnchor(view.Title, this._configuration.ThumbnailZoomAnchor);
				(view as IGameLogPreview)?.KeepFocusMarkers();

				bool isDisabled = this._configuration.IsThumbnailDisabled(view.Title);

				// Another program's window bound to an entry while another tab is in front: the entry's choice (a
				// placeholder by default, the window, or no preview). An entry whose preview is hidden stays hidden,
				// never a placeholder (see WindowIdentity.PreviewOf)
				EntryPreview entryPreview = EntryPreview.Live;
				if (this._otherWindows.TryGetValue(view.Id, out OtherWindow other))
				{
					entryPreview = WindowIdentity.PreviewOf(isDisabled, other.Name.OtherTabInFront, other.Name.Background);
					view.SetPlaceholder(entryPreview == EntryPreview.Placeholder);
				}

				if (hideAllThumbnails || isDisabled || (entryPreview == EntryPreview.Hidden))
				{
					if (view.IsActive)
					{
						view.Hide();
					}
					continue;
				}

				if (this._configuration.HideActiveClientThumbnail && (view.Id == this._activeClient.Handle) && this.ActiveClientUpOrComingUp(view.Id))
				{
					if (view.IsActive)
					{
						view.Hide();
					}
					continue;
				}

				// Only a login screen that goes by "EVE": a logged-off window that keeps its character (KeepCharacterAfterLogOff)
				// keeps its preview, while one never logged in, or any login screen with that setting off, follows the setting
				if (this._configuration.HideLoginClientThumbnail && (view.Title == DEFAULT_CLIENT_TITLE) && this.ShowsLoginTitle(view))
				{
					if (view.IsActive)
					{
						view.Hide();
					}
					continue;
				}

				// No need to update Thumbnails while one of them is highlighted
				if (this._hoveredThumbnail == IntPtr.Zero)
				{
					// Nor the size and place of a preview the player is resizing, even if the hover ended during the drag: its
					// per-client size is saved only at the drag's end, so the saved one would put the drag back
					if (entry.Key != this._resizeDragged)
					{
						// Everyone's size without one of its own, not the preview's: a per-client size taken out of the profile
						// (a reset, a reload, a character file) would otherwise stay on the open preview
						Size size = this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize);
						// Do not even move thumbnails with default caption. Nor while a drag moves every preview (ThumbnailViewMoveAll),
						// even if the hover ended during it: its places are saved only at its end, so the layout's places would put
						// the drag back
						if (this.IsManageableThumbnail(view) && (this._moveAllDragged == IntPtr.Zero))
						{
							view.ThumbnailLocation = this.ClampedLayoutLocation(view, size);
						}
						view.ThumbnailSize = size;
					}

					view.SetOpacity(this._configuration.GetThumbnailOpacity(view.Title));
					view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);
				}

				view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;

				view.SetHighlight(
					this._configuration.EnableActiveClientHighlight && (view.Id == this._activeClient.Handle) && this._configuration.IsHighlightShown(view.Title),
					this._configuration.ActiveClientHighlightThickness,
					this._configuration.ActiveClientHighlightDashStyle);

				if (!view.IsActive)
				{
					view.Show();
				}
				else
				{
					view.Refresh(forceRefresh || this._refreshForcedFor.Contains(entry.Key));
				}

				// Still on top, shown and not cloaked? (see CheckPreviewLayers)
				this.CheckPreviewLayer(view, "tick");

			}

			this._refreshForcedFor.Clear();
			this.EnableViewEvents();

			this.RefreshNextBoost();
			this.RestoreReleasedCoreAffinities();
		}

		// Hide preview of active EVE client hides it while the client is up, or while the restore of its switch is still to come
		// (its activation pending, the steal guard's own restore, a refused switch's restore), so a switch to a minimized client
		// shows no flash of its preview. Minimized otherwise (Minimize all, its own button, the taskbar), its preview is shown: it
		// is the way back to the client. Before, Minimize all left that client with no preview (review matrix bin 3, p02)
		private bool ActiveClientUpOrComingUp(IntPtr handle)
		{
			if (!this._windowManager.IsWindowMinimized(handle) || (this._activationPending.IsPending && (this._activationPending.Handle == handle))
				|| this._prewarmSteal.AwaitsOwnRestore(handle))
			{
				return true;
			}
#if !LINUX
			return this._refusedTarget == handle;
#else
			return false;
#endif
		}

		// A window that came up from minimized, or whose size changed, may show a new picture the preview's DWM thumbnail
		// doesn't follow: its own preview is refreshed by force at this refresh, not left to the regular forced one (see
		// ClientLook). Only its own: the other previews' thumbnails are of other windows, and a forced refresh of all of them
		// holds the UI thread for tens of ms, on most refreshes while clients are cycled through minimized, which also pushed
		// the lazy minimize's round (the refresh timer's, after the refresh) later. Reads each window's state and rect, as the
		// rest of EVE-O does
		private void RequestRefreshForChangedClients()
		{
			if (this._clientLooks.Count > this._thumbnailViews.Count)
			{
				foreach (IntPtr gone in this._clientLooks.Keys.Where(h => !this._thumbnailViews.ContainsKey(h)).ToList())
				{
					this._clientLooks.Remove(gone);
				}
			}

			foreach (IntPtr handle in this._thumbnailViews.Keys)
			{
				bool minimized = this._windowManager.IsWindowMinimized(handle);
				var position = this._windowManager.GetWindowPosition(handle);
				var look = new ClientLook(minimized, position.Right - position.Left, position.Bottom - position.Top);

				ClientLook? previous = this._clientLooks.TryGetValue(handle, out ClientLook known) ? known : (ClientLook?)null;
				if (look.ChangedSince(previous))
				{
					this._refreshForcedFor.Add(handle);
				}

				this._clientLooks[handle] = look;
			}
		}

		public void UpdateThumbnailsSize()
		{
			// The configured size is applied to the previews' own places, not to zoomed windows
			this.UnzoomAll(null);
			this.SetThumbnailsSize(this._configuration.ThumbnailSize);
		}
		public void UpdateCycleGroupIndicator()
		{
			this.DisableViewEvents();
			this.InvalidatePredictionsCache();

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				this.ApplyExclusion(entry.Value, entry.Value.Title, "settings changed");
				this.ShowCycleGroupIndicator(entry.Value);
				entry.Value.Refresh(false);
			}

			this.EnableViewEvents();
		}

		// The cycle group mark on a preview: shown while the client is left out of its cycle group and the mark is on (CycleGroupIndicatorEnabled),
		// as a symbol of the status markers' row
		private void ShowCycleGroupIndicator(IThumbnailView view)
		{
			view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup && this._configuration.CycleGroupIndicatorEnabled);
		}

		private void SetThumbnailsSize(Size size)
		{
			this.DisableViewEvents();

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				if (!this._configuration.PerClientThumbnailSize.ContainsKey(entry.Value.Title))
				{
					entry.Value.ThumbnailSize = size;
					entry.Value.Refresh(false);
				}
			}

			this.EnableViewEvents();
		}

		public void UpdateThumbnailFrames()
		{
			// Zoom settings may have changed (this runs at each settings apply): a zoom that no longer applies ends at once
			this.UnzoomAll(null);
			this.DisableViewEvents();

			if (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.DoNothing)
			{
				this.AskAllCaptionBarsBack();
			}

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				entry.Value.SetFrames(this._configuration.ShowThumbnailFrames);
				entry.Value.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
				ApplyCaptionBar(entry.Value);
				entry.Value.SetPreventPreviews();
				// The names and labels may have changed too (a profile switch, a reload of the profile file)
				entry.Value.SetOverlayLabel();
			}

			this.GetActiveClient()?.SetHighlight(true);

			// The priority boost settings may have changed: the clients get, or lose, their CPU class at once
			this.UpdatePriorityBoost();

			this.EnableViewEvents();
		}

		private void EnableViewEvents()
		{
			this._ignoreViewEvents = false;
		}

		private void DisableViewEvents()
		{
			this._ignoreViewEvents = true;
		}

		private async void ThumbnailToggleCycleGroup(IntPtr id)
		{
			var view = GetClientByPointer(id);
			if (view != null)
			{
				view.IsExcludedFromCycleGroup = !view.IsExcludedFromCycleGroup;
				this.InvalidatePredictionsCache();
				this.ShowCycleGroupIndicator(view);

				bool isLoginScreen = (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE);
				if (isLoginScreen)
				{
					if (this._configuration.ExcludeLoginScreensTogether)
					{
						if (this._configuration.CycleGroupExclusions == null)
						{
							this._configuration.CycleGroupExclusions = new Dictionary<string, bool>();
						}
						this._configuration.CycleGroupExclusions[view.Title] = view.IsExcludedFromCycleGroup;

						foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
						{
							if (entry.Value.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
							{
								entry.Value.IsExcludedFromCycleGroup = view.IsExcludedFromCycleGroup;
								this.ShowCycleGroupIndicator(entry.Value);
							}
						}

						this.WriteExclusionToggled(view, "every login screen, kept in the profile");
						await this._mediator.Send(new SaveConfiguration());
					}
					else
					{
						this.WriteExclusionToggled(view, "this login screen only, not kept (Exclude login screens together is off)");
					}
				}
				else if (!this.IsSharedView(view))
				{
					if (this._configuration.CycleGroupExclusions == null)
					{
						this._configuration.CycleGroupExclusions = new Dictionary<string, bool>();
					}
					this._configuration.CycleGroupExclusions[view.Title] = view.IsExcludedFromCycleGroup;
					this.WriteExclusionToggled(view, "kept in the profile");
					await this._mediator.Send(new SaveConfiguration());
				}
				else
				{
					this.WriteExclusionToggled(view, "a shared name, not kept");
				}
			}
			RefreshThumbnails();
		}

		private void ThumbnailViewMoved(IntPtr id)
		{
			if (this._ignoreViewEvents)
			{
				return;
			}

			IThumbnailView view = this._thumbnailViews[id];

			// A zoomed preview's place is the hover's, never saved
			if (view.IsZoomed)
			{
				return;
			}

			// A preview under a program's shared name has no place in the layout to go back to: with the lock on too, it stays
			// where it is moved, unsaved, as without the lock
			if (this._configuration.LockThumbnailLocation && !this.IsSharedView(view))
			{
				// A login screen's: back to its own spot of the login screens' strip (under "EVE" every one went to one spot)
				Point clamped = (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
					? this.LoginSpotOf(view)
					: this.ClampedLayoutLocation(view, view.ThumbnailSize);

				this.DisableViewEvents();
				view.ThumbnailLocation = clamped;
				this.EnableViewEvents();
				view.Refresh(false);
				return;
			}

			// A login screen's preview dragged off its spot of the strip lets it go: it stands where it is dropped, unsaved
			this._loginSpots.Remove(view.Id);
			view.Refresh(false);
			this.EnqueueLocationChange(view);
		}

		// Where the layout has a preview (with per-client layouts, the layout of the client in front): its saved place, kept on
		// a monitor, read once and kept until it is saved again or the layout or the monitors change (_clampedThumbnailLocations)
		private Point ClampedLayoutLocation(IThumbnailView view, Size size)
		{
			string locationKey = this.GetLocationKey(view.Title, this._activeClient.Title);
			if (!this._clampedThumbnailLocations.TryGetValue(locationKey, out Point clamped))
			{
				Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
				clamped = this.GetClampedThumbnailLocation(savedLocation, size);
				this._clampedThumbnailLocations[locationKey] = clamped;
			}

			return clamped;
		}

		// A Ctrl + right-button drag on a preview (ThumbnailView.MouseDownEventHandler) moves every preview of the layout by
		// the dragged one's offset, so they keep their arrangement: the previews the layout places (IsManageableThumbnail),
		// shown or hidden (a preview hidden for now, such as the client in front's or one with Hide preview, keeps its place in
		// the layout too), and the dragged one, whatever it is. A login screen's or a shared name's preview that isn't dragged
		// stays: no layout places it. The preview dragged (Zero: none), where each of them began, when the others last
		// followed, and the client in front when the drag began (with per-client layouts, the layout the drag moves)
		private IntPtr _moveAllDragged;
		private readonly Dictionary<IntPtr, Point> _moveAllStarts = new Dictionary<IntPtr, Point>();
		private long _moveAllStepMs;
		private string _moveAllFront;

		private async void ThumbnailViewMoveAll(IntPtr id, Point offset, MoveAllStep step)
		{
			if (step == MoveAllStep.Begin)
			{
				this.ClearMoveAll();

				// "Lock preview positions" holds every preview where it is, as it holds a single drag (the view moves none
				// while it is on)
				if (this._configuration.LockThumbnailLocation || !this._thumbnailViews.ContainsKey(id))
				{
					return;
				}

				this.BeginMoveAll(id);

				// The single move the undone hover zoom queued for the dragged preview goes with the drag from its start: if the
				// hover ends during the drag, the refresh would take it and dock the dragged preview alone and save it there
				// mid-drag, a place a drag put back would leave saved (see ClearMoveAll)
				this.DropLocationChange(id);
			}
			else if ((this._moveAllDragged == IntPtr.Zero) || (id != this._moveAllDragged))
			{
				return;
			}

			// The lock turned on during the drag: every preview goes back to where it began, and nothing is saved
			if (this._configuration.LockThumbnailLocation)
			{
				this.PlaceMoveAll(Point.Empty, true, false);
				this.ClearMoveAll();
				return;
			}

			if (step != MoveAllStep.End)
			{
				// The others follow in steps, the first one at once (the dragged one follows the pointer by itself)
				long now = this._clock.Milliseconds;
				if ((step == MoveAllStep.Move) && ((now - this._moveAllStepMs) < PreviewMoveAll.STEP_MS))
				{
					return;
				}

				this._moveAllStepMs = now;
				this.PlaceMoveAll(offset, false, false);
				return;
			}

			// With a layout for each client in front, another client came to the front during the drag (a client or cycle
			// hotkey pressed while the button was held): the drag began in the other client's layout and would be saved into
			// this one's, so every preview goes back to where it began and nothing is saved, as with the lock. The refresh then
			// places them in the layout of the client in front now. Without per-client layouts every client has the one layout
			if (this._configuration.EnablePerClientThumbnailLayouts && (this._activeClient.Title != this._moveAllFront))
			{
				this.PlaceMoveAll(Point.Empty, true, false);
				this.ClearMoveAll();
				return;
			}

			// The end: the dragged preview's grid snap and clamp make the offset of all of them (PreviewMoveAll.FinalOffset),
			// and each is saved as a single move saves it, in the layout of the client in front
			Point finalOffset = offset;
			if (this._thumbnailViews.TryGetValue(id, out IThumbnailView dragged))
			{
				finalOffset = PreviewMoveAll.FinalOffset(new Rectangle(this._moveAllStarts[id], dragged.ThumbnailSize), offset,
					this._configuration.ThumbnailSnapToGrid, ThumbnailLimits.SnapToGridDistanceX, ThumbnailLimits.SnapToGridDistanceY,
					this._windowManager.GetAllMonitorBounds(), this._windowManager.GetNearestWorkArea);
			}

			this.PlaceMoveAll(finalOffset, true, true);
			// A login screen's preview dragged with the others lets its spot of the strip go, as a single drag does
			// (ThumbnailViewMoved, which this drag's moves never reach): it stands where it is dropped, unsaved (review,
			// finding 2)
			this._loginSpots.Remove(id);
			this.ClearMoveAll();
			await this._mediator.Send(new SaveConfiguration());
		}

		// Where each preview of the drag begins: the dragged one where it is, a shown one where it is, and a hidden one where
		// the layout has it (where the refresh puts it when it is shown again)
		private void BeginMoveAll(IntPtr id)
		{
			this._moveAllDragged = id;
			this._moveAllFront = this._activeClient.Title;
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;
				if (entry.Key == id)
				{
					this._moveAllStarts[entry.Key] = view.ThumbnailLocation;
				}
				else if (this.IsManageableThumbnail(view))
				{
					this._moveAllStarts[entry.Key] = view.IsActive
						? view.ThumbnailLocation
						: this.ClampedLayoutLocation(view, this._configuration.GetThumbnailSize(view.Title, this._configuration.ThumbnailSize));
				}
			}
		}

		// The drag's previews to where they began plus the offset, without the view events of a single move. The dragged one
		// only with includeDragged (until the end it follows the pointer by itself), and a hidden one only at the end (final),
		// when each is also kept on a monitor (PreviewMoveAll.Place) and saved. A preview closed during the drag is left out
		private void PlaceMoveAll(Point offset, bool includeDragged, bool final)
		{
			IReadOnlyList<Rectangle> monitors = final ? this._windowManager.GetAllMonitorBounds() : null;
			string activeClientTitle = this._activeClient.Title;

			this.DisableViewEvents();
			foreach (KeyValuePair<IntPtr, Point> start in this._moveAllStarts)
			{
				if (!this._thumbnailViews.TryGetValue(start.Key, out IThumbnailView view))
				{
					continue;
				}

				bool isDragged = (start.Key == this._moveAllDragged);
				if ((isDragged && !includeDragged) || (!final && !view.IsActive))
				{
					continue;
				}

				view.ThumbnailLocation = (final && !isDragged)
					? PreviewMoveAll.Place(new Rectangle(start.Value, view.ThumbnailSize), offset, monitors, this._windowManager.GetNearestWorkArea)
					: new Point(start.Value.X + offset.X, start.Value.Y + offset.Y);

				if (view.IsActive)
				{
					view.Refresh(false);
				}

				if (final)
				{
					this.SaveThumbnailLocation(view, activeClientTitle);
				}
			}
			this.EnableViewEvents();
		}

		// The drag is over: at its end, or put back (the lock, another client in front, its preview hidden or closed). The
		// single move queued for the dragged preview goes with it: the hover zoom undone as the drag began moved it
		// (ThumbnailView.EnterCustomMouseMode) before the manager heard of the drag, and once the hover ends the refresh would
		// dock it alone to another preview's edge (SnapThumbnailView) and save it there, out of the block. The end saves it
		// with the others, and a drag put back saves nothing
		private void ClearMoveAll()
		{
			this.DropLocationChange(this._moveAllDragged);
			this._moveAllDragged = IntPtr.Zero;
			this._moveAllStarts.Clear();
			this._moveAllFront = null;
		}

		private void ThumbnailZoomIn(IThumbnailView view)
		{
			this.DisableViewEvents();

			view.ZoomIn(ViewZoomAnchorConverter.Convert(view.ClientZoomAnchor), this._configuration.GetThumbnailZoomFactor(view.Title));
			view.Refresh(false);

			this.EnableViewEvents();
		}

		private void ThumbnailZoomOut(IThumbnailView view)
		{
			this.DisableViewEvents();

			view.ZoomOut();
			// A hidden thumbnail is refreshed when it is shown again (a refresh now shows the overlay of a hidden
			// prevent-previews thumbnail)
			if (view.IsActive)
			{
				view.Refresh(false);
			}

			this.EnableViewEvents();
		}

		private void SnapThumbnailView(IThumbnailView view)
		{
			// Check if this feature is enabled
			if (!this._configuration.EnableThumbnailSnap)
			{
				return;
			}

			// Only borderless thumbnails can be docked
			if (this._configuration.ShowThumbnailFrames)
			{
				return;
			}

			// Each preview's own size (a client may have its own)
			int width = view.ThumbnailSize.Width;
			int height = view.ThumbnailSize.Height;

			int baseX = view.ThumbnailLocation.X;
			int baseY = view.ThumbnailLocation.Y;

			Point[] viewPoints = { new Point(baseX, baseY), new Point(baseX + width, baseY), new Point(baseX, baseY + height), new Point(baseX + width, baseY + height) };

			int thresholdX = Math.Max(20, width / 10);
			int thresholdY = Math.Max(20, height / 10);

			foreach (var entry in this._thumbnailViews)
			{
				IThumbnailView testView = entry.Value;

				// A hidden preview is not on the screen to dock to
				if ((view.Id == testView.Id) || !testView.IsActive)
				{
					continue;
				}

				int testX = testView.ThumbnailLocation.X;
				int testY = testView.ThumbnailLocation.Y;
				int testWidth = testView.ThumbnailSize.Width;
				int testHeight = testView.ThumbnailSize.Height;

				Point[] testPoints = { new Point(testX, testY), new Point(testX + testWidth, testY), new Point(testX, testY + testHeight), new Point(testX + testWidth, testY + testHeight) };

				var delta = ThumbnailManager.TestViewPoints(viewPoints, testPoints, thresholdX, thresholdY);

				if ((delta.X == 0) && (delta.Y == 0))
				{
					continue;
				}

				view.ThumbnailLocation = new Point(view.ThumbnailLocation.X + delta.X, view.ThumbnailLocation.Y + delta.Y);
				this.SaveThumbnailLocation(view, this._activeClient.Title);
				break;
			}
		}

		private static (int X, int Y) TestViewPoints(Point[] viewPoints, Point[] testPoints, int thresholdX, int thresholdY)
		{
			// Point combinations that we need to check
			// No need to check all 4x4 combinations
			(int ViewOffset, int TestOffset)[] testOffsets =
								{   ( 0, 3 ), ( 0, 2 ), ( 1, 2 ),
									( 0, 1 ), ( 0, 0 ), ( 1, 0 ),
									( 2, 1 ), ( 2, 0 ), ( 3, 0 )};

			foreach (var testOffset in testOffsets)
			{
				Point viewPoint = viewPoints[testOffset.ViewOffset];
				Point testPoint = testPoints[testOffset.TestOffset];

				int deltaX = testPoint.X - viewPoint.X;
				int deltaY = testPoint.Y - viewPoint.Y;

				if ((Math.Abs(deltaX) <= thresholdX) && (Math.Abs(deltaY) <= thresholdY))
				{
					return (deltaX, deltaY);
				}
			}

			return (0, 0);
		}

		// Another program's window previewed through ExecutablesToPreview (such as a browser), not an EVE client. The
		// client settings that change a window or its process (caption bar style, core affinity, window position) are for
		// EVE clients only: for a browser the affinity would pin the whole browser to EVE's cores
		private bool IsOtherProgramWindow(IThumbnailView view)
		{
			return this._otherProgramWindows.Contains(view.Id);
		}

		// Another program's window bound to an entry with "Restore this window's position" on (off by default): its
		// position is recorded under the entry's name, and applied when the window appears, never at a title change
		private bool RestoresPosition(IThumbnailView view)
		{
			return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && (other.Name.Kind == WindowNameKind.Entry) && other.Name.RestorePosition;
		}

#if LINUX
		// The window's own title, for the Linux/Wine activation, which finds a window by its title (wmctrl -a): another
		// program's window goes by a name that isn't its title
		private string WindowTitleOf(IntPtr handle, string fallback)
		{
			return this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.WindowTitle : fallback;
		}
#endif

		private const uint CaptionMask = Implementation.WindowManager.CaptionMask;
		private readonly Dictionary<IntPtr, (uint OriginalBits, uint SetBits)> _captionStylesChanged = new Dictionary<IntPtr, (uint OriginalBits, uint SetBits)>();
		// The restores asked of the client worker that may not have landed yet (the client busy): a Force setting chosen again
		// before one lands takes the original bits from here, as the window still shows the bits EVE-O set. Only while the
		// client's queue still holds or runs a call (ClientWindowWorker.HasCalls): once the restore landed, the bits are the game's
		private readonly Dictionary<IntPtr, (uint OriginalBits, uint SetBits)> _captionRestores = new Dictionary<IntPtr, (uint OriginalBits, uint SetBits)>();
		private ClientWindowWorker _clientWindows;

		// The calls on a client's window that wait for its thread, off the UI thread
		private ClientWindowWorker ClientWindows => this._clientWindows ??= new ClientWindowWorker(work => this._platform.Run(work));

		// A client gone from the scan: the calls still waiting for its window are dropped
		private void DropClientWindowCalls(IntPtr handle)
		{
			this._clientWindows?.Drop(handle);
			this._captionRestores.Remove(handle);
		}

		private void RestoreCaptionBar(IntPtr handle)
		{
			// A window with no preview now (vanished) keeps its record until it is back. A client at the login screen has its
			// preview, and gets its own bits back like any other: the record says EVE-O changed them
			if (!this._captionStylesChanged.TryGetValue(handle, out var recorded) || !this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
			{
				return;
			}

			this._captionStylesChanged.Remove(handle);

			if (this.IsOtherProgramWindow(view) || (recorded.SetBits == recorded.OriginalBits))
			{
				return;
			}

			// On the client worker, which reads the style when it runs: only bits still as EVE-O set them are put back
			this._captionRestores[handle] = recorded;
			this.ClientWindows.Want(handle, ClientWindowCall.CaptionBar, () => Implementation.WindowManager.RestoreCaptionBits(handle, recorded.SetBits, recorded.OriginalBits));
		}

		// At the exit: every caption bar EVE-O changed is put back, and EVE-O waits for those calls a bounded time
		// (ClientWindowWorker.EXIT_WAIT_MS), so a client busy then doesn't hold up the exit for long
		private void RestoreAllCaptionBars()
		{
			this.AskAllCaptionBarsBack();
			this._clientWindows?.WaitIdle(this._clock, ClientWindowWorker.EXIT_WAIT_MS);
		}

		// Every caption bar EVE-O changed is asked back of the client worker, without waiting (the setting turned to DoNothing)
		private void AskAllCaptionBarsBack()
		{
			if (this._captionStylesChanged.Count == 0)
			{
				return;
			}

			var handles = this._captionStylesChanged.Keys.ToList();
			foreach (IntPtr handle in handles)
			{
				this.RestoreCaptionBar(handle);
			}
		}

		private void ApplyCaptionBar(IThumbnailView view)
		{
			if (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) return;
			if (this.IsOtherProgramWindow(view)) return;
			if (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.DoNothing)
			{
				this.RestoreCaptionBar(view.Id);
				return;
			}

			// Read only here (GetWindowLong never waits for the client); the write is the client worker's
			IntPtr handle = view.Id;
			uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);
			if (style == 0)
			{
				return;
			}

			uint currentBits = style & CaptionMask;
			uint targetBits = (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.ForceNoCaptionBar) ? 0 : CaptionMask;

			// A call of EVE-O's own may still be on its way (the client busy): an earlier Force setting's write, or a restore.
			// The new one takes its place in the client's queue, so it is asked even when the bits read as wanted now
			uint originalBits;
			bool restoring = this._captionRestores.Remove(handle, out var restore) && this.ClientWindows.HasCalls(handle);
			if (this._captionStylesChanged.TryGetValue(handle, out var recorded))
			{
				originalBits = recorded.OriginalBits;
			}
			else if (restoring && (currentBits == restore.SetBits))
			{
				originalBits = restore.OriginalBits;
			}
			else if (currentBits == targetBits)
			{
				return;
			}
			else
			{
				originalBits = currentBits;
			}

			this._captionStylesChanged[handle] = (originalBits, targetBits);
			this.ClientWindows.Want(handle, ClientWindowCall.CaptionBar, () => Implementation.WindowManager.SetCaptionBits(handle, targetBits));
		}
		// A thumbnail's place, saved under its client's title. Not for a login screen's thumbnail ("EVE"): a nameless one
		// goes to a spot of the login screens' strip (TakeLoginSpot), so an entry under "EVE" (FlatLayout, or PerClientLayout's
		// for the client in front) was written with the next save of anything and never read
		private void SaveThumbnailLocation(IThumbnailView view, string activeClientTitle)
		{
			// Nor for a preview under a program's shared name: it stays where it is dragged, unsaved, like a login screen's
			if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view))
			{
				return;
			}

			this._configuration.SetThumbnailLocation(view.Title, activeClientTitle, view.ThumbnailLocation);
			this._clampedThumbnailLocations[this.GetLocationKey(view.Title, activeClientTitle)] = view.ThumbnailLocation;
		}

		private void EnqueueLocationChange(IThumbnailView view)
		{
			if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view))
			{
				return;
			}

			string activeClientTitle = this._activeClient.Title;
			this.SaveThumbnailLocation(view, activeClientTitle);

			lock (this._locationChangeNotificationSyncRoot)
			{
				if (this._enqueuedLocationChangeNotification.Handle == IntPtr.Zero)
				{
					this._enqueuedLocationChangeNotification = (view.Id, view.Title, activeClientTitle, view.ThumbnailLocation, ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY);
					return;
				}

				// Reset the delay and exit
				if ((this._enqueuedLocationChangeNotification.Handle == view.Id) &&
					(this._enqueuedLocationChangeNotification.ActiveClient == activeClientTitle))
				{
					this._enqueuedLocationChangeNotification.Delay = ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY;
					return;
				}

				this.RaiseThumbnailLocationUpdatedNotification(this._enqueuedLocationChangeNotification.Title);
				this._enqueuedLocationChangeNotification = (view.Id, view.Title, activeClientTitle, view.ThumbnailLocation, ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY);
			}
		}

		private bool TryDequeueLocationChange(IntPtr hovered, out (IntPtr Handle, string Title, string ActiveClient, Point Location) change)
		{
			lock (this._locationChangeNotificationSyncRoot)
			{
				change = (IntPtr.Zero, null, null, Point.Empty);

				if ((this._enqueuedLocationChangeNotification.Handle == IntPtr.Zero) || ((hovered != IntPtr.Zero) && (this._enqueuedLocationChangeNotification.Handle != hovered)))
				{
					return false;
				}

				this._enqueuedLocationChangeNotification.Delay--;

				if (this._enqueuedLocationChangeNotification.Delay > 0)
				{
					return false;
				}

				change = (this._enqueuedLocationChangeNotification.Handle, this._enqueuedLocationChangeNotification.Title, this._enqueuedLocationChangeNotification.ActiveClient, this._enqueuedLocationChangeNotification.Location);
				this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);

				return true;
			}
		}

		// The single move queued before the previews are placed anew is not snapped against their new places. Its save is still
		// sent: the refresh finds a client in front no title matches, and only notifies
		private void DropQueuedSnap()
		{
			lock (this._locationChangeNotificationSyncRoot)
			{
				if (this._enqueuedLocationChangeNotification.Handle != IntPtr.Zero)
				{
					this._enqueuedLocationChangeNotification.ActiveClient = ThumbnailManager.NO_SNAP;
				}
			}
		}

		private const string NO_SNAP = "\0";

		// The single move queued for this preview, if one is, is dropped: no snap and no save of it (see ClearMoveAll)
		private void DropLocationChange(IntPtr id)
		{
			lock (this._locationChangeNotificationSyncRoot)
			{
				if ((id != IntPtr.Zero) && (this._enqueuedLocationChangeNotification.Handle == id))
				{
					this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);
				}
			}
		}

		private async void RaiseThumbnailLocationUpdatedNotification(string title)
		{
			if (string.IsNullOrEmpty(title) || (title == ThumbnailManager.DEFAULT_CLIENT_TITLE))
			{
				return;
			}

			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
