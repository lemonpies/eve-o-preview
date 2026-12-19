using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public Size CurrentWindowSize =>
			(this.WindowState == FormWindowState.Normal) ? this.Size : this.RestoreBounds.Size;

		// The footer's line (the presenter's): kept for the shell built on the window's first show (M2), shown at once once it is
		public void ShowFooter(FooterLine line, DateTime time = default, string profile = null)
		{
			this._footer = (line, time, profile);
			this._shell?.ShowFooter(line, time, profile);
			this._generalShell?.ShowFooter(line, time, profile);
			this._previewsTabs?.SettingsShell.ShowFooter(line, time, profile);
			this._previewsTabs?.MarkersShell.ShowFooter(line, time, profile);
			this._profilesShell?.ShowFooter(line, time, profile);
			this._intelShell?.ShowFooter(line, time, profile);
			this._cycleGroupsShell?.ShowFooter(line, time, profile);
			this._setupShell?.ShowFooter(line, time, profile);
			this._aboutShell?.ShowFooter(line, time, profile);
		}

		public new Size SizeFromClientSize(Size clientSize) => clientSize;

		internal void InitShell()
		{
			// Borderless window: CreateParams in MainForm.Chrome.cs sets WS_THICKFRAME | WS_MINIMIZEBOX | WS_SYSMENU
			// and clears WS_MAXIMIZEBOX, while WM_NCCALCSIZE keeps ClientSize == Size.
			this.FormBorderStyle = FormBorderStyle.None;

			// The window's canvases fill the window (one shows at a time)
			this.InitWindowlessShell();
			this.Controls.Add(this._shellCanvas);
			this.Controls.Add(this._generalCanvas);
			this.Controls.Add(this._previewsSettingsCanvas);
			this.Controls.Add(this._previewsMarkersCanvas);
			this.Controls.Add(this._profilesCanvas);
			this.Controls.Add(this._intelCanvas);
			this.Controls.Add(this._cycleGroupsCanvas);
			this.Controls.Add(this._charactersCanvas);
			this.Controls.Add(this._setupCanvas);
			this.Controls.Add(this._aboutCanvas);

			this.InitChrome();
			this.ApplyV6ShellStyle();
		}

		// Shows the page with this key: the General page's (the start page's) item; does nothing for another key. Every page is drawn on a
		// canvas of its own (General, Previews, Characters, Cycle groups, Intel, Profiles, Setup and About)
		public bool ShowPage(string pageName)
		{
			if (string.Equals(pageName, MainForm.ProfileGeneralTab, StringComparison.OrdinalIgnoreCase))
			{
				this.ShowMenuItem(SettingsShell.GeneralItem);
				return true;
			}

			return false;
		}

		// Keyboard navigation: Ctrl+Tab and Ctrl+Shift+Tab move between pages (SHOULD-10);
		// Alt+Space opens the borderless window menu and Alt+F4 closes the window.
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			if (keyData == (Keys.Control | Keys.Tab))
			{
				this.SelectNextPage(forward: true);
				return true;
			}
			if (keyData == (Keys.Control | Keys.Shift | Keys.Tab))
			{
				this.SelectNextPage(forward: false);
				return true;
			}
			if (keyData == (Keys.Alt | Keys.Space))
			{
				this.OpenWindowSystemMenu();
				return true;
			}
			if (keyData == (Keys.Alt | Keys.F4))
			{
				this.Close();
				return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		// Ctrl+Tab and Ctrl+Shift+Tab: the side menu's next or previous item, round
		private void SelectNextPage(bool forward)
		{
			int count = SettingsShell.ItemCount;
			int current = Math.Max(0, this._shownMenuItem);
			this.MenuItemChosen(forward ? ((current + 1) % count) : ((current - 1 + count) % count));
		}

		public void RestoreWindowPlacement(Point location, Size size, bool minimized)
		{
			// Restore size if valid, clamped to minimums and screen bounds
			if (size.Width > 0 && size.Height > 0)
			{
				int targetWidth = Math.Max(this.MinimumSize.Width, size.Width);
				int targetHeight = Math.Max(this.MinimumSize.Height, size.Height);

				Screen currentScreen = Screen.FromPoint(location);
				if (currentScreen != null)
				{
					targetWidth = Math.Min(targetWidth, currentScreen.WorkingArea.Width);
					targetHeight = Math.Min(targetHeight, currentScreen.WorkingArea.Height);
				}

				this.Size = new Size(targetWidth, targetHeight);
			}

			if (IsLocationVisible(location))
			{
				this.StartPosition = FormStartPosition.Manual;
				this.Location = location;
			}

			if (minimized)
			{
				this.WindowState = FormWindowState.Minimized;
			}
		}

		// Closes and recreates the window on the same page on theme change (T2)
		public void RecreateWindow()
		{
			// The files and logs window is owned by this window, and Windows destroys an owned window with its owner's handle: the recreation
			// waits until the window is closed (the setup wizard does the same for a theme chosen in it)
			if (this.DeferRecreateWhileFilesAndLogsOpen())
			{
				return;
			}

			// Null unless debug mode is on: then nothing is timed
			PageSwitchTiming timing = this.TakeThemeTiming();
			Point loc = this.CurrentWindowLocation;
			Size sz = this.CurrentWindowSize;
			bool minimized = this.IsCurrentlyMinimized;

			this.SuspendLayout();
			// The window and the canvases in it (MainForm.ThemingHandles.cs)
			int handles = MainForm.RemakeHandles(this);
			this.RestoreWindowPlacement(loc, sz, minimized);
			if (MainForm.NeedsDarkThemeFallback())
			{
				if (this.IsEffectiveDarkTheme())
				{
					this.ApplyDarkFallbackTheme(this);
				}
				else
				{
					// The reset takes the dark fallback's colours off the shell too; a window opened in the light theme has the shell in the
					// palette
					this.ApplyLightFallbackTheme(this);
					this.ApplyV6ShellStyle();
				}
			}
			else
			{
				MainForm.ApplyGridsSystemColorsIn(this);
			}
			// The shell's buttons and those of the page in front draw in the new colour mode (MainForm.ThemingButtons.cs)
			MainForm.RenewButtonLooks(this);
			this.ResumeLayout(true);
			this.EndThemeTiming(timing, handles);
		}
	}
}
