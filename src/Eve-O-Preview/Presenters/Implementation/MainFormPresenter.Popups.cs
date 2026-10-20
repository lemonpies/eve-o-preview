using System.Drawing;
using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	// The settings of the two windows of the Characters page, "Cores…" and "Login screens…" (they were on the Windows and CPU page and
	// the Login screens page). The windows are made when their button is clicked, so the view keeps the values and these are pushed
	// whenever a profile is loaded, whether or not a window is open; the ones that were saved with the rest of the page's settings
	// are still read back in SaveApplicationSettings, the other ones have an action of their own
	public partial class MainFormPresenter
	{
		private void InitPopups()
		{
			this.View.DefaultCoreAffinityChanged = this.UserEdit<string>(this.SaveDefaultCoreAffinity);
			this.View.EveOPriorityHighChanged = this.UserEdit<bool>(this.SaveEveOPriorityHigh);
			this.View.HideLoginClientThumbnailChanged = this.UserEdit<bool>(this.SaveHideLoginClientThumbnail);
			this.View.LoginThumbnailLocationChanged = this.UserEdit<Point>(this.SaveLoginThumbnailLocation);
			this.View.PageSelected = this.OnPageSelected;
		}

		private void PushPopupsToView()
		{
			this.View.CoreAffinity = this._configuration.CoreAffinity;
			this.View.DefaultCoreAffinity = this._configuration.DefaultCoreAffinity;
			this.View.EveOPriorityHigh = this._configuration.EveOPriorityHigh;
			this.View.HideLoginClientThumbnail = this._configuration.HideLoginClientThumbnail;
			this.View.LoginThumbnailLocation = this._configuration.LoginThumbnailLocation;
			this.View.ExcludeLoginScreensTogether = this._configuration.ExcludeLoginScreensTogether;
			this.View.KeepCharacterAfterLogOff = this._configuration.KeepCharacterAfterLogOff;
			this.View.TellLoginScreensApart = this._configurationStorage.AppSettings.TellLoginScreensApart;
			this.View.LookUpCharacterNames = this._configurationStorage.AppSettings.LookUpCharacterNames;
		}

		// The picker's text: empty for "All cores", else the 0 and 1 of the cores (with any cores beyond the shown ones kept)
		private async void SaveDefaultCoreAffinity(string mask)
		{
			this._configuration.DefaultCoreAffinity = mask;
			await this._mediator.Send(new SaveConfiguration());
		}

		private async void SaveEveOPriorityHigh(bool enabled)
		{
			this._configuration.EveOPriorityHigh = enabled;
			this.UpdateAdvancedOptionsDifferenceCount();
			await this._mediator.Send(new SaveConfiguration());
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
