using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the one question for a player who refused the game log features on the setup wizard's first page (AppSettings.DisableGameLogFeatures)
	// and now switches one of them on, starts a character or launch group import, or applies an imported configuration that allows them.
	// every door asks with the drawn dialog (00 section 10.7, GameLogQuestion), modal to the settings window, or to the wizard while it is
	// open
	public partial class MainForm
	{
		public bool PromptGameLogFeaturesBack()
		{
			DialogFromData dialog = GameLogQuestion.Dialog(LocalizationExtensions.CurrentLanguage);
			using (dialog.Dialog)
			{
				return dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) == DialogResult.OK;
			}
		}
	}
}
