using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Size _lastSize = new Size(384, 216);

		public RatioLockToggle ThumbnailSizeRatioLockToggle { get; private set; }
		public TrackBar ThumbnailScaleTrackBar { get; private set; }
		public Label ThumbnailScaleLabel { get; private set; }
		public Label ThumbnailScaleValueLabel { get; private set; }

		public bool LockThumbnailSizeRatio
		{
			get => this.ThumbnailSizeRatioLockToggle != null && this.ThumbnailSizeRatioLockToggle.Checked;
			set
			{
				if (this.ThumbnailSizeRatioLockToggle != null)
				{
					this.ThumbnailSizeRatioLockToggle.Checked = value;
				}
			}
		}

		private static void RemoveSpinButtons(NumericUpDown numeric)
		{
			void Adjust()
			{
				if (numeric.Controls.Count > 0)
				{
					numeric.Controls[0].Visible = false;
					numeric.Controls[0].Enabled = false;
					if (numeric.Controls.Count > 1)
					{
						numeric.Controls[1].Width = numeric.ClientSize.Width - numeric.Controls[1].Left;
					}
				}
			}

			Adjust();
			numeric.HandleCreated += (s, e) => Adjust();
			numeric.Resize += (s, e) => Adjust();
			numeric.Layout += (s, e) => Adjust();
		}

		private void InitSizeControls(FlowLayoutPanel sizeRow, FlowLayoutPanel displayFlow)
		{
			RemoveSpinButtons(this.ThumbnailsWidthNumericEdit);
			RemoveSpinButtons(this.ThumbnailsHeightNumericEdit);

			this.ThumbnailSizeRatioLockToggle = new RatioLockToggle
			{
				Name = "ThumbnailSizeRatioLockToggle",
				Size = new Size(this.LogicalToDeviceUnits(26), this.LogicalToDeviceUnits(26)),
				Margin = new Padding(2, 0, 0, 0),
				AccessibleName = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailSizeRatioLockToggle.AccessibleName",
					"Lock aspect ratio")
			};
			this.ThumbnailSizeRatioLockToggle.CheckedChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this._lastSize = this.ThumbnailSize;
					this.OptionChanged_Handler(this.ThumbnailSizeRatioLockToggle, EventArgs.Empty);
				}
			};
			sizeRow.Controls.Add(this.ThumbnailSizeRatioLockToggle);

			// Scale Row
			FlowLayoutPanel scaleRow = new FlowLayoutPanel
			{
				Name = "ThumbnailScaleRow",
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 1, 2, 1)
			};

			this.ThumbnailScaleLabel = new Label
			{
				Name = "ThumbnailScaleLabel",
				Text = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ScaleLabel", "Scale:"),
				AutoSize = true,
				Margin = new Padding(0, 3, 2, 0)
			};

			this.ThumbnailScaleTrackBar = new TrackBar
			{
				Name = "ThumbnailScaleTrackBar",
				AutoSize = false,
				Width = this.LogicalToDeviceUnits(130),
				Height = this.LogicalToDeviceUnits(30),
				Margin = new Padding(0, 0, 4, 0),
				TickStyle = TickStyle.None,
				TabStop = true,
				AccessibleRole = AccessibleRole.Slider,
				SmallChange = 5,
				LargeChange = 50,
				AccessibleName = LocalizationExtensions.GetString(
					$"{this.Name}.ContentTabControl.ThumbnailTabPage.ThumbnailScaleTrackBar.AccessibleName",
					"Preview scale")
			};

			this.ThumbnailScaleTrackBar.Scroll += this.ThumbnailScaleTrackBar_Scroll;
			this.ThumbnailScaleTrackBar.ValueChanged += this.ThumbnailScaleTrackBar_ValueChanged;

			this.ThumbnailScaleValueLabel = new Label
			{
				Name = "ThumbnailScaleValueLabel",
				Text = $"{this.ThumbnailSize.Width}x{this.ThumbnailSize.Height}",
				AutoSize = true,
				Margin = new Padding(0, 3, 2, 0)
			};

			scaleRow.Controls.Add(this.ThumbnailScaleLabel);
			scaleRow.Controls.Add(this.ThumbnailScaleTrackBar);
			scaleRow.Controls.Add(this.ThumbnailScaleValueLabel);

			displayFlow.Controls.Add(scaleRow);

			this.UpdateScaleSlider();
		}

		private void UpdateScaleSlider()
		{
			if (this.ThumbnailScaleTrackBar == null)
			{
				return;
			}

			int w = this.ThumbnailSize.Width;
			int h = this.ThumbnailSize.Height;
			if (w <= 0 || h <= 0)
			{
				return;
			}

			double ratio = (double)w / h;
			int minW = Math.Max(this._minimumSize.Width, (int)Math.Ceiling(this._minimumSize.Height * ratio));
			int maxW = Math.Min(this._maximumSize.Width, (int)Math.Floor(this._maximumSize.Height * ratio));
			if (maxW < minW)
			{
				maxW = minW;
			}

			bool before = this._suppressEvents;
			this._suppressEvents = true;
			this.ThumbnailScaleTrackBar.Minimum = minW;
			this.ThumbnailScaleTrackBar.Maximum = maxW;
			this.ThumbnailScaleTrackBar.Value = Math.Min(Math.Max(w, minW), maxW);
			this.UpdateScaleLabel();
			this._suppressEvents = before;
		}

		private void UpdateScaleLabel()
		{
			if (this.ThumbnailScaleValueLabel != null)
			{
				this.ThumbnailScaleValueLabel.Text = $"{this.ThumbnailSize.Width}x{this.ThumbnailSize.Height}";
			}
		}

		private void ThumbnailScaleTrackBar_Scroll(object sender, EventArgs e)
		{
			this.ApplyScaleSliderChange();
		}

		private void ThumbnailScaleTrackBar_ValueChanged(object sender, EventArgs e)
		{
			this.ApplyScaleSliderChange();
		}

		private void ApplyScaleSliderChange()
		{
			if (this._suppressEvents)
			{
				return;
			}

			int newWidth = this.ThumbnailScaleTrackBar.Value;
			double ratio = (this._lastSize.Height > 0)
				? (double)this._lastSize.Width / this._lastSize.Height
				: (16.0 / 9.0);
			int newHeight = (int)Math.Round(newWidth / ratio);

			newWidth = Math.Min(Math.Max(newWidth, this._minimumSize.Width), this._maximumSize.Width);
			newHeight = Math.Min(Math.Max(newHeight, this._minimumSize.Height), this._maximumSize.Height);

			this._suppressEvents = true;
			this.ThumbnailsWidthNumericEdit.Value = newWidth;
			this.ThumbnailsHeightNumericEdit.Value = newHeight;
			this._lastSize = new Size(newWidth, newHeight);
			this.UpdateScaleLabel();
			this._suppressEvents = false;

			this.ThumbnailsSizeChanged?.Invoke();
		}
	}
}
