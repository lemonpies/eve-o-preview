using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The old windows' shared look and texts the old wizard and the settings window's other old windows still use: the page look of a popup
	// window, a plain modal dialog, the Characters page's locale section (the keys window's and the cycle group question's texts) and the
	// Other programs page's (the presenter's messages about programs)
	public partial class MainForm
	{
		internal const string OtherProgramsLocaleSection = "OtherProgramsTabPage";

		private const string CharactersKeyPrefix = ".ContentTabControl.CharactersTabPage.";

		// The window in the look of the settings window's pages: the page background, the V6 cards and the button and input colors
		internal void StyleSettingsPopup(Form dialog)
		{
			UiPalette palette = Ui.CurrentPalette;
			dialog.BackColor = palette.PageBack;
			dialog.ForeColor = palette.BodyText;
			dialog.Font = MainForm.BodyFont;
			foreach (Control control in MainForm.GetAllControls(dialog))
			{
				this.StyleV6Control(control);
			}
		}

		internal string CharactersText(string keySuffix, string fallback)
		{
			return LocalizationExtensions.GetString($"{this.Name}{CharactersKeyPrefix}{keySuffix}", fallback);
		}

		// A modal dialog based on DialogBase
		private DialogBase CreateDialog(string title, Size clientSize)
		{
			return new DialogBase
			{
				Text = title,
				ClientSize = clientSize
			};
		}
	}
}
