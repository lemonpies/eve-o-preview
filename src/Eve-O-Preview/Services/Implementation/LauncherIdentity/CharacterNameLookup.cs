using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Services.Implementation
{
	// What came back from one request to CCP's public ESI for character names (or why nothing did). The headers are the ones ESI
	// uses to limit errors and rates; each is null when the response had none.
	public sealed class CharacterNameLookupResult
	{
		// The HTTP status; 0: no response (offline, timeout, any other failure to get one)
		public int Status { get; set; }
		// Why there was no response: the kind of exception only, never its text (it may carry a path or an address)
		public string Error { get; set; }
		public string Body { get; set; }
		public int? ErrorLimitRemain { get; set; }
		public int? ErrorLimitReset { get; set; }
		public int? RateLimitRemaining { get; set; }
		public int? RetryAfterSeconds { get; set; }
	}

	// The ESI name lookup (stage B; on while the game log features are allowed, an opt-out): sends the character ids EVE-O learned from the
	// launcher's log to CCP's public ESI, to ask for their names. Behind an interface so tests use a fake and never the network.
	public interface ICharacterNameLookup
	{
		// POSTs the ids (one request) and calls done with the outcome, from any thread. Never throws
		void Request(IReadOnlyList<long> ids, Action<CharacterNameLookupResult> done);
	}

	// What the request is made of and what the response is read as, without any network
	public static class EsiNames
	{
		public const string Host = "esi.evetech.net";
		public const string Datasource = "tranquility";
		// POST /universe/names/ takes at most 1000 ids
		public const int MaxIdsPerRequest = 1000;
		public static readonly string Url = "https://" + EsiNames.Host + "/latest/universe/names/?datasource=" + EsiNames.Datasource;
		public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

		// The JSON array of ids, and nothing else: [2100000001,2100000002]
		public static string BuildBody(IEnumerable<long> ids)
		{
			return "[" + string.Join(",", ids.Select(id => id.ToString(CultureInfo.InvariantCulture))) + "]";
		}

		// The ids cut into requests of at most MaxIdsPerRequest, in order
		public static List<List<long>> Batches(IEnumerable<long> ids)
		{
			return (ids ?? Enumerable.Empty<long>())
				.Chunk(EsiNames.MaxIdsPerRequest)
				.Select(chunk => chunk.ToList())
				.ToList();
		}

		// [{"category":"character","id":2100000001,"name":"Test Pilot One"}, ...]: the entries of category "character" whose id was
		// asked for and whose name is a name. Anything else (other categories, ids not asked for, entries that don't read) is
		// ignored. false: the body is not a JSON array
		public static bool TryParseNames(string body, ICollection<long> asked, out List<KeyValuePair<long, string>> names)
		{
			names = new List<KeyValuePair<long, string>>();
			JArray array;
			try
			{
				array = JArray.Parse(body ?? "");
			}
			// Malformed JSON payload from ESI: cannot parse character names
			catch (Exception ex) when (ex is Newtonsoft.Json.JsonException)
			{
				return false;
			}

			HashSet<long> seen = new HashSet<long>();
			foreach (JToken token in array)
			{
				if (!(token is JObject entry))
				{
					continue;
				}

				JToken category = entry["category"];
				JToken idToken = entry["id"];
				JToken nameToken = entry["name"];
				if ((category == null) || (category.Type != JTokenType.String) || ((string)category != "character")
					|| (idToken == null) || (idToken.Type != JTokenType.Integer) || (nameToken == null) || (nameToken.Type != JTokenType.String))
				{
					continue;
				}

				// An integer too big for a long is a BigInteger, and casting it throws: such an entry is ignored (security pass 4, SC1)
				if (!(idToken is JValue { Value: long id }))
				{
					continue;
				}

				string name = ((string)nameToken).Trim();
				if (!string.IsNullOrWhiteSpace(name) && asked.Contains(id) && seen.Add(id))
				{
					names.Add(new KeyValuePair<long, string>(id, name));
				}
			}

			return true;
		}

		// A header value as a whole number of seconds or a count; null when absent or not a number. (Retry-After may also be a date:
		// then it is not read, and the default wait applies.)
		public static int? ReadInt(string value)
		{
			return int.TryParse((value ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : (int?)null;
		}
	}

	// Looks up the names of the characters the store knows by id only, at ESI, politely (stage B; the OK 2026-10-08):
	// - only while the game log features are allowed, only the tranquility tenant's ids, never an id that has a name, in one request of
	//   at most 1000 ids; an id ESI does not return (or says is invalid) is not asked again in this session;
	// - at most one request per 30 s (batches after the first, and the first after the backfill, wait their turn);
	// - off the UI thread (the ICharacterNameLookup), the answer applied to the store on the UI thread, where a name never
	//   replaces a known one (titles are authoritative);
	// - a failure (offline, 4xx/5xx, bad JSON, timeout) is logged as one line and tried again later, 1 minute at first and doubling
	//   up to 1 hour; a 404 for a request with more than one id (some id is invalid) splits it in halves, down to the single id,
	//   which is then skipped;
	// - ESI's limits: X-ESI-Error-Limit-Remain below 10, or a 420, waits X-ESI-Error-Limit-Reset seconds; X-Ratelimit-Remaining 0
	//   or a 429 waits Retry-After seconds; on top of the backoff.
	// Nothing but the ids leaves: no account id, no token, no name, no log text. Not thread-safe: the UI thread uses it alone.
	public sealed class CharacterNameLookupScheduler
	{
		public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(30);
		public static readonly TimeSpan FirstBackoff = TimeSpan.FromMinutes(1);
		public static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);
		// The wait when a limit says to wait and gives no time
		public static readonly TimeSpan DefaultLimitWait = TimeSpan.FromSeconds(60);
		public const int LowErrorLimitRemain = 10;

		private readonly LauncherIdentityStore _store;
		private readonly ICharacterNameLookup _lookup;
		private readonly Func<DateTime> _utcNow;
		private readonly Action<Action> _postToUi;
		private readonly Action<string, string> _log;
		private readonly Func<bool> _enabled;
		private readonly HashSet<long> _skipped = new HashSet<long>();
		private readonly Queue<List<long>> _halves = new Queue<List<long>>();
		private TimeSpan _minInterval;
		private bool _inFlight;
		private bool _stopped;
		private int _failures;
		private DateTime _nextAt = DateTime.MinValue;
		private DateTime _pausedUntil = DateTime.MinValue;
		private DateTime _backoffUntil = DateTime.MinValue;
		// The store was looked through and had nothing to ask, at its ChangeVersion _emptyAtVersion: until the store changes, a
		// refresh does not look through it again
		private bool _emptyChecked;
		private int _emptyAtVersion = -1;

		public CharacterNameLookupScheduler(LauncherIdentityStore store, ICharacterNameLookup lookup, Func<DateTime> utcNow,
			Action<Action> postToUi, Action<string, string> log, Func<bool> enabled, TimeSpan? minInterval = null)
		{
			this._store = store;
			this._lookup = lookup;
			this._utcNow = utcNow;
			this._postToUi = postToUi;
			this._log = log ?? ((eventName, detail) => { });
			this._enabled = enabled;
			this._minInterval = minInterval ?? CharacterNameLookupScheduler.MinInterval;
		}

		// The interval between requests (default 30 s, import sets 2 s)
		public TimeSpan CurrentMinInterval => this._minInterval;

		public void SetMinInterval(TimeSpan interval)
		{
			TimeSpan newInterval = (interval <= TimeSpan.Zero) ? CharacterNameLookupScheduler.MinInterval : interval;
			DateTime now = this._utcNow();
			if (this._nextAt > now + newInterval)
			{
				this._nextAt = now + newInterval;
			}

			this._minInterval = newInterval;
		}

		// Requests made (for the tests and the log)
		public int RequestsMade { get; private set; }
		// The times the store was looked through for ids to ask (for the tests: none while nothing is due)
		public int StoreScans { get; private set; }
		// A request is on its way and its answer not in yet (what the import panel shows as "Asking ESI…")
		public bool InFlight => this._inFlight;
		// Failures in a row since the last answer that was taken (0 after one): the import panel says "ESI did not answer"
		public int Failures => this._failures;
		// Some unnamed id of the tranquility tenant is still to be asked for (not skipped as unknown to ESI in this session)
		public bool HasIdsToAsk => this._store.UnnamedCharacterIds(EsiNames.Datasource).Any(id => !this._skipped.Contains(id));
		// Names taken from ESI so far in this session
		public int NamesLearned { get; private set; }
		// Counts the times names were taken (the caller looks at windows named by the store again when it changes)
		public int Revision { get; private set; }

		// The backoff after the nth failure in a row: 1 minute, doubling, at most 1 hour
		public static TimeSpan Backoff(int failures)
		{
			if (failures <= 0)
			{
				return TimeSpan.Zero;
			}

			double minutes = CharacterNameLookupScheduler.FirstBackoff.TotalMinutes * Math.Pow(2, Math.Min(failures - 1, 20));
			return TimeSpan.FromMinutes(Math.Min(minutes, CharacterNameLookupScheduler.MaxBackoff.TotalMinutes));
		}

		// Each refresh, on the UI thread: asks, if the lookup is allowed and it is time and there are ids without names
		public void Tick()
		{
			if (this._stopped || this._inFlight || !this._enabled())
			{
				return;
			}

			// Nothing was to be asked at the last look and the store has not changed since: no look, no allocation
			if (this._emptyChecked && (this._emptyAtVersion == this._store.ChangeVersion) && (this._halves.Count == 0))
			{
				return;
			}

			DateTime now = this._utcNow();
			if ((now < this._nextAt) || (now < this._pausedUntil) || (now < this._backoffUntil))
			{
				return;
			}

			List<long> batch = this.NextBatch();
			if (batch.Count == 0)
			{
				// Nothing to ask: the store is looked through again only once it changed. The time of the next request stays as it
				// was, so an id learned at a client's start is asked at the next refresh, not an interval later (lab r349, li-esi-*)
				this._emptyChecked = true;
				this._emptyAtVersion = this._store.ChangeVersion;
				return;
			}

			this._emptyChecked = false;
			this._inFlight = true;
			this._nextAt = now + this._minInterval;
			this.RequestsMade++;
			this._lookup.Request(batch, result => this._postToUi(() => this.Complete(batch, result)));
		}

		// EVE-O stops, or the route went off: an answer on its way is dropped
		public void Stop()
		{
			this._stopped = true;
		}

		private List<long> NextBatch()
		{
			this.StoreScans++;
			HashSet<long> unnamed = new HashSet<long>(this._store.UnnamedCharacterIds(EsiNames.Datasource));
			while (this._halves.Count > 0)
			{
				List<long> half = this._halves.Dequeue().Where(id => unnamed.Contains(id) && !this._skipped.Contains(id)).ToList();
				if (half.Count > 0)
				{
					return half;
				}
			}

			return unnamed.Where(id => !this._skipped.Contains(id)).OrderBy(id => id).Take(EsiNames.MaxIdsPerRequest).ToList();
		}

		private void Complete(List<long> batch, CharacterNameLookupResult result)
		{
			this._inFlight = false;
			if (this._stopped)
			{
				return;
			}

			try
			{
				this.CompleteAnswer(batch, result);
			}
			// This runs as a posted action on the UI thread, where an exception that escapes ends EVE-O. A bad answer from ESI (or
			// anyone answering in its place) costs one backoff and a log line with the exception's type, never the process
			catch (Exception ex)
			{
				this.Fail(this._utcNow(), "the answer could not be read (" + ex.GetType().Name + ")");
			}
		}

		private void CompleteAnswer(List<long> batch, CharacterNameLookupResult result)
		{
			DateTime now = this._utcNow();
			this.ApplyLimits(result, now);

			if (result.Status == 200)
			{
				if (!EsiNames.TryParseNames(result.Body, batch, out List<KeyValuePair<long, string>> names))
				{
					this.Fail(now, "the answer was not a list");
					return;
				}

				this._failures = 0;
				this._backoffUntil = DateTime.MinValue;
				int taken = 0;
				int refused = 0;
				foreach (KeyValuePair<long, string> pair in names)
				{
					if (!this._store.IsCharacterKnown(EsiNames.Datasource, pair.Key))
					{
						// Forgotten while its name was asked for: the answer does not bring it back
						continue;
					}

					if (this._store.LearnLookedUpName(EsiNames.Datasource, pair.Key, pair.Value, now.Date))
					{
						taken++;
					}
					else
					{
						// Another id has the name (or the store can't use it): asking again would get the same answer, so the id is
						// not asked again in this session
						this._skipped.Add(pair.Key);
						refused++;
					}
				}

				// An id ESI did not return is not asked again in this session
				HashSet<long> returned = new HashSet<long>(names.Select(pair => pair.Key));
				foreach (long id in batch.Where(id => !returned.Contains(id)))
				{
					this._skipped.Add(id);
				}

				this.NamesLearned += taken;
				if (taken > 0)
				{
					this.Revision++;
				}

				this._log("lookup", taken + " names for " + batch.Count + " ids" + ((refused > 0) ? "; " + refused + " not taken (another id has the name, or it can't be used), not asked again in this session" : ""));
				return;
			}

			if (result.Status == 404)
			{
				// Some id of the request is not one ESI knows. Not a failure of ESI: no backoff
				if (batch.Count > 1)
				{
					int middle = batch.Count / 2;
					this._halves.Enqueue(batch.Take(middle).ToList());
					this._halves.Enqueue(batch.Skip(middle).ToList());
					this._log("lookup", "ESI did not know an id of " + batch.Count + "; asking in halves");
				}
				else
				{
					this._skipped.Add(batch[0]);
					this._log("lookup", "ESI did not know an id; skipped for this session");
				}

				return;
			}

			if ((result.Status == 420) || (result.Status == 429))
			{
				this.Fail(now, "limited (" + result.Status + ")");
				return;
			}

			this.Fail(now, (result.Status == 0) ? "no answer (" + (result.Error ?? "failed") + ")" : "status " + result.Status);
		}

		// ESI's limits, read from the headers of any answer: how long to make no request at all
		private void ApplyLimits(CharacterNameLookupResult result, DateTime now)
		{
			if (result.Status == 0)
			{
				return;
			}

			TimeSpan wait = TimeSpan.Zero;
			string why = null;
			bool errorLimited = (result.Status == 420) || (result.ErrorLimitRemain.HasValue && (result.ErrorLimitRemain.Value < CharacterNameLookupScheduler.LowErrorLimitRemain));
			if (errorLimited)
			{
				wait = TimeSpan.FromSeconds(result.ErrorLimitReset ?? result.RetryAfterSeconds ?? CharacterNameLookupScheduler.DefaultLimitWait.TotalSeconds);
				why = "error limit";
			}

			bool rateLimited = (result.Status == 429) || (result.RateLimitRemaining.HasValue && (result.RateLimitRemaining.Value <= 0));
			if (rateLimited)
			{
				TimeSpan rateWait = TimeSpan.FromSeconds(result.RetryAfterSeconds ?? CharacterNameLookupScheduler.DefaultLimitWait.TotalSeconds);
				if (rateWait > wait)
				{
					wait = rateWait;
				}

				why = (why == null) ? "rate limit" : why + " and rate limit";
			}

			if ((wait > TimeSpan.Zero) && (result.RetryAfterSeconds.HasValue) && (TimeSpan.FromSeconds(result.RetryAfterSeconds.Value) > wait))
			{
				wait = TimeSpan.FromSeconds(result.RetryAfterSeconds.Value);
			}

			if (wait > CharacterNameLookupScheduler.MaxBackoff)
			{
				wait = CharacterNameLookupScheduler.MaxBackoff;
			}

			if (wait > TimeSpan.Zero)
			{
				DateTime until = now + wait;
				if (until > this._pausedUntil)
				{
					this._pausedUntil = until;
				}

				this._log("lookup", "ESI " + why + ": no request for " + (int)wait.TotalSeconds + " s");
			}
		}

		private void Fail(DateTime now, string reason)
		{
			this._failures++;
			TimeSpan delay = CharacterNameLookupScheduler.Backoff(this._failures);
			DateTime next = now + delay;
			if (next > this._backoffUntil)
			{
				this._backoffUntil = next;
			}

			this._log("lookup", "failed: " + reason + "; next try in " + (int)delay.TotalSeconds + " s");
		}
	}
}
