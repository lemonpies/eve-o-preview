using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Login screens" page, part 1: the settings that moved here from Start (keep character, the launcher-log setting, the
	// Login screens button, the name lookup) and from Overlay (exclude login screens together) with their Designer controls and
	// save path, the greyed-out chain of the first three, and the two new settings (no preview for a client at the login screen,
	// and, Advanced, where the login-screen previews start)
	public partial class MainForm
	{
		// The spin boxes take this range; the code moves a place off the screen onto it where it uses it
		// (ThumbnailManager.GetClampedThumbnailLocation), so the range only keeps the boxes usable
		private const int LoginLocationMinimum = -32768;
		private const int LoginLocationMaximum = 32767;

		private ToolTip _loginScreensToolTip;

		public CheckBox HideLoginClientThumbnailCheckBox { get; private set; }
		public Label LoginThumbnailLocationXLabel { get; private set; }
		public NumericUpDown LoginThumbnailLocationXNumericEdit { get; private set; }
		public Label LoginThumbnailLocationYLabel { get; private set; }
		public NumericUpDown LoginThumbnailLocationYNumericEdit { get; private set; }

		public Action<bool> HideLoginClientThumbnailChanged { get; set; }
		public Action<Point> LoginThumbnailLocationChanged { get; set; }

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

		public bool HideLoginClientThumbnail
		{
			get => this.HideLoginClientThumbnailCheckBox.Checked;
			set => this.HideLoginClientThumbnailCheckBox.Checked = value;
		}

		// The place as the profile has it, or as the user last typed it. The boxes show it clamped to their range; an edit sends
		// the place with only the edited coordinate changed, so a value the boxes can't show stays as the profile has it
		private Point _loginThumbnailLocation;

		public Point LoginThumbnailLocation
		{
			get => this._loginThumbnailLocation;
			set
			{
				this._loginThumbnailLocation = value;
				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				try
				{
					this.LoginThumbnailLocationXNumericEdit.Value = Math.Clamp(value.X, LoginLocationMinimum, LoginLocationMaximum);
					this.LoginThumbnailLocationYNumericEdit.Value = Math.Clamp(value.Y, LoginLocationMinimum, LoginLocationMaximum);
				}
				finally
				{
					this._suppressEvents = suppress;
				}
			}
		}

		// Called by a box's ValueChanged (not while a push runs): sends the place with its one coordinate changed
		private void EditLoginThumbnailCoordinate(bool horizontal, int value)
		{
			this._loginThumbnailLocation = horizontal
				? new Point(value, this._loginThumbnailLocation.Y)
				: new Point(this._loginThumbnailLocation.X, value);
			this.LoginThumbnailLocationChanged?.Invoke(this._loginThumbnailLocation);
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

		// The Login screens button works while the launcher-log setting is on (and so usable). The name lookup is not part of
		// this chain and has its own rule (always usable). Future work: the character import (a later step) will use the lookup
		// without the launcher log; until then the lookup runs only while its route runs (keep character and the launcher log on)
		private void UpdateLoginScreensButton()
		{
			this.LoginScreensButton.Enabled = this.TellLoginScreensApartCheckBox.Enabled && this.TellLoginScreensApartCheckBox.Checked;
		}

		private void LoginScreensButton_Click(object sender, EventArgs e)
		{
			this.LoginScreensRequested?.Invoke();
		}

		// Also called when the language changes; nothing to do before the page is built
		private void InitLoginScreensToolTips()
		{
			if (this.HideLoginClientThumbnailCheckBox == null)
			{
				return;
			}

			this._loginScreensToolTip ??= new ToolTip();

			this._loginScreensToolTip.SetToolTip(this.KeepCharacterAfterLogOffCheckBox, this.LoginText(
				"KeepCharacterAfterLogOffCheckBox.ToolTip",
				"A client that logs off to character selection keeps its character's place in cycle groups, its own hotkey, priority, thumbnail place and colours, and shows as \"EVE (Name)\", until another character logs in on it or the client closes. Login screens with no character go in the order they were opened. Default: On"));
			this._loginScreensToolTip.SetToolTip(this.TellLoginScreensApartCheckBox, this.LoginText(
				"TellLoginScreensApartCheckBox.ToolTip",
				"For clients started by the EVE launcher. EVE-O reads the launcher's log (read only) and each client's start time, to see which account, and which character, a client was started for. It learns which characters belong to which account as you log in, and keeps that on this PC. Start accounts one by one, or with at least 1 second between clients in the launcher's groups: clients started within a few hundredths of a second of each other are told apart only once they log in. Needs the setting above (clients keep their character) to be on. Default: Off"));
			this._loginScreensToolTip.SetToolTip(this.LoginScreensButton, this.LoginText(
				"LoginScreensButton.ToolTip",
				"Pick the character a login screen goes as for each account EVE-O knows, in the active profile (each profile is a preset), or forget an account. Without a pick, the login screen of an account with one known character goes by that character, and one with several stays plain EVE. Default: No character picked"));
			this._loginScreensToolTip.SetToolTip(this.LookUpCharacterNamesCheckBox, this.LoginText(
				"LookUpCharacterNamesCheckBox.ToolTip",
				"For characters EVE-O knows only by their id (from the launcher's log), so it can show their names without waiting for them to log in. EVE-O asks CCP's public ESI (esi.evetech.net, POST /universe/names/) for the names of those ids, over the internet. Only character ids are sent: no account, no name, no token, nothing from the logs. Until the character import (a later step) exists, names are looked up only while the two settings above (keep character and the launcher log) are on. Default: Off"));
			this._loginScreensToolTip.SetToolTip(this.ExcludeLoginScreensTogetherCheckBox, this.LoginText(
				"ExcludeLoginScreensTogetherCheckBox.ToolTip",
				"Hold Shift while clicking a login screen thumbnail to toggle excluding all login screens. Default: Off"));
			this._loginScreensToolTip.SetToolTip(this.HideLoginClientThumbnailCheckBox, this.LoginText(
				"HideLoginClientThumbnailCheckBox.ToolTip",
				"Clients that are still at the login screen get no preview. Default: Off"));

			string locationToolTip = this.LoginText(
				"LoginThumbnailLocationNumericEdit.ToolTip",
				"Where the previews of clients at the login screen start, in pixels from the top left corner of the screen. A place off the screen is moved onto it. Default: 5, 5");
			this._loginScreensToolTip.SetToolTip(this.LoginThumbnailLocationXNumericEdit, locationToolTip);
			this._loginScreensToolTip.SetToolTip(this.LoginThumbnailLocationYNumericEdit, locationToolTip);
		}
	}
}
