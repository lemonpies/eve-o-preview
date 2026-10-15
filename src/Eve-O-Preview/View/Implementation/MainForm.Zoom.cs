using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        private readonly Dictionary<ViewZoomAnchor, RadioButton> _zoomAnchorMap;
        private ViewZoomAnchor _cachedThumbnailZoomAnchor;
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
            get => GetAnchor(this._zoomAnchorMap, ref this._cachedThumbnailZoomAnchor);
            set => SetAnchor(this._zoomAnchorMap, ref this._cachedThumbnailZoomAnchor, value);
        }

        public void RefreshZoomSettings()
        {
            bool enableControls = this.EnableThumbnailZoom;
            this.ThumbnailZoomFactorNumericEdit.Enabled = enableControls;
            this.ZoomAnchorPanel.Enabled = enableControls;
        }

        private void InitZoomAnchorMap()
        {
            InitAnchorMap(this._zoomAnchorMap,
                this.ZoomAanchorNWRadioButton, this.ZoomAanchorNRadioButton, this.ZoomAanchorNERadioButton,
                this.ZoomAanchorWRadioButton, this.ZoomAanchorCRadioButton, this.ZoomAanchorERadioButton,
                this.ZoomAanchorSWRadioButton, this.ZoomAanchorSRadioButton, this.ZoomAanchorSERadioButton);
        }
	}
}
