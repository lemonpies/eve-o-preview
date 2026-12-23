using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace EveOPreview.Configuration.Implementation
{
	/// <summary>
	/// Search result holding an entry and its match score.
	/// </summary>
	public readonly struct SettingsSearchResult
	{
		public SettingsSearchEntry Entry { get; }
		public double Score { get; }

		public SettingsSearchResult(SettingsSearchEntry entry, double score)
		{
			this.Entry = entry;
			this.Score = score;
		}
	}

	/// <summary>
	/// Pure scoring and ranking logic for settings search.
	/// No index, no background thread, no timer, and no heap allocation per keystroke except the returned result list.
	/// </summary>
	public static class SettingsSearch
	{
		private const int MaxResults = 12;
		public const int MaxQueryLength = 64;

		public const double ScoreWordPrefix = 1.0;
		public const double ScoreSubstring = 0.8;
		public const double ScoreEveryQueryWordPrefix = 0.7;
		public const double ScoreSynonym = 0.7;
		public const double ScoreJsonKeySubstring = 0.6;
		public const double ScoreTypo = 0.5;
		// Tooltip match: score 0.4 per MUST-5 of the GUI and UX review, below label (0.8) and synonyms (0.7).
		public const double ScoreTooltip = 0.4;
		public const double ScoreSubsequence = 0.3;
		// The fewest letters a shorthand of word beginnings needs: a three-letter query ("gpu", "fps", "dpi") is found by its prefix, its
		// substring or a search word only
		public const int MinSubsequenceLetters = 4;
		public const double ScoreNone = 0.0;

		private static readonly char[] FoldTable = InitializeFoldTable();

		/// <summary>
		/// Parse comma-separated words/phrases from locale search key format, e.g. "minimise, minimize, iconify, tray".
		/// </summary>
		public static IReadOnlyList<string> ParseSynonyms(string raw)
		{
			if (string.IsNullOrWhiteSpace(raw))
			{
				return Array.Empty<string>();
			}

			string[] parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (parts.Length == 0)
			{
				return Array.Empty<string>();
			}

			return parts;
		}

		/// <summary>
		/// Given search entries and a query, returns the best entries ranked, at most 12.
		/// </summary>
		public static IReadOnlyList<SettingsSearchEntry> Search(IReadOnlyList<SettingsSearchEntry> entries, string query)
		{
			IReadOnlyList<SettingsSearchResult> ranked = SettingsSearch.SearchWithScores(entries, query);
			if (ranked.Count == 0)
			{
				return Array.Empty<SettingsSearchEntry>();
			}

			List<SettingsSearchEntry> results = new List<SettingsSearchEntry>(ranked.Count);
			foreach (SettingsSearchResult result in ranked)
			{
				results.Add(result.Entry);
			}

			return results;
		}

		// A query as the search reads it: trimmed, and cut where it is overly long (a pasted block, Finding 7) to prevent excessive
		// character scanning on the UI thread during reverse substring synonym matching. Null: no query (empty or only spaces)
		private static string NormalizedQuery(string query)
		{
			if (string.IsNullOrWhiteSpace(query))
			{
				return null;
			}

			string trimmed = query.Trim();
			return (trimmed.Length > SettingsSearch.MaxQueryLength) ? trimmed.Substring(0, SettingsSearch.MaxQueryLength) : trimmed;
		}

		/// <summary>
		/// Given search entries and a query, returns the best entries ranked with their scores, at most 12.
		/// </summary>
		public static IReadOnlyList<SettingsSearchResult> SearchWithScores(IReadOnlyList<SettingsSearchEntry> entries, string query)
		{
			string trimmed = SettingsSearch.NormalizedQuery(query);
			if ((entries == null) || (entries.Count == 0) || (trimmed == null))
			{
				return Array.Empty<SettingsSearchResult>();
			}

			Span<int> topIndices = stackalloc int[SettingsSearch.MaxResults];
			Span<double> topScores = stackalloc double[SettingsSearch.MaxResults];
			int topCount = 0;

			int entryCount = entries.Count;
			for (int i = 0; i < entryCount; i++)
			{
				SettingsSearchEntry entry = entries[i];
				if (entry == null)
				{
					continue;
				}

				double score = Score(entry, trimmed);
				if (score <= SettingsSearch.ScoreNone)
				{
					continue;
				}

				InsertCandidate(entries, topIndices, topScores, ref topCount, i, score);
			}

			List<SettingsSearchResult> results = new List<SettingsSearchResult>(topCount);
			for (int i = 0; i < topCount; i++)
			{
				results.Add(new SettingsSearchResult(entries[topIndices[i]], topScores[i]));
			}

			return results;
		}

		/// <summary>
		/// Calculates the match score of an entry against the query.
		/// The best text of an entry wins.
		/// </summary>
		public static double Score(SettingsSearchEntry entry, string query)
		{
			string trimmed = SettingsSearch.NormalizedQuery(query);
			if ((entry == null) || (trimmed == null))
			{
				return SettingsSearch.ScoreNone;
			}

			double bestScore = SettingsSearch.ScoreNone;

			// 1. Label in window language
			string label = entry.Label;
			if (!string.IsNullOrEmpty(label))
			{
				bestScore = Math.Max(bestScore, ScoreLabelText(label.AsSpan(), trimmed.AsSpan()));
				if (bestScore >= SettingsSearch.ScoreWordPrefix)
				{
					return SettingsSearch.ScoreWordPrefix;
				}
			}

			// 2. English label
			string englishLabel = entry.EnglishLabel;
			if (!string.IsNullOrEmpty(englishLabel))
			{
				bestScore = Math.Max(bestScore, ScoreLabelText(englishLabel.AsSpan(), trimmed.AsSpan()));
				if (bestScore >= SettingsSearch.ScoreWordPrefix)
				{
					return SettingsSearch.ScoreWordPrefix;
				}
			}

			// 3. Synonyms: 0.7
			IReadOnlyList<string> synonyms = entry.Synonyms;
			if ((synonyms != null) && (synonyms.Count > 0))
			{
				if (MatchesSynonyms(synonyms, trimmed.AsSpan()))
				{
					bestScore = Math.Max(bestScore, SettingsSearch.ScoreSynonym);
				}
			}

			// 4. JSON key substring: 0.6
			string jsonKey = entry.JsonKey;
			if (!string.IsNullOrEmpty(jsonKey))
			{
				if (ContainsSubstring(jsonKey.AsSpan(), trimmed.AsSpan()))
				{
					bestScore = Math.Max(bestScore, SettingsSearch.ScoreJsonKeySubstring);
				}
			}

			// 5. Tooltip text (window language and English): 0.4 per MUST-5
			string tooltip = entry.Tooltip;
			if (!string.IsNullOrEmpty(tooltip))
			{
				if (MatchesTooltip(tooltip.AsSpan(), trimmed.AsSpan()))
				{
					bestScore = Math.Max(bestScore, SettingsSearch.ScoreTooltip);
				}
			}

			string englishTooltip = entry.EnglishTooltip;
			if (!string.IsNullOrEmpty(englishTooltip))
			{
				if (MatchesTooltip(englishTooltip.AsSpan(), trimmed.AsSpan()))
				{
					bestScore = Math.Max(bestScore, SettingsSearch.ScoreTooltip);
				}
			}

			return bestScore;
		}

		private static double ScoreLabelText(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			if ((text.Length == 0) || (query.Length == 0))
			{
				return SettingsSearch.ScoreNone;
			}

			// Chinese and other text with CJK ideographs: substring only (no word or typo matching)
			if (HasCjk(text))
			{
				return ContainsSubstring(text, query) ? SettingsSearch.ScoreSubstring : SettingsSearch.ScoreNone;
			}

			// Check word prefix: 1.0 (query matches prefix of any word in text)
			if (MatchesWordPrefix(text, query))
			{
				return SettingsSearch.ScoreWordPrefix;
			}

			// Check substring: 0.8
			if (ContainsSubstring(text, query))
			{
				return SettingsSearch.ScoreSubstring;
			}

			// Check every query word a prefix: 0.7
			if (MatchesEveryQueryWordPrefix(text, query))
			{
				return SettingsSearch.ScoreEveryQueryWordPrefix;
			}

			// Check typo by Damerau-Levenshtein distance: 0.5
			// Distance <= 1 on words of 5 letters or more, <= 2 on 8 or more
			if (MatchesTypo(text, query))
			{
				return SettingsSearch.ScoreTypo;
			}

			// Check subsequence: 0.3 ("mintray" finds "Minimize to tray")
			if (MatchesSubsequence(text, query))
			{
				return SettingsSearch.ScoreSubsequence;
			}

			return SettingsSearch.ScoreNone;
		}

		private static bool MatchesWordPrefix(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			int textLen = text.Length;
			int queryLen = query.Length;

			if (queryLen > textLen)
			{
				return false;
			}

			bool atWordStart = true;
			for (int i = 0; i <= textLen - queryLen; i++)
			{
				if (atWordStart && !IsWordSeparator(text[i]))
				{
					bool match = true;
					for (int k = 0; k < queryLen; k++)
					{
						if (Fold(text[i + k]) != Fold(query[k]))
						{
							match = false;
							break;
						}
					}

					if (match)
					{
						return true;
					}
				}

				atWordStart = IsWordSeparator(text[i]);
			}

			return false;
		}

		private static bool ContainsSubstring(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			int textLen = text.Length;
			int queryLen = query.Length;

			if (queryLen > textLen)
			{
				return false;
			}

			for (int i = 0; i <= textLen - queryLen; i++)
			{
				bool match = true;
				for (int k = 0; k < queryLen; k++)
				{
					if (Fold(text[i + k]) != Fold(query[k]))
					{
						match = false;
						break;
					}
				}

				if (match)
				{
					return true;
				}
			}

			return false;
		}

		private static bool MatchesEveryQueryWordPrefix(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			int queryLen = query.Length;
			int qStart = -1;
			int wordCount = 0;

			for (int i = 0; i < queryLen; i++)
			{
				if (!IsWordSeparator(query[i]))
				{
					if (qStart < 0)
					{
						qStart = i;
						wordCount++;
					}
				}
				else
				{
					qStart = -1;
				}
			}

			if (wordCount <= 1)
			{
				return false;
			}

			qStart = -1;
			for (int i = 0; i <= queryLen; i++)
			{
				if ((i < queryLen) && !IsWordSeparator(query[i]))
				{
					if (qStart < 0)
					{
						qStart = i;
					}
				}
				else if (qStart >= 0)
				{
					ReadOnlySpan<char> qWord = query.Slice(qStart, i - qStart);
					if (!MatchesWordPrefix(text, qWord))
					{
						return false;
					}

					qStart = -1;
				}
			}

			return true;
		}

		private static bool MatchesTypo(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			int textLen = text.Length;
			int tStart = -1;

			for (int i = 0; i <= textLen; i++)
			{
				if ((i < textLen) && !IsWordSeparator(text[i]))
				{
					if (tStart < 0)
					{
						tStart = i;
					}
				}
				else if (tStart >= 0)
				{
					ReadOnlySpan<char> targetWord = text.Slice(tStart, i - tStart);
					tStart = -1;

					int wordLen = targetWord.Length;
					if (wordLen < 5)
					{
						continue;
					}

					int maxAllowed = (wordLen >= 8) ? 2 : 1;
					if (DamerauLevenshteinDistance(query, targetWord, maxAllowed) <= maxAllowed)
					{
						return true;
					}
				}
			}

			return false;
		}

		// Shorthand made of word beginnings: the query's letters (its spaces and punctuation left out), at least MinSubsequenceLetters of
		// them, split into pieces that each begin a word of the text, the words in the text's order, a word skipped or used once ("mintray"
		// is "min" + "tray" of "Minimize to tray"). Letters scattered inside words match nothing, so "gpu" does not find "settin[g]s: [p][u]lse"
		private static bool MatchesSubsequence(ReadOnlySpan<char> text, ReadOnlySpan<char> query)
		{
			Span<char> letters = stackalloc char[SettingsSearch.MaxQueryLength];
			int letterCount = 0;
			for (int i = 0; (i < query.Length) && (letterCount < letters.Length); i++)
			{
				if (!IsWordSeparator(query[i]))
				{
					letters[letterCount++] = Fold(query[i]);
				}
			}

			if ((letterCount < SettingsSearch.MinSubsequenceLetters) || (letterCount > text.Length))
			{
				return false;
			}

			// reached[k]: the first k letters are matched by pieces of the words read so far
			Span<bool> reached = stackalloc bool[letterCount + 1];
			reached.Clear();
			reached[0] = true;

			int textLen = text.Length;
			int wordStart = -1;
			for (int i = 0; i <= textLen; i++)
			{
				if ((i < textLen) && !IsWordSeparator(text[i]))
				{
					if (wordStart < 0)
					{
						wordStart = i;
					}

					continue;
				}

				if (wordStart < 0)
				{
					continue;
				}

				ReadOnlySpan<char> word = text.Slice(wordStart, i - wordStart);
				wordStart = -1;

				// From the most letters matched down, so a piece this word adds is never followed by another piece of the same word
				for (int k = letterCount - 1; k >= 0; k--)
				{
					if (!reached[k])
					{
						continue;
					}

					for (int n = 0; (n < word.Length) && (k + n < letterCount) && (Fold(word[n]) == letters[k + n]); n++)
					{
						reached[k + n + 1] = true;
					}
				}

				if (reached[letterCount])
				{
					return true;
				}
			}

			return false;
		}

		private static bool MatchesSynonyms(IReadOnlyList<string> synonyms, ReadOnlySpan<char> query)
		{
			int count = synonyms.Count;
			for (int i = 0; i < count; i++)
			{
				string synonym = synonyms[i];
				if (string.IsNullOrEmpty(synonym))
				{
					continue;
				}

				ReadOnlySpan<char> sSpan = synonym.AsSpan();
				if (MatchesWordPrefix(sSpan, query) || ContainsSubstring(sSpan, query) || ContainsSubstring(query, sSpan))
				{
					return true;
				}
			}

			return false;
		}

		private static bool MatchesTooltip(ReadOnlySpan<char> tooltip, ReadOnlySpan<char> query)
		{
			if ((tooltip.Length == 0) || (query.Length == 0))
			{
				return false;
			}

			if (ContainsSubstring(tooltip, query))
			{
				return true;
			}

			int queryLen = query.Length;
			int qStart = -1;
			int wordCount = 0;

			for (int i = 0; i <= queryLen; i++)
			{
				if ((i < queryLen) && !IsWordSeparator(query[i]))
				{
					if (qStart < 0)
					{
						qStart = i;
					}
				}
				else if (qStart >= 0)
				{
					wordCount++;
					ReadOnlySpan<char> qWord = query.Slice(qStart, i - qStart);
					if (!ContainsSubstring(tooltip, qWord))
					{
						return false;
					}

					qStart = -1;
				}
			}

			return wordCount > 0;
		}

		private static int DamerauLevenshteinDistance(ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, int maxAllowed)
		{
			int len1 = s1.Length;
			int len2 = s2.Length;

			if (Math.Abs(len1 - len2) > maxAllowed)
			{
				return maxAllowed + 1;
			}

			if (len1 == 0)
			{
				return len2;
			}

			if (len2 == 0)
			{
				return len1;
			}

			if ((len1 > 32) || (len2 > 32))
			{
				return maxAllowed + 1;
			}

			int rowSize = len2 + 1;
			Span<int> d = stackalloc int[(len1 + 1) * rowSize];

			for (int i = 0; i <= len1; i++)
			{
				d[i * rowSize] = i;
			}
			for (int j = 0; j <= len2; j++)
			{
				d[j] = j;
			}

			for (int i = 1; i <= len1; i++)
			{
				char c1 = Fold(s1[i - 1]);
				for (int j = 1; j <= len2; j++)
				{
					char c2 = Fold(s2[j - 1]);
					int cost = (c1 == c2) ? 0 : 1;

					int min = Math.Min(
						d[(i - 1) * rowSize + j] + 1,
						Math.Min(
							d[i * rowSize + (j - 1)] + 1,
							d[(i - 1) * rowSize + (j - 1)] + cost
						)
					);

					if ((i > 1) && (j > 1))
					{
						char prevC1 = Fold(s1[i - 2]);
						char prevC2 = Fold(s2[j - 2]);
						if ((c1 == prevC2) && (prevC1 == c2))
						{
							min = Math.Min(min, d[(i - 2) * rowSize + (j - 2)] + 1);
						}
					}

					d[i * rowSize + j] = min;
				}
			}

			return d[len1 * rowSize + len2];
		}

		private static void InsertCandidate(
			IReadOnlyList<SettingsSearchEntry> entries,
			Span<int> topIndices,
			Span<double> topScores,
			ref int topCount,
			int newIndex,
			double newScore)
		{
			SettingsSearchEntry newEntry = entries[newIndex];
			if (topCount < SettingsSearch.MaxResults)
			{
				int pos = topCount;
				while ((pos > 0) && (CompareEntries(newEntry, newScore, entries[topIndices[pos - 1]], topScores[pos - 1]) < 0))
				{
					topIndices[pos] = topIndices[pos - 1];
					topScores[pos] = topScores[pos - 1];
					pos--;
				}

				topIndices[pos] = newIndex;
				topScores[pos] = newScore;
				topCount++;
			}
			else
			{
				if (CompareEntries(newEntry, newScore, entries[topIndices[SettingsSearch.MaxResults - 1]], topScores[SettingsSearch.MaxResults - 1]) >= 0)
				{
					return;
				}

				topIndices[SettingsSearch.MaxResults - 1] = newIndex;
				topScores[SettingsSearch.MaxResults - 1] = newScore;
				int pos = SettingsSearch.MaxResults - 1;
				while ((pos > 0) && (CompareEntries(entries[topIndices[pos]], topScores[pos], entries[topIndices[pos - 1]], topScores[pos - 1]) < 0))
				{
					int tempIdx = topIndices[pos];
					topIndices[pos] = topIndices[pos - 1];
					topIndices[pos - 1] = tempIdx;

					double tempScore = topScores[pos];
					topScores[pos] = topScores[pos - 1];
					topScores[pos - 1] = tempScore;

					pos--;
				}
			}
		}

		private static int CompareEntries(SettingsSearchEntry aEntry, double aScore, SettingsSearchEntry bEntry, double bScore)
		{
			// 1. Higher score first
			if (aScore > bScore)
			{
				return -1;
			}
			if (aScore < bScore)
			{
				return 1;
			}

			// 2. Normal before Advanced
			if (aEntry.IsAdvanced != bEntry.IsAdvanced)
			{
				return aEntry.IsAdvanced ? 1 : -1;
			}

			// 3. Page order (ascending)
			if (aEntry.PageOrder != bEntry.PageOrder)
			{
				return aEntry.PageOrder.CompareTo(bEntry.PageOrder);
			}

			// 4. Label (case-insensitive)
			int cmp = string.Compare(aEntry.Label, bEntry.Label, StringComparison.OrdinalIgnoreCase);
			if (cmp != 0)
			{
				return cmp;
			}

			// 5. JSON key (case-insensitive)
			return string.Compare(aEntry.JsonKey, bEntry.JsonKey, StringComparison.OrdinalIgnoreCase);
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool HasCjk(ReadOnlySpan<char> text)
		{
			int len = text.Length;
			for (int i = 0; i < len; i++)
			{
				char c = text[i];
				if (((c >= 0x2E80) && (c <= 0x9FFF)) || ((c >= 0xF900) && (c <= 0xFAFF)))
				{
					return true;
				}
			}

			return false;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static bool IsWordSeparator(char c)
		{
			return char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static char Fold(char c)
		{
			return (c < 65536) ? SettingsSearch.FoldTable[c] : char.ToLowerInvariant(c);
		}

		private static char[] InitializeFoldTable()
		{
			char[] table = new char[65536];
			for (int i = 0; i < 65536; i++)
			{
				char c = (char)i;
				if (char.IsSurrogate(c))
				{
					table[i] = c;
					continue;
				}

				try
				{
					string s = c.ToString().Normalize(NormalizationForm.FormD);
					char baseChar = c;
					for (int j = 0; j < s.Length; j++)
					{
						if (CharUnicodeInfo.GetUnicodeCategory(s[j]) != UnicodeCategory.NonSpacingMark)
						{
							baseChar = s[j];
							break;
						}
					}

					table[i] = char.ToLowerInvariant(baseChar);
				}
				catch (ArgumentException)
				{
					// Protects against ArgumentException from Unicode noncharacters (e.g. 0xFDD0..0xFDEF, 0xFFFE..0xFFFF) during static table initialization
					table[i] = char.ToLowerInvariant(c);
				}
			}

			table['ł'] = 'l';
			table['Ł'] = 'l';
			table['ø'] = 'o';
			table['Ø'] = 'o';
			table['ß'] = 's';
			table['æ'] = 'a';
			table['Æ'] = 'a';
			table['œ'] = 'o';
			table['Œ'] = 'o';

			return table;
		}
	}
}
