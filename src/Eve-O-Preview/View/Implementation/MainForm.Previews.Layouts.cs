using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Previews" page: the card "Previews and layouts" (always on top, hide when no client is active, track client locations, a unique
	// layout for each client; moved from Start). The check boxes are the Designer controls of Start: they keep their save path (the
	// settings changed event) and are pushed and read whether or not the page is built
	public partial class MainForm
	{
		public GroupBox PreviewsGroupBox { get; private set; }

		private void BuildPreviewsAndLayoutsCard(FlowLayoutPanel column)
		{
			this.PreviewsGroupBox = new GroupBox
			{
				Name = "PreviewsGroupBox",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ThumbnailTabPage.PreviewsGroupBox", "Previews and layouts"),
				Width = this.LogicalToDeviceUnits(245),
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowOnly,
				Padding = new Padding(4, 1, 4, 1),
				Margin = new Padding(2, 0, 2, 2)
			};

			FlowLayoutPanel flow = new FlowLayoutPanel
			{
				Dock = DockStyle.Fill,
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				Padding = new Padding(0),
				Margin = new Padding(0)
			};

			foreach (CheckBox box in this.PreviewsAndLayoutsCheckBoxes())
			{
				box.AutoSize = true;
				box.Margin = new Padding(2, 1, 2, 1);
				flow.Controls.Add(box);
			}

			this.PreviewsGroupBox.Controls.Add(flow);
			column.Controls.Add(this.PreviewsGroupBox);
		}

		private CheckBox[] PreviewsAndLayoutsCheckBoxes()
		{
			return new[]
			{
				this.ShowThumbnailsAlwaysOnTopCheckBox, this.HideThumbnailsOnLostFocusCheckBox,
				this.EnableClientLayoutTrackingCheckBox, this.EnablePerClientThumbnailsLayoutsCheckBox
			};
		}

		// Wraps the card's check boxes inside the card's widest line instead of widening it (the width itself: FitAndBalanceCards)
		private void UpdatePreviewsAndLayoutsCard(int contentW)
		{
			foreach (CheckBox box in this.PreviewsAndLayoutsCheckBoxes())
			{
				this.UpdateMultilineCheckBox(box, contentW);
			}
		}

		private void SetPreviewsAndLayoutsToolTips()
		{
			string prefix = $"{this.Name}.ContentTabControl.ThumbnailTabPage.";
			this._previewsToolTip.SetToolTip(this.ShowThumbnailsAlwaysOnTopCheckBox, LocalizationExtensions.GetString(
				prefix + "ShowThumbnailsAlwaysOnTopCheckBox.ToolTip",
				"Keeps the previews on top of all other windows. Default: On"));
			this._previewsToolTip.SetToolTip(this.HideThumbnailsOnLostFocusCheckBox, LocalizationExtensions.GetString(
				prefix + "HideThumbnailsOnLostFocusCheckBox.ToolTip",
				"Hides all previews while no EVE client is in front, after about 1 second, so a quick switch to another window does not hide them. Default: Off"));
			this._previewsToolTip.SetToolTip(this.EnableClientLayoutTrackingCheckBox, LocalizationExtensions.GetString(
				prefix + "EnableClientLayoutTrackingCheckBox.ToolTip",
				"Remembers where each EVE client's window is, puts it back when the client is activated or started, and tracks it whenever the client comes to the front. Default: Off"));
			this._previewsToolTip.SetToolTip(this.EnablePerClientThumbnailsLayoutsCheckBox, LocalizationExtensions.GetString(
				prefix + "EnablePerClientThumbnailsLayoutsCheckBox.ToolTip",
				"Each EVE client that is in front has its own places for the previews. Default: Off"));
		}
	}
}
