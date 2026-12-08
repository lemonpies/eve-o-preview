using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A drawn list's entries as a page fills its list with them (the tooling review's P1-7: the engine reads the record's "entries"): each
	/// entry's stored value and its text in a language, in the record's order
	/// </summary>
	public static class ListEntries
	{
		/// <summary>The entries of a list node (none where it records none): (value, text) in the language.</summary>
		public static IReadOnlyList<(string Value, string Text)> Of(ElementData list, string language)
		{
			return (list?.Entries ?? new List<EntryData>()).Select(e => (e.Value ?? e.Key, ListEntries.Text(e, language))).ToList();
		}

		/// <summary>
		/// An entry's text: English's, else the current language's row (LocalizationExtensions holds English and the current language only,
		/// as LayoutPass.LocaleText reads a text)
		/// </summary>
		public static string Text(EntryData entry, string language)
		{
			if (entry.Locale == null || language == LayoutPass.English)
			{
				return entry.Source;
			}

			return LocalizationExtensions.GetString(entry.Locale, entry.Source);
		}
	}
}
