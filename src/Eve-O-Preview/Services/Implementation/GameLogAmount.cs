using System;

namespace EveOPreview.Services.Implementation
{
	// The numbers of a line in another language. A client may group the digits by a comma, a full stop, a space or an apostrophe ("67.500",
	// "67 500"): one counts only in front of exactly three digits, so the space before the next word is none. Only ASCII digits.
	internal static class GameLogAmount
	{
		// The most digits of a hit, as in English
		private const int MaxDamageDigits = 9;

		// The most digits of an amount of ISK, below what a decimal holds
		private const int MaxIskDigits = 19;

		private const int MaxUnitLength = 4;

		// How many characters the whole number at the start of the text has, 0 for none. signed: a sign may come first
		public static int LengthAtStart(ReadOnlySpan<char> text, bool signed)
		{
			int start = signed && (text.Length > 0) && ((text[0] == '-') || (text[0] == '+')) ? 1 : 0;
			int end = start;
			while (IsDigit(text, end))
			{
				end++;
			}

			if (end == start)
			{
				return 0;
			}

			if (end - start <= 3)
			{
				while (IsSeparator(text, end) && IsDigit(text, end + 1) && IsDigit(text, end + 2) && IsDigit(text, end + 3) && !IsDigit(text, end + 4))
				{
					end += 4;
				}
			}

			return end;
		}

		// The value of LengthAtStart's number, false when it has more digits than a hit
		public static bool TryDamage(ReadOnlySpan<char> text, out int amount)
		{
			amount = 0;
			int digits = 0;
			foreach (char c in text)
			{
				if (!char.IsAsciiDigit(c))
				{
					continue;
				}

				digits++;
				if (digits > MaxDamageDigits)
				{
					return false;
				}

				amount = (amount * 10) + (c - '0');
			}

			return digits > 0;
		}

		// "67.500 ISK": a number, with or without one or two decimals, and its unit in letters
		public static bool IsIsk(ReadOnlySpan<char> text)
		{
			return TryReadIsk(text, default, out _);
		}

		// The amount as the hub reads it (GameLogHub.IskShape): the digits without their groups, and a full stop before the decimals
		public static string Isk(ReadOnlySpan<char> text)
		{
			Span<char> digits = stackalloc char[MaxIskDigits + 3];
			return TryReadIsk(text, digits, out int length) ? new string(digits.Slice(0, length)) : string.Empty;
		}

		// digits: empty to look at the shape alone
		private static bool TryReadIsk(ReadOnlySpan<char> text, Span<char> digits, out int length)
		{
			length = 0;
			int whole = LengthAtStart(text, false);
			for (int i = 0; i < whole; i++)
			{
				if (!char.IsAsciiDigit(text[i]))
				{
					continue;
				}

				if (length == MaxIskDigits)
				{
					return false;
				}

				Put(digits, ref length, text[i]);
			}

			int end = whole;
			if ((whole > 0) && (whole < text.Length) && ((text[whole] == '.') || (text[whole] == ',')) && IsDigit(text, whole + 1))
			{
				Put(digits, ref length, '.');
				for (end = whole + 1; IsDigit(text, end) && (end <= whole + 2); end++)
				{
					Put(digits, ref length, text[end]);
				}
			}

			ReadOnlySpan<char> unit = text.Slice(end).Trim();
			foreach (char c in unit)
			{
				if (!char.IsLetter(c))
				{
					return false;
				}
			}

			return (whole > 0) && (unit.Length > 0) && (unit.Length <= MaxUnitLength);
		}

		private static void Put(Span<char> digits, ref int length, char c)
		{
			if (digits.Length > 0)
			{
				digits[length] = c;
			}

			length++;
		}

		private static bool IsDigit(ReadOnlySpan<char> text, int index)
		{
			return (index < text.Length) && char.IsAsciiDigit(text[index]);
		}

		private static bool IsSeparator(ReadOnlySpan<char> text, int index)
		{
			return (index < text.Length) && ((text[index] == ',') || (text[index] == '.') || (text[index] == ' ') || (text[index] == '\''));
		}
	}
}
