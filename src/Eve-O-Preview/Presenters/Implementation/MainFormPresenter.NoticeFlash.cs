using System;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// A profile hotkey: switches like Activate. A failure is told by a notice from the tray icon, never a dialog, since
		// the player is in EVE. When Focus Assist / Do Not Disturb hides toasts, the active preview's border flashes.
		// After the hotkey's message has been handled: the switch registers the profile hotkeys anew.
		private void OnProfileHotkeyPressed(string profileName)
		{
			this._dispatcher.BeginInvoke(new Action(async () =>
			{
				if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}

				if (!this.SaveAndSwitchProfile(profileName))
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", profileName));
					this.FlashActiveClient();
					return;
				}

				await this.ApplyConfigurationToUi();
				this.RefreshProfilesView();
			}));
		}

		internal void FlashActiveClient()
		{
			try
			{
				Services.IThumbnailManager manager = this._thumbnailManager ?? this.Controller?.Create<Services.IThumbnailManager>();
				manager?.GetActiveClient()?.FlashBorder();
			}
			catch
			{
				// In headless tests or environments without thumbnail manager
			}
		}
	}
}
