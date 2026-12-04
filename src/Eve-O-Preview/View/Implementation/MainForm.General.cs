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
		// EVE-O's own icon: applied only when it changes (see AppIcon.Set)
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

				// The same icon as shown: nothing is loaded or applied (every profile switch sets it)
				if (!this._appIcon.Set(value))
				{
					return;
				}

				// pull icon from resources
				try
				{
					var iconObject = Properties.Resources.ResourceManager.GetObject(this._appIcon.Name);
					if (iconObject is Icon icon)
					{
						this.Icon = icon;
						this.NotifyIcon.Icon = icon;
						this.SyncWindowChromeIcon();
						this._appIcon.Applied();
					}
					else if (iconObject is byte[] iconBytes)
					{
						using var ms = new MemoryStream(iconBytes);
						this.Icon = new Icon(ms);
						this.NotifyIcon.Icon = this.Icon;
						this.SyncWindowChromeIcon();
						this._appIcon.Applied();
					}
				}
				// Missing or invalid icon resource: the previous icon stays and _appIcon.Applied() is skipped
				catch (Exception)
				{
				}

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
