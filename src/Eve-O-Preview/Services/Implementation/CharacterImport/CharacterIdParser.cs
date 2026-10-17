using System;
using System.Globalization;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public static class CharacterIdParser
	{
		private const string Prefix = "core_char_";
		private const string Suffix = ".dat";

		public static bool TryParse(string fileName, out long characterId)
		{
			characterId = 0;
			if (string.IsNullOrEmpty(fileName))
			{
				return false;
			}

			if (!fileName.StartsWith(Prefix, StringComparison.Ordinal) ||
				!fileName.EndsWith(Suffix, StringComparison.Ordinal))
			{
				return false;
			}

			int digitsLength = fileName.Length - Prefix.Length - Suffix.Length;
			if (digitsLength <= 0)
			{
				return false;
			}

			ReadOnlySpan<char> digits = fileName.AsSpan(Prefix.Length, digitsLength);

			// ASCII digits only, no leading zero
			if (digits[0] == '0')
			{
				return false;
			}

			for (int i = 0; i < digits.Length; i++)
			{
				char c = digits[i];
				if (c < '0' || c > '9')
				{
					return false;
				}
			}

			if (!long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out characterId) || characterId <= 1)
			{
				characterId = 0;
				return false;
			}

			return true;
		}

		public static bool IsValidFileName(string fileName)
		{
			return TryParse(fileName, out _);
		}
	}
}
