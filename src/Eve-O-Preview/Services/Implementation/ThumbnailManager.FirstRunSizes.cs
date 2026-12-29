using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace EveOPreview.Services
{
	// The size a preview has: its client's own (PerClientThumbnailSize), else everyone's. On a first run, until the player chooses a size
	// (IConfigurationStorage.PreviewSizeUnchosen), an EVE client's preview without a size of its own has the client's shape instead, over the
	// same area as everyone's size: a portrait client's preview is portrait, a wide one's wide. It is never written to the profile, and once
	// a size is chosen every preview takes that one
	sealed partial class ThumbnailManager
	{
		// The client areas read on a first run (GetClientRect), by window. One is read again only after the window came up from minimized or
		// changed its size (RequestRefreshForChangedClients), so a preview keeps its shape while its client is minimized
		private readonly Dictionary<IntPtr, Size> _firstRunClientAreas = new Dictionary<IntPtr, Size>();

		private Size PreviewSizeOf(IThumbnailView view)
		{
			return this.PreviewSizeOf(view.Id, view.Title, !this.IsOtherProgramWindow(view));
		}

		private Size PreviewSizeOf(IntPtr handle, string title, bool isEveClient)
		{
			Size everyones = this._configuration.ThumbnailSize;
			if (isEveClient && this._configurationStorage.PreviewSizeUnchosen && !this._configuration.PerClientThumbnailSize.ContainsKey(title))
			{
				return PreviewShapes.SizeMatchingArea(this.FirstRunClientArea(handle), everyones,
					this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
			}

			return this._configuration.GetThumbnailSize(title, everyones);
		}

		// Empty while a client minimized since it was found has no area to read: its preview has everyone's size until it comes up
		private Size FirstRunClientArea(IntPtr handle)
		{
			if (this._firstRunClientAreas.TryGetValue(handle, out Size known))
			{
				return known;
			}

			Size area = this._windowManager.IsWindowMinimized(handle) ? Size.Empty : this._windowManager.GetClientAreaSize(handle);
			if ((area.Width <= 0) || (area.Height <= 0))
			{
				return Size.Empty;
			}

			this._firstRunClientAreas[handle] = area;
			return area;
		}
	}
}
