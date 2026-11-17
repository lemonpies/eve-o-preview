using System;
using System.Drawing;

namespace EveOPreview.Services
{
	// The queued move of a single preview
	sealed partial class ThumbnailManager
	{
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
	}
}
