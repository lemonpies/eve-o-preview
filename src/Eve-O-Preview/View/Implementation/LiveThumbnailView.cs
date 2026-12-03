using System.Drawing;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	sealed class LiveThumbnailView : ThumbnailView
	{
		#region Private fields
		private IDwmThumbnail _thumbnail;
		private Point _startLocation;
		private Point _endLocation;
		// Registrations in a row DWM refused (0: the last one worked), and why the first of them was refused
		private int _refusedRegistrations;
		private string _refusedReason;
		#endregion

		public LiveThumbnailView(IWindowManager windowManager, IThumbnailConfiguration config, IThumbnailManager thumbnailManager)
			: base(windowManager, config, thumbnailManager)
		{
			this._startLocation = new Point(0, 0);
			this._endLocation = new Point(this.ClientSize);
		}

		protected override void RefreshThumbnail(bool forceRefresh)
		{
			if (this.IsPreventPreviews())
			{
				this.DropThumbnail();
				return;
			}

			// A hidden preview takes no thumbnail: a settings, size or activation refresh must not register one (Show() does)
			if (this.IsHidden)
			{
				return;
			}

			// To prevent flickering the old broken thumbnail is removed AFTER the new shiny one is created
			IDwmThumbnail obsoleteThumbnail = forceRefresh ? this._thumbnail : null;

			if (ThumbnailRegistration.IsNeeded(this._thumbnail != null, this._thumbnail?.IsRegistered ?? false, this.WindowManager.IsCompositionEnabled, forceRefresh))
			{
				this.RegisterThumbnail();
				obsoleteThumbnail?.Unregister();
			}
		}

		protected override void ResizeThumbnail(int baseWidth, int baseHeight, int highlightWidthTop, int highlightWidthRight, int highlightWidthBottom, int highlightWidthLeft)
		{
			var left = 0 + highlightWidthLeft;
			var top = 0 + highlightWidthTop;
			var right = baseWidth - highlightWidthRight;
			var bottom = baseHeight - highlightWidthBottom;

			if ((this._startLocation.X == left) && (this._startLocation.Y == top) && (this._endLocation.X == right) && (this._endLocation.Y == bottom))
			{
				return; // No update required
			}
			this._startLocation = new Point(left, top);
			this._endLocation = new Point(right, bottom);

			this._thumbnail?.Move(left, top, right, bottom);
			this._thumbnail?.Update();
		}


		protected override void DropThumbnail()
		{
			this._thumbnail?.Unregister();
			this._thumbnail = null;
		}

		private void RegisterThumbnail()
		{
			this._thumbnail = this.WindowManager.GetLiveThumbnail(this.Handle, this.Id);
			this._thumbnail.Move(this._startLocation.X, this._startLocation.Y, this._endLocation.X, this._endLocation.Y);
			this._thumbnail.Update();
			this.LogRegistration();
		}

		// A thumbnail DWM refused is tried again at each refresh (ThumbnailRegistration.IsNeeded): one row when the refusals
		// start, and one when a try works again, with the number of refused tries; nothing for each refresh between
		private void LogRegistration()
		{
			if (!this._thumbnail.IsRegistered)
			{
				if (this._refusedRegistrations == 0)
				{
					this._refusedReason = (this._thumbnail as DwmThumbnail)?.LastRegisterError ?? "refused";
					ThumbnailManager.WriteThumbnailRegistration(this.Title, "dwm-refused", this._refusedReason, "retry-at-refresh");
				}
				this._refusedRegistrations++;
				return;
			}

			if (this._refusedRegistrations > 0)
			{
				ThumbnailManager.WriteThumbnailRegistration(this.Title, "dwm-registered", this._refusedReason, "registered-after-" + this._refusedRegistrations);
				this._refusedRegistrations = 0;
				this._refusedReason = null;
			}
		}
	}
}
