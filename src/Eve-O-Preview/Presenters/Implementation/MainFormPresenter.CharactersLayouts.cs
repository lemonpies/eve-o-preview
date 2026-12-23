using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The saved places of a character on the Characters page's "Other…" window (settings GUI plan 10.11 P16 B): whether the
	// character has a saved preview position (FlatLayout, PerClientLayout) or client window layout (ClientLayout), and the
	// reset of each. A reset takes out only that character's entries of its own settings, the way Forget does for all 21
	// (ThumbnailConfiguration.GetAllClientSettings), and saves the profile as Forget does (FinishForget).
	public partial class MainFormPresenter
	{
		private static readonly string[] PreviewPositionSettings = { "FlatLayout", "PerClientLayout" };
		private static readonly string[] WindowLayoutSettings = { "ClientLayout" };

		// The title has an entry in one of the named per-client settings
		private static bool HoldsClientSetting(IThumbnailConfiguration configuration, string[] settings, string title)
		{
			return (configuration is ThumbnailConfiguration profile)
				&& profile.GetAllClientSettings().Any(setting => settings.Contains(setting.Name) && setting.Has(title));
		}

		// The reset of the window: the saved place goes, only for this title; the rows are pushed again (the window shows that
		// there is none now). Nothing is saved when the title held nothing of it (the window was out of date)
		private void ResetCharacterLayout(string title, CharacterLayoutKind kind)
		{
			if (!(this._configuration is ThumbnailConfiguration profile) || string.IsNullOrEmpty(title))
			{
				return;
			}

			if (this.OpenClientTitles().Contains(title, System.StringComparer.Ordinal))
			{
				// The window offers no reset for an open client (it writes its places again as it is used, as Forget refuses it); the
				// client opened since the rows were pushed
				this.PushCharactersToView();
				return;
			}

			string[] settings = (kind == CharacterLayoutKind.PreviewPosition) ? MainFormPresenter.PreviewPositionSettings : MainFormPresenter.WindowLayoutSettings;
			int removed = profile.GetAllClientSettings().Where(setting => settings.Contains(setting.Name)).Sum(setting => setting.Remove(title, true));
			if (removed > 0)
			{
				this.Previews()?.ForgetCachedThumbnailLocations(title);
				this._configurationStorage.Save();
			}

			this.PushCharactersToView();
		}

		// One saved preview place of the window's list, by the client in front (null: the default layout). As the reset, never for an
		// open client
		private void RemoveCharacterSavedPlace(string title, string activeClient)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			if (!this.OpenClientTitles().Contains(title, System.StringComparer.Ordinal)
				&& this._configuration.RemoveSavedPlace(title, activeClient))
			{
				this.Previews()?.ForgetCachedThumbnailLocations(title);
				this._configurationStorage.Save();
			}

			this.PushCharactersToView();
		}
	}
}
