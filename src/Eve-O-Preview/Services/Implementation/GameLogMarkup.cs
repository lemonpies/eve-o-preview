using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// The text of a line in another language without its markup, written into the caller's buffer, so a line that is no event costs no
	// memory
	internal static class GameLogMarkup
	{
		// EVE writes a translated name with its English one: <localized hint="Jita">...*</localized>, the closing tag not always there
		private const string Hint = "<localized hint=\"";

		private const string ColourTag = "<color=0x";

		// "0x" and eight digits
		private const int ColourLength = 10;

		// The raw text with its tags gone, a translated name replaced by its English one (EVE-O's own tables of systems are English), every
		// kind of white space a single plain space, a plain apostrophe, and no space or full stop at the ends. target: at least as long as
		// raw, which the result never outgrows
		public static ReadOnlySpan<char> Flatten(ReadOnlySpan<char> raw, Span<char> target)
		{
			int length = 0;
			int i = 0;
			while (i < raw.Length)
			{
				int tagLength = raw[i] == '<' ? TagLength(raw.Slice(i)) : 0;
				if (tagLength == 0)
				{
					Put(target, ref length, raw[i]);
					i++;
					continue;
				}

				ReadOnlySpan<char> english = EnglishName(raw.Slice(i, tagLength));
				i += tagLength;
				if (english.IsEmpty)
				{
					continue;
				}

				foreach (char c in english)
				{
					Put(target, ref length, c);
				}

				i += TranslationLength(raw.Slice(i), out _);
			}

			return target.Slice(0, length).TrimEnd(" .。");
		}

		// Notes each translated name of a line with its English one
		public static void ReadTranslations(ReadOnlySpan<char> line, Dictionary<string, string> englishNames)
		{
			for (int at = line.IndexOf('<'); at >= 0; at = line.IndexOf('<'))
			{
				line = line.Slice(at);
				int tagLength = TagLength(line);
				ReadOnlySpan<char> english = tagLength == 0 ? default : EnglishName(line.Slice(0, tagLength));
				line = line.Slice(Math.Max(tagLength, 1));
				if (english.IsEmpty)
				{
					continue;
				}

				int length = TranslationLength(line, out ReadOnlySpan<char> translation);
				if (!translation.IsEmpty)
				{
					englishNames[translation.ToString()] = english.ToString();
				}

				line = line.Slice(length);
			}
		}

		// The first colour of a raw text, as "0xffcc0000", what the pattern GameLogLayout.FirstColour finds; empty for none
		public static ReadOnlySpan<char> FirstColour(ReadOnlySpan<char> raw)
		{
			for (int at = raw.IndexOf(ColourTag, StringComparison.Ordinal); at >= 0; at = raw.IndexOf(ColourTag, StringComparison.Ordinal))
			{
				raw = raw.Slice(at + ColourTag.Length - 2);
				if ((raw.Length > ColourLength) && (raw[ColourLength] == '>') && IsHex(raw.Slice(2, ColourLength - 2)))
				{
					return raw.Slice(0, ColourLength);
				}
			}

			return default;
		}

		// The English name in a translated name's tag, empty for any other tag
		private static ReadOnlySpan<char> EnglishName(ReadOnlySpan<char> tag)
		{
			if (!tag.StartsWith(Hint, StringComparison.Ordinal))
			{
				return default;
			}

			ReadOnlySpan<char> name = tag.Slice(Hint.Length);
			return name.Slice(0, Math.Max(name.IndexOf('"'), 0));
		}

		// How far the translation behind that tag goes: over its star, or to the next tag
		private static int TranslationLength(ReadOnlySpan<char> text, out ReadOnlySpan<char> translation)
		{
			int end = text.IndexOfAny('*', '<');
			end = end < 0 ? text.Length : end;
			translation = text.Slice(0, end).Trim();
			return (end < text.Length) && (text[end] == '*') ? end + 1 : end;
		}

		// "<...>" with neither sign inside; 0 when the "<" opens none and is text
		private static int TagLength(ReadOnlySpan<char> text)
		{
			int end = text.Slice(1).IndexOfAny('<', '>');
			return (end >= 0) && (text[end + 1] == '>') ? end + 2 : 0;
		}

		private static void Put(Span<char> target, ref int length, char c)
		{
			if (char.IsWhiteSpace(c))
			{
				if ((length == 0) || (target[length - 1] == ' '))
				{
					return;
				}

				c = ' ';
			}

			target[length] = c == '’' ? '\'' : c;
			length++;
		}

		private static bool IsHex(ReadOnlySpan<char> text)
		{
			foreach (char c in text)
			{
				if (!char.IsAsciiHexDigit(c))
				{
					return false;
				}
			}

			return true;
		}
	}
}
