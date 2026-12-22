using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace EveOPreview.Services.Implementation.Intel
{
	public enum IntelOutcomeKind
	{
		// Within IntelPress.Floor of the last press, or while one is on its way: nothing happens and nothing is said
		Ignored,
		// The site's page opened in the default browser
		Opened,
		// The paste goes nowhere (IntelOutcome.Refusal says why)
		Refused,
		// ESI knows no character of that name
		UnknownName,
		// The site asked EVE-O to wait (429, ESI's 420, or a Retry-After): IntelOutcome.WaitSeconds, and no request until then
		Waiting,
		// Another answer that is no success (IntelOutcome.Status)
		SiteError,
		// No answer at all: no network, a timeout, TLS
		NoAnswer,
		// The answer named no page on the site's own host: nothing opened
		NoLink,
		// A build for the test suite: it never sends anything
		Unavailable
	}

	public sealed class IntelOutcome
	{
		public static readonly IntelOutcome Ignored = new IntelOutcome(IntelOutcomeKind.Ignored, IntelRoute.None);

		public IntelOutcome(IntelOutcomeKind kind, IntelRoute route, IntelRefusal refusal = IntelRefusal.None, int waitSeconds = 0, int status = 0)
		{
			this.Kind = kind;
			this.Route = route;
			this.Refusal = refusal;
			this.WaitSeconds = waitSeconds;
			this.Status = status;
		}

		public IntelOutcomeKind Kind { get; }
		public IntelRoute Route { get; }
		public IntelRefusal Refusal { get; }
		public int WaitSeconds { get; }
		public int Status { get; }
	}

	// One press of the intel button: the clipboard is read once, routed (IntelPaste), sent to the one site of its route, and the page that
	// comes back opened, only when it is on that site's own host (IntelTargets.IsAllowed). The clipboard is only read, never written, and
	// its text is in no log line: a line says the route, the line count and the outcome. A site that asks EVE-O to wait is not asked again
	// on that route until the wait is over, and no answer is ever retried: one press, at most one request to ESI and one to a site. Not
	// thread-safe: the UI thread presses
	public sealed class IntelPress
	{
		// A second press within this of the last one is ignored, so a double click or a held button never posts twice
		public static readonly TimeSpan Floor = TimeSpan.FromSeconds(1);

		// The wait after a 429 or 420 that names none, and the longest wait honoured (a site's hour is long enough for a button)
		public static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(60);
		public static readonly TimeSpan MaxWait = TimeSpan.FromHours(1);

		private readonly IntelHttpClient _http;
		private readonly Func<string> _readClipboard;
		private readonly Action<Uri> _open;
		private readonly Action<string> _log;
		private readonly Func<DateTime> _utcNow;
		private readonly Dictionary<IntelRoute, DateTime> _heldUntil = new Dictionary<IntelRoute, DateTime>();
		private DateTime? _lastPress;
		private bool _busy;

		// http: null in a build for the test suite, which never sends. readClipboard: the clipboard's text, or null when it holds none.
		// open: starts the default browser on an address IntelTargets.IsAllowed passed. log: one line per press, never the paste
		public IntelPress(IntelHttpClient http, Func<string> readClipboard, Action<Uri> open, Action<string> log, Func<DateTime> utcNow)
		{
			this._http = http;
			this._readClipboard = readClipboard;
			this._open = open;
			this._log = log;
			this._utcNow = utcNow;
		}

		public async Task<IntelOutcome> Press()
		{
			DateTime now = this._utcNow();
			if (this._busy || (this._lastPress.HasValue && (now - this._lastPress.Value < IntelPress.Floor)))
			{
				return IntelOutcome.Ignored;
			}

			this._lastPress = now;
			this._busy = true;
			try
			{
				IntelRouting routing = IntelPaste.Classify(this._readClipboard());
				IntelOutcome outcome = await this.Send(routing, now);
				this._log(FormattableString.Invariant($"intel route={routing.Route} lines={routing.Lines} outcome={outcome.Kind} status={outcome.Status} wait={outcome.WaitSeconds}"));
				return outcome;
			}
			finally
			{
				this._busy = false;
			}
		}

		private async Task<IntelOutcome> Send(IntelRouting routing, DateTime now)
		{
			IntelRoute route = routing.Route;
			if (route == IntelRoute.None)
			{
				return new IntelOutcome(IntelOutcomeKind.Refused, route, routing.Refusal);
			}

			if (this._http == null)
			{
				return new IntelOutcome(IntelOutcomeKind.Unavailable, route);
			}

			if (this._heldUntil.TryGetValue(route, out DateTime until) && (until > now))
			{
				return new IntelOutcome(IntelOutcomeKind.Waiting, route, waitSeconds: (int)Math.Ceiling((until - now).TotalSeconds));
			}

			IntelAnswer answer;
			Uri link;
			switch (route)
			{
				case IntelRoute.Zkill:
					// Only the id ESI gives for the name builds the page: zkillboard is sent nothing
					answer = await this._http.ResolveCharacterId(routing.Text);
					// ESI's answer is read from its body, so a redirect is no answer (it is not an unknown name)
					if (!IntelPress.Answered(answer) || (answer.Status >= 300))
					{
						return this.Failed(route, answer);
					}

					long? id = IntelSites.ReadCharacterId(answer.Body, routing.Text);
					if (id == null)
					{
						return new IntelOutcome(IntelOutcomeKind.UnknownName, route, status: answer.Status);
					}

					link = IntelTargets.ZkillCharacter(id.Value);
					break;
				case IntelRoute.LocalThreat:
					answer = await this._http.PostLocalThreat(routing.Text);
					if (!IntelPress.Answered(answer))
					{
						return this.Failed(route, answer);
					}

					link = IntelSites.LocalThreatLink(answer);
					break;
				default:
					answer = await this._http.PostDscan(routing.Text);
					if (!IntelPress.Answered(answer))
					{
						return this.Failed(route, answer);
					}

					link = IntelSites.DscanLink(answer);
					break;
			}

			// A link on any other host, or not https, opens nothing: a site's reply never sends the player anywhere else
			if (!IntelTargets.IsAllowed(link))
			{
				return new IntelOutcome(IntelOutcomeKind.NoLink, route, status: answer.Status);
			}

			this._open(link);
			return new IntelOutcome(IntelOutcomeKind.Opened, route, status: answer.Status);
		}

		// A 2xx, or a 3xx whose Location is the link
		private static bool Answered(IntelAnswer answer)
		{
			return (answer.Status >= 200) && (answer.Status < 400);
		}

		// No answer, or one that is no success: one message. A 429, ESI's 420 or any answer with a wait in it holds the route for that
		// long (DefaultWait when it names none, MaxWait at most); nothing is asked again by itself
		private IntelOutcome Failed(IntelRoute route, IntelAnswer answer)
		{
			if (answer.Status == 0)
			{
				return new IntelOutcome(IntelOutcomeKind.NoAnswer, route);
			}

			if ((answer.Status == 429) || (answer.Status == 420) || answer.RetryAfterSeconds.HasValue)
			{
				double seconds = answer.RetryAfterSeconds ?? IntelPress.DefaultWait.TotalSeconds;
				seconds = Math.Max(1, Math.Min(IntelPress.MaxWait.TotalSeconds, seconds));
				this._heldUntil[route] = this._utcNow() + TimeSpan.FromSeconds(seconds);
				return new IntelOutcome(IntelOutcomeKind.Waiting, route, waitSeconds: (int)seconds, status: answer.Status);
			}

			return new IntelOutcome(IntelOutcomeKind.SiteError, route, status: answer.Status);
		}
	}
}
