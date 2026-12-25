using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.View.Windowless.Pages;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The active profile's icon (IconName), which picks its colour square: the page is updated only when it changes (see AppIcon.Set). A
		// colour is kept as it is, a named one of the six (Palette.SwatchOf) or a picked "#RRGGBB" (Palette.CustomColorOf); it is not put on the
		// window or the tray, which keep the original icon (ShowOriginalIcon)
		private readonly AppIcon _appIcon = new AppIcon(name => AppIcon.IsLegacyName(name) || ProfilesPage.IsColourId(name));

		// Kept here and shown by the Setup page (MainForm.SetupCanvas.cs)
		public bool MinimizeToTray
		{
			get => this._minimizeToTray;
			set
			{
				if (this._minimizeToTray == value)
				{
					return;
				}

				this._minimizeToTray = value;
				this.ShowSetupValues();
				this.OptionChanged_Handler(this, EventArgs.Empty);
			}
		}

		public bool StartMinimized
		{
			get => this._startMinimized;
			set
			{
				if (this._startMinimized == value)
				{
					return;
				}

				this._startMinimized = value;
				this.ShowSetupValues();
				this.OptionChanged_Handler(this, EventArgs.Empty);
			}
		}

		public bool MinimizeInsteadOfClosing
		{
			get => this._minimizeInsteadOfClosing;
			set
			{
				if (this._minimizeInsteadOfClosing == value)
				{
					return;
				}

				this._minimizeInsteadOfClosing = value;
				this.ShowSetupValues();
				this.OptionChanged_Handler(this, EventArgs.Empty);
			}
		}

		// What the profile stored or the user picked, as handed in last: "" stays "" until an icon is picked, so a save of the
		// settings doesn't turn the profile's empty IconName into the default icon's name
		private string _iconNameHandedIn = "";

		public string IconName
		{
			// The icon in effect, except that a name handed in empty (a profile that never picked one) reads back empty
			get => string.IsNullOrEmpty(this._iconNameHandedIn) ? "" : this._appIcon.Name;
			set
			{
				this._iconNameHandedIn = value;

				// The same icon as before: nothing changes (every profile switch sets it)
				if (!this._appIcon.Set(value))
				{
					return;
				}

				// the profile's icon only picks its colour square on the Profiles page. The window's top left, the taskbar and the tray
				// always show EVE-O's original icon, whatever profile is active (ShowOriginalIcon)
				this._appIcon.Applied();

				// The Profiles page shows the active profile's colour square and, while it is selected, the icon box
				if (!string.IsNullOrEmpty(this._activeProfileName))
				{
					this.SetProfileIcon(this._activeProfileName, this._appIcon.Name);
				}

				this.ShowProfiles();
			}
		}

		// EVE-O's original icon (original-icon.ico) on the window, its top-left box, the taskbar and the tray: set
		// once, when the window is made (InitChrome); no profile and no icon setting changes it
		private void ShowOriginalIcon()
		{
			// A missing or invalid icon resource (null): the window and the tray keep the icon the designer set
			Icon icon = MainForm.LoadOriginalIcon();
			if (icon != null)
			{
				this.Icon = icon;
				this.NotifyIcon.Icon = icon;
			}
		}

		// EVE-O's original icon as a new icon of the caller's, which disposes it with its window: the settings window's and every
		// drawn dialog's (DialogWindow: its taskbar button); null when the resource is missing or invalid
		internal static Icon LoadOriginalIcon()
		{
			try
			{
				return Windowless.IconRegistry.Logo();
			}
			catch (Exception)
			{
				// Missing or invalid icon resource: the window keeps the icon it has
				return null;
			}
		}
	}
}
