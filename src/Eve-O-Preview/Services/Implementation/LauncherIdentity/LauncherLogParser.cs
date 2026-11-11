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
	// 2. "client(s) are no longer running [ ... ]" (CONFIRMED in 1.17.1): per entry of the list only
	//    characterId, name and tenantOrBranchId.
	// 3. "Client exited with no errors { ... }" (also written by 1.17.1, with no character or name): known, nothing is taken from it.
	// 4. The two [esi] events (ASSUMED layout, LauncherLogLayout A7): "Fetching details for <n> character(s) { characterIds: [...] }"
	//    and the "Fetched <n> character details { userId }" after it. They pair (same count, within 10 s) into an account's list of
	//    character ids; only the account and the ids are taken, no name (there is none).
	// 5. "[client-queue] Queued client ... { tenant, characterId, profile, group }": only group and characterId, for the setup offer of
	// launch groups as cycle groups (LaunchGroups).
	//
	// What doesn't fit is skipped and counted (LauncherLogResult), so a launcher update that changes the format fails safe.
	//
	// The text comes in pieces (Feed), as a file grows: the parser keeps the line cut at the end of one piece and the event
	// being read, and finishes them at the next. A launch is delivered as soon as its line with the LauncherData is whole,
	// without waiting for the rest of its event; a "no longer running" event once its list is closed, or when the next event
	// begins (then skipped, if it was not closed). One parser reads one file. How the file is laid out is assumed in
	// LauncherLogLayout only. No WinForms and no Windows.
	public sealed partial class LauncherLogParser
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
		private int _goneAfterMessage = -1;
		private int _goneListOpen = -1;
		private readonly ListEndScanner _goneListScanner = new ListEndScanner();

		// Test seam: used by ParserTests and RealLayoutTests to inspect collected "no longer running" text before parsing
		internal Action<string> CollectedGoneTextHook { get; set; }
		// The text of an [esi] event, the same way
		private readonly StringBuilder _esiText = new StringBuilder();
		private int _esiListOpen = -1;
		private readonly ListEndScanner _esiListScanner = new ListEndScanner();
		// "Fetching details" events read and not paired yet (this file only), oldest first
		private readonly List<(DateTime Time, int Count, List<long> Ids)> _fetching = new List<(DateTime, int, List<long>)>();
		private const int MaxPendingFetching = 16;

		// the "[client-queue] Queued client ... { tenant, characterId, profile, group }" block (the launcher logs, counts only, 2026-11-10:
		// the fields one per line after the "{" up to "}"). Its layout is here, not in LauncherLogLayout, as it is read for the setup offer
		// of launch groups only and the identity route never uses it
		private const string QueueTag = "[client-queue]";
		private const string QueuedMessage = "Queued client";
		private const int MaxQueuedEventLength = 4096;
		// The event being read is such a block, and its text from the line it began
		private bool _queuedEvent;
		private readonly StringBuilder _queuedText = new StringBuilder();
		private readonly ListEndScanner _queuedScanner = new ListEndScanner();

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
				if (this._queuedEvent)
				{
					result.Skip(LauncherLogSkip.QueuedUnreadable);
				}
				else if (this._kind == LauncherLogLayout.EventKind.Launch)
				{
					result.Skip(LauncherLogSkip.NoLauncherData);
				}
				else if ((this._kind == LauncherLogLayout.EventKind.EsiFetching) || (this._kind == LauncherLogLayout.EventKind.EsiFetched))
				{
					result.Skip((this._kind == LauncherLogLayout.EventKind.EsiFetching) ? LauncherLogSkip.EsiNotClosed : LauncherLogSkip.EsiUnreadable);
				}
				else if (this._kind == LauncherLogLayout.EventKind.Gone)
				{
					bool listOpened = this._goneListOpen >= 0;
					result.Skip(listOpened ? LauncherLogSkip.GoneNotClosed : LauncherLogSkip.GoneNoList);
				}
			}

			this._kind = LauncherLogLayout.EventKind.Other;
			this._done = true;
			this._goneText.Clear();
			this._esiText.Clear();
			this._esiListOpen = -1;
			this._esiListScanner.Reset();
			this.ResetGoneFilter();
			this._queuedEvent = false;
			this._queuedText.Clear();
			this._queuedScanner.Reset();
		}

		private void BeginEvent(DateTime time, string rest, LauncherLogResult result)
		{
			result.Events++;
			this._time = time;
			if (LauncherLogParser.IsQueuedClient(rest))
			{
				// Not counted as Recognised: a log of only queued events must still raise the identity route's layout warning
				this._kind = LauncherLogLayout.EventKind.Other;
				this._queuedEvent = true;
				this._done = false;
				this.AppendQueuedLine(rest, result);
				return;
			}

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
				this._esiListOpen = -1;
				this._esiListScanner.Reset();
				if (rest.Length > LauncherLogParser.MaxGoneEventLength)
				{
					result.Skip((this._kind == LauncherLogLayout.EventKind.EsiFetching) ? LauncherLogSkip.EsiNotClosed : LauncherLogSkip.EsiUnreadable);
					this._done = true;
					this._esiText.Clear();
					return;
				}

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

			if (this._queuedEvent)
			{
				this.AppendQueuedLine(line, result);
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
					this._esiListOpen = -1;
					this._esiListScanner.Reset();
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
			// Invalid base64 sequence: skip token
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

		// ---- the queued client of a launch group ----

		// The first line of a "[client-queue] Queued client ..." event
		private static bool IsQueuedClient(string rest)
		{
			return !string.IsNullOrEmpty(rest) && (rest.IndexOf(LauncherLogParser.QueueTag, StringComparison.OrdinalIgnoreCase) >= 0)
				&& (rest.IndexOf(LauncherLogParser.QueuedMessage, StringComparison.Ordinal) >= 0);
		}

		// One line of the block: its object is read once the "}" that closes the first "{" after the message has come
		private void AppendQueuedLine(string line, LauncherLogResult result)
		{
			if (this._queuedText.Length + line.Length + 1 > LauncherLogParser.MaxQueuedEventLength)
			{
				result.Skip(LauncherLogSkip.QueuedUnreadable);
				this._done = true;
				this._queuedText.Clear();
				this._queuedScanner.Reset();
				return;
			}

			if (this._queuedText.Length > 0)
			{
				this._queuedText.Append('\n');
			}

			this._queuedText.Append(line);
			if (this._queuedScanner.Open < 0)
			{
				string textSoFar = this._queuedText.ToString();
				int message = textSoFar.IndexOf(LauncherLogParser.QueuedMessage, StringComparison.Ordinal);
				int open = (message < 0) ? -1 : textSoFar.IndexOf('{', message);
				if (open < 0)
				{
					return;
				}

				this._queuedScanner.Open = open;
				this._queuedScanner.ScanIndex = open;
			}

			int close = this._queuedScanner.Scan(this._queuedText);
			if (close < 0)
			{
				return;
			}

			string text = this._queuedText.ToString();
			int start = this._queuedScanner.Open;
			this._done = true;
			this._queuedText.Clear();
			this._queuedScanner.Reset();
			LauncherLogParser.ReadQueuedEntry(text, start, close + 1, this._time, result);
		}

		// ---- the [esi] pair (ASSUMED layout, LauncherLogLayout A7) ----

		// A "Fetching details" event is read once its list is closed; a "Fetched" one once its user id is read. A pair is out when
		// the second is read: the "Fetched <n>" takes the latest unpaired "Fetching" of the same count before it, within 10 s
		private void TryFinishEsi(LauncherLogResult result)
		{
			if (this._done)
			{
				return;
			}

			if (this._kind == LauncherLogLayout.EventKind.EsiFetching)
			{
				if (this._esiListOpen < 0)
				{
					string textSoFar = this._esiText.ToString();
					int open = LauncherLogLayout.FindCharacterIdsListStart(textSoFar);
					if (open < 0)
					{
						return;
					}

					this._esiListOpen = open;
					this._esiListScanner.Open = open;
					this._esiListScanner.ScanIndex = open;
				}

				int close = this._esiListScanner.Scan(this._esiText);
				if (close < 0)
				{
					return;
				}

				string text = this._esiText.ToString();
				int openIndex = this._esiListOpen;
				this._done = true;
				this._esiText.Clear();
				this._esiListOpen = -1;
				this._esiListScanner.Reset();

				if (!LauncherLogLayout.TryReadFetchingCount(text, out int count) || !LauncherLogParser.ReadIdList(text, openIndex, close, out List<long> ids) || (ids.Count != count))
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

			string fetchedText = this._esiText.ToString();
			if (!LauncherLogLayout.TryReadUserId(fetchedText, out long userId))
			{
				return;
			}

			this._done = true;
			this._esiText.Clear();
			this._esiListOpen = -1;
			this._esiListScanner.Reset();

			if (!LauncherLogLayout.TryReadFetchedCount(fetchedText, out int fetched))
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
	}
}
