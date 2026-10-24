using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	/// <summary>
	/// The names the language lists show instead of the locale codes ("Deutsch", not "de-DE"). A name is the language's own, so it is
	/// the same in every display language and needs no locale entry. The list items stay the codes, which is what the settings hold.
	/// </summary>
	internal static class LanguageNames
	{
		private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
		{
			["en-US"] = "English",
			["zh-CN"] = "中文 (简体)",
			["de-DE"] = "Deutsch",
			["es-ES"] = "Español",
			["fr-FR"] = "Français",
			["ru-RU"] = "Русский",
			["pl-PL"] = "Polski",
			["nl-NL"] = "Nederlands",
			["sv-SE"] = "Svenska",
			["da-DK"] = "Dansk",
			["fi-FI"] = "Suomi",
			["nb-NO"] = "Norsk bokmål"
		};

		/// <summary>The name for a locale code; a code without a name (a language added to the locale file) shows as itself.</summary>
		public static string Of(string code)
		{
			return (code != null) && LanguageNames.Names.TryGetValue(code, out string name) ? name : code;
		}

		/// <summary>Makes a combo box that holds the codes show the names.</summary>
		public static void Show(ComboBox combo)
		{
			combo.FormattingEnabled = true;
			combo.Format += (sender, e) => e.Value = LanguageNames.Of(e.ListItem as string);
		}
	}
}
