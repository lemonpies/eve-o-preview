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
				string piece = SlotFill.Piece(part, marked.Success ? marked.Groups[2].Value : part.Source, inLanguage);
				return marked.Success ? "{" + marked.Groups[1].Value + "}" + piece + "{/" + marked.Groups[1].Value + "}" : piece;
			}));
		}

		/// <summary>
		/// A slot's value that is itself composed (TextSlot.Parts) in a language: each part its own row with its own slots filled (a sample as
		/// written), a list's separator part the language's separator, in the parts' order; so each row keeps its language's word order inside
		/// the outer row's (06's "Could not read {0} settings: {1}" with "{0} (line {1})" items and "+ {0} more")
		/// </summary>
		public static string Parts(IEnumerable<TextPart> parts, Func<string, string, string> inLanguage)
		{
			return string.Concat(parts.Select(part => SlotFill.Piece(part, part.Source, inLanguage)));
		}

		// One part in the language: its row (or the separator, or its sample) with its slots filled
		private static string Piece(TextPart part, string source, Func<string, string, string> inLanguage)
		{
			string piece = inLanguage(part.Key, source);
			Dictionary<int, string> values = SlotFill.Values(part.Slots, inLanguage);
			return SlotFill.Token.Replace(piece, m => m.Groups[1].Length == 0 && m.Groups[3].Length == 0 && values.TryGetValue(int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), out string value) ? value : m.Value);
		}

		// Each slot's value in the language: a composed one its parts' (TextSlot.Parts), else its row or its sample
		private static Dictionary<int, string> Values(IEnumerable<TextSlot> slots, Func<string, string, string> inLanguage)
		{
			Dictionary<int, string> values = new Dictionary<int, string>();
			foreach (TextSlot slot in slots)
			{
				values[slot.Slot] = slot.Parts.Count > 0 ? SlotFill.Parts(slot.Parts, inLanguage) : inLanguage(slot.Key, slot.Source);
			}

			return values;
		}
	}
}
