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
				bool before = this._suppressEvents;
				this._suppressEvents = true;
				this.ThumbnailsWidthNumericEdit.Value = value.Width;
				this.ThumbnailsHeightNumericEdit.Value = value.Height;
				this._lastSize = value;
				this.UpdateScaleSlider();
				this._suppressEvents = before;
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
			this.ThumbnailsWidthNumericEdit.Minimum = minimumSize.Width;
			this.ThumbnailsWidthNumericEdit.Maximum = maximumSize.Width;
			this.ThumbnailsHeightNumericEdit.Minimum = minimumSize.Height;
			this.ThumbnailsHeightNumericEdit.Maximum = maximumSize.Height;
			this.UpdateScaleSlider();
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

			if (this.LockThumbnailSizeRatio && this._lastSize.Width > 0 && this._lastSize.Height > 0)
			{
				double ratio = (double)this._lastSize.Width / this._lastSize.Height;
				if (ReferenceEquals(sender, this.ThumbnailsHeightNumericEdit))
				{
					int h = Math.Min(Math.Max((int)this.ThumbnailsHeightNumericEdit.Value, this._minimumSize.Height), this._maximumSize.Height);
					int w = (int)Math.Round(h * ratio);
					w = Math.Min(Math.Max(w, this._minimumSize.Width), this._maximumSize.Width);
					h = (int)Math.Round(w / ratio);
					h = Math.Min(Math.Max(h, this._minimumSize.Height), this._maximumSize.Height);
					thumbnailSize = new Size(w, h);
				}
				else
				{
					int w = Math.Min(Math.Max((int)this.ThumbnailsWidthNumericEdit.Value, this._minimumSize.Width), this._maximumSize.Width);
					int h = (int)Math.Round(w / ratio);
					h = Math.Min(Math.Max(h, this._minimumSize.Height), this._maximumSize.Height);
					w = (int)Math.Round(h * ratio);
					w = Math.Min(Math.Max(w, this._minimumSize.Width), this._maximumSize.Width);
					thumbnailSize = new Size(w, h);
				}
			}
			else
			{
				thumbnailSize.Width = Math.Min(Math.Max(thumbnailSize.Width, this._minimumSize.Width), this._maximumSize.Width);
				thumbnailSize.Height = Math.Min(Math.Max(thumbnailSize.Height, this._minimumSize.Height), this._maximumSize.Height);
			}

			this.ThumbnailsWidthNumericEdit.Value = thumbnailSize.Width;
			this.ThumbnailsHeightNumericEdit.Value = thumbnailSize.Height;
			this._lastSize = thumbnailSize;
			this.UpdateScaleSlider();
			this._suppressEvents = false;

			this.ThumbnailsSizeChanged?.Invoke();
		}

	}
}
