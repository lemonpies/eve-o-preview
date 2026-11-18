using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// Held with the form, not with the page: the presenter may set the anchor before the Previews page is first opened. It is changed in
		// the "Where things sit on a preview…" window (MainForm.PreviewLayout.cs); the page shows it in a line
		private ZoomAnchor _thumbnailZoomAnchor = ZoomAnchor.NW;

		public LinkLabel ZoomAnchorSummaryLabel { get; private set; }

		public bool EnableThumbnailZoom
		{
			get => this.EnableThumbnailZoomCheckBox.Checked;
			set
			{
				this.EnableThumbnailZoomCheckBox.Checked = value;
				this.RefreshZoomSettings();
			}
		}

		public int ThumbnailZoomFactor
		{
			get => (int)this.ThumbnailZoomFactorNumericEdit.Value;
			set => this.ThumbnailZoomFactorNumericEdit.Value = value;
		}

		public ViewZoomAnchor ThumbnailZoomAnchor
		{
			get => ViewZoomAnchorConverter.Convert(this._thumbnailZoomAnchor);
			set
			{
				this._thumbnailZoomAnchor = ViewZoomAnchorConverter.Convert(value);
				this.RefreshPlaceLines();
			}
		}

		public void RefreshZoomSettings()
		{
			bool enableControls = this.EnableThumbnailZoom;
			this.ThumbnailZoomFactorNumericEdit.Enabled = enableControls;
			if (this.ZoomAnchorSummaryLabel != null)
			{
				this.ZoomAnchorSummaryLabel.Enabled = enableControls;
			}
		}
	}
}
