using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// One line shape of a client in another language: EVE's own text with a slot where it puts a name or a number, as "Springe von {any}
	// nach {system}". The fixed text is compared character by character from both ends and between the slots, so a line that is another
	// costs a comparison or two and no memory. A slot's text is checked, and only the wanted one is handed out: a pilot's, a corporation's
	// or a ship's name goes no further than the parser's question whether it is the player's own.
	public sealed class GameLogWording
	{
		private enum Slot
		{
			// {any}: an overview label or anything else, 1 to 300 characters
			Any,
			// {source}: the same, handed out: who a warp scramble or disruption comes from (GameLogPhrases.IsOwn)
			Source,
			// {pilot}: an inviter's name, at most three words, as in English (GameLogLayout.PilotName)
			Pilot,
			// {leader}: the name of a fleet's leader, at most six words and 64 characters (GameLogLayout.FleetWarpPilot)
			Leader,
			// {object}: up to 150 characters without a colon, brackets or markup, so a quoted line gives no event
			Object,
			// {module}: the same, handed out
			Module,
			// {system}: a solar system's name, handed out
			System,
			// {channel}: a channel's name with the system behind it, handed out
			Channel,
			// {number}: a whole number at the start of the line, handed out
			Number,
			// {energy}: the same with or without a sign, which each language puts on other lines; not handed out
			Energy,
			// {isk}: an amount of ISK, handed out
			Isk,
			// {tail}: whatever follows, or nothing. A letter or a digit right behind the fixed text makes it another text
			Tail
		}

		private const int MaxLabelLength = 300;
		private const int MaxObjectLength = 150;
		private const int MaxNameLength = 64;
		private const int MaxWordLength = 24;

		// One more than the slots; the first and the last may be empty
		private readonly string[] _fixed;
		private readonly Slot[] _slots;
		private readonly int _fixedLength;

		public GameLogWording(string pattern)
		{
			List<string> pieces = new List<string>();
			List<Slot> slots = new List<Slot>();
			int start = 0;
			for (int open = pattern.IndexOf('{'); open >= 0; open = pattern.IndexOf('{', start))
			{
				int close = pattern.IndexOf('}', open);
				pieces.Add(pattern.Substring(start, open - start));
				slots.Add(Enum.Parse<Slot>(pattern.AsSpan(open + 1, close - open - 1), true));
				start = close + 1;
			}

			pieces.Add(pattern.Substring(start));
			this._fixed = pieces.ToArray();
			this._slots = slots.ToArray();
			foreach (string piece in this._fixed)
			{
				this._fixedLength += piece.Length;
			}
		}

		public bool IsMatch(ReadOnlySpan<char> text)
		{
			return this.TryMatch(text, out _);
		}

		// text as GameLogMarkup.Flatten gives it. wanted: the text of the slot that is handed out, empty when the wording has none
		public bool TryMatch(ReadOnlySpan<char> text, out ReadOnlySpan<char> wanted)
		{
			wanted = default;
			string first = this._fixed[0];
			string last = this._fixed[^1];
			if ((text.Length < this._fixedLength) || !text.StartsWith(first, StringComparison.Ordinal) || !text.EndsWith(last, StringComparison.Ordinal))
			{
				return false;
			}

			if (this._slots.Length == 0)
			{
				return text.Length == first.Length;
			}

			ReadOnlySpan<char> rest = text.Slice(first.Length, text.Length - first.Length - last.Length);
			int from = 0;
			if ((this._slots[0] == Slot.Number) || (this._slots[0] == Slot.Energy))
			{
				// The word behind a number may come again in a name ("30 de Sentinelle de Test"), so both are read from the left
				bool isEnergy = this._slots[0] == Slot.Energy;
				int length = GameLogAmount.LengthAtStart(rest, isEnergy);
				ReadOnlySpan<char> behind = rest.Slice(length).TrimStart();
				ReadOnlySpan<char> word = this._fixed[1].AsSpan().TrimStart();
				if ((length == 0) || !behind.StartsWith(word, StringComparison.Ordinal))
				{
					return false;
				}

				wanted = isEnergy ? default : rest.Slice(0, length);
				rest = behind.Slice(word.Length);
				from = 1;
			}

			// From the right: a name in front may hold the words between two slots, the system's name, which comes last, does not
			for (int i = this._slots.Length - 1; i > from; i--)
			{
				int cut = rest.LastIndexOf(this._fixed[i], StringComparison.Ordinal);
				if ((cut < 0) || !this.Take(i, rest.Slice(cut + this._fixed[i].Length), ref wanted))
				{
					return false;
				}

				rest = rest.Slice(0, cut);
			}

			return this.Take(from, rest, ref wanted);
		}

		private bool Take(int slot, ReadOnlySpan<char> text, ref ReadOnlySpan<char> wanted)
		{
			ReadOnlySpan<char> name = text.Trim();
			switch (this._slots[slot])
			{
				case Slot.Any:
					return IsLabel(name);
				case Slot.Pilot:
					return IsWords(name, 3);
				case Slot.Leader:
					// A line that says its phrase twice is no name
					string next = this._fixed[slot + 1];
					return (name.Length <= MaxNameLength) && IsWords(name, 6) && ((next.Length == 0) || (name.IndexOf(next, StringComparison.Ordinal) < 0));
				case Slot.Object:
					return IsObject(name);
				case Slot.Tail:
					return (text.Length == 0) || !char.IsLetterOrDigit(text[0]);
				case Slot.System:
					// EVE marks a translated name with a star; the English one stands beside it only in the markup
					wanted = name.TrimEnd("* ");
					return IsSystem(wanted);
				case Slot.Module:
					wanted = name;
					return IsObject(name);
				case Slot.Isk:
					wanted = name;
					return GameLogAmount.IsIsk(name);
				default:
					wanted = name;
					return IsLabel(name);
			}
		}

		private static bool IsLabel(ReadOnlySpan<char> text)
		{
			return (text.Length > 0) && (text.Length <= MaxLabelLength);
		}

		private static bool IsObject(ReadOnlySpan<char> text)
		{
			return (text.Length > 0) && (text.Length <= MaxObjectLength) && (text.IndexOfAny("[]<>:") < 0);
		}

		// As the English patterns' Name, with the two signs a Japanese system name may hold
		internal static bool IsSystem(ReadOnlySpan<char> text)
		{
			foreach (char c in text)
			{
				if (!IsNameCharacter(c) && (c != ' ') && (c != '・') && (c != '＝'))
				{
					return false;
				}
			}

			return (text.Length > 0) && (text.Length <= MaxNameLength);
		}

		private static bool IsWords(ReadOnlySpan<char> text, int most)
		{
			int words = 0;
			while (text.Length > 0)
			{
				int length = text.IndexOf(' ');
				ReadOnlySpan<char> word = length < 0 ? text : text.Slice(0, length);
				words++;
				if ((word.Length == 0) || (word.Length > MaxWordLength) || (words > most))
				{
					return false;
				}

				foreach (char c in word)
				{
					if (!IsNameCharacter(c))
					{
						return false;
					}
				}

				text = length < 0 ? default : text.Slice(length + 1);
			}

			return words > 0;
		}

		private static bool IsNameCharacter(char c)
		{
			return char.IsLetterOrDigit(c) || (c == '\'') || (c == '-') || (c == '.');
		}
	}
}
