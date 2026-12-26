using System.Windows.Forms;

namespace EveOPreview.View
{
	// The settings window first appears drawn (FirstShowGate): invisible until its controls are laid out and painted
	public partial class MainForm
	{
		private FirstShowGate _firstShow;

		// The gate of the window's first show; a test reads and sets its fields
		internal FirstShowGate FirstShow => this._firstShow ??= new FirstShowGate(this);

		// The first show asked for is the start's own (Application.Run shows its main form), and the window starts in the system tray: true from
		// the presenter's start until that show, which is left out. A test reads it
		internal bool StartsInTray { get; private set; }

		public void StartInTray()
		{
			this.StartsInTray = true;
		}

		protected override void SetVisibleCore(bool value)
		{
			// The start in the system tray: the window stays hidden, off the taskbar, and builds nothing, but has its handle: a second start's
			// restore message (WndProc), the end of the Windows session and a close all come to it. Its first show is then the one that opens it
			// from the tray, below
			if (value && this.StartsInTray)
			{
				this.StartsInTray = false;
				_ = this.Handle;
				return;
			}

			// The shell is built, and its data read, on the window's first show (M2), with the page the window opens on; every other page on
			// its first visit (MainForm.LazyPages.cs)
			if (value)
			{
				this.EnsureShownPage();
			}

			this.FirstShow.OnSetVisible(value, base.SetVisibleCore);
		}
	}
}