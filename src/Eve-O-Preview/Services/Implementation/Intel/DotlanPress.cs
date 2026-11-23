using System;
using System.Threading.Tasks;
using EveOPreview.Configuration;

namespace EveOPreview.Configuration
{
	// The Dotlan button's two actions: which system a press looks up. The profile keeps the number, so a value is never renumbered.
	// Declared beside the press that runs it, as the test project that links DotlanPress.cs compiles no file of its own for it
	public enum DotlanAction
	{
		// The system of the client last in front, as the game log shows it on that client's preview
		FrontSystem = 0,
		// The system name the player copied to the Windows clipboard, read once at the press and checked against EVE-O's table
		Clipboard = 1
	}
}

namespace EveOPreview.Services.Implementation.Intel
{
	// Why the Dotlan button has no system to open
	public enum DotlanRefusal
	{
		None,
		// EVE-O has seen no EVE client in front
		NoClient,
		// The system-name feature of the game log is off for the client in front's character (or the game log is off)
		FeatureOff,
		// The feature is on, but no system is known for that client: no jump or Local line seen yet, or the name was lost (the
		// character logged off, the reader stopped)
		NoName,
		// The clipboard action: what the player copied is not one system name EVE-O's table knows: nothing copied, several lines, or a
		// name not in the table. The reason for the check: no page is asked of Dotlan for a system that does not exist
		NotASystem
	}

	public enum DotlanOutcomeKind
	{
		// Within IntelPress.Floor of the last press, or while one is on its way: nothing happens and nothing is said
		Ignored,
		// The page opened in the default browser
		Opened,
		// No system to open (DotlanOutcome.Refusal says why)
		NoSystem,
		// For a map page, the system is not in EVE-O's table (DotlanRegions): not a system, or one newer than the table. For any page, a
		// name Dotlan's addresses cannot carry
		UnknownSystem,
		// The address built is not on Dotlan's own host: nothing opened
		NoLink,
		// A build for the test suite: it opens nothing and sends nothing
		Unavailable
	}

	public sealed class DotlanOutcome
	{
		public static readonly DotlanOutcome Ignored = new DotlanOutcome(DotlanOutcomeKind.Ignored);

		public DotlanOutcome(DotlanOutcomeKind kind, DotlanRefusal refusal = DotlanRefusal.None)
		{
			this.Kind = kind;
			this.Refusal = refusal;
		}

		public DotlanOutcomeKind Kind { get; }
		public DotlanRefusal Refusal { get; }
	}

	// The system of the client EVE-O last saw in front, as its preview's system-name label shows it, or why there is none
	public readonly struct DotlanFront
	{
		private DotlanFront(string system, DotlanRefusal refusal)
		{
			this.System = system;
			this.Refusal = refusal;
		}

		public string System { get; }

		public DotlanRefusal Refusal { get; }

		// character: the client in front's character, null when no EVE client with a character is in front. systemNameOn: the game log's
		// system-name feature is on for that character. shown: the name on its preview's label now, empty when none. A logged-off client
		// shows the login screen: whatever it held is not its system now
		public static DotlanFront Of(string character, bool loggedOff, bool systemNameOn, string shown)
		{
			if (string.IsNullOrEmpty(character))
			{
				return new DotlanFront(null, DotlanRefusal.NoClient);
			}

			if (!systemNameOn)
			{
				return new DotlanFront(null, DotlanRefusal.FeatureOff);
			}

			string system = shown?.Trim();
			return (loggedOff || string.IsNullOrEmpty(system)) ? new DotlanFront(null, DotlanRefusal.NoName) : new DotlanFront(system, DotlanRefusal.None);
		}
	}

	// One press of the Dotlan button, of one of its two actions. The front system's action: the system of the client last in front, as
	// EVE-O already shows it on that client's preview, on the page the player chose. The system's own page is built from that name alone;
	// a map page needs the system's region, which EVE-O's own table gives (DotlanRegions). The clipboard's action: the text the player
	// copied, read once at the press and never kept, trimmed and matched against that table without regard to case, so no page is asked
	// for a system that does not exist; a text the table does not know opens nothing and says so. A press sends no request: the only
	// network it leads to is the browser opening the page, and only when the address is on Dotlan's own host (DotlanTargets.IsAllowed). A
	// log line says the action, the page and the outcome, never the text. Not thread-safe: the UI thread presses
	public sealed class DotlanPress
	{
		private readonly DotlanRegions _regions;
		private readonly Func<Task<DotlanFront>> _readFront;
		private readonly Func<string> _readClipboard;
		private readonly Func<DotlanPage> _page;
		private readonly Action<Uri> _open;
		private readonly Action<string> _log;
		private readonly Func<DateTime> _utcNow;
		private DateTime? _lastPress;
		private bool _busy;

		// suiteBuild: a build for the test suite, which opens nothing. readFront: the front client's system or why there is none.
		// readClipboard: the text on the Windows clipboard now, null when it holds none (the view's one read; called only by the
		// clipboard's action, once per press). page: the profile's page now. open: starts the default browser on an address
		// DotlanTargets.IsAllowed passed. log: one line per press
		public DotlanPress(bool suiteBuild, Func<Task<DotlanFront>> readFront, Func<string> readClipboard, Func<DotlanPage> page, Action<Uri> open, Action<string> log,
			Func<DateTime> utcNow)
		{
			this._regions = suiteBuild ? null : new DotlanRegions();
			this._readFront = readFront;
			this._readClipboard = readClipboard;
			this._page = page;
			this._open = open;
			this._log = log;
			this._utcNow = utcNow;
		}

		// A press with nothing to read the clipboard with: its clipboard action finds no text and opens nothing. The tests of the front
		// system's action alone make one (the region table's and the glow's)
		public DotlanPress(bool suiteBuild, Func<Task<DotlanFront>> readFront, Func<DotlanPage> page, Action<Uri> open, Action<string> log, Func<DateTime> utcNow)
			: this(suiteBuild, readFront, () => null, page, open, log, utcNow)
		{
		}

		// Test seam: the page's address from its page, system and region (DotlanTargets.Build), so a test can hand an address off the host
		internal Func<DotlanPage, string, string, Uri> Build { get; set; } = DotlanTargets.Build;

		// Test seam: the region table (null in a build for the test suite), so a test can see when it is read
		internal DotlanRegions Regions => this._regions;

		// The front system's action, what the button did earlier
		public Task<DotlanOutcome> Press()
		{
			return this.Press(DotlanAction.FrontSystem);
		}

		// One activation of the action: a click on the button (its main action) or the action's hotkey, the two being the same thing here
		public async Task<DotlanOutcome> Press(DotlanAction action)
		{
			DateTime now = this._utcNow();
			if (this._busy || (this._lastPress.HasValue && (now - this._lastPress.Value < IntelPress.Floor)))
			{
				return DotlanOutcome.Ignored;
			}

			this._lastPress = now;
			this._busy = true;
			try
			{
				DotlanPage page = this._page();
				DotlanOutcome outcome = await this.Open(action, page);
				this._log(FormattableString.Invariant($"dotlan action={action} page={page} outcome={outcome.Kind} refusal={outcome.Refusal}"));
				return outcome;
			}
			finally
			{
				this._busy = false;
			}
		}

		private async Task<DotlanOutcome> Open(DotlanAction action, DotlanPage page)
		{
			if (this._regions == null)
			{
				return new DotlanOutcome(DotlanOutcomeKind.Unavailable);
			}

			string system;
			string region = null;
			if (action == DotlanAction.Clipboard)
			{
				// Read once, for this press; what it held is not kept past the page's address
				system = this._readClipboard()?.Trim();
				if (string.IsNullOrEmpty(system) || !this._regions.TryKnown(system, out region))
				{
					return new DotlanOutcome(DotlanOutcomeKind.NoSystem, DotlanRefusal.NotASystem);
				}
			}
			else
			{
				DotlanFront front = await this._readFront();
				if (front.System == null)
				{
					return new DotlanOutcome(DotlanOutcomeKind.NoSystem, front.Refusal);
				}

				system = front.System;
				if (DotlanTargets.NeedsRegion(page) && !this._regions.TryKnown(system, out region))
				{
					return new DotlanOutcome(DotlanOutcomeKind.UnknownSystem);
				}
			}

			Uri link = this.Build(page, system, region);
			if (link == null)
			{
				return new DotlanOutcome(DotlanOutcomeKind.UnknownSystem);
			}

			// An address on any other host, or not https, opens nothing
			if (!DotlanTargets.IsAllowed(link))
			{
				return new DotlanOutcome(DotlanOutcomeKind.NoLink);
			}

			this._open(link);
			return new DotlanOutcome(DotlanOutcomeKind.Opened);
		}
	}
}
