using System;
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
		/// A recorded composed text in a language (LayoutPass.LocaleText): a list, or a text of keyed parts with no key of its own (03's More
		/// settings hint). Each keyed part is its own locale row in the current language (TextPart.Locale; its source in English, and where the
		/// locale has no row for it, as LocalizationExtensions.GetString falls back), with its slots filled; a list's separator parts are the
		/// language's separator; a part with no key stays as written
		/// </summary>
		public static string Compose(ElementData element, string language)
		{
			return ListText.Compose(element, language, LocalizationExtensions.GetString);
		}

		// The test seam: row gives a locale row's text in the current language, or the source where the locale has none
		// (LocalizationExtensions.GetString); a test gives the final translations, which the locale doesn't hold yet
		internal static string Compose(ElementData element, string language, Func<string, string, string> row)
		{
			Dictionary<string, string> locales = new Dictionary<string, string>();
			foreach (TextPart part in element.Text.Parts.Where(p => p.Key != null && p.Locale != null))
			{
				locales.TryAdd(part.Key, part.Locale);
			}

			return SlotFill.Composed(element.Text, (key, source) =>
			{
				if (language == LayoutPass.English)
				{
					return key == SeparatorKey ? EnglishSeparator : source;
				}

				if (key == SeparatorKey)
				{
					return row(SeparatorLocale, EnglishSeparator);
				}

				return key != null && locales.TryGetValue(key, out string locale) ? row(locale, source) : source;
			}) ?? element.Text.Source;
		}
	}
}
