using System;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The window's size as the player left it: the window opens at the shell's size for its language (README section 3) and keeps it until
	// the player resizes it
	public partial class MainForm
	{
		private bool _userResizedWindow;
		private bool _updatingAutomaticWindowSize;
		private bool _initialized;

		protected override void OnClientSizeChanged(EventArgs e)
		{
			base.OnClientSizeChanged(e);
			this.NoteUserResize();
		}

		protected override void OnResizeEnd(EventArgs e)
		{
			base.OnResizeEnd(e);
			this.NoteUserResize();
		}

		// A size the window took that is not the shell's, after it was built and not set by the window itself, is the player's
		private void NoteUserResize()
		{
			if (!this._initialized || this._updatingAutomaticWindowSize)
			{
				return;
			}

			if (this.ClientSize != this.ShellWindowSize())
			{
				this._userResizedWindow = true;
			}
		}
	}
}
