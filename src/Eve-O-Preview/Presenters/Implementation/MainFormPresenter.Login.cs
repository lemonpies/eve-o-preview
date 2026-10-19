using System.Drawing;
using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	// The "Login screens" page: the two settings that are new there. The ones that moved to it from Start and Overlay keep
	// their save path (SaveApplicationSettings).
	public partial class MainFormPresenter
	{
		private void InitLogin()
		{
			this.View.HideLoginClientThumbnailChanged = this.UserEdit<bool>(this.SaveHideLoginClientThumbnail);
			this.View.LoginThumbnailLocationChanged = this.UserEdit<Point>(this.SaveLoginThumbnailLocation);
		}

		private void PushLoginToView()
		{
			this.View.HideLoginClientThumbnail = this._configuration.HideLoginClientThumbnail;
			this.View.LoginThumbnailLocation = this._configuration.LoginThumbnailLocation;
			this.View.ExcludeLoginScreensTogether = this._configuration.ExcludeLoginScreensTogether;
			this.View.KeepCharacterAfterLogOff = this._configuration.KeepCharacterAfterLogOff;
			this.View.TellLoginScreensApart = this._configurationStorage.AppSettings.TellLoginScreensApart;
			this.View.LookUpCharacterNames = this._configurationStorage.AppSettings.LookUpCharacterNames;
		}

		private async void SaveHideLoginClientThumbnail(bool hide)
		{
			this._configuration.HideLoginClientThumbnail = hide;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveLoginThumbnailLocation(Point location)
		{
			this._configuration.LoginThumbnailLocation = location;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
		}
	}
}
