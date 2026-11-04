using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Presenters
{
	// The Done screen's "Where next?" list: the page Finish goes to, which the list marks as recommended
	public partial class MainFormPresenter
	{
		private const string WizardCharactersPageKey = "CharactersTabPage";
		private const string WizardGeneralPageKey = "ProfileGeneralTabPage";

		// Characters when the profile has characters or cycle groups with members, otherwise General (what a player with no characters
		// can still set up). The open clients don't count: a login screen alone says nothing about the player's characters
		private string WizardRecommendedPage()
		{
			bool characters = this.AddedCharacterTitles().Count > 0;
			if (!characters)
			{
				IReadOnlyList<KnownCharacter> known = (this._configuration is ThumbnailConfiguration profile)
					? KnownCharacters.List(profile, this._configurationStorage.AppSettings, new List<string>())
					: KnownCharacters.List(new List<string>(), null, null, null);
				characters = known.Count > 0;
			}

			bool groups = this.CycleGroups.Any(group => (group.ClientsOrder != null) && (group.ClientsOrder.Count > 0));
			return (characters || groups) ? MainFormPresenter.WizardCharactersPageKey : MainFormPresenter.WizardGeneralPageKey;
		}
	}
}
