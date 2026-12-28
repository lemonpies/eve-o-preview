using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	// The settings of the "Login screens" window of the General page (they were on the Login screens page). The window is made when its button is clicked, so the view keeps the values and these are pushed
	// whenever a profile is loaded, whether or not a window is open; the ones that were saved with the rest of the page's settings
	// are still read back in SaveApplicationSettings, the other ones have an action of their own
	public partial class MainFormPresenter
	{
		// The value EVE-O last showed the Tell login screens apart box with (ShowTellLoginScreensApart), or the player's own value once a
		// save took it: a save writes the setting only where the box differs from this (see SaveApplicationSettings)
		private bool _tellLoginScreensApartShown;

		private void InitPopups()
		{
			this.View.HideLoginClientThumbnailChanged = this.UserEdit<bool>(this.SaveHideLoginClientThumbnail);
		}

		private void PushPopupsToView()
		{
			this.View.HideLoginClientThumbnail = this._configuration.HideLoginClientThumbnail;
			this.View.ExcludeLoginScreensTogether = this._configuration.ExcludeLoginScreensTogether;
			this.View.KeepCharacterAfterLogOff = this._configuration.KeepCharacterAfterLogOff;
			this.ShowTellLoginScreensApart();
		}

		// Shows the Tell login screens apart box with TellLoginScreensApartValue and remembers it as shown. Called under a push
		private void ShowTellLoginScreensApart()
		{
			this._tellLoginScreensApartShown = this.TellLoginScreensApartValue();
			this.View.TellLoginScreensApart = this._tellLoginScreensApartShown;
		}

		// A refusal lifted at a door (ConfirmGameLogFeaturesBack, ApplyImportedPermissions) shows the Tell login screens apart box with the
		// app-wide setting at once, not at the next save. Only while the box still shows what EVE-O last showed it: a box the player ticked
		// since, whose question lifted the refusal, is left as it is. Called under a push
		private void ShowTellLoginScreensApartAfterLift()
		{
			if (this.View.TellLoginScreensApart == this._tellLoginScreensApartShown)
			{
				this.ShowTellLoginScreensApart();
			}
		}

		// What the Tell login screens apart box shows. It reads the launcher's log, so while the player has refused the game log features (the
		// wizard's first page, AppSettings.DisableGameLogFeatures) it shows unticked, as the thumbnail manager treats it
		// (ThumbnailManager.SyncLaunchRoute), and stays clickable: a tick asks first (ConfirmTellLoginScreensApartBack). Clients keep their
		// character reads no log and asks nobody anything, so the refusal does not touch it
		private bool TellLoginScreensApartValue()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			return app.TellLoginScreensApart && !app.DisableGameLogFeatures;
		}

		private async void SaveHideLoginClientThumbnail(bool hide)
		{
			this._configuration.HideLoginClientThumbnail = hide;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
