using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EveOPreview.Services.Implementation
{
	// Reads the EVE launcher's log text (client-identity design 2.6) and takes from it two kinds of events, and from each only
	// the fields the design names. Every other event is skipped after its tag.
	//
	// 1. "Starting game client": the line's UTC time and the base64 after the literal prefix /LauncherData= (it decodes to
	//    eve-online:<tenant>::<user id>:<character id>), nothing else. The token arguments (/ssoToken= and the others) are
	//    never looked at, parsed, kept or logged: the parser only searches a line for the one prefix, and nothing of a launch
	//    event is kept beyond the parse. The line does pass through memory: the part of it cut at the end of a piece is held
	//    until the rest comes, and each line is a transient string while it is searched. Those strings are not stored, logged
	//    or passed on; only the time, the tenant and the two ids leave the parser.
	// 2. "client(s) are no longer running [ ... ]" (older launchers; 1.17.1 doesn't write it): per entry of the list only
	//    characterId, name and tenantOrBranchId.
	// 3. "Client exited with no errors { ... }" (what 1.17.1 writes instead): known, nothing is taken from it.
	// 4. The two [esi] events (ASSUMED layout, LauncherLogLayout A7): "Fetching details for <n> character(s) { characterIds: [...] }"
	//    and the "Fetched <n> character details { userId }" after it. They pair (same count, within 10 s) into an account's list of
	//    character ids; only the account and the ids are taken, no name (there is none).
	//
	// What doesn't fit is skipped and counted (LauncherLogResult), so a launcher update that changes the format fails safe.
	//
	// The text comes in pieces (Feed), as a file grows: the parser keeps the line cut at the end of one piece and the event
	// being read, and finishes them at the next. A launch is delivered as soon as its line with the LauncherData is whole,
	// without waiting for the rest of its event; a "no longer running" event once its list is closed, or when the next event
	// begins (then skipped, if it was not closed). One parser reads one file. How the file is laid out is assumed in
	// LauncherLogLayout only. No WinForms and no Windows.
	public sealed class LauncherLogParser
	{
		// A line longer than this is dropped (a launch line with its arguments is a few KB), and a "no longer running" event
		// longer than this is skipped (25 entries were a few KB)
		private const int MaxLineLength = 1 << 20;
		private const int MaxGoneEventLength = 1 << 18;
		private const int MaxBase64Length = 4096;

		private readonly StringBuilder _partialLine = new StringBuilder();
		private bool _discardingLine;

		// The event being read
		private LauncherLogLayout.EventKind _kind = LauncherLogLayout.EventKind.Other;
		private DateTime _time;
		// Its fields are out (or it is dropped): the rest of its lines are ignored
		private bool _done = true;
		// The text of a "no longer running" event (the first line's text after the time, then the other lines)
		private readonly StringBuilder _goneText = new StringBuilder();
		// Filtering commandLine out of "no longer running" events so login tokens are never kept
		private bool _goneInQuote;
		private char _goneQuoteChar;
		private bool _goneEscaped;
		private bool _goneWaitingForColon;
		private bool _goneSkippingValue;
		private bool _goneValueStarted;
		private bool _goneValueIsString;
		private char _goneValueQuoteChar;
		private bool _goneValueEscaped;
		private int _goneValueDepth;

		// Test hook: called with the collected text of a "no longer running" event just before it is parsed
		internal Action<string> CollectedGoneTextHook { get; set; }
		// The text of an [esi] event, the same way
		private readonly StringBuilder _esiText = new StringBuilder();
		// "Fetching details" events read and not paired yet (this file only), oldest first
		private readonly List<(DateTime Time, int Count, List<long> Ids)> _fetching = new List<(DateTime, int, List<long>)>();
		private const int MaxPendingFetching = 16;

		// Reads the next piece of the file's text. Returns what it found in the lines that are whole now
		public LauncherLogResult Feed(string text)
		{
			LauncherLogResult result = new LauncherLogResult();
			if (string.IsNullOrEmpty(text))
			{
				return result;
			}

			int start = 0;
			while (start < text.Length)
			{
				int lineFeed = text.IndexOf('\n', start);
				if (lineFeed < 0)
				{
					this.AppendToLine(text, start, text.Length - start, result);
					break;
				}

				this.AppendToLine(text, start, lineFeed - start, result);
				if (!this._discardingLine)
				{
					this.ProcessLine(this._partialLine.ToString().TrimEnd('\r'), result);
				}

				this._partialLine.Clear();
				this._discardingLine = false;
				start = lineFeed + 1;
			}

			return result;
		}

		private void AppendToLine(string text, int start, int length, LauncherLogResult result)
		{
			if (this._discardingLine || (length == 0))
			{
				return;
			}

			if (this._partialLine.Length + length > LauncherLogParser.MaxLineLength)
			{
				this._discardingLine = true;
				this._partialLine.Clear();
				result.Skip(LauncherLogSkip.LineTooLong);
				return;
			}

			this._partialLine.Append(text, start, length);
		}

		private void ProcessLine(string line, LauncherLogResult result)
		{
			if (LauncherLogLayout.TryReadEventStart(line, out DateTime time, out string rest))
			{
				this.EndEvent(result);
				this.BeginEvent(time, rest, result);
			}
			else
			{
				this.ContinueEvent(line, result);
			}
		}

		// The event being read ends because the next one began: what wasn't delivered by now is skipped
		private void EndEvent(LauncherLogResult result)
		{
			if (!this._done)
			{
				if (this._kind == LauncherLogLayout.EventKind.Launch)
				{
					result.Skip(LauncherLogSkip.NoLauncherData);
				}
				else if ((this._kind == LauncherLogLayout.EventKind.EsiFetching) || (this._kind == LauncherLogLayout.EventKind.EsiFetched))
				{
					result.Skip((this._kind == LauncherLogLayout.EventKind.EsiFetching) ? LauncherLogSkip.EsiNotClosed : LauncherLogSkip.EsiUnreadable);
				}
				else if (this._kind == LauncherLogLayout.EventKind.Gone)
				{
					string text = this._goneText.ToString();
					bool listOpened = LauncherLogLayout.TryFindGoneMessage(text, out int afterMessage) && (LauncherLogLayout.FindListStart(text, afterMessage) >= 0);
					result.Skip(listOpened ? LauncherLogSkip.GoneNotClosed : LauncherLogSkip.GoneNoList);
				}
			}

			this._kind = LauncherLogLayout.EventKind.Other;
			this._done = true;
			this._goneText.Clear();
			this._esiText.Clear();
			this.ResetGoneFilter();
		}

		private void BeginEvent(DateTime time, string rest, LauncherLogResult result)
		{
			result.Events++;
			this._time = time;
			this._kind = LauncherLogLayout.KindOf(rest);
			this._done = (this._kind == LauncherLogLayout.EventKind.Other) || (this._kind == LauncherLogLayout.EventKind.Exit);
			if (this._kind == LauncherLogLayout.EventKind.Other)
			{
				return;
			}

			result.Recognised++;
			if (this._kind == LauncherLogLayout.EventKind.Exit)
			{
				// Known, and nothing is taken from it
				return;
			}
			if (this._kind == LauncherLogLayout.EventKind.Launch)
			{
				this.ScanLaunchLine(rest, result);
			}
			else if ((this._kind == LauncherLogLayout.EventKind.EsiFetching) || (this._kind == LauncherLogLayout.EventKind.EsiFetched))
			{
				this._esiText.Append(rest);
				this.TryFinishEsi(result);
			}
			else
			{
				this.ResetGoneFilter();
				this.AppendGoneLine(rest, result);
				this.TryFinishGone(result);
			}
		}

		private void ContinueEvent(string line, LauncherLogResult result)
		{
			if (this._done)
			{
				return;
			}

			if (this._kind == LauncherLogLayout.EventKind.Launch)
			{
				this.ScanLaunchLine(line, result);
				return;
			}

			if ((this._kind == LauncherLogLayout.EventKind.EsiFetching) || (this._kind == LauncherLogLayout.EventKind.EsiFetched))
			{
				if (this._esiText.Length + line.Length + 1 > LauncherLogParser.MaxGoneEventLength)
				{
					result.Skip((this._kind == LauncherLogLayout.EventKind.EsiFetching) ? LauncherLogSkip.EsiNotClosed : LauncherLogSkip.EsiUnreadable);
					this._done = true;
					this._esiText.Clear();
					return;
				}

				this._esiText.Append('\n').Append(line);
				this.TryFinishEsi(result);
				return;
			}

			if (!this._goneSkippingValue)
			{
				this.AppendToGone(result, '\n');
			}

			this.AppendGoneLine(line, result);
			this.TryFinishGone(result);
		}

		// ---- the launch ----

		// One whole line of a launch event: if it has the LauncherData, the launch is out and the rest of the event is ignored
		private void ScanLaunchLine(string line, LauncherLogResult result)
		{
			string base64 = LauncherLogLayout.FindLauncherData(line);
			if (base64 == null)
			{
				return;
			}

			this._done = true;
			LauncherLogSkip? skip = LauncherLogParser.ReadLauncherData(base64, this._time, out LauncherLaunch launch);
			if (skip.HasValue)
			{
				result.Skip(skip.Value);
			}
			else
			{
				result.Launches.Add(launch);
			}
		}

		// eve-online:<tenant>::<user id>:<character id>, in base64 (the URL-safe alphabet and missing padding are allowed).
		// null: read; else why not
		private static LauncherLogSkip? ReadLauncherData(string base64, DateTime time, out LauncherLaunch launch)
		{
			launch = default;
			string normalized = base64.Replace('-', '+').Replace('_', '/').TrimEnd('=');
			if ((normalized.Length == 0) || (normalized.Length > LauncherLogParser.MaxBase64Length) || (normalized.Length % 4 == 1))
			{
				return LauncherLogSkip.BadBase64;
			}

			normalized = normalized.PadRight(normalized.Length + ((4 - (normalized.Length % 4)) % 4), '=');
			string decoded;
			try
			{
				decoded = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(normalized));
			}
			catch (FormatException)
			{
				return LauncherLogSkip.BadBase64;
			}
			catch (ArgumentException)
			{
				// Bytes that aren't UTF-8
				return LauncherLogSkip.BadBase64;
			}

			string[] fields = decoded.Split(':');
			if (!string.Equals(fields[0], "eve-online", StringComparison.Ordinal))
			{
				return LauncherLogSkip.OtherProduct;
			}

			if ((fields.Length != 5) || (fields[2].Length != 0))
			{
				return LauncherLogSkip.NotFiveFields;
			}

			if (!LauncherLogParser.IsTenant(fields[1]))
			{
				return LauncherLogSkip.BadTenant;
			}

			if (!LauncherLogParser.TryReadId(fields[3], out long userId))
			{
				return LauncherLogSkip.BadId;
			}

			long characterId = 0;
			if ((fields[4].Length > 0) && !LauncherLogParser.TryReadId(fields[4], out characterId))
			{
				return LauncherLogSkip.BadId;
			}

			launch = new LauncherLaunch(time, fields[1], userId, characterId);
			return null;
		}

		private static bool IsTenant(string tenant)
		{
			if ((tenant.Length == 0) || (tenant.Length > 64))
			{
				return false;
			}

			foreach (char character in tenant)
			{
				bool allowed = ((character >= 'a') && (character <= 'z')) || ((character >= 'A') && (character <= 'Z'))
					|| ((character >= '0') && (character <= '9')) || (character == '.') || (character == '_') || (character == '-');
				if (!allowed)
				{
					return false;
				}
			}

			return true;
		}

		// Digits only, up to 18 of them (so a long holds it)
		private static bool TryReadId(string text, out long id)
		{
			id = 0;
			if ((text.Length == 0) || (text.Length > 18))
			{
				return false;
			}

			foreach (char character in text)
			{
				if ((character < '0') || (character > '9'))
				{
					return false;
				}
			}

			return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id);
		}

		// ---- the [esi] pair (ASSUMED layout, LauncherLogLayout A7) ----

		// A "Fetching details" event is read once its list is closed; a "Fetched" one once its user id is read. A pair is out when
		// the second is read: the "Fetched <n>" takes the latest unpaired "Fetching" of the same count before it, within 10 s
		private void TryFinishEsi(LauncherLogResult result)
		{
			string text = this._esiText.ToString();
			if (this._kind == LauncherLogLayout.EventKind.EsiFetching)
			{
				int open = LauncherLogLayout.FindCharacterIdsListStart(text);
				if (open < 0)
				{
					return;
				}

				int close = LauncherLogParser.FindListEnd(text, open);
				if (close < 0)
				{
					return;
				}

				this._done = true;
				this._esiText.Clear();
				if (!LauncherLogLayout.TryReadFetchingCount(text, out int count) || !LauncherLogParser.ReadIdList(text, open, close, out List<long> ids) || (ids.Count != count))
				{
					result.Skip(LauncherLogSkip.EsiUnreadable);
					return;
				}

				this._fetching.RemoveAll(pending => this._time - pending.Time > LauncherLogLayout.EsiPairWindow);
				this._fetching.Add((this._time, count, ids));
				if (this._fetching.Count > LauncherLogParser.MaxPendingFetching)
				{
					this._fetching.RemoveAt(0);
				}

				return;
			}

			if (!LauncherLogLayout.TryReadUserId(text, out long userId))
			{
				return;
			}

			this._done = true;
			this._esiText.Clear();
			if (!LauncherLogLayout.TryReadFetchedCount(text, out int fetched))
			{
				result.Skip(LauncherLogSkip.EsiUnreadable);
				return;
			}

			int at = this._fetching.FindLastIndex(pending => (pending.Count == fetched) && (pending.Time <= this._time) && (this._time - pending.Time <= LauncherLogLayout.EsiPairWindow));
			if (at < 0)
			{
				result.Skip(LauncherLogSkip.EsiUnpaired);
				return;
			}

			result.Accounts.Add(new LauncherAccountCharacters(this._time, userId, this._fetching[at].Ids));
			this._fetching.RemoveAt(at);
		}

		// The ids in the list from open to close ("[ 2100000001, 2100000002 ]"): digits, as numbers or in quotes. false: anything else
		private static bool ReadIdList(string text, int open, int close, out List<long> ids)
		{
			ids = new List<long>();
			int index = open + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, close);
				if (index >= close)
				{
					return true;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				int end = LauncherLogParser.FindValueEnd(text, index, close);
				if ((end <= index) || !LauncherLogParser.ReadIdValue(text, index, end, out long id) || (id <= 1))
				{
					return false;
				}

				ids.Add(id);
				index = end;
			}
		}

		// ---- the "no longer running" list ----

		private void ResetGoneFilter()
		{
			this._goneInQuote = this._goneEscaped = this._goneWaitingForColon = this._goneSkippingValue = this._goneValueStarted = this._goneValueIsString = this._goneValueEscaped = false;
			this._goneQuoteChar = this._goneValueQuoteChar = '\0';
			this._goneValueDepth = 0;
		}

		private void AppendToGone(LauncherLogResult result, char ch)
		{
			if (this._done) return;
			if (this._goneText.Length + 1 > LauncherLogParser.MaxGoneEventLength) { result.Skip(LauncherLogSkip.GoneTooLong); this._done = true; this._goneText.Clear(); this.ResetGoneFilter(); return; }
			this._goneText.Append(ch);
		}

		private void AppendToGone(LauncherLogResult result, string text)
		{
			if (this._done || string.IsNullOrEmpty(text)) return;
			if (this._goneText.Length + text.Length > LauncherLogParser.MaxGoneEventLength) { result.Skip(LauncherLogSkip.GoneTooLong); this._done = true; this._goneText.Clear(); this.ResetGoneFilter(); return; }
			this._goneText.Append(text);
		}

		private static bool IsKey(string line, int i, string key, out int colon)
		{
			colon = -1;
			int len = key.Length;
			if ((i + len > line.Length) || (string.CompareOrdinal(line, i, key, 0, len) != 0)) return false;
			if ((i + len < line.Length) && (char.IsLetterOrDigit(line[i + len]) || (line[i + len] == '_') || (line[i + len] == '$'))) return false;
			int k = i + len;
			while ((k < line.Length) && char.IsWhiteSpace(line[k])) k++;
			if (k < line.Length) { if (line[k] == ':') colon = k; return line[k] == ':'; }
			colon = line.Length;
			return true;
		}

		private void SkipGoneValue(char ch, LauncherLogResult result)
		{
			if (!this._goneValueStarted)
			{
				if (char.IsWhiteSpace(ch)) return;
				this._goneValueStarted = true;
				if (LauncherLogParser.IsQuote(ch)) { this._goneValueIsString = true; this._goneValueQuoteChar = ch; this._goneValueEscaped = false; }
				else if ((ch == '[') || (ch == '{')) { this._goneValueIsString = false; this._goneValueQuoteChar = '\0'; this._goneValueDepth = 1; this._goneValueEscaped = false; }
				else { this._goneValueIsString = false; this._goneValueDepth = 0; if ((ch == ',') || (ch == '}')) { this._goneSkippingValue = false; this.AppendToGone(result, ch); } }
				return;
			}
			if (this._goneValueIsString)
			{
				if (this._goneValueEscaped) this._goneValueEscaped = false;
				else if (ch == '\\') this._goneValueEscaped = true;
				else if (ch == this._goneValueQuoteChar) this._goneSkippingValue = false;
				return;
			}
			if (this._goneValueDepth > 0)
			{
				if (this._goneValueQuoteChar != '\0')
				{
					if (this._goneValueEscaped) this._goneValueEscaped = false;
					else if (ch == '\\') this._goneValueEscaped = true;
					else if (ch == this._goneValueQuoteChar) this._goneValueQuoteChar = '\0';
					return;
				}
				if (LauncherLogParser.IsQuote(ch)) { this._goneValueQuoteChar = ch; this._goneValueEscaped = false; }
				else if ((ch == '[') || (ch == '{')) this._goneValueDepth++;
				else if (((ch == ']') || (ch == '}')) && (--this._goneValueDepth == 0)) this._goneSkippingValue = false;
				return;
			}
			if ((ch == ',') || (ch == '}')) { this._goneSkippingValue = false; this.AppendToGone(result, ch); }
		}

		private void AppendGoneLine(string line, LauncherLogResult result)
		{
			if (this._done || (line == null)) return;
			for (int i = 0; i < line.Length; i++)
			{
				if (this._done) return;
				char ch = line[i];
				if (this._goneSkippingValue) { this.SkipGoneValue(ch, result); continue; }
				if (this._goneWaitingForColon)
				{
					if (char.IsWhiteSpace(ch)) { this.AppendToGone(result, ch); continue; }
					if (ch == ':') { this.AppendToGone(result, ": []"); this._goneWaitingForColon = false; this._goneSkippingValue = true; this._goneValueStarted = false; continue; }
					this._goneWaitingForColon = false;
					this.AppendToGone(result, ch);
					continue;
				}
				if (this._goneInQuote)
				{
					if (this._goneEscaped) this._goneEscaped = false;
					else if (ch == '\\') this._goneEscaped = true;
					else if (ch == this._goneQuoteChar) { this._goneInQuote = false; this._goneQuoteChar = '\0'; }
					this.AppendToGone(result, ch);
					continue;
				}
				if (LauncherLogParser.IsQuote(ch))
				{
					if (LauncherLogParser.IsKey(line, i + 1, "commandLine" + ch, out int colon))
					{
						if (colon < line.Length) { this.AppendToGone(result, line.Substring(i, colon - i + 1) + " []"); this._goneSkippingValue = true; this._goneValueStarted = false; i = colon; continue; }
						this.AppendToGone(result, line.Substring(i)); this._goneWaitingForColon = true; break;
					}
					this._goneInQuote = true; this._goneQuoteChar = ch; this._goneEscaped = false;
					this.AppendToGone(result, ch);
					continue;
				}
				if ((ch == 'c') && ((i == 0) || (!char.IsLetterOrDigit(line[i - 1]) && (line[i - 1] != '_') && (line[i - 1] != '$'))))
				{
					if (LauncherLogParser.IsKey(line, i, "commandLine", out int colon))
					{
						if (colon < line.Length) { this.AppendToGone(result, line.Substring(i, colon - i + 1) + " []"); this._goneSkippingValue = true; this._goneValueStarted = false; i = colon; continue; }
						this.AppendToGone(result, line.Substring(i)); this._goneWaitingForColon = true; break;
					}
				}
				this.AppendToGone(result, ch);
			}
		}

		private void TryFinishGone(LauncherLogResult result)
		{
			string text = this._goneText.ToString();
			if (!LauncherLogLayout.TryFindGoneMessage(text, out int afterMessage))
			{
				return;
			}

			int open = LauncherLogLayout.FindListStart(text, afterMessage);
			if (open < 0)
			{
				return;
			}

			int close = LauncherLogParser.FindListEnd(text, open);
			if (close < 0)
			{
				return;
			}

			this.CollectedGoneTextHook?.Invoke(text);

			this._done = true;
			this._goneText.Clear();
			this.ResetGoneFilter();
			LauncherLogParser.ReadGoneList(text, open, close, result);
		}

		// The "]" that closes the "[" at open, or -1 when the text ends first (the list isn't all on disk yet). Strings, in
		// any of the three quote styles, hide the brackets they hold.
		private static int FindListEnd(string text, int open)
		{
			int depth = 0;
			for (int index = open; index < text.Length; index++)
			{
				char character = text[index];
				if (LauncherLogParser.IsQuote(character))
				{
					index = LauncherLogParser.FindStringEnd(text, index);
					if (index < 0)
					{
						return -1;
					}
				}
				else if ((character == '[') || (character == '{'))
				{
					depth++;
				}
				else if ((character == ']') || (character == '}'))
				{
					depth--;
					if (depth == 0)
					{
						return index;
					}
				}
			}

			return -1;
		}

		private static void ReadGoneList(string text, int open, int close, LauncherLogResult result)
		{
			int index = open + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, close);
				if (index >= close)
				{
					return;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				int end = LauncherLogParser.FindValueEnd(text, index, close);
				if (end <= index)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				LauncherLogParser.ReadGoneEntry(text, index, end, result);
				index = end;
			}
		}

		// One entry, "{ characterId: 1, name: 'Test Pilot One', tenantOrBranchId: 'tranquility', ... }": its three fields, and no
		// other. The value of any other key is skipped without being read.
		private static void ReadGoneEntry(string text, int start, int end, LauncherLogResult result)
		{
			int closeBrace = end - 1;
			while ((closeBrace > start) && char.IsWhiteSpace(text[closeBrace]))
			{
				closeBrace--;
			}

			if ((text[start] != '{') || (text[closeBrace] != '}'))
			{
				result.Skip(LauncherLogSkip.GoneEntryUnreadable);
				return;
			}

			long characterId = 0;
			string name = null;
			string tenant = null;
			int index = start + 1;
			while (true)
			{
				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (index >= closeBrace)
				{
					break;
				}

				if (text[index] == ',')
				{
					index++;
					continue;
				}

				string key;
				if (LauncherLogParser.IsQuote(text[index]))
				{
					key = LauncherLogParser.ReadString(text, index, out index);
				}
				else
				{
					int keyStart = index;
					while ((index < closeBrace) && (char.IsLetterOrDigit(text[index]) || (text[index] == '_') || (text[index] == '$')))
					{
						index++;
					}

					key = text.Substring(keyStart, index - keyStart);
				}

				index = LauncherLogParser.SkipWhitespace(text, index, closeBrace);
				if (string.IsNullOrEmpty(key) || (index >= closeBrace) || (text[index] != ':'))
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				index = LauncherLogParser.SkipWhitespace(text, index + 1, closeBrace);
				int valueEnd = LauncherLogParser.FindValueEnd(text, index, closeBrace);
				if (valueEnd < 0)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				bool read = true;
				if (key == "characterId")
				{
					read = LauncherLogParser.ReadIdValue(text, index, valueEnd, out characterId);
				}
				else if (key == "name")
				{
					read = LauncherLogParser.ReadStringValue(text, index, valueEnd, out name);
				}
				else if (key == "tenantOrBranchId")
				{
					read = LauncherLogParser.ReadStringValue(text, index, valueEnd, out tenant);
				}

				if (!read)
				{
					result.Skip(LauncherLogSkip.GoneEntryUnreadable);
					return;
				}

				index = valueEnd;
			}

			name = name?.Trim();
			if ((characterId <= 1) || string.IsNullOrEmpty(name))
			{
				result.Skip(LauncherLogSkip.GoneEntryNoCharacter);
			}
			else if (!LauncherLogParser.IsName(name))
			{
				result.Skip(LauncherLogSkip.GoneEntryUnreadable);
			}
			else if (string.IsNullOrWhiteSpace(tenant))
			{
				result.Skip(LauncherLogSkip.GoneEntryNoTenant);
			}
			else
			{
				result.Gone.Add(new LauncherGoneClient(characterId, name, tenant.Trim()));
			}
		}

		// A name a character can have: one line, nothing but printable text
		private static bool IsName(string name)
		{
			if (name.Length > 100)
			{
				return false;
			}

			foreach (char character in name)
			{
				if (char.IsControl(character))
				{
					return false;
				}
			}

			return true;
		}

		// The value of characterId: digits, as a number or in quotes. null or undefined give 0 (no character)
		private static bool ReadIdValue(string text, int start, int end, out long id)
		{
			id = 0;
			string raw;
			if ((start < end) && LauncherLogParser.IsQuote(text[start]))
			{
				raw = LauncherLogParser.ReadString(text, start, out int next);
				if ((raw == null) || (next > end) || (text.Substring(next, end - next).Trim().Length > 0))
				{
					return false;
				}
			}
			else
			{
				raw = text.Substring(start, end - start).Trim();
				if ((raw == "null") || (raw == "undefined"))
				{
					return true;
				}
			}

			return LauncherLogParser.TryReadId(raw, out id);
		}

		// The value of name or tenantOrBranchId: a string in quotes. null, undefined or anything else that isn't a string gives
		// null (absent); a string that doesn't read is a failure
		private static bool ReadStringValue(string text, int start, int end, out string value)
		{
			value = null;
			if ((start >= end) || !LauncherLogParser.IsQuote(text[start]))
			{
				return true;
			}

			value = LauncherLogParser.ReadString(text, start, out int next);
			if (value == null)
			{
				return false;
			}

			// Only white space may follow the string inside its value (not "'a' + 'b'")
			return text.Substring(next, end - next).Trim().Length == 0;
		}

		// ---- JavaScript notation, as far as the list needs it ----

		private static bool IsQuote(char character)
		{
			return (character == '\'') || (character == '"') || (character == '`');
		}

		private static int SkipWhitespace(string text, int index, int limit)
		{
			while ((index < limit) && char.IsWhiteSpace(text[index]))
			{
				index++;
			}

			return index;
		}

		// The index of the quote that closes the string opened at start, or -1
		private static int FindStringEnd(string text, int start)
		{
			char quote = text[start];
			for (int index = start + 1; index < text.Length; index++)
			{
				if (text[index] == '\\')
				{
					index++;
				}
				else if (text[index] == quote)
				{
					return index;
				}
			}

			return -1;
		}

		// Where the value that begins at start ends (exclusive): at the first comma, or closing bracket of the enclosing
		// list or object, outside strings and brackets; or at limit. -1: a string that doesn't end.
		private static int FindValueEnd(string text, int start, int limit)
		{
			int depth = 0;
			for (int index = start; index < limit; index++)
			{
				char character = text[index];
				if (LauncherLogParser.IsQuote(character))
				{
					index = LauncherLogParser.FindStringEnd(text, index);
					if ((index < 0) || (index >= limit))
					{
						return -1;
					}
				}
				else if ((character == '[') || (character == '{'))
				{
					depth++;
				}
				else if ((character == ']') || (character == '}'))
				{
					if (depth == 0)
					{
						return index;
					}

					depth--;
				}
				else if ((character == ',') && (depth == 0))
				{
					return index;
				}
			}

			return limit;
		}

		// The string that begins at start (quote included), with its escapes resolved. next: the index after its closing quote.
		// null: it doesn't end, or has an escape that isn't one.
		private static string ReadString(string text, int start, out int next)
		{
			next = start;
			char quote = text[start];
			StringBuilder value = new StringBuilder();
			int index = start + 1;
			while (index < text.Length)
			{
				char character = text[index];
				if (character == quote)
				{
					next = index + 1;
					return value.ToString();
				}

				if (character != '\\')
				{
					value.Append(character);
					index++;
					continue;
				}

				if (index + 1 >= text.Length)
				{
					return null;
				}

				char escaped = text[index + 1];
				index += 2;
				switch (escaped)
				{
					case 'n': value.Append('\n'); break;
					case 'r': value.Append('\r'); break;
					case 't': value.Append('\t'); break;
					case 'b': value.Append('\b'); break;
					case 'f': value.Append('\f'); break;
					case 'v': value.Append('\v'); break;
					case '0': value.Append('\0'); break;
					case '\n': break;
					case 'x':
					case 'u':
						if (!LauncherLogParser.ReadHexEscape(text, ref index, escaped, value))
						{
							return null;
						}

						break;
					default: value.Append(escaped); break;
				}
			}

			return null;
		}

		// \xHH, \uHHHH and \u{H...} after the "\x" or "\u" (index is after them)
		private static bool ReadHexEscape(string text, ref int index, char kind, StringBuilder value)
		{
			int digits = kind == 'x' ? 2 : 4;
			int start = index;
			int length = digits;
			if ((kind == 'u') && (index < text.Length) && (text[index] == '{'))
			{
				int close = text.IndexOf('}', index);
				if (close < 0)
				{
					return false;
				}

				start = index + 1;
				length = close - start;
				index = close + 1;
			}
			else
			{
				index += digits;
			}

			if ((length < 1) || (length > 6) || (start + length > text.Length)
				|| !int.TryParse(text.AsSpan(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code)
				|| (code > 0x10FFFF))
			{
				return false;
			}

			if (code >= 0x10000)
			{
				value.Append(char.ConvertFromUtf32(code));
			}
			else
			{
				value.Append((char)code);
			}

			return true;
		}
	}
}
