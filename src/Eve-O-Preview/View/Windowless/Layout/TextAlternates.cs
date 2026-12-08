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
		public static TextAlternate TwinFor(TextData text, IReadOnlyDictionary<int, string> values)
		{
			if (text?.Twins == null || values == null || values.Count == 0)
			{
				return null;
			}

			return text.Twins.Where(twin => TextAlternates.Reads(twin.When))
				.Select(twin => (Twin: twin, Conditions: twin.When.Split(',').Select(part => Condition.Match(part.Trim())).ToList()))
				.Where(t => t.Conditions.All(match => values.TryGetValue(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), out string value)
					&& string.Equals(value, match.Groups[2].Value, StringComparison.Ordinal)))
				.OrderByDescending(t => t.Conditions.Count)
				.Select(t => t.Twin)
				.FirstOrDefault();
		}

		/// <summary>The alternate of a text with this when, or null.</summary>
		public static TextAlternate Alternate(TextData text, string when)
		{
			return text?.Alternates?.FirstOrDefault(a => string.Equals(a.When, when, StringComparison.Ordinal));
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
