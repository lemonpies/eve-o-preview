using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        // EVE-O's own icon: applied only when it changes (see AppIcon.Set)
        private readonly AppIcon _appIcon = new AppIcon(name => Properties.Resources.ResourceManager.GetObject(name) != null);

		private ToolTip _unminimizeNextInCycleToolTip;
		private ToolTip _keepCharacterToolTip;
        public bool MinimizeToTray
        {
            get => this.MinimizeToTrayCheckBox.Checked;
            set => this.MinimizeToTrayCheckBox.Checked = value;
        }

        public string IconName
        {
            get => this._appIcon.Name;
            set
            {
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
						this._appIcon.Applied();
					}
					else if (iconObject is byte[] iconBytes)
					{
						using var ms = new MemoryStream(iconBytes);
						this.Icon = new Icon(ms);
						this.NotifyIcon.Icon = this.Icon;
						this._appIcon.Applied();
					}
				}
				// Missing or invalid icon resource: fall back to default icon
				catch (Exception)
                {
                }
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
		public int UnminimizeNextInCycleDepth
		{
			get => (int)this.UnminimizeNextInCycleDepthNumericEdit.Value;
			set => this.UnminimizeNextInCycleDepthNumericEdit.Value = Math.Max(this.UnminimizeNextInCycleDepthNumericEdit.Minimum,
				Math.Min(this.UnminimizeNextInCycleDepthNumericEdit.Maximum, value));
		}
		public bool PriorityBoostFrontGpu
		{
			get => this.PriorityBoostFrontGpuCheckBox.Checked;
			set => this.PriorityBoostFrontGpuCheckBox.Checked = value;
		}

		// Unminimize next in cycle is part of minimize inactive clients: it can only be changed while that is on. The clients
		// to prepare ahead are part of it in turn: only while it is on (and can be changed)
		private void InitUnminimizeNextInCycle()
		{
			this._unminimizeNextInCycleToolTip = new ToolTip();
			this.MinimizeInactiveClientsCheckBox.CheckedChanged += (sender, e) => this.UpdateUnminimizeNextInCycleEnabled();
			this.UnminimizeNextInCycleCheckBox.CheckedChanged += (sender, e) => this.UpdateUnminimizeNextInCycleEnabled();
			this.UpdateUnminimizeNextInCycleEnabled();
		}

		private void UpdateUnminimizeNextInCycleEnabled()
		{
			this.UnminimizeNextInCycleCheckBox.Enabled = this.MinimizeInactiveClientsCheckBox.Checked;
			bool depthEnabled = this.UnminimizeNextInCycleCheckBox.Enabled && this.UnminimizeNextInCycleCheckBox.Checked;
			this.UnminimizeNextInCycleDepthNumericEdit.Enabled = depthEnabled;
			this.UnminimizeNextInCycleDepthLabel.Enabled = depthEnabled;
		}
		public ViewCaptionBarStyle CaptionOnClientsStyle
		{
			get => (ViewCaptionBarStyle)this.CaptionOnClientsStyleCombo.SelectedItem;
			set => this.CaptionOnClientsStyleCombo.SelectedIndex = (int)value;
		}
		public ViewAnimationStyle WindowsAnimationStyle
		{
			get => (ViewAnimationStyle)this.AnimationStyleCombo.SelectedItem;
			set
			{
				// Also set by the presenter while saving (the default style can switch itself), so no change event
				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				this.AnimationStyleCombo.SelectedIndex = (int)value;
				this._suppressEvents = suppress;
			}
		}
		public ViewOutlineStyle ActiveClientOutlineStyle
		{
			get => (ViewOutlineStyle)this.ActiveClientOutlineStyleCombo.SelectedItem;
			set => this.ActiveClientOutlineStyleCombo.SelectedIndex = (int)value;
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
            set => this.PreventPreviewsCheckBox.Checked = value;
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

        public bool ExcludeLoginScreensTogether
        {
            get => this.ExcludeLoginScreensTogetherCheckBox.Checked;
            set => this.ExcludeLoginScreensTogetherCheckBox.Checked = value;
        }

        public bool KeepCharacterAfterLogOff
        {
            get => this.KeepCharacterAfterLogOffCheckBox.Checked;
            set => this.KeepCharacterAfterLogOffCheckBox.Checked = value;
        }

        public bool TellLoginScreensApart
        {
            get => this.TellLoginScreensApartCheckBox.Checked;
            set => this.TellLoginScreensApartCheckBox.Checked = value;
        }

        public Action LoginScreensRequested { get; set; }

        public bool LookUpCharacterNames
        {
            get => this.LookUpCharacterNamesCheckBox.Checked;
            set => this.LookUpCharacterNamesCheckBox.Checked = value;
        }

        // The launcher-log setting needs the keep-character one: it is greyed out (and keeps its value) while that is off, and a
        // small hint says why (a disabled control shows no tooltip)
        private void KeepCharacterAfterLogOffCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            this.TellLoginScreensApartCheckBox.Enabled = this.KeepCharacterAfterLogOffCheckBox.Checked;
            this.TellLoginScreensApartHintLabel.Visible = !this.KeepCharacterAfterLogOffCheckBox.Checked;
            this.UpdateLoginScreensButton();
        }

        private void TellLoginScreensApartCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            this.UpdateLoginScreensButton();
        }

        // The Login screens button works while the launcher-log setting is on (and so usable)
        private void UpdateLoginScreensButton()
        {
            this.LoginScreensButton.Enabled = this.TellLoginScreensApartCheckBox.Enabled && this.TellLoginScreensApartCheckBox.Checked;
            // The name lookup works on what the launcher-log setting learns: greyed out (and keeps its value) while that is off
            this.LookUpCharacterNamesCheckBox.Enabled = this.LoginScreensButton.Enabled;
        }

        private void LoginScreensButton_Click(object sender, EventArgs e)
        {
            this.LoginScreensRequested?.Invoke();
        }

		public bool CoreAffinity
		{
			get => this.CoreAffinityCheckBox.Checked;
			set => this.CoreAffinityCheckBox.Checked = value;
		}
		private void GeneralSettingsPanel_Paint(object sender, PaintEventArgs e)
		{

		}

	}
}
