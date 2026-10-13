using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public void ShowNotice(string message)
		{
			if (this.NotifyIcon != null && this.NotifyIcon.Visible)
			{
				this.NotifyIcon.ShowBalloonTip(4000, "EVE-O Preview", message, ToolTipIcon.Info);
			}

			ThumbnailView.FlashActive();
		}
	}
}
