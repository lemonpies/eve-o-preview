using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The outline styles' words in the window's language, which ApplyLocalization does not set by a control's name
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
	}
}
