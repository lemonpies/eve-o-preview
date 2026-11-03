using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public double ThumbnailOpacity
		{
			get => Math.Min(this.ThumbnailOpacityTrackBar.Value / (double)ThumbnailLimits.OpacityMax, 1.00);
			set
			{
				int barValue = ThumbnailLimits.OpacityPercentOf(value);
				if (barValue > ThumbnailLimits.OpacityMax)
				{
					barValue = ThumbnailLimits.OpacityMax;
				}
				else if (barValue < ThumbnailLimits.OpacityMin)
				{
					barValue = ThumbnailLimits.OpacityMin;
				}

				this.ThumbnailOpacityTrackBar.Value = barValue;
			}
		}

		public Size ThumbnailSize
		{
			get => (this.ThumbnailSizeEditor != null) ? this.ThumbnailSizeEditor.PreviewSize : this._seenThumbnailSize;
			set => this.PushSizeEditor(value, this._seenThumbnailLock);
		}

		public bool ShowThumbnailOverlays
		{
			get => this.ShowThumbnailOverlaysCheckBox.Checked;
			set => this.ShowThumbnailOverlaysCheckBox.Checked = value;
		}

		public bool ShowThumbnailFrames
		{
			get => this.ShowThumbnailFramesCheckBox.Checked;
			set => this.ShowThumbnailFramesCheckBox.Checked = value;
		}
		public bool LockThumbnailLocation
		{
			get => this.LockThumbnailLocationCheckbox.Checked;
			set => this.LockThumbnailLocationCheckbox.Checked = value;
		}
		public bool ThumbnailSnapToGrid
		{
			get => this.ThumbnailSnapToGridCheckBox.Checked;
			set
			{
				this.ThumbnailSnapToGridCheckBox.Checked = value;
				this.UpdateThumbnailSnapToGridEnabledState();
			}
		}

		private void UpdateThumbnailSnapToGridEnabledState()
		{
			bool enabled = this.ThumbnailSnapToGridCheckBox.Checked;
			if (this.SnapXLabel != null) this.SnapXLabel.Enabled = enabled;
			if (this.ThumbnailSnapToGridSizeXNumericEdit != null) this.ThumbnailSnapToGridSizeXNumericEdit.Enabled = enabled;
			if (this.SnapYLabel != null) this.SnapYLabel.Enabled = enabled;
			if (this.ThumbnailSnapToGridSizeYNumericEdit != null) this.ThumbnailSnapToGridSizeYNumericEdit.Enabled = enabled;
		}

		private void UpdatePreventPreviewEnabledState()
		{
			bool enabled = this.PreventPreviewsCheckBox.Checked;
			if (this.DoNotDisplayPreviewColour != null) this.DoNotDisplayPreviewColour.Enabled = enabled;
			if (this.PreventPreviewColorButton != null) this.PreventPreviewColorButton.Enabled = enabled;
		}
		public int ThumbnailSnapToGridSizeX
		{
			get => (int)ThumbnailSnapToGridSizeXNumericEdit.Value;
			set => ThumbnailSnapToGridSizeXNumericEdit.Value = value;
		}
		public int ThumbnailSnapToGridSizeY
		{
			get => (int)ThumbnailSnapToGridSizeYNumericEdit.Value;
			set => ThumbnailSnapToGridSizeYNumericEdit.Value = value;
		}

		public void SetThumbnailSizeLimitations(Size minimumSize, Size maximumSize)
		{
			this._minimumSize = minimumSize;
			this._maximumSize = maximumSize;
			this.PushSizeEditor(this.ThumbnailSize, this._seenThumbnailLock);
		}

		public Action ThumbnailsSizeChanged { get; set; }

	}
}
