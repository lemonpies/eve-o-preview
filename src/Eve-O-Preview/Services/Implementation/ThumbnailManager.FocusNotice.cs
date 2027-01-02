using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using System;

namespace EveOPreview.Services
{
	// Whether an EVE client or EVE-O has the focus (1263e: the Intel page's "Only show buttons while an EVE client or EVE-BridgeView has
	// focus"), from the window the thumbnail refresh already looks at each round (RefreshThumbnails): no call of its own to Windows and none
	// to a client. Told to the presenter only when it changes (EveOrOwnFocusChanged), the first look included
	sealed partial class ThumbnailManager
	{
		// What the last round told (null: nothing told yet)
		private bool? _eveOrOwnFocusTold;

		// Test seam: whether a window is one of EVE-O's own (the settings window, a dialog, a file or colour picker, the Dummy
		// preview, a preview, either floating button): a window of EVE-O's own process, whatever its handle is by now
		internal Func<IntPtr, bool> IsOwnWindow { get; set; } = ThumbnailManager.IsOwnProcessWindow;

		private static bool IsOwnProcessWindow(IntPtr window)
		{
			User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
			return processId == Implementation.WindowManager.OwnProcessId;
		}

		// The round's window in front (never NULL here): an EVE client (the one in front, or one a preview knows), or EVE-O's own window. A
		// window of another program EVE-O previews (ExecutablesToPreview, such as a browser) has a preview and can be the active client too,
		// but it is neither: the buttons go while it has the focus
		private void NoteEveOrOwnFocus(IntPtr foreground, bool isClientWindow, bool isOwnWindow)
		{
			bool isEveClient = !this._otherProgramWindows.Contains(foreground)
				&& (isClientWindow || (foreground == this._activeClient.Handle) || this._thumbnailViews.ContainsKey(foreground));
			bool focused = isEveClient || isOwnWindow;
			if (this._eveOrOwnFocusTold == focused)
			{
				return;
			}

			this._eveOrOwnFocusTold = focused;
			this._mediator.Publish(new EveOrOwnFocusChanged(focused)).GetAwaiter().GetResult();
		}
	}
}
