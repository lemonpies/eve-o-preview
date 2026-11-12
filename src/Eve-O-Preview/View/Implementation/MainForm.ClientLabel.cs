using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The Overlay page's place for the per-character label (the Characters page's Label column): one position picker in the
	// Character label card, next to the character label's and the cycle group indicator's. The label is drawn in the character
	// label's font, colour and outline, so it has no look settings of its own
	public partial class MainForm
	{
		public Label ClientLabelPositionLabel { get; private set; }
		public AnchorPicker ClientLabelAnchorPicker { get; private set; }

		public Action<ZoomAnchor> ClientLabelAnchorChanged { get; set; }

		public ZoomAnchor ClientLabelAnchor
		{
			get => this.ClientLabelAnchorPicker?.Value ?? ThumbnailLimits.ClientLabelAnchorDefault;
			set
			{
				if (this.ClientLabelAnchorPicker == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.ClientLabelAnchorPicker.Value = value;
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// The caption with its picker beside it, a row of its own under the character label's and the cycle group indicator's pickers
		private Control BuildClientLabelPositionRow()
		{
			this.ClientLabelPositionLabel = new Label
			{
				Name = "ClientLabelPositionLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelPositionLabel", "Label position:"),
				AutoSize = true,
				// 4 px to its input, as every label of a label row has
				Margin = new Padding(0, 3, 4, 0)
			};
			this.ClientLabelAnchorPicker = new AnchorPicker
			{
				Name = "ClientLabelAnchorPicker",
				AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.ClientLabelAnchor", "Character label (Label column) position"),
				Value = ThumbnailLimits.ClientLabelAnchorDefault,
				Margin = new Padding(0, 0, 0, 0)
			};
			this.ClientLabelAnchorPicker.ValueChanged += (s, e) =>
			{
				if (!this._suppressEvents)
				{
					this.ClientLabelAnchorChanged?.Invoke(this.ClientLabelAnchorPicker.Value);
				}
			};

			FlowLayoutPanel row = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(2, 2, 2, 2)
			};
			row.Controls.Add(this.ClientLabelPositionLabel);
			row.Controls.Add(this.ClientLabelAnchorPicker);
			return row;
		}

		private void SetClientLabelToolTip(ToolTip toolTip)
		{
			toolTip.SetToolTip(this.ClientLabelAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelAnchorPicker.ToolTip",
				"Corner or edge of the preview where a character's label (the Label column on the Characters page) is drawn, in the character label's font and colours. Default: S"));
		}
	}
}
