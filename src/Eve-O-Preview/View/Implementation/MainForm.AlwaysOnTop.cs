using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.View.Windowless;

namespace EveOPreview.View
{
	// the Setup page's Always on top (app-wide, off by default): the settings window's TopMost, which holds the value, and what follows it
	public partial class MainForm
	{
		// The start's notices that are open (ShowStartNotice): they have no owner, so Windows doesn't move them with the settings window
		private readonly List<DialogWindow> _openStartNotices = new List<DialogWindow>();

		public Action<bool> SettingsWindowAlwaysOnTopChanged { get; set; }

		// The dialogs open beside the window (02's Dummy preview) and the start's notices change with it. The window itself is last: a change of
		// TopMost activates its window, and the player is in this one
		public bool SettingsWindowAlwaysOnTop
		{
			get => this.TopMost;
			set
			{
				if (this.TopMost != value)
				{
					foreach (DialogWindow open in this._openStartNotices.Concat(this.OwnedForms.OfType<DialogWindow>()).ToList())
					{
						open.TopMost = value;
					}

					this.TopMost = value;
				}

				this.ShowSetupValues();
			}
		}

		// The box ticked or unticked on the Setup page: the window follows at once, and the presenter saves it
		private void AlwaysOnTopEdited(bool on)
		{
			this.SettingsWindowAlwaysOnTop = on;
			this.SettingsWindowAlwaysOnTopChanged?.Invoke(on);
		}

		// The window restored comes over the other programs' windows also while it doesn't stay on top: on top for a moment, as a dialog that
		// opens (DialogWindow.OnShown). A second start restores it from another process, where Windows may refuse it the foreground
		private void ComeOverOtherWindows()
		{
			if (!this.TopMost)
			{
				this.TopMost = true;
				this.TopMost = false;
			}
		}
	}
}
