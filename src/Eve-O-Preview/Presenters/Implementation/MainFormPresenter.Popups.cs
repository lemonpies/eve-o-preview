using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	// The settings of the "Login screens" window of the General page (they were on the Login screens page). The window is made when its button is clicked, so the view keeps the values and these are pushed
	// whenever a profile is loaded, whether or not a window is open; the ones that were saved with the rest of the page's settings
	// are still read back in SaveApplicationSettings, the other ones have an action of their own
	public partial class MainFormPresenter
	{
		// the value EVE-O last showed the Keep the character box with (ShowKeepCharacter), or the player's own value once a save took it. A
		// save never writes off a box shown unticked that the player left alone (see SaveApplicationSettings)
		private bool _keepCharacterShown;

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
			this.ShowKeepCharacter();
			this.ShowTellLoginScreensApart();
		}

		// Shows the Tell login screens apart box with the app-wide setting and remembers it as shown. Called under a push
		private void ShowTellLoginScreensApart()
		{
			this._tellLoginScreensApartShown = this._configurationStorage.AppSettings.TellLoginScreensApart;
			this.View.TellLoginScreensApart = this._tellLoginScreensApartShown;
		}

		// Shows the Keep the character box with KeepCharacterShown and remembers it as shown. Called under a push
		private void ShowKeepCharacter()
		{
			this._keepCharacterShown = this.KeepCharacterShown();
			this.View.KeepCharacterAfterLogOff = this._keepCharacterShown;
		}

		// a refusal lifted at a door (ConfirmGameLogFeaturesBack, ApplyImportedPermissions) shows the Keep box with the profile's value at
		// once, not at the next save. Only while the box still shows what EVE-O last showed it: a box the player changed since is left as it
		// is. Called under a push
		private void ShowKeepCharacterAfterLift()
		{
			if (this.View.KeepCharacterAfterLogOff == this._keepCharacterShown)
			{
				this.ShowKeepCharacter();
			}
		}

		// what the Keep the character box shows. While the player has refused the game log features (the wizard's first page,
		// AppSettings.DisableGameLogFeatures) the box shows unticked and the profile keeps the player's own value, as the thumbnail manager
		// already treats it (ThumbnailManager.SyncKeepCharacters): the refusal's untick is shown, not written, so it is not the player
		// unticking the box by hand, and lifting the refusal gives back what the player had. A save writes the profile only where the box
		// differs from this, and never for a box shown unticked that the player left alone (_keepCharacterShown)
		private bool KeepCharacterShown()
		{
			return this._configuration.KeepCharacterAfterLogOff && !this._configurationStorage.AppSettings.DisableGameLogFeatures;
		}

		private async void SaveHideLoginClientThumbnail(bool hide)
		{
			this._configuration.HideLoginClientThumbnail = hide;
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
