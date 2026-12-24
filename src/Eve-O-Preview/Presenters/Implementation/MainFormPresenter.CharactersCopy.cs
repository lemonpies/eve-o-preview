using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Presenters
{
	// The More settings window's Copy settings and Paste settings: the row's own entries of every setting Reset all to defaults takes (the
	// window's settings but its saved preview positions) and its label's text, which Reset all keeps, are held in memory as they were when
	// copied, and Paste settings writes them over another row's, saved and shown on the previews as Reset all is. CPU Affinity and Custom
	// Marker Settings, which an application's window greys, go only from a character to a character; an application's window takes and gives
	// Preview Mode, Custom Preview Settings and the label alone
	public partial class MainFormPresenter
	{
		// The label's text (the Characters page's Label column), which a character and an application both have
		private static readonly string[] LabelSettings = { "PerClientLabels" };

		private ClientSettingsCopy _copiedCharacterSettings;

		private void InitCharacterCopy()
		{
			this.View.CharacterSettingsCopied = this.CopyCharacterSettings;
			this.View.CharacterSettingsPasted = this.UserEdit<string>(this.PasteCharacterSettings);
		}

		// The settings a row's window holds and a copy takes or gives
		private static IEnumerable<string> CopiedSettings(string title)
		{
			IEnumerable<string> shared = MainFormPresenter.PreviewModeSettings.Concat(MainFormPresenter.CustomPreviewSettings).Concat(MainFormPresenter.LabelSettings);
			return KnownCharacters.KindOf(title) == KnownCharacterKind.OtherProgram
				? shared
				: shared.Concat(MainFormPresenter.CoreSettings).Concat(MainFormPresenter.MarkerSettings);
		}

		// Copying changes nothing in the profile, so nothing is saved
		private void CopyCharacterSettings(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			this._copiedCharacterSettings = ClientSettingsCopy.Take(this._configuration, title, MainFormPresenter.CopiedSettings(title));
		}

		private async void PasteCharacterSettings(string title)
		{
			if (string.IsNullOrEmpty(title) || (this._copiedCharacterSettings == null))
			{
				return;
			}

			this._copiedCharacterSettings.PasteOn(this._configuration, title, MainFormPresenter.CopiedSettings(title));
			await this.FinishCharacterDetailEdit(true, true);
		}
	}
}
