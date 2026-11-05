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

		// The caption with its picker under it, between the character label's and the cycle group indicator's pickers: on a row of its own
		// the card was too tall for the page to hold the game log's card without a scroll bar
		private Control BuildClientLabelPositionColumn()
		{
			this.ClientLabelPositionLabel = new Label
			{
				Name = "ClientLabelPositionLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelPositionLabel", "Label position:"),
				AutoSize = true,
				Margin = new Padding(0, 1, 0, 2)
			};
			this.ClientLabelAnchorPicker = new AnchorPicker
			{
				Name = "ClientLabelAnchorPicker",
				AccessibleName = "Character label (Label column) position",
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

			FlowLayoutPanel column = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Margin = new Padding(0, 1, 8, 1)
			};
			column.Controls.Add(this.ClientLabelPositionLabel);
			column.Controls.Add(this.ClientLabelAnchorPicker);
			return column;
		}

		private void SetClientLabelToolTip(ToolTip toolTip)
		{
			toolTip.SetToolTip(this.ClientLabelAnchorPicker, LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.OverlayTabPage.ClientLabelAnchorPicker.ToolTip",
				"Corner or edge of the preview where a character's label (the Label column on the Characters page) is drawn, in the character label's font and colours. Default: S"));
		}
	}
}
