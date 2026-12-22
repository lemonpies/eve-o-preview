using EveOPreview.Mediator.Messages;
using System;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Whether an EVE client or EVE-O has the focus (1263e: the Intel page's "Only show buttons while an EVE client or Eve-O-Preview has
	// focus"), from the window the thumbnail refresh already looks at each round (RefreshThumbnails): no call of its own to Windows and none
	// to a client. Told to the presenter only when it changes (EveOrOwnFocusChanged), the first look included
	sealed partial class ThumbnailManager
	{
		// What the last round told (null: nothing told yet)
		private bool? _eveOrOwnFocusTold;

		// Test seam: whether a window is one of EVE-O's own (the settings window, a dialog, the Dummy preview, a preview, either floating
		// button): a window this process made, found in its own window table without asking Windows
		internal Func<IntPtr, bool> IsOwnWindow { get; set; } = window => Control.FromHandle(window) != null;

		// The round's window in front (never NULL here): an EVE client (the one in front, or one a preview knows), or EVE-O's own window
		private void NoteEveOrOwnFocus(IntPtr foreground, bool isClientWindow, bool isMainWindowActive)
		{
			bool focused = isClientWindow || isMainWindowActive || (foreground == this._activeClient.Handle) || this._thumbnailViews.ContainsKey(foreground)
				|| this.IsOwnWindow(foreground);
			if (this._eveOrOwnFocusTold == focused)
			{
				return;
			}

			this._eveOrOwnFocusTold = focused;
			this._mediator.Publish(new EveOrOwnFocusChanged(focused)).GetAwaiter().GetResult();
		}
	}
}
