using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.Services.Implementation
{
	// Turns what the game log source gives into what each client should show (game-log design, section 4): several markers at once,
	// most urgent first, the system name, and the ISK counter's total. GameLogRunner drives it and takes the system name, the markers
	// (MarkersOf) and the total (IskOf) to the previews.
	//
	// Two opt-ins come from the bounty tick lines and keep a little state per client: the ISK counter adds the amounts up, and Ratting
	// idle shows once a client that had ticks has none for RattingIdleAfter. Both end with the client's character, and with their tick box.
	//
	// Own path: the markers and the system name come from EVE's log files alone.
	//
	// Binding (design 1.3): a client is its window and its character. When the name changes or goes, or the window goes, all it had
	// here goes too. A name that differs only in case or a trailing space is the same character.
	//
	// Time: a marker's age counts from when the line was read, by IClock's Milliseconds, which no change of the PC's clock moves. The
	// line's own time is EVE's UTC and is good for the order of lines. It also tells a line over MaxLineAge old, which gives no
	// marker and clears none (a PC clock that fast shows no markers at all: the safe side). Such a line still gives its system
	// name, as that is what a tail read is for.
	//
	// The caller decides when, on one thread of its own: this class is not thread-safe, and it starts nothing.
	public sealed partial class GameLogHub
	{
		// Older than this when read: no marker (design 4)
		public static readonly TimeSpan MaxLineAge = TimeSpan.FromSeconds(60);

		// The lives of design 4
		public static readonly TimeSpan BountyTicksLife = TimeSpan.FromSeconds(10);

		// The life of Aggression: a constant and no setting (the design rule, 2026-11-21). The value is the default of the Alerts and
		// markers card's AgressionSeconds, which went with the card
		public static readonly TimeSpan AggressionLife = TimeSpan.FromSeconds(60);

		// Taking damage is a status effect (the page spec): its bleed lasts this long after the last hit that renewed it
		public static readonly TimeSpan UnderFireLife = TimeSpan.FromSeconds(10);

		// the until-focus markers end by their client being looked at, not on a clock (IsUntilFocus), by the design rule of 2026-11-22.
		// One that fires while its client is in the back stays until that client is in front; one that fires while it is in front shows
		// this long. In front is the window with the foreground, not the client used last behind another program. The preview applies both
		// (GameLogFocusMarkers), as only it knows the front client
		public static readonly TimeSpan FrontLife = TimeSpan.FromSeconds(10);

		// A disconnect line more than this after the one that fired the marker is a firing of its own. Most losses have all their lines within
		// it; the few that go on for longer show the marker once more, which is the safe side of hiding a client's own loss
		public static readonly TimeSpan DisconnectedNewFiringAfter = TimeSpan.FromSeconds(60);

		// The lives of the status effects (status-effects design, section 2): constants and no settings (the go, 2026-11-15), from the
		// last line that renewed the marker. The values are GameLogLayout's.
		public static readonly TimeSpan WarpScrambleLife = TimeSpan.FromSeconds(GameLogLayout.WarpScrambleLifeSeconds);
		public static readonly TimeSpan WarpDisruptionLife = TimeSpan.FromSeconds(GameLogLayout.WarpDisruptionLifeSeconds);
		public static readonly TimeSpan DidntWarpLife = TimeSpan.FromSeconds(GameLogLayout.DidntWarpLifeSeconds);
		public static readonly TimeSpan EnergyLife = TimeSpan.FromSeconds(GameLogLayout.EnergyLifeSeconds);
		public static readonly TimeSpan EcmJammedLife = TimeSpan.FromSeconds(GameLogLayout.EcmJammedLifeSeconds);

		// The lives of the two fleet moves, from the fleet-warp line that showed them. The values are GameLogLayout's
		public static readonly TimeSpan FleetWarpLife = TimeSpan.FromSeconds(GameLogLayout.FleetWarpLifeSeconds);
		public static readonly TimeSpan FleetRegroupLife = TimeSpan.FromSeconds(GameLogLayout.FleetRegroupLifeSeconds);

		// How long a client that had bounty ticks goes without one before Ratting idle shows. A kill of a site's last rats and the warp to the next
		// belt take minutes, so 3 minutes is the builder's choice: shorter would show it between two kills. It stays until the next tick, which
		// GameLogHub hands over as a marker that renews itself every RattingIdleLife
		public static readonly TimeSpan RattingIdleAfter = TimeSpan.FromMinutes(3);
		public static readonly TimeSpan RattingIdleLife = TimeSpan.FromHours(1);

		// The hourglass is renewed this long before its end, so the overlay never reaches the end of the marker it holds and drops the icon
		public static readonly TimeSpan RattingIdleRenewBefore = TimeSpan.FromMinutes(1);

		// The span an until-focus marker is handed with while it waits for its client (GameLogFocusMarkers, Waiting). It is a carrier only: the
		// overlay ends an icon at its time, so the waiting marker has an end that comes round every WaitingLife less WaitingRenewBefore and never
		// nears it. The marker has no clock of its own: it ends when its client is in front. Ratting idle has its own span, RattingIdleLife, and its own clock
		public static readonly TimeSpan WaitingLife = TimeSpan.FromHours(1);
		public static readonly TimeSpan WaitingRenewBefore = TimeSpan.FromMinutes(1);

		// A stale marker after a jump would be wrong (design 4), and a scram of the system before a jump says nothing after it (status-effects
		// design, section 2). Out of ammo, Bounty ticks and the invites stay
		private static readonly GameLogMarkerKind[] EndedByNewSystem =
		{
			GameLogMarkerKind.AutopilotArrived,
			GameLogMarkerKind.Aggression,
			GameLogMarkerKind.UnderFire,
			GameLogMarkerKind.Decloak,
			GameLogMarkerKind.DecloakEffect,
			GameLogMarkerKind.WarpScramble,
			GameLogMarkerKind.WarpDisruption,
			GameLogMarkerKind.DidntWarp,
			GameLogMarkerKind.NeutralizerOnYou,
			GameLogMarkerKind.NosferatuOnYou,
			GameLogMarkerKind.EcmJammed
		};

		private sealed class ActiveMarker
		{
			public long ReadAtMs;
			public TimeSpan Life;
			// Which firing this is (GameLogMarker.Serial): a kind read again is a new one
			public long Serial;
			// The line's own time: for a late bubble line to take back the fleet move of the same warp, and for the preview's until-focus rule
			public DateTime LineTime;
		}

		private sealed class ClientState
		{
			public ClientState(GameLogHubClient client)
			{
				this.Window = client.Window;
				this.Reader = client.Client;
			}

			public readonly IntPtr Window;

			// What the reader knows it by. Name and start stay the same character, the spelling of the name may not
			public GameLogClient Reader;
			public readonly Dictionary<GameLogMarkerKind, ActiveMarker> Markers = new Dictionary<GameLogMarkerKind, ActiveMarker>();

			// The newest system the log gave, and that line's own time
			public string LogSystem;
			public DateTime LogSystemLineTime;

			// The ISK counter: the amounts of the bounty ticks read since the client was bound, and whether any was read
			public decimal IskTotal;
			public bool HasIsk;

			// Ratting idle: when the last bounty tick was read (IClock's Milliseconds); null until one is
			public long? LastBountyMs;

			// Didn't warp: the line time of the newest one, for a follow line of the same fleet warp not to end it
			public DateTime DidntWarpTime;

			// The damage meters; null until damage is read with the meter on, and again once their window is empty
			public ClientDamage Damage;

			public string Name => this.Reader.Name;
		}

		private readonly IGameLogSource _source;
		private readonly IClock _clock;
		private readonly List<ClientState> _clients = new List<ClientState>();
		private readonly Dictionary<string, ClientState> _byName = new Dictionary<string, ClientState>(StringComparer.OrdinalIgnoreCase);
		private GameLogHubSettings _settings;
		private long _serial;
		private GameLogClient[] _readerClients = new GameLogClient[0];
		private readonly Dictionary<GameLogFeature, long> _matched = new Dictionary<GameLogFeature, long>();

		public GameLogHub(IGameLogSource source, IClock clock, GameLogHubSettings settings)
		{
			this._source = source;
			this._clock = clock;
			this._settings = settings;
		}

		// The counts of the latest listing or binding (design 4.1)
		public GameLogStatus Status { get; private set; } = new GameLogStatus();

		// The diagnostic counts of design 3, numbers only: lines read and none matched tell that the client writes texts the parser doesn't
		// know. Per tick box, whether it is on or not
		public long LinesRead { get; private set; }

		public IReadOnlyDictionary<GameLogFeature, long> Matched => this._matched;

		// Takes the switches as they are now. What was switched off goes at once. Nothing is read at all with all off: a file lost its
		// binding, so the lines in between are not replayed (design 1.3).
		public void Apply(GameLogHubSettings settings)
		{
			this._settings = settings;
			foreach (ClientState client in this._clients)
			{
				foreach (GameLogMarkerKind off in client.Markers.Keys.Where(kind => !settings.IsOn(GameLogHub.FeatureOf(kind))).ToList())
				{
					client.Markers.Remove(off);
				}

				if (!settings.IsOn(GameLogFeature.IskCounter))
				{
					client.IskTotal = 0;
					client.HasIsk = false;
				}

				if (!settings.IsOn(GameLogFeature.RattingIdle))
				{
					client.LastBountyMs = null;
				}

				if (!settings.IsOn(GameLogFeature.DamageMeter))
				{
					client.Damage = null;
				}

				if (!settings.AnyOn)
				{
					client.LogSystem = null;
				}
			}

			this.UpdateReaderClients();
		}

		// Takes the open clients as they are now, in the order the caller holds them
		public void SetClients(IReadOnlyCollection<GameLogHubClient> clients)
		{
			List<ClientState> next = new List<ClientState>();
			foreach (GameLogHubClient client in clients)
			{
				ClientState known = this.ClientAt(client.Window);
				if ((known != null) && GameLogHub.IsSameCharacter(known.Reader, client.Client))
				{
					known.Reader = client.Client;
					next.Add(known);
				}
				else
				{
					next.Add(new ClientState(client));
				}
			}

			this._clients.Clear();
			this._clients.AddRange(next);
			this.UpdateReaderClients();
		}

		// Every 10 seconds (design 1.5)
		public void List()
		{
			if (this._settings.AnyOn)
			{
				this.Status = this._source.List(this._readerClients);
			}
		}

		// The source asks for a listing before its time (IGameLogSource.ListWanted); read from any thread
		public bool ListWanted => this._source.ListWanted;

		// Every second (design 1.5). The reads of one client are taken together, in the order of their lines: the Gamelog and the
		// Local file of a client each have a read
		public void Poll()
		{
			this.Poll(true);
		}

		// withLocal false: a fast poll between two seconds' polls, which leaves the Local files out (GameLogRunner.FastPollEvery)
		public void Poll(bool withLocal)
		{
			if (!this._settings.AnyOn)
			{
				return;
			}

			DateTime nowUtc = this._clock.UtcNow;
			foreach (IGrouping<ClientState, GameLogRead> reads in this._source.Poll(nowUtc, withLocal).GroupBy(read => this.ClientNamed(read.Character)))
			{
				if (reads.Key != null)
				{
					this.Take(reads.Key, reads, nowUtc);
				}
			}
		}

		// The hub is let go (GameLogRunner.End): a source that holds something of the system (the reader's folder watches) lets it go too.
		// Called only while no read of this hub runs
		public void Close()
		{
			(this._source as IDisposable)?.Dispose();
		}

		// True when no file is bound or shared as of the last listing or binding and nothing on a preview is still running down: no marker with time
		// left, no bounty tick waiting to become Ratting idle, no damage left in a meter's window. A second's poll would then read nothing and hand over nothing, so the
		// runner leaves the polls out until the next listing (design 1.5). A system name or an ISK total that stays on a preview needs no poll,
		// and neither does an until-focus marker after FrontLife, the Life it has here: it ends on no clock of the hub's, and the preview
		// ends it when its client is in front.
		public bool IsIdle()
		{
			if ((this.Status.Bound > 0) || (this.Status.Shared > 0))
			{
				return false;
			}

			long nowMs = this._clock.Milliseconds;
			foreach (ClientState client in this._clients)
			{
				if (client.LastBountyMs.HasValue || (client.Damage?.IsActive(nowMs) == true)
					|| client.Markers.Values.Any(marker => marker.Life.TotalMilliseconds - (nowMs - marker.ReadAtMs) > 0))
				{
					return false;
				}
			}

			return true;
		}

		// The client's active markers, most urgent first
		public IReadOnlyList<GameLogMarker> MarkersOf(IntPtr window)
		{
			ClientState client = this.ClientAt(window);
			if (client == null)
			{
				return new GameLogMarker[0];
			}

			long nowMs = this._clock.Milliseconds;
			List<(GameLogMarker Marker, long ReadAtMs)> markers = client.Markers
				.Select(marker => (Marker: GameLogHub.HandOver(marker.Key, marker.Value, nowMs), ReadAtMs: marker.Value.ReadAtMs))
				.Where(marker => marker.Marker.Remaining > TimeSpan.Zero)
				.ToList();
			GameLogMarker? idle = GameLogHub.RattingIdleOf(client, nowMs);
			if (idle.HasValue)
			{
				markers.Add((idle.Value, 0));
			}

			// The ones that stop a warp are equal in rank: the newest line first (status-effects design, 2.1). The rest, and a tie, go by kind
			return markers
				.OrderBy(marker => GameLogRanking.OfMarker(marker.Marker.Kind))
				.ThenByDescending(marker => GameLogHub.StopsWarp(marker.Marker.Kind) ? marker.ReadAtMs : 0)
				.ThenBy(marker => marker.Marker.Kind)
				.Select(marker => marker.Marker)
				.ToList();
		}

		// The markers that end by their client being looked at, not on a clock; Disconnected ends with the client's next line too (Take).
		// Ratting idle is not one: it is a condition (no bounty tick for
		// a while), so a look at the client must not end it. It keeps its own clock and ends with the next tick. The Decloak effect's bleed
		// ends by this same rule as the Decloak marker
		public static bool IsUntilFocus(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
				case GameLogMarkerKind.AutopilotArrived:
				case GameLogMarkerKind.Decloak:
				case GameLogMarkerKind.DecloakEffect:
				case GameLogMarkerKind.OutOfAmmo:
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return true;
				default:
					return false;
			}
		}

		// A marker as the overlay's list has it. An until-focus one has no clock here: it is handed for as long as nothing ends it, with
		// the time it shows once its client is in front, and the preview works out the rest (GameLogFocusMarkers)
		private static GameLogMarker HandOver(GameLogMarkerKind kind, ActiveMarker marker, long nowMs)
		{
			if (GameLogHub.IsUntilFocus(kind))
			{
				return new GameLogMarker(kind, GameLogHub.FrontLife, GameLogHub.FrontLife, true, marker.Serial, marker.LineTime);
			}

			return new GameLogMarker(kind, marker.Life, marker.Life - TimeSpan.FromMilliseconds(nowMs - marker.ReadAtMs));
		}

		private static bool StopsWarp(GameLogMarkerKind kind)
		{
			return (kind == GameLogMarkerKind.WarpScramble) || (kind == GameLogMarkerKind.WarpDisruption) || (kind == GameLogMarkerKind.DidntWarp);
		}

		// What the client's bounty ticks added up to, null while the tick box is off or none was read (design 2)
		public decimal? IskOf(IntPtr window)
		{
			ClientState client = this.ClientAt(window);
			return ((client != null) && client.HasIsk) ? client.IskTotal : (decimal?)null;
		}

		// Ratting idle has no end of its own: it stays until the next tick, and it is no until-focus marker, so a look at its client does not end
		// it. The overlay ends an icon at its time, so the marker is handed with an end that is the same at every read and comes round again every
		// RattingIdleLife less RattingIdleRenewBefore, so its remaining time never gets near its end Ratting idle's life is set here, not in LifeOf:
		// this marker never enters client.Markers, so Show never hands it over
		private static GameLogMarker? RattingIdleOf(ClientState client, long nowMs)
		{
			if (!client.LastBountyMs.HasValue)
			{
				return null;
			}

			long idleMs = nowMs - client.LastBountyMs.Value - (long)GameLogHub.RattingIdleAfter.TotalMilliseconds;
			if (idleMs < 0)
			{
				return null;
			}

			long lifeMs = (long)GameLogHub.RattingIdleLife.TotalMilliseconds;
			long cycleMs = lifeMs - (long)GameLogHub.RattingIdleRenewBefore.TotalMilliseconds;
			return new GameLogMarker(GameLogMarkerKind.RattingIdle, GameLogHub.RattingIdleLife, TimeSpan.FromMilliseconds(lifeMs - (idleMs % cycleMs)), false, client.LastBountyMs.Value);
		}

		// The client's system name, as its newest log line gave it (design 5), null when there is none. The game log is its one source:
		// with the system name off there is none
		public string SystemOf(IntPtr window)
		{
			ClientState client = this.ClientAt(window);
			if (client == null)
			{
				return null;
			}

			return this._settings.IsOn(GameLogFeature.SystemName) ? client.LogSystem : null;
		}

		private void Take(ClientState client, IEnumerable<GameLogRead> reads, DateTime nowUtc)
		{
			// Any new line says the client writes again, and a new file's first lines are new lines too, but for the lines of the lost
			// connection itself: its events, and the lines with no time that go on with it, in whichever read they come. A Disconnected in
			// these reads sets its marker below: the lines beside it say nothing, and the next new line ends it.
			int newLines = reads.Sum(read => read.NewLines);
			this.LinesRead += newLines;
			if (newLines > reads.Sum(read => read.ContinuationLines + read.Events.Count(line => line.Kind == GameLogEventKind.Disconnected)))
			{
				client.Markers.Remove(GameLogMarkerKind.Disconnected);
			}

			foreach (GameLogEvent line in reads.SelectMany(read => read.Events).OrderBy(taken => taken.Time))
			{
				this.CountMatch(line);
				bool old = (nowUtc - line.Time) > GameLogHub.MaxLineAge;
				if (line.Kind == GameLogEventKind.SystemChanged)
				{
					this.TakeSystem(client, line, old);
				}
				else if (!old)
				{
					this.TakeTimed(client, line);
				}
			}
		}

		// A bounty tick line counts for the three tick boxes that are made from it, a decloak line for the Decloak marker's and the
		// Decloak effect's, and an incoming hit for Taking damage and the damage meter
		private void CountMatch(GameLogEvent line)
		{
			GameLogFeature? feature = GameLogHub.FeatureOf(line);
			if (feature.HasValue)
			{
				this.Count(feature.Value);
				if (line.Kind == GameLogEventKind.BountyTick)
				{
					this.Count(GameLogFeature.IskCounter);
					this.Count(GameLogFeature.RattingIdle);
				}
				else if (line.Kind == GameLogEventKind.Decloaked)
				{
					this.Count(GameLogFeature.DecloakEffect);
				}
				else if ((line.Kind == GameLogEventKind.UnderFire) && (line.Amount > 0))
				{
					this.Count(GameLogFeature.DamageMeter);
				}
			}
		}

		private void Count(GameLogFeature feature)
		{
			this._matched.TryGetValue(feature, out long count);
			this._matched[feature] = count + 1;
		}

		// The tick box of an event; the kinds with none (a fleet join, a Loading line, a bubble line) are no feature of their own. A neut or a
		// nosferatu counts only when it is on the client: the client's own gives no marker. A follow or regroup line counts for its fleet move
		private static GameLogFeature? FeatureOf(GameLogEvent line)
		{
			switch (line.Kind)
			{
				case GameLogEventKind.EcmJammed:
					return GameLogFeature.EcmJammed;
				case GameLogEventKind.FleetWarpFollow:
					return GameLogFeature.FleetWarp;
				case GameLogEventKind.FleetRegroup:
					return GameLogFeature.FleetRegroup;
				case GameLogEventKind.WarpScramble:
					return GameLogFeature.WarpScramble;
				case GameLogEventKind.WarpDisruption:
					return GameLogFeature.WarpDisruption;
				case GameLogEventKind.DidntWarp:
					return GameLogFeature.DidntWarp;
				case GameLogEventKind.EnergyNeutralized:
					return (line.Direction == GameLogEventDirection.Incoming) ? GameLogFeature.NeutralizerOnYou : (GameLogFeature?)null;
				case GameLogEventKind.EnergyDrained:
					return (line.Direction == GameLogEventDirection.Incoming) ? GameLogFeature.NosferatuOnYou : (GameLogFeature?)null;
				case GameLogEventKind.SystemChanged:
					return GameLogFeature.SystemName;
				case GameLogEventKind.Disconnected:
					return GameLogFeature.Disconnected;
				case GameLogEventKind.Decloaked:
					return GameLogFeature.Decloak;
				case GameLogEventKind.AutopilotArrived:
					return GameLogFeature.AutopilotArrived;
				case GameLogEventKind.OutOfAmmo:
					return GameLogFeature.OutOfAmmo;
				case GameLogEventKind.InviteFleet:
				case GameLogEventKind.InviteConversation:
					return GameLogFeature.Invites;
				case GameLogEventKind.UnderFire:
					return GameLogFeature.UnderFire;
				case GameLogEventKind.BountyTick:
					return GameLogFeature.BountyTicks;
				case GameLogEventKind.DamageDealt:
					return GameLogFeature.DamageMeter;
				case GameLogEventKind.Aggression:
					return GameLogFeature.Aggression;
				default:
					return null;
			}
		}

		// A line older than the newest one read is dropped whole: it clears nothing and gives no name. Only a new system clears: the
		// Gamelog and Local both tell of one jump, and the later of the two must not end a marker of the new system. An old line still
		// gives its name and clears nothing
		private void TakeSystem(ClientState client, GameLogEvent line, bool old)
		{
			if ((client.LogSystem != null) && (line.Time < client.LogSystemLineTime))
			{
				return;
			}

			if (!old && (line.Detail != client.LogSystem))
			{
				foreach (GameLogMarkerKind kind in GameLogHub.EndedByNewSystem)
				{
					client.Markers.Remove(kind);
				}

				// No fight goes on across a jump
				client.Damage = null;
			}

			client.LogSystem = line.Detail;
			client.LogSystemLineTime = line.Time;
		}

		private void TakeTimed(ClientState client, GameLogEvent line)
		{
			switch (line.Kind)
			{
				case GameLogEventKind.Disconnected:
					// The network line, the transport line and the lines of the other clients that share the file are one lost connection and one
					// firing: a later one doesn't bring back a marker the player has looked at. The client's next other line ends it (Take), so a
					// later loss is a new one. A client that stayed connected and quiet has no such line: its own loss, well after another's, is
					// told by the time since the firing
					if (!client.Markers.TryGetValue(GameLogMarkerKind.Disconnected, out ActiveMarker fired)
						|| ((this._clock.Milliseconds - fired.ReadAtMs) > GameLogHub.DisconnectedNewFiringAfter.TotalMilliseconds))
					{
						this.Show(client, GameLogMarkerKind.Disconnected, line.Time);
					}

					break;
				case GameLogEventKind.Decloaked:
					// The marker and the effect each by their own tick box: either, both or neither
					this.Show(client, GameLogMarkerKind.Decloak, line.Time);
					this.Show(client, GameLogMarkerKind.DecloakEffect, line.Time);
					break;
				case GameLogEventKind.AutopilotArrived:
					this.Show(client, GameLogMarkerKind.AutopilotArrived, line.Time);
					break;
				case GameLogEventKind.OutOfAmmo:
					this.Show(client, GameLogMarkerKind.OutOfAmmo, line.Time);
					break;
				case GameLogEventKind.InviteFleet:
					this.Show(client, GameLogMarkerKind.InviteFleet, line.Time);
					break;
				case GameLogEventKind.InviteConversation:
					this.Show(client, GameLogMarkerKind.InviteConversation, line.Time);
					break;
				case GameLogEventKind.UnderFire:
					this.Show(client, GameLogMarkerKind.UnderFire, line.Time);
					this.TakeDamage(client, line, true);
					break;
				case GameLogEventKind.DamageDealt:
					this.TakeDamage(client, line, false);
					break;
				case GameLogEventKind.BountyTick:
					this.Show(client, GameLogMarkerKind.BountyTicks, line.Time);
					this.TakeBounty(client, line.Detail);
					break;
				case GameLogEventKind.Aggression:
					this.Show(client, GameLogMarkerKind.Aggression, line.Time);
					break;
				case GameLogEventKind.FleetJoined:
					client.Markers.Remove(GameLogMarkerKind.InviteFleet);
					break;
				case GameLogEventKind.WarpScramble:
					this.Show(client, GameLogMarkerKind.WarpScramble, line.Time);
					break;
				case GameLogEventKind.WarpDisruption:
					this.Show(client, GameLogMarkerKind.WarpDisruption, line.Time);
					break;
				case GameLogEventKind.DidntWarp:
					client.DidntWarpTime = line.Time;
					// The bubble line may come a poll after its fleet warp was shown: the character did not warp
					GameLogHub.EndFleetMoveOf(client, GameLogMarkerKind.FleetWarp, line.Time);
					GameLogHub.EndFleetMoveOf(client, GameLogMarkerKind.FleetRegroup, line.Time);
					this.Show(client, GameLogMarkerKind.DidntWarp, line.Time);
					break;
				case GameLogEventKind.FleetWarpFollow:
				case GameLogEventKind.FleetRegroup:
					// A fleet warp that no bubble line has come with (GameLogWarpPairing): the character did warp, and its fleet move shows. A
					// second line of the very warp that was held (a regroup line beside a follow line) is no later warp: it ends nothing and
					// shows nothing. Only a later follow line ends Didn't warp: a leader who sees the bubble orders a regroup within seconds,
					// which says nothing of the character being free
					if ((line.Time - client.DidntWarpTime) > GameLogWarpPairing.LineWindow)
					{
						GameLogMarkerKind move = GameLogMarkerKind.FleetRegroup;
						if (line.Kind == GameLogEventKind.FleetWarpFollow)
						{
							client.Markers.Remove(GameLogMarkerKind.DidntWarp);
							move = GameLogMarkerKind.FleetWarp;
						}

						this.Show(client, move, line.Time);
					}

					break;
				case GameLogEventKind.EcmJammed:
					// Only a jam on the client gives an event (the parser gives none for the client's own)
					this.Show(client, GameLogMarkerKind.EcmJammed, line.Time);
					break;
				case GameLogEventKind.EnergyNeutralized:
				case GameLogEventKind.EnergyDrained:
					// Only one on the client gives a marker (omits those by you). A direction is never guessed: a line with none gives
					// no marker (the parser gives none)
					if (line.Direction == GameLogEventDirection.Incoming)
					{
						this.Show(client, (line.Kind == GameLogEventKind.EnergyNeutralized) ? GameLogMarkerKind.NeutralizerOnYou : GameLogMarkerKind.NosferatuOnYou, line.Time);
					}

					break;
			}
		}

		// Only the fleet move of the warp the bubble line belongs to; an older warp's marker stays
		private static void EndFleetMoveOf(ClientState client, GameLogMarkerKind kind, DateTime didntWarp)
		{
			if (client.Markers.TryGetValue(kind, out ActiveMarker shown) && ((didntWarp - shown.LineTime).Duration() <= GameLogWarpPairing.LineWindow))
			{
				client.Markers.Remove(kind);
			}
		}

		// The one shape of an amount the parser knows: digits, groups of three after commas, and up to two decimals after a dot
		private static readonly Regex IskShape = new Regex(@"^(\d{1,3}(,\d{3})*|\d+)(\.\d{1,2})?$", RegexOptions.CultureInvariant);

		// The opt-ins made from a bounty tick: the amount is added to the counter, and the tick restarts the wait of Ratting idle. The parser
		// gives an amount of a client in another language in this shape too (GameLogAmount.Isk); one of any other shape ("123.456") is left
		// out of the total, not added wrong
		private void TakeBounty(ClientState client, string amount)
		{
			if (this._settings.IsOn(GameLogFeature.IskCounter)
				&& GameLogHub.IskShape.IsMatch(amount)
				&& decimal.TryParse(amount, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal isk))
			{
				client.IskTotal += isk;
				client.HasIsk = true;
			}

			if (this._settings.IsOn(GameLogFeature.RattingIdle))
			{
				client.LastBountyMs = this._clock.Milliseconds;
			}
		}

		// The same kind starts its timer again, and is a new firing for an until-focus kind. Every life is a constant above zero, so a
		// marker that is on always shows
		private void Show(ClientState client, GameLogMarkerKind kind, DateTime lineTime)
		{
			if (this._settings.IsOn(GameLogHub.FeatureOf(kind)))
			{
				client.Markers[kind] = new ActiveMarker { ReadAtMs = this._clock.Milliseconds, Life = GameLogHub.LifeOf(kind), Serial = ++this._serial, LineTime = lineTime };
			}
		}

		private static TimeSpan LifeOf(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.BountyTicks:
					return GameLogHub.BountyTicksLife;
				case GameLogMarkerKind.WarpScramble:
					return GameLogHub.WarpScrambleLife;
				case GameLogMarkerKind.WarpDisruption:
					return GameLogHub.WarpDisruptionLife;
				case GameLogMarkerKind.DidntWarp:
					return GameLogHub.DidntWarpLife;
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NosferatuOnYou:
					return GameLogHub.EnergyLife;
				case GameLogMarkerKind.UnderFire:
					return GameLogHub.UnderFireLife;
				case GameLogMarkerKind.Aggression:
					return GameLogHub.AggressionLife;
				case GameLogMarkerKind.EcmJammed:
					return GameLogHub.EcmJammedLife;
				case GameLogMarkerKind.FleetWarp:
					return GameLogHub.FleetWarpLife;
				case GameLogMarkerKind.FleetRegroup:
					return GameLogHub.FleetRegroupLife;
				default:
					// The until-focus kinds (IsUntilFocus): no clock, only what they show once their client is in front
					return GameLogHub.FrontLife;
			}
		}

		private static GameLogFeature FeatureOf(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.Disconnected:
					return GameLogFeature.Disconnected;
				case GameLogMarkerKind.UnderFire:
					return GameLogFeature.UnderFire;
				case GameLogMarkerKind.Decloak:
					return GameLogFeature.Decloak;
				case GameLogMarkerKind.DecloakEffect:
					return GameLogFeature.DecloakEffect;
				case GameLogMarkerKind.Aggression:
					return GameLogFeature.Aggression;
				case GameLogMarkerKind.OutOfAmmo:
					return GameLogFeature.OutOfAmmo;
				case GameLogMarkerKind.InviteFleet:
				case GameLogMarkerKind.InviteConversation:
					return GameLogFeature.Invites;
				case GameLogMarkerKind.AutopilotArrived:
					return GameLogFeature.AutopilotArrived;
				case GameLogMarkerKind.RattingIdle:
					return GameLogFeature.RattingIdle;
				case GameLogMarkerKind.WarpScramble:
					return GameLogFeature.WarpScramble;
				case GameLogMarkerKind.WarpDisruption:
					return GameLogFeature.WarpDisruption;
				case GameLogMarkerKind.DidntWarp:
					return GameLogFeature.DidntWarp;
				case GameLogMarkerKind.NeutralizerOnYou:
					return GameLogFeature.NeutralizerOnYou;
				case GameLogMarkerKind.NosferatuOnYou:
					return GameLogFeature.NosferatuOnYou;
				case GameLogMarkerKind.EcmJammed:
					return GameLogFeature.EcmJammed;
				case GameLogMarkerKind.FleetWarp:
					return GameLogFeature.FleetWarp;
				case GameLogMarkerKind.FleetRegroup:
					return GameLogFeature.FleetRegroup;
				default:
					return GameLogFeature.BountyTicks;
			}
		}

		// What the reader binds to. When that changed it binds again at once, without a listing: until then it would read for a
		// character the client no longer has (design 1.3). The names go by the first client of a name, as the reader's do.
		private void UpdateReaderClients()
		{
			this._byName.Clear();
			List<GameLogClient> readerClients = new List<GameLogClient>();
			foreach (ClientState client in this._settings.AnyOn ? this._clients : Enumerable.Empty<ClientState>())
			{
				readerClients.Add(client.Reader);
				string name = client.Name.Trim();
				if (name.Length > 0)
				{
					this._byName.TryAdd(name, client);
				}
			}

			bool changed = !readerClients.Select(client => (client.Name, client.StartUtc)).SequenceEqual(this._readerClients.Select(client => (client.Name, client.StartUtc)));
			this._readerClients = readerClients.ToArray();
			if (changed)
			{
				this.Status = this._source.Rebind(this._readerClients);
			}
		}

		private static bool IsSameCharacter(GameLogClient known, GameLogClient client)
		{
			return (known.StartUtc == client.StartUtc) && string.Equals(known.Name.Trim(), client.Name.Trim(), StringComparison.OrdinalIgnoreCase);
		}

		private ClientState ClientAt(IntPtr window)
		{
			return this._clients.Find(client => client.Window == window);
		}

		private ClientState ClientNamed(string character)
		{
			return this._byName.TryGetValue(character.Trim(), out ClientState client) ? client : null;
		}
	}
}
