using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A list of texts joined by the language's own list separator, never by the English ", " ('s F5 (a): ", " in 11 languages, "、" in zh-CN).
	/// The locale holds it as Windowless.ListSeparator in each language (locale_import.py writes it with the first page that draws a list); a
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
			return SlotFill.Composed(element.Text, ListText.InLanguage(element.Text.Parts, language, row)) ?? element.Text.Source;
		}

		/// <summary>
		/// A slot's composed value in a language (TextSlot.Parts), for a page that fills a slot from its own data with the record's rows (06's
		/// unticked groups, the settings it could not read; then Canvas.SetSlot): each keyed part its own locale row (TextPart.Locale) with its
		/// slots filled, a separator part the language's list separator, a part with no key as written
		/// </summary>
		public static string ComposeParts(IEnumerable<TextPart> parts, string language)
		{
			return ListText.ComposeParts(parts, language, LocalizationExtensions.GetString);
		}

		// The test seam, as Compose's: row gives a locale row's text in the current language
		internal static string ComposeParts(IEnumerable<TextPart> parts, string language, Func<string, string, string> row)
		{
			List<TextPart> list = parts.ToList();
			return SlotFill.Parts(list, ListText.InLanguage(list, language, row));
		}

		// A part's text in a language from its key and source: English's source and separator; else the separator's row, a keyed part's own
		// locale row (from the parts and, inside their slots, their slots' parts: TextSlot.Parts), and a part with no row as written
		private static Func<string, string, string> InLanguage(IEnumerable<TextPart> parts, string language, Func<string, string, string> row)
		{
			Dictionary<string, string> locales = new Dictionary<string, string>();
			void Gather(IEnumerable<TextPart> some)
			{
				foreach (TextPart part in some)
				{
					// A key met again keeps its first locale: a text's parts take each key's row from one element (Windowless.t.<key>, or the
					// override that element takes), so a repeated key names the same row (the low)
					if (part.Key != null && part.Locale != null)
					{
						locales.TryAdd(part.Key, part.Locale);
					}

					foreach (TextSlot slot in part.Slots)
					{
						Gather(slot.Parts);
					}
				}
			}

			Gather(parts);
			return (key, source) =>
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
			};
		}
	}
}
