using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	// Keeps the previews and their overlays on top while "Previews always on top" is on. Something outside EVE-O (a Windows
	// Photos closing, a screenshot overlay) can take WS_EX_TOPMOST from them, or hide them, and EVE-O's own state ("topmost" in
	// the view) does not know; the next client then covers every preview until EVE-O restarts. So each refresh tick, and each
	// switch EVE-O completes, reads for every shown preview (EVE-O's own windows only) its topmost bit, the overlay's, and
	// whether the preview is visible and not cloaked. All right: nothing more, no call that changes a window. Otherwise
	// HWND_TOPMOST again (no activation), and at the next look the preview's Hide and Show (see PreviewLayerWatch). Every state
	// that differs is logged to EVE-O-Preview-previews.csv: `time,event,client,lost,preview_topmost,
	// overlay_topmost,shown,cloaked,repair`, with event `tick` or `switch`, or `switch-after-outside` for the first switch after
	// a window of another program was in front (one row, for the preview of the client now in front, whatever its state).
	sealed partial class ThumbnailManager
	{
		private static readonly Lazy<CsvLog> PreviewLog = new Lazy<CsvLog>(() => new CsvLog("EVE-O-Preview-previews.csv", "time,event,client,lost,preview_topmost,overlay_topmost,shown,cloaked,repair", "PreviewLog"));

		private readonly PreviewLayerWatch _previewLayers = new PreviewLayerWatch();

		// A window of another program was in front at a refresh, and no switch has been seen since
		private bool _outsideWasInFront;

		// After a switch EVE-O completed: every shown preview, so the previews come back with the switch
		private void CheckPreviewLayers(string source)
		{
			if (!this._configuration.ShowThumbnailsAlwaysOnTop)
			{
				return;
			}

			bool afterOutside = this._outsideWasInFront;
			this._outsideWasInFront = false;

			this._previewLayers.Prune(this._thumbnailViews.Keys);
			foreach (IThumbnailView view in new List<IThumbnailView>(this._thumbnailViews.Values))
			{
				this.CheckPreviewLayer(view, source);
			}

			if (afterOutside && this._thumbnailViews.TryGetValue(this._activeClient.Handle, out IThumbnailView front) && front.IsActive)
			{
				this.ReadPreviewLayers(front, out bool previewTop, out bool overlayTop, out bool shown, out bool cloaked);
				this.WritePreviewLog("switch-after-outside", front, PreviewLayerWatch.LostOf(previewTop, overlayTop, shown, cloaked), previewTop, overlayTop, shown, cloaked, LayerRepair.None);
			}
		}

		private void CheckPreviewLayer(IThumbnailView view, string source)
		{
			if (!this._configuration.ShowThumbnailsAlwaysOnTop)
			{
				return;
			}

			if (!view.IsActive)
			{
				this._previewLayers.Forget(view.Id);
				return;
			}

			if (!this.ReadPreviewLayers(view, out bool previewTop, out bool overlayTop, out bool shown, out bool cloaked))
			{
				return;
			}

			PreviewLayerWatch.Verdict verdict = this._previewLayers.Judge(view.Id, previewTop, overlayTop, shown, cloaked, this._hoveredThumbnail != view.Id, this._clock.UtcNow);
			if (verdict.Lost.Length == 0)
			{
				return;
			}

			if ((verdict.Repair & LayerRepair.Topmost) != 0)
			{
				// The preview before its owned overlay, as SetTopMost does (Windows 11 suppresses the preview's bit otherwise)
				if (!previewTop)
				{
					this._windowManager.SetTopMostNoActivate(view.WindowHandle);
				}
				if ((!overlayTop || !previewTop) && (view.OverlayHandle != IntPtr.Zero))
				{
					this._windowManager.SetTopMostNoActivate(view.OverlayHandle);
				}
			}

			if ((verdict.Repair & LayerRepair.HideShow) != 0)
			{
				// What the hide-all hotkey, pressed twice, did to bring the previews back: no activation
				view.Hide();
				view.Show();
			}

			if (verdict.Log)
			{
				this.WritePreviewLog(source, view, verdict.Lost, previewTop, overlayTop, shown, cloaked, verdict.Repair);
			}
		}

		// false: the preview's window isn't created yet (nothing to look at)
		private bool ReadPreviewLayers(IThumbnailView view, out bool previewTop, out bool overlayTop, out bool shown, out bool cloaked)
		{
			previewTop = true;
			overlayTop = true;
			shown = true;
			cloaked = false;

			IntPtr window = view.WindowHandle;
			if (window == IntPtr.Zero)
			{
				return false;
			}

			WindowLayerState state = this._windowManager.GetLayerState(window);
			previewTop = state.TopMost;
			shown = state.Visible;
			cloaked = state.Cloaked;

			// An overlay not created yet has no band to lose
			IntPtr overlay = view.OverlayHandle;
			overlayTop = (overlay == IntPtr.Zero) || this._windowManager.GetLayerState(overlay).TopMost;
			return true;
		}

		private void WritePreviewLog(string eventName, IThumbnailView view, string lost, bool previewTop, bool overlayTop, bool shown, bool cloaked, LayerRepair repair)
		{
			string done = (repair == LayerRepair.None) ? "none"
				: (repair == LayerRepair.Topmost) ? "topmost"
				: (repair == LayerRepair.HideShow) ? "hide-show"
				: "topmost+hide-show";
			ThumbnailManager.PreviewLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(view.Title),
				CsvLog.Quote(lost), previewTop ? "1" : "0", overlayTop ? "1" : "0", shown ? "1" : "0", cloaked ? "1" : "0", done));
		}
	}
}
