using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Controls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// Made with the form, not with the page: the presenter may set the anchor before the Previews page is first opened
		public AnchorPicker ZoomAnchorPicker { get; } = new AnchorPicker
		{
			Name = "ZoomAnchorPicker",
			AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.ZoomAnchor", "Zoom anchor"),
			Margin = new Padding(0, 0, 2, 0)
		};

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
			get => ViewZoomAnchorConverter.Convert(this.ZoomAnchorPicker.Value);
			set => this.ZoomAnchorPicker.Value = ViewZoomAnchorConverter.Convert(value);
		}

		public void RefreshZoomSettings()
		{
			bool enableControls = this.EnableThumbnailZoom;
			this.ThumbnailZoomFactorNumericEdit.Enabled = enableControls;
			this.ZoomAnchorPicker.Enabled = enableControls;
		}
	}
}
