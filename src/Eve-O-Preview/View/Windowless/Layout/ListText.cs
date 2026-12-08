using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A list of texts joined by the language's own list separator, never by the English ", " ((a): ", " in 11 languages, "、" in zh-CN). The
	/// locale holds it as Windowless.ListSeparator in each language (locale_import.py writes it with the first page that draws a list); a
	/// recorded list's separator part has the reserved key list-separator. A list a page builds at run time (03's Import column) is joined the
	/// same way (Join)
	/// </summary>
	public static class ListText
	{
		/// <summary>The reserved key of a recorded list's separator part (not a row of the translations).</summary>
		public const string SeparatorKey = "list-separator";

		/// <summary>The locale key of each language's list separator.</summary>
		public const string SeparatorLocale = "Windowless.ListSeparator";

		/// <summary>The English separator, and the one a locale without the row gives.</summary>
		public const string EnglishSeparator = ", ";

		/// <summary>The list separator in a language: English's, else the current language's row (LocalizationExtensions holds that one).</summary>
		public static string Separator(string language)
		{
			return language == LayoutPass.English ? EnglishSeparator : LocalizationExtensions.GetString(SeparatorLocale, EnglishSeparator);
		}

		/// <summary>Items joined by a separator.</summary>
		public static string Join(IEnumerable<string> items, string separator)
		{
			return string.Join(separator, items);
		}

		/// <summary>Items joined by the language's separator (a list a page builds at run time).</summary>
		public static string JoinIn(IEnumerable<string> items, string language)
		{
			return ListText.Join(items, ListText.Separator(language));
		}

		/// <summary>
		/// A recorded list's text in a language (LayoutPass.LocaleText): each item its row's text in the current language, found by its key on the
		/// element of the same view that shows that row (the source where none does, or in English), with its slots filled; the separator
		/// parts the language's separator
		/// </summary>
		public static string Compose(ElementData element, string language)
		{
			ElementData root = element;
			while (root.Parent != null)
			{
				root = root.Parent;
			}

			Dictionary<string, string> locales = new Dictionary<string, string>();
			foreach (ElementData node in root.Descendants().Where(d => d.Text?.Key != null && d.Text.Locale != null))
			{
				locales.TryAdd(node.Text.Key, node.Text.Locale);
			}

			return SlotFill.Composed(element.Text, (key, source) =>
			{
				if (key == SeparatorKey)
				{
					return ListText.Separator(language);
				}

				return key == null || language == LayoutPass.English || !locales.TryGetValue(key, out string locale) ? source : LocalizationExtensions.GetString(locale, source);
			}) ?? element.Text.Source;
		}
	}
}
