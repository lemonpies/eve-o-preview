using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// The rows that stand in a recorded text (the tooling review's P1-5): a twin taken for the slot values a page set (one character, not
	/// two), an alternate taken by its when (an undrawn state, a mechanical gap row)
	/// </summary>
	public static class TextAlternates
	{
		// One condition of a twin: slot n holds exactly this value
		private static readonly Regex Condition = new Regex(@"^\{(\d+)\}=(.*)$", RegexOptions.CultureInvariant);

		/// <summary>Whether a twin's when is a form the engine reads: "{n}=value", several joined with ", " (03's "{0}=1, {2}=1").</summary>
		public static bool Reads(string when)
		{
			return !string.IsNullOrEmpty(when) && when.Split(',').All(part => Condition.IsMatch(part.Trim()));
		}

		/// <summary>
		/// The twin whose every condition the slot values meet, the one with the most conditions where several do ("{0}=1, {1}=1" before
		/// "{0}=1"), or null (the text itself)
		/// </summary>
		public static TextAlternate TwinFor(TextData text, IReadOnlyDictionary<int, string> values, string language)
		{
			return TextAlternates.TwinAmong(text?.Twins, values, language);
		}

		// Of these twins, the one whose every condition the values meet, the most conditions first, or null
		private static TextAlternate TwinAmong(List<TextAlternate> twins, IReadOnlyDictionary<int, string> values, string language)
		{
			if (twins == null || values == null || values.Count == 0)
			{
				return null;
			}

			return twins.Where(twin => TextAlternates.Meets(twin.When, values, language))
				.OrderByDescending(twin => twin.When.Split(',').Length)
				.FirstOrDefault();
		}

		/// <summary>
		/// The row a recorded text shows for the slot values a page set: its twin those values choose; a drawn singular twin's plural where they
		/// don't meet its when (text.singularOf); else null (the text's own row)
		/// </summary>
		public static TextAlternate RowFor(TextData text, IReadOnlyDictionary<int, string> values, string language)
		{
			TextAlternate twin = TextAlternates.TwinFor(text, values, language);
			if (twin != null)
			{
				return twin;
			}

			TextAlternate plural = text?.SingularOf;
			if (plural?.Key == null || values == null || values.Count == 0 || !TextAlternates.Reads(plural.When) || TextAlternates.Meets(plural.When, values, language))
			{
				return null;
			}

			return new TextAlternate { Key = plural.Key, Locale = plural.Locale ?? TextAlternates.LocalePrefix + plural.Key };
		}

		// A row's locale key by its text key (1175's locale keys by text: Windowless.t.<key>)
		private const string LocalePrefix = "Windowless.t.";

		/// <summary>
		/// Whether slot values meet a twin's when: each "{n}=value" holds; a count of 0 meets "=1" in a language whose singular takes 0 (French:
		/// "0 membre"; the coordinator's rule)
		/// </summary>
		public static bool Meets(string when, IReadOnlyDictionary<int, string> values, string language)
		{
			return TextAlternates.Reads(when) && values != null && when.Split(',').Select(part => Condition.Match(part.Trim())).All(match =>
				values.TryGetValue(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), out string value)
				&& (string.Equals(value, match.Groups[2].Value, StringComparison.Ordinal)
					|| (match.Groups[2].Value == "1" && value == "0" && TextAlternates.SingularTakesZero(language))));
		}

		/// <summary>Whether a language's singular takes a count of 0 (CLDR's "one" holds 0 among the twelve languages only in French).</summary>
		public static bool SingularTakesZero(string language)
		{
			return language != null && language.StartsWith("fr", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// The alternate of a text with this when, or null; where the page's slot values meet one of the alternate's own twins, that twin (the
		/// coordinator's 2026-12-08T04:08Z line: d93f67d182 is the {1}=1 twin of a606ac9e42, an alternate of b5f99fafef)
		/// </summary>
		public static TextAlternate Alternate(TextData text, string when, IReadOnlyDictionary<int, string> values = null, string language = null)
		{
			TextAlternate alternate = text?.Alternates?.FirstOrDefault(a => string.Equals(a.When, when, StringComparison.Ordinal));
			return TextAlternates.TwinAmong(alternate?.Twins, values, language) ?? alternate;
		}

		/// <summary>
		/// A twin's or alternate's row in a language: English's or the current language's (LocalizationExtensions holds those two, as
		/// LayoutPass.LocaleText reads a text); fallback where the locale has no such row
		/// </summary>
		public static string Text(TextAlternate row, string language, string fallback)
		{
			if (row?.Locale == null)
			{
				return fallback;
			}

			return language == LayoutPass.English ? LocalizationExtensions.GetEnglishString(row.Locale, fallback) : LocalizationExtensions.GetString(row.Locale, fallback);
		}
	}
}
