using EveOPreview.Mediator.Messages;
using EveOPreview.View;
using System;
using System.Drawing;

namespace EveOPreview.Services
{
	// A preview's resize, by a drag with both buttons: every preview follows one without a size of its own; a
	// preview with a per-client size keeps the drag's size until the drag's end saves it
	sealed partial class ThumbnailManager
	{
		// The preview with a per-client size the player is resizing now (Zero: none). The refresh leaves its size and place as the
		// drag has them (RefreshThumbnails): the saved per-client size would put the drag back on each tick once the hover ended.
		// The drag's end (ThumbnailViewResizeEnded) saves the size and clears it
		private IntPtr _resizeDragged;

		private async void ThumbnailViewResized(IntPtr id)
		{
			if (this._ignoreViewEvents)
			{
				return;
			}

			// A zoomed preview's size is the hover's, never saved or followed
			if (this._thumbnailViews.TryGetValue(id, out IThumbnailView zoomedView) && zoomedView.IsZoomed)
			{
				return;
			}

			// A resize queued for a preview hidden or closed in the same turn: there is nothing left to resize (as at the drag's end)
			if (!this._thumbnailViews.TryGetValue(id, out IThumbnailView view) || this.RestoreLockedSize(view))
			{
				return;
			}

			if (this._configuration.PerClientThumbnailSize.ContainsKey(view.Title))
			{
				this._resizeDragged = id;
				view.Refresh(false);
				return;
			}

			// The player's choice of everyone's size: a first run's previews leave their clients' own shapes for it
			this._configurationStorage.PreviewSizeChosen();
			this.SetThumbnailsSize(view.ThumbnailSize);

			view.Refresh(false);

			await this._mediator.Publish(new ThumbnailActiveSizeUpdated(view.ThumbnailSize));
		}

		private async void ThumbnailViewResizeEnded(IntPtr id)
		{
			// The drag is over, whatever its end does with the size
			if (id == this._resizeDragged)
			{
				this._resizeDragged = IntPtr.Zero;
			}

			if (this._ignoreViewEvents)
			{
				return;
			}

			// A zoomed preview's size is the hover's, never saved
			if (this._thumbnailViews.TryGetValue(id, out IThumbnailView zoomedView) && zoomedView.IsZoomed)
			{
				return;
			}

			if (!this._thumbnailViews.TryGetValue(id, out IThumbnailView view) || this.RestoreLockedSize(view))
			{
				return;
			}

			if (this._configuration.PerClientThumbnailSize.ContainsKey(view.Title))
			{
				this._configuration.PerClientThumbnailSize[view.Title] = view.ThumbnailSize;
				await this._mediator.Send(new SaveConfiguration());
				return;
			}

			this._configurationStorage.PreviewSizeChosen();
			await this._mediator.Publish(new ThumbnailActiveSizeCommitted(view.ThumbnailSize));
		}

		// Lock preview positions is on: the preview takes its saved size back, with no resize event of its own, and the resize is
		// over. true: the size was put back
		private bool RestoreLockedSize(IThumbnailView view)
		{
			if (!this._configuration.LockThumbnailLocation)
			{
				return false;
			}

			Size originalSize = this.PreviewSizeOf(view);
			this.DisableViewEvents();
			view.ThumbnailSize = originalSize;
			this.EnableViewEvents();
			view.Refresh(false);
			return true;
		}

		// A resize drag whose end will not arrive: its preview was hidden or closed, or Lock preview positions turned on during it
		// (the view tells no end of a drag under the lock, ThumbnailView.ExitCustomMouseMode). Nothing of the drag is saved, and
		// this refresh puts the saved size back
		private void DropVanishedResizeDrag()
		{
			if ((this._resizeDragged != IntPtr.Zero)
				&& (this._configuration.LockThumbnailLocation
					|| !(this._thumbnailViews.TryGetValue(this._resizeDragged, out IThumbnailView view) && view.IsActive)))
			{
				this._resizeDragged = IntPtr.Zero;
			}
		}
	}
}
