using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		// The active profile's icon (IconName), which picks its colour square: the page is updated only when it changes (see AppIcon.Set).
		// it is no longer put on the window or the tray, which keep the original icon (ShowOriginalIcon)
		private readonly AppIcon _appIcon = new AppIcon(name => Properties.Resources.ResourceManager.GetObject(name) != null);

		private ToolTip _unminimizeNextInCycleToolTip;
		// Kept here and shown by the "Preferences and look…" window while it is open (MainForm.Preferences.cs)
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
				this._preferencesWindow?.ShowValues();
				this.UpdateCloseButtonToolTip();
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

				// the profile's icon only picks its colour square on the Profiles page. The window's top left, the taskbar and
				// the tray always show EVE-O's original icon, whatever profile is active (ShowOriginalIcon)
				this._appIcon.Applied();

				// The Profiles page's icon box shows the live icon while its card shows the active profile or none (another profile's icon is
				// that profile's own)
				if (this.IconCombo != null && !this.CardShowsOtherProfile)
				{
					bool suppress = this._suppressEvents;
					this._suppressEvents = true;
					this.IconCombo.SelectedItem = this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
					this._suppressEvents = suppress;
				}
				if (!string.IsNullOrEmpty(this._activeProfileName))
				{
					this.SetProfileIcon(this._activeProfileName, this._appIcon.Name);
				}
				this.FillProfilesList();
			}
		}

		// EVE-O's original icon (IconDefault, the picture of original-icon.ico) on the window, its top-left box, the taskbar and the tray: set
		// once, when the window is made (InitChrome); no profile and no icon setting changes it
		private void ShowOriginalIcon()
		{
			try
			{
				object iconObject = Properties.Resources.ResourceManager.GetObject(AppIcon.DEFAULT_NAME);
				if (iconObject is Icon icon)
				{
					this.Icon = icon;
					this.NotifyIcon.Icon = icon;
				}
				else if (iconObject is byte[] iconBytes)
				{
					using MemoryStream ms = new MemoryStream(iconBytes);
					this.Icon = new Icon(ms);
					this.NotifyIcon.Icon = this.Icon;
				}
			}
			// Missing or invalid icon resource: the window and the tray keep the icon the designer set
			catch (Exception)
			{
			}

			this.SyncWindowChromeIcon();
		}

		public bool EnableClientLayoutTracking
		{
			get => this.EnableClientLayoutTrackingCheckBox.Checked;
			set => this.EnableClientLayoutTrackingCheckBox.Checked = value;
		}

		public bool HideActiveClientThumbnail
		{
			get => this.HideActiveClientThumbnailCheckBox.Checked;
			set => this.HideActiveClientThumbnailCheckBox.Checked = value;
		}

		public bool MinimizeInactiveClients
		{
			get => this.MinimizeInactiveClientsCheckBox.Checked;
			set => this.MinimizeInactiveClientsCheckBox.Checked = value;
		}
		public bool UnminimizeNextInCycle
		{
			get => this.UnminimizeNextInCycleCheckBox.Checked;
			set => this.UnminimizeNextInCycleCheckBox.Checked = value;
		}

		// Unminimize next in cycle is part of minimize inactive clients: it can only be changed while that is on
		private void InitUnminimizeNextInCycle()
		{
			this._unminimizeNextInCycleToolTip = FormToolTips.For(this);
			this.MinimizeInactiveClientsCheckBox.CheckedChanged += (sender, e) => this.UpdateUnminimizeNextInCycleEnabled();
			this.UpdateUnminimizeNextInCycleEnabled();
		}

		private void UpdateUnminimizeNextInCycleEnabled()
		{
			this.UnminimizeNextInCycleCheckBox.Enabled = this.MinimizeInactiveClientsCheckBox.Checked;
		}
		private ViewOutlineStyle _cachedActiveClientOutlineStyle = ViewOutlineStyle.Solid;

		public ViewOutlineStyle ActiveClientOutlineStyle
		{
			get => (this.ActiveClientOutlineStyleCombo.SelectedItem is OutlineStyleChoice choice)
				? (ViewOutlineStyle)(int)choice.Style
				: this._cachedActiveClientOutlineStyle;
			set
			{
				this._cachedActiveClientOutlineStyle = value;
				if (this.ActiveClientOutlineStyleCombo.Items.Count > (int)value && (int)value >= 0)
				{
					this.ActiveClientOutlineStyleCombo.SelectedIndex = (int)value;
				}
			}
		}

		public bool ShowThumbnailsAlwaysOnTop
		{
			get => this.ShowThumbnailsAlwaysOnTopCheckBox.Checked;
			set => this.ShowThumbnailsAlwaysOnTopCheckBox.Checked = value;
		}
		public bool UseLazyMinimize
		{
			get => this.UseLazyMinimizeCheckBox.Checked;
			set => this.UseLazyMinimizeCheckBox.Checked = value;
		}
		public bool PreventPreviews
		{
			get => this.PreventPreviewsCheckBox.Checked;
			set
			{
				this.PreventPreviewsCheckBox.Checked = value;
				this.UpdatePreventPreviewEnabledState();
			}
		}

		public bool HideThumbnailsOnLostFocus
		{
			get => this.HideThumbnailsOnLostFocusCheckBox.Checked;
			set => this.HideThumbnailsOnLostFocusCheckBox.Checked = value;
		}

		public bool EnablePerClientThumbnailLayouts
		{
			get => this.EnablePerClientThumbnailsLayoutsCheckBox.Checked;
			set => this.EnablePerClientThumbnailsLayoutsCheckBox.Checked = value;
		}
	}
}
