using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The texts of the settings window that ApplyLocalization does not set by a control's name: the outline styles' words and the texts of
	// the pages built in code under a key that is not their control's name. Each is made from the locale text when its page is built and made again when the language
	// changes (InitializeLanguageControls calls RefreshBuiltPageTexts), so a window switched to another language shows no English left
	public partial class MainForm
	{
		// The English word of each outline style, in the order of the enum; the key is ActiveClientOutlineStyleCombo.<the style's name>
		private static readonly (OutlineStyle Style, string English)[] OutlineStyleWords =
		{
			(OutlineStyle.Solid, "Solid"),
			(OutlineStyle.Dash, "Dashed")
		};

		// The word of an outline style in the window's language: the default the import summary names (SettingControlEntry.GetDefaultValueDisplayText)
		internal static string OutlineStyleText(OutlineStyle style)
		{
			string english = OutlineStyleWords.First(word => word.Style == style).English;
			return LocalizationExtensions.GetString($"MainForm.ContentTabControl.OverlayTabPage.ActiveClientOutlineStyleCombo.{style}", english);
		}

		// "<n> logs" line of the "EVE-O files and logs" window's card (its texts are the Setup page's), with the count of the log files
		private string LogFilesSummaryText()
		{
			return LocalizationExtensions.Format(
				this.TabText(FilesAndLogsPage, "LogFilesSummary", LogFilesListEnglish), LogFilesListEnglish, DiagnosticLogFileNames.Length);
		}

		// Everything of this file that shows text, in the window's language: called when the language changes. A page that is not built
		// yet has nothing to set, and is built in the new language
		private void RefreshBuiltPageTexts()
		{
			if (this._logFilesListLabel != null)
			{
				this._logFilesListLabel.Text = this.LogFilesSummaryText();
			}

			this.UpdateStorageDetailsText();
		}
	}
}
