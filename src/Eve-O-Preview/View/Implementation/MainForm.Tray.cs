using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The tray icon's menu (TR1-TR27): the engine's TrayMenuWindow, opened at the cursor on a right-click of the tray icon (TR24) with the
	// rows TrayMenuItems draws; a double-click on the icon still opens the settings window (TR25)
	public partial class MainForm
	{
		private TrayMenuWindow _trayMenu;

		public Func<(IReadOnlyList<string> Names, string Active)> TrayProfilesRequested { get; set; }
		public Func<bool> TrayPreviewsHiddenRequested { get; set; }
		public Func<bool> TrayHotkeysOnRequested { get; set; }
		public Action TrayHideAllPreviewsToggled { get; set; }
		public Action TrayHotkeysToggled { get; set; }

		private void InitTrayMenu()
		{
			this.NotifyIcon.MouseUp += this.NotifyIconMouseUp;
		}

		private void NotifyIconMouseUp(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				this.OpenTrayMenu(Cursor.Position);
			}
		}

		// A double-click with the left button opens the settings window (TR25); a right double-click is two menu opens, never a restore
		private void NotifyIconMouseDoubleClick(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				this.RestoreMainForm_Handler(sender, e);
			}
		}

		// The menu's rows as things stand now: the profiles, the active one's tick and the two ticked rows read at each open
		internal IReadOnlyList<TrayMenuItem> TrayItemsNow()
		{
			(IReadOnlyList<string> names, string active) = this.TrayProfilesRequested?.Invoke() ?? (this._profileNames, this._activeProfileName);
			return TrayMenuItems.Build(names, active,
				this.TrayPreviewsHiddenRequested?.Invoke() ?? false, this.TrayHotkeysOnRequested?.Invoke() ?? true);
		}

		// The menu as it stands now, in the window's theme, at the window's scale
		private void OpenTrayMenu(Point cursor)
		{
			this._trayMenu?.Close();
			IReadOnlyList<TrayMenuItem> items = this.TrayItemsNow();
			TrayMenuWindow menu = new TrayMenuWindow(items, this.ShellPalette(), LocalizationExtensions.CurrentLanguage, Ui.Dpi(this) / 96f);
			menu.Chosen += (sender, item) => this.TrayItemChosen(item);
			menu.FormClosed += (sender, e) =>
			{
				if (this._trayMenu == menu)
				{
					this._trayMenu = null;
				}
			};
			this._trayMenu = menu;
			menu.ShowAt(cursor);
		}

		// A row chosen: a profile is activated (TR4), the two ticked rows toggle what they show (TR10), the last two open the settings window
		// and close EVE-BridgeView as Restore and Exit did (TR11, TR13)
		private void TrayItemChosen(TrayMenuItem item)
		{
			switch (item.Id)
			{
				case TrayMenuItems.HideAllPreviewsId:
					this.TrayHideAllPreviewsToggled?.Invoke();
					break;
				case TrayMenuItems.HotkeysOnId:
					this.TrayHotkeysToggled?.Invoke();
					break;
				case TrayMenuItems.OpenSettingsId:
					this.RestoreMainForm_Handler(this, EventArgs.Empty);
					break;
				case TrayMenuItems.CloseId:
					this.ApplicationExitRequested?.Invoke();
					break;
				default:
					string profile = TrayMenuItems.ProfileOf(item);
					// No switch under a window modal over the settings window (the setup wizard, a dialog): it edits the profile active now
					if (profile != null && !this.ModalWindowOpen)
					{
						this.ProfileActivateRequested?.Invoke(profile);
					}

					break;
			}
		}
	}
}
