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
				int barValue = (int)(ThumbnailLimits.OpacityMax * value);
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
			get => new Size((int)this.ThumbnailsWidthNumericEdit.Value, (int)this.ThumbnailsHeightNumericEdit.Value);
			set
			{
				this.ThumbnailsWidthNumericEdit.Value = value.Width;
				this.ThumbnailsHeightNumericEdit.Value = value.Height;
			}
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
		}

		public Action ThumbnailsSizeChanged { get; set; }

		private void ThumbnailSizeChanged_Handler(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			// Perform some View work that is not properly done in the Control
			this._suppressEvents = true;
			Size thumbnailSize = this.ThumbnailSize;
			thumbnailSize.Width = Math.Min(Math.Max(thumbnailSize.Width, this._minimumSize.Width), this._maximumSize.Width);
			thumbnailSize.Height = Math.Min(Math.Max(thumbnailSize.Height, this._minimumSize.Height), this._maximumSize.Height);
			this.ThumbnailSize = thumbnailSize;
			this._suppressEvents = false;

			this.ThumbnailsSizeChanged?.Invoke();
		}

	}
}
