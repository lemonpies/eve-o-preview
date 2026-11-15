using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	// Keeps the previews and their overlays on top while "Previews always on top" is on. Something outside EVE-O (a Windows Photos
	// closing, a screenshot overlay) can take WS_EX_TOPMOST from them, put them below the client in front, or hide them, and
	// EVE-O's own state ("topmost" in the view) does not know; the next client then covers every preview until EVE-O restarts. So
	// each refresh tick, and each switch EVE-O completes, reads for every shown preview (EVE-O's own windows, and the z-order walk
	// and topmost bit of the client in front that the stack order reads as well): its topmost bit, the overlay's, whether the
	// client in front is above it, and, with an EVE client or EVE-O in front, whether it is visible and not cloaked (the shell's
	// cloak of another virtual desktop is left alone). All right: nothing more, no call that changes a window. Otherwise
	// HWND_TOPMOST again (no activation), and at a later tick the preview's Hide and Show (see PreviewLayerWatch). A switch only
	// re-applies the topmost; the first switch after a window of another program was in front re-applies it to every shown preview
	// and overlay, once. Every state that differs is logged to EVE-O-Preview-previews.csv:
	// `time,event,client,lost,preview_topmost,overlay_topmost,shown,cloaked,client_above,client_topmost,repair`, with event `tick`
	// or `switch`, or `switch-after-outside` for the first switch after a window of another program was in front (one row, for the
	// preview of the client now in front, whatever its state, as read before that re-apply). cloaked is the raw DWMWA_CLOAKED
	// value; client_above and client_topmost are 1 or 0 (empty: no EVE client in front). Event `topmost-retry` is
	// ThumbnailView.SetTopMost's own retry (see WriteTopMostRetry). Events `dwm-refused` and `dwm-registered` are a live preview's
	// DWM thumbnail (see WriteThumbnailRegistration).
	sealed partial class ThumbnailManager
	{
		private static readonly Lazy<CsvLog> PreviewLog = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.Previews,"time,event,client,lost,preview_topmost,overlay_topmost,shown,cloaked,client_above,client_topmost,repair", "PreviewLog"));

		private readonly PreviewLayerWatch _previewLayers = new PreviewLayerWatch();

		// A window of another program was in front at a refresh, and no switch has been seen since
		private bool _outsideWasInFront;

		// What is in front, read once for a look at all previews (BeginPreviewLayerLook), and the handles already verified to
		// stand above the front client during this look (filled as ReadPreviewLayers walks upward from each shown preview)
		private bool _layerEveInFront;
		private bool _layerFrontKnown;
		private bool _layerFrontTopMost;
		private HashSet<IntPtr> _layerAboveFront;
		private IntPtr _layerFront;

		// Topmost clients whose cover has been logged; a client that is topmost for good (exclusive fullscreen) covers the previews
		// at each activation and is logged once, until it stops being topmost
		private readonly HashSet<IntPtr> _topMostFrontsLogged = new HashSet<IntPtr>();

		// The foreground window for the looks that follow: an EVE client or EVE-O in front, and for a client its topmost bit
		private void BeginPreviewLayerLook(IntPtr foreground, bool eveInFront)
		{
			this.BeginPreviewLayerLook(foreground, eveInFront, foreground);
		}

		// front: the client taken as the one in front (at a switch the client just activated, which a foreground that has not
		// caught up yet does not show)
		private void BeginPreviewLayerLook(IntPtr foreground, bool eveInFront, IntPtr front)
		{
			this._layerEveInFront = eveInFront;
			this._layerFrontKnown = false;
			this._layerFrontTopMost = false;
			this._layerAboveFront = null;
			this._layerFront = IntPtr.Zero;

			if (!this._configuration.ShowThumbnailsAlwaysOnTop || (front == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(front))
			{
				return;
			}

			this._layerFrontKnown = true;
			this._layerFrontTopMost = this._windowManager.IsTopMost(front);
			this._layerFront = front;
			this._layerAboveFront = new HashSet<IntPtr>();
			if (!this._layerFrontTopMost)
			{
				this._topMostFrontsLogged.Remove(front);
			}
		}

		// After a switch EVE-O completed: every shown preview, so the previews come back with the switch. Only the topmost step
		// here; the Hide() and Show() steps are the tick's
		private void CheckPreviewLayers(string source)
		{
			if (!this._configuration.ShowThumbnailsAlwaysOnTop)
			{
				return;
			}

			bool afterOutside = this._outsideWasInFront;
			this._outsideWasInFront = false;

			// The switch has put its client in front
			this.BeginPreviewLayerLook(this._activeClient.Handle, true, this._activeClient.Handle);

			// Before anything is repaired: the state the row of the first switch after another program was in front tells
			LayerReading? frontReading = null;
			IThumbnailView front = null;
			if (afterOutside && this._thumbnailViews.TryGetValue(this._activeClient.Handle, out front) && front.IsActive)
			{
				frontReading = this.ReadPreviewLayers(front);
			}

			this._previewLayers.Prune(this._thumbnailViews.Keys);
			this.PruneLayerLooks();
			var views = new List<IThumbnailView>(this._thumbnailViews.Values);
			foreach (IThumbnailView view in views)
			{
				this.CheckPreviewLayer(view, source, false);
			}

			if (!afterOutside)
			{
				return;
			}

			if (frontReading.HasValue)
			{
				LayerReading reading = frontReading.Value;
				this.WritePreviewLog("switch-after-outside", front, reading, LayerRepair.None);
			}

			// The case, whatever the reads said: the previews and overlays on top again, once, without activation The
			// zoomed preview last, so it stays above the others
			foreach (IThumbnailView view in views)
			{
				if (view.IsActive && (view.WindowHandle != IntPtr.Zero) && (view.Id != this._hoveredThumbnail))
				{
					this.ReapplyTopMost(view, true, true);
				}
			}
			if (this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView hovered) && hovered.IsActive && (hovered.WindowHandle != IntPtr.Zero))
			{
				this.ReapplyTopMost(hovered, true, true);
			}
		}

		private void ReapplyTopMost(IThumbnailView view, bool preview, bool overlay)
		{
			// The preview before its owned overlay, as SetTopMost does (Windows 11 suppresses the preview's bit otherwise)
			if (preview)
			{
				this._windowManager.SetTopMostNoActivate(view.WindowHandle);
			}
			if (overlay && (view.OverlayHandle != IntPtr.Zero))
			{
				this._windowManager.SetTopMostNoActivate(view.OverlayHandle);
			}
		}

		private void CheckPreviewLayer(IThumbnailView view, string source, bool tick = true)
		{
			if (!this._configuration.ShowThumbnailsAlwaysOnTop)
			{
				return;
			}

			if (!view.IsActive)
			{
				this._previewLayers.Forget(view.Id);
				this._layerLooks.Remove(view.Id);
				return;
			}

			if (view.WindowHandle == IntPtr.Zero)
			{
				return;
			}

			LayerReading reading = this.ReadPreviewLayers(view);
			// A preview zoomed on hover is not covered by another preview's repair: those wait for the hover to end
			bool hovering = this._hoveredThumbnail != IntPtr.Zero;
			PreviewLayerWatch.Verdict verdict = this._previewLayers.Judge(view.Id, reading, tick && (this._hoveredThumbnail != view.Id), !hovering, this._clock.UtcNow);
			this._layerLooks[view.Id] = verdict.Lost;
			if (verdict.Lost.Length == 0)
			{
				return;
			}

			if ((verdict.Repair & LayerRepair.Topmost) != 0)
			{
				// Only the window that lost it, but the overlay after a preview that did, and both for a covered preview
				bool both = !reading.PreviewTopMost || reading.IsCovered;
				this.ReapplyTopMost(view, both, both || !reading.OverlayTopMost);
			}

			if ((verdict.Repair & LayerRepair.HideShow) != 0)
			{
				// What the hide-all hotkey, pressed twice, did to bring the previews back: no activation
				view.Hide();
				view.Show();
			}

			// A topmost client's cover: one row per client, not one per preview at every switch to it
			bool repeatedCover = verdict.Log && reading.FrontTopMost && reading.IsCovered && !this._topMostFrontsLogged.Add(this._layerFront);
			if (verdict.Log && !repeatedCover)
			{
				this.WritePreviewLog(source, view, reading, verdict.Repair);
			}
		}

		private LayerReading ReadPreviewLayers(IThumbnailView view)
		{
			WindowLayerState state = this._windowManager.GetLayerState(view.WindowHandle);

			// An overlay not created yet has no band to lose
			IntPtr overlay = view.OverlayHandle;
			bool overlayTop = (overlay == IntPtr.Zero) || this._windowManager.IsTopMost(overlay);

			bool frontKnown = this._layerFrontKnown;
			bool covered = false;
			if (frontKnown && !this._layerAboveFront.Contains(view.WindowHandle))
			{
				// Walk upward (GW_HWNDPREV) from the preview itself, after view.Show() has placed it: a topmost preview in the
				// topmost band only visits windows above it in that band and never enters the normal band where clients move;
				// it is covered only when the client in front is really encountered above it (a topmost client above it in the
				// topmost band, or the preview itself sitting below the client out of the topmost band)
				HashSet<IntPtr> abovePreview = this._windowManager.GetZOrderAbove(view.WindowHandle);
				if (abovePreview == null)
				{
					frontKnown = false;
				}
				else if (abovePreview.Contains(this._layerFront))
				{
					covered = true;
				}
				else
				{
					this._layerAboveFront.Add(view.WindowHandle);
					this._layerAboveFront.UnionWith(abovePreview);
				}
			}

			return new LayerReading(state.TopMost, overlayTop, state.Visible, state.CloakedValue, this._layerEveInFront, frontKnown, covered, this._layerFrontTopMost);
		}

		private void WritePreviewLog(string eventName, IThumbnailView view, LayerReading reading, LayerRepair repair)
		{
			string done = (repair == LayerRepair.None) ? "none"
				: (repair == LayerRepair.Topmost) ? "topmost"
				: (repair == LayerRepair.HideShow) ? "hide-show"
				: "topmost+hide-show";
			ThumbnailManager.PreviewLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(view.Title, CsvLog.MaxNameLength),
				CsvLog.Quote(reading.Lost), reading.PreviewTopMost ? "1" : "0", reading.OverlayTopMost ? "1" : "0", reading.Visible ? "1" : "0",
				reading.CloakedValue.ToString(),
				reading.FrontKnown ? (reading.Covered ? "1" : "0") : "", reading.FrontKnown ? (reading.FrontTopMost ? "1" : "0") : "", done));
		}

		// The row of ThumbnailView.RetryTopMost, with the bits as read after the retry. The view has no look at the stack, so
		// cloaked and the client's columns stay empty, and no manager (IThumbnailManager has no log), so the time is the system's
		internal static void WriteTopMostRetry(string title, bool previewTopMost, bool overlayTopMost, bool shown)
		{
			ThumbnailManager.PreviewLog.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), "topmost-retry", CsvLog.Quote(title, CsvLog.MaxNameLength),
				CsvLog.Quote("preview-topmost"), previewTopMost ? "1" : "0", overlayTopMost ? "1" : "0", shown ? "1" : "0",
				"", "", "", previewTopMost ? "retry-worked" : "retry-failed"));
		}

		// The rows of LiveThumbnailView's DWM thumbnail: `dwm-refused` when DWM first refuses it (lost: why, see
		// DwmThumbnail.LastRegisterError; repair `retry-at-refresh`), and `dwm-registered` when a later try works (lost: the
		// first refusal's reason; repair `registered-after-<refused tries>`). The view has no look at the stack, so the window
		// columns stay empty, and the time is the system's, as in WriteTopMostRetry
		internal static void WriteThumbnailRegistration(string title, string eventName, string reason, string repair)
		{
			ThumbnailManager.PreviewLog.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(title, CsvLog.MaxNameLength),
				CsvLog.Quote(reason), "", "", "", "", "", "", repair));
		}
	}
}
