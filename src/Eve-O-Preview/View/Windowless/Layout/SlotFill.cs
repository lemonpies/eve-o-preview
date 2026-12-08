using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// Slot rows and composed texts in a language (moved into the engine): a drawn text with sample values is its slot row ("Active: {0}") with
	/// the values the importer read ("Mining ops"), and a text made of pieces that each have a row (a search result: page, separator, setting;
	/// 03's "Hotkey (F5)") is its pieces. Each language's row has its slots filled with the same values (a value with a row of its own in its
	/// translation), and its inline markers take the drawn numbers. The translations come from the caller: inLanguage gives a row's text in the
	/// language from its key and its source (the source where it has none)
	/// </summary>
	public static class SlotFill
	{
		private static readonly Regex Token = new Regex(@"\{(/?)(\d+)(/?)\}", RegexOptions.Compiled);
		private static readonly Regex Marked = new Regex(@"^\{(\d+)\}(.*)\{/\1\}$", RegexOptions.Compiled | RegexOptions.Singleline);

		/// <summary>A row's text in a language (its translation) with the drawn sample values in its slots and the drawn numbers on its markers.</summary>
		public static string Fill(TextData text, string translation, Func<string, string, string> inLanguage)
		{
			if (text.Slots.Count == 0)
			{
				return translation;
			}

			Dictionary<int, string> values = SlotFill.Values(text.Slots, inLanguage);
			return SlotFill.Token.Replace(translation, m =>
			{
				int n = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
				bool plain = m.Groups[1].Length == 0 && m.Groups[3].Length == 0;
				if (plain && values.TryGetValue(n, out string value) && !text.Markers.ContainsKey(n))
				{
					return value;
				}

				return text.Markers.TryGetValue(n, out int drawn) ? "{" + m.Groups[1].Value + drawn.ToString(CultureInfo.InvariantCulture) + m.Groups[3].Value + "}" : m.Value;
			});
		}

		/// <summary>A composed text in a language: each piece in its own translation with its slots filled, inside the piece's drawn marker; null when the text isn't one.</summary>
		public static string Composed(TextData text, Func<string, string, string> inLanguage)
		{
			if (text.Parts.Count == 0)
			{
				return null;
			}

			return string.Concat(text.Parts.Select(part =>
			{
				Match marked = SlotFill.Marked.Match(part.Source);
				string piece = inLanguage(part.Key, marked.Success ? marked.Groups[2].Value : part.Source);
				Dictionary<int, string> values = SlotFill.Values(part.Slots, inLanguage);
				piece = SlotFill.Token.Replace(piece, m => m.Groups[1].Length == 0 && m.Groups[3].Length == 0 && values.TryGetValue(int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), out string value) ? value : m.Value);
				return marked.Success ? "{" + marked.Groups[1].Value + "}" + piece + "{/" + marked.Groups[1].Value + "}" : piece;
			}));
		}

		private static Dictionary<int, string> Values(IEnumerable<TextSlot> slots, Func<string, string, string> inLanguage)
		{
			Dictionary<int, string> values = new Dictionary<int, string>();
			foreach (TextSlot slot in slots)
			{
				values[slot.Slot] = inLanguage(slot.Key, slot.Source);
			}

			return values;
		}
	}
}
