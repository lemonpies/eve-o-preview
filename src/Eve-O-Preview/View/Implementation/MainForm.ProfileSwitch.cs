using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public Action ViewShown { get; set; }

		protected override void OnVisibleChanged(EventArgs e)
		{
			base.OnVisibleChanged(e);
			if (this.Visible)
			{
				this.ViewShown?.Invoke();
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			if (this.Visible && this.WindowState != FormWindowState.Minimized)
			{
				this.ViewShown?.Invoke();
			}
		}
	}
}
