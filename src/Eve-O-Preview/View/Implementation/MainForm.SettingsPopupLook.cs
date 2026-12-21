using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The old windows' shared look and texts the old wizard and the settings window's other old windows still use: the page look of a popup
	// window, a plain modal dialog, and the Other programs page's locale section (the presenter's messages about programs)
	public partial class MainForm
	{
		internal const string OtherProgramsLocaleSection = "OtherProgramsTabPage";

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
