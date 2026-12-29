using System;
using System.Drawing;
using EveOPreview.View;

namespace EveOPreview.Configuration.Implementation
{
	// The preview size of a first start's Default: the main monitor's shape from the start, and whether the player has chosen a size since
	sealed partial class ConfigurationStorage
	{
		// The main monitor's size. Program.Main sets it: a test process never runs Main, so a test without a monitor of its own keeps the
		// 16:9 default and never reads the real PC's
		internal static Func<Size?> MainMonitorSize { get; set; }

		private bool _previewSizeUnchosen;

		public bool PreviewSizeUnchosen => this._previewSizeUnchosen;

		public void PreviewSizeChosen()
		{
			this._previewSizeUnchosen = false;
		}

		// Before the Default's first write, so its file has the size and the Default counts as untouched (IsFirstStartDefaultUntouched)
		private void TakeMainMonitorShape()
		{
			Size? monitor = ConfigurationStorage.MainMonitorSize?.Invoke();
			if (monitor.HasValue)
			{
				this._thumbnailConfiguration.ThumbnailSize = PreviewShapes.SuggestedSize(PreviewShapes.Suggest(null, monitor).Shape,
					this._thumbnailConfiguration.ThumbnailMinimumSize, this._thumbnailConfiguration.ThumbnailMaximumSize);
			}
		}

		// The live settings the size editor sets: an edit of the profile's file that changes one is the player's choice
		private (Size Size, bool Locked, string Monitor) PreviewSizeSettings()
		{
			return (this._thumbnailConfiguration.ThumbnailSize, this._thumbnailConfiguration.LockThumbnailSizeRatio, this._thumbnailConfiguration.ThumbnailSizeMonitor ?? "");
		}
	}
}
