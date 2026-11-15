using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// What a client's preview can show from the game log (game-log design, section 4). Most urgent first: GameLogRanking has the
	// order. The two invites are one place in that order and one tick box, but only the fleet join line ends the fleet's. Ratting
	// idle is no line of the log: the hub makes it when a client that had bounty ticks has none for GameLogHub.RattingIdleAfter.
	public enum GameLogMarkerKind
	{
		Disconnected,
		UnderFire,
		Decloak,
		Aggression,
		OutOfAmmo,
		InviteFleet,
		InviteConversation,
		AutopilotArrived,
		RattingIdle,
		BountyTicks,
		// The status effects (status-effects design, sections 1 and 2): a timer from the last line that renewed them, no end line. The
		// energy four are a neutralizer or a nosferatu, each on you or by you (their symbols differ, their life, rank and tick boxes do not);
		// GameLogRanking has their places
		WarpScramble,
		WarpDisruption,
		DidntWarp,
		NeutralizerOnYou,
		NeutralizerByYou,
		NosferatuOnYou,
		NosferatuByYou
	}

	// The tick boxes of design 4.1. The ISK counter has text and no marker, Ratting idle a marker that is no line of the log; both are
	// made from the bounty tick lines and are off by default. The last five are the status effects: the hub honours them, but no setting
	// can turn them on yet (status-effects design, step 4)
	public enum GameLogFeature
	{
		SystemName,
		Disconnected,
		Decloak,
		AutopilotArrived,
		OutOfAmmo,
		Invites,
		Aggression,
		UnderFire,
		BountyTicks,
		IskCounter,
		RattingIdle,
		WarpScramble,
		WarpDisruption,
		DidntWarp,
		EnergyOnYou,
		EnergyByYou
	}

	// One active marker, as the hub gives it to the overlay. Life is how long it stays in all, Remaining what is left of that.
	// WantsBorder: Under fire and Decloak also ask for the alert border (design 4).
	public readonly struct GameLogMarker
	{
		public GameLogMarker(GameLogMarkerKind kind, TimeSpan life, TimeSpan remaining)
		{
			this.Kind = kind;
			this.Life = life;
			this.Remaining = remaining;
		}

		public GameLogMarkerKind Kind { get; }

		public TimeSpan Life { get; }

		public TimeSpan Remaining { get; }

		public bool WantsBorder => (this.Kind == GameLogMarkerKind.UnderFire) || (this.Kind == GameLogMarkerKind.Decloak);
	}

	// One open client as the hub knows it: its window, and what the reader needs of it
	public sealed class GameLogHubClient
	{
		public GameLogHubClient(IntPtr window, string name, DateTime startUtc)
		{
			this.Window = window;
			this.Client = new GameLogClient(name, startUtc);
		}

		public IntPtr Window { get; }

		public GameLogClient Client { get; }
	}

	// One preview's window as the thumbnail manager sees it, which GameLogRunner makes the hub's clients of. Character is null while the
	// window has none yet (the login screen)
	public sealed class GameLogWindow
	{
		public GameLogWindow(IntPtr window, int processId, string character, bool isOtherProgram)
		{
			this.Window = window;
			this.ProcessId = processId;
			this.Character = character;
			this.IsOtherProgram = isOtherProgram;
		}

		public IntPtr Window { get; }

		public int ProcessId { get; }

		public string Character { get; }

		public bool IsOtherProgram { get; }
	}

	// The switches and the times the hub works by, as plain input (ThumbnailManager.GameLog.cs reads them from the settings). The opt
	// out is of a whole character, and names compare trimmed and in any case, as a Listener does (design 1.3).
	public sealed class GameLogHubSettings
	{
		private readonly HashSet<GameLogFeature> _features;
		private readonly HashSet<string> _optedOut;

		public GameLogHubSettings(bool mainSwitch, IEnumerable<GameLogFeature> features, IEnumerable<string> optedOutCharacters, int alertSeconds, int aggressionSeconds)
		{
			this.MainSwitch = mainSwitch;
			this._features = new HashSet<GameLogFeature>(features);
			this._optedOut = new HashSet<string>(optedOutCharacters.Select(name => name.Trim()), StringComparer.OrdinalIgnoreCase);
			this.AlertSeconds = alertSeconds;
			this.AggressionSeconds = aggressionSeconds;
		}

		public bool MainSwitch { get; }

		// Main switch off, or all tick boxes off: nothing is read (design 1.5)
		public bool AnyOn => this.MainSwitch && (this._features.Count > 0);

		public int AlertSeconds { get; }

		public int AggressionSeconds { get; }

		// The same switches and times: the runner reads at once when they changed, even while it leaves its polls out (design 1.5)
		public bool SameAs(GameLogHubSettings other)
		{
			return (other != null) && (this.MainSwitch == other.MainSwitch) && (this.AlertSeconds == other.AlertSeconds)
				&& (this.AggressionSeconds == other.AggressionSeconds) && this._features.SetEquals(other._features) && this._optedOut.SetEquals(other._optedOut);
		}

		public bool IsOptedOut(string character)
		{
			return this._optedOut.Contains(character.Trim());
		}

		public bool IsOn(GameLogFeature feature, string character)
		{
			return this.MainSwitch && this._features.Contains(feature) && !this.IsOptedOut(character);
		}
	}
}
