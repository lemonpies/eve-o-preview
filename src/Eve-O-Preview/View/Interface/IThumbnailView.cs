using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Services;

namespace EveOPreview.View
{
	public interface IThumbnailView : IView
	{
		IntPtr Id { get; set; }
		int ProcessId { get; set; }
		// The key every per-client setting uses: an EVE client's title; for another program's window the name of the entry
		// it goes by (see WindowIdentity)
		string Title { get; set; }
		// The window's own title now: the same as Title for an EVE client; for another program's window its page title
		string WindowTitle { get; set; }
		// The label shows WindowTitle instead of Title (a program's windows that share an entry's name)
		bool LabelsWindowTitle { get; set; }
		// An EVE client that shows the login screen now but goes by the character it had: the label reads "EVE (Name)"
		// (see WindowIdentity.LoggedOffLabel)
		bool IsLoggedOff { get; set; }
		// With IsLoggedOff: the key is the preset or only character of the account the window was launched for (the launch-line
		// route), not the window's own: the label reads "EVE (Name's account)" (see WindowIdentity.AccountLabel)
		bool IsAccountStandIn { get; set; }
		string ClientName { get; set; }
		bool IsActive { get; set; }
		Point ThumbnailLocation { get; set; }
		Size ThumbnailSize { get; set; }
		bool IsOverlayEnabled { get; set; }
		bool IsExcludedFromCycleGroup { get; set; }

		ZoomAnchor ClientZoomAnchor { get; set; }
		bool IsKnownHandle(IntPtr handle);
		// The preview's window and its overlay's, Zero while not created (read only: what the stack check looks at)
		IntPtr WindowHandle { get; }
		IntPtr OverlayHandle { get; }

		void SetSizeLimitations(Size minimumSize, Size maximumSize);
		void SetOpacity(double opacity);
		void SetOverlayLabel();
		void SetCycleGroupIndicator(bool displayCycleGroup);
		void SetTopMost(bool enableTopmost);
		// HWND_TOPMOST again for the preview, its overlay with the windows that go with it, or both: no move, no size, no activation. For
		// what something outside EVE-O took from them (see ThumbnailManager.CheckPreviewLayers); SetTopMost does nothing while the setting stays
		void ReapplyTopMost(bool preview, bool overlay);
		void SetHighlight(bool forceSet = false);
		void SetHighlight(bool enabled, int width, OutlineStyle ds, bool forceSet = false);
		bool IsPreventPreviews();
		void SetPreventPreviews();
		void ZoomIn(ViewZoomAnchor anchor, int zoomFactor);
		void ZoomOut();
		// The hover zoom is on: the view is bigger than its own place
		bool IsZoomed { get; }

		bool RegisterHotkey(Keys hotkey);
		void UnregisterHotkey();

		void Refresh(bool forceRefresh);

		Action<IntPtr> ThumbnailResized { get; set; }
		Action<IntPtr> ThumbnailResizeEnded { get; set; }
		Action<IntPtr> ThumbnailMoved { get; set; }
		Action<IntPtr> ThumbnailFocused { get; set; }
		Action<IntPtr> ThumbnailLostFocus { get; set; }

		Action<IntPtr, string> ThumbnailActivated { get; set; }
		Action<IntPtr, bool> ThumbnailDeactivated { get; set; }
		Action<IntPtr> ThumbnailToggleCycleGroup { get; set; }
		// A Ctrl + right-button drag on this preview moves every preview of the layout with it: the drag's whole offset so far,
		// from where this preview was when the drag began (see PreviewMoveAll, ThumbnailManager.ThumbnailViewMoveAll)
		Action<IntPtr, Point, MoveAllStep> ThumbnailMoveAll { get; set; }

		IWindowManager WindowManager { get; }
		void ClearBorder();
		void SetToMinimize(bool value = false);
		bool IsMinimizeIfRequired();
		void FlashBorder();
		bool IsFlashing { get; }
	}
}