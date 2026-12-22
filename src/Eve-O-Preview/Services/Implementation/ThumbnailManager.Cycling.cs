using EveOPreview.Configuration;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// The cycle keys, mouse-release wait, hotkey registrations and cycling predictions
	sealed partial class ThumbnailManager
	{
		private long _waitQueuedMs;
		private string _waitTarget = "";
		private string _lastCycleTarget = "";
		private bool _configuredHotkeysRegistered;

		// The title of the client the key went on from (after FollowForegroundAtKey)
		public string CycleNextClient(bool isForwards, Dictionary<string, int> cycleOrder, bool byMouse = false)
		{
			// Remembered so the clients the cycle keys would switch to next can be prepared (see PredictNextClients)
			this._cycleKeyLastUse[(cycleOrder, isForwards)] = ++this._keyUses;
			this.InvalidatePredictionsCache();

			// A client the user brought to the front since EVE-O's last look: the key goes on from it
			this.FollowForegroundAtKey("key");
			string from = this._activeClient.Title;

			var next = this.FindNextClient(cycleOrder, isForwards, this._activeClient);
			this._lastCycleTarget = next?.Client.Value.Title ?? "";

			// The key goes nowhere only when it has no client, or only the active one and that one is in front. The active client
			// behind another window (alt-tab, Minimize all) is brought back: no note, no flash, no notice, and the exclusion notice
			// is left as it is (telling it a client was found would bring the notice back after every alt-tab and key)
			bool toActive = (next != null) && (next.Value.Client.Key == this._activeClient.Handle);
			bool stays = (next == null) || (toActive && (this._windowManager.GetForegroundWindowHandle() == this._activeClient.Handle));
			if (stays)
			{
				this.WriteNoCycleTargetNote(cycleOrder, isForwards);
			}
			else if (!toActive)
			{
				this._cycleExclusionNotice.Evaluate(this.GroupNameOf(cycleOrder), true, null);
			}

			if (next == null)
			{
				// unable to select anything !
				return from;
			}

			if (stays)
			{
				this.ResumePrewarmAfterUserAction(this._clock.UtcNow);
				return from;
			}

			this.SetActive(next.Value.Client, byMouse: byMouse);
			if (next.Value.FromStart && !this._windowManager.LastForegroundRefused)
			{
				this._activeClient = (next.Value.Client.Key, next.Value.Client.Value.Title);
				this.NoteCycleGroupPlaces(this._activeClient);
				this.InvalidatePredictionsCache();
			}
			return from;
		}

		// A cycle key with nowhere to go (no client of its group is there but the one in front, or none at all) stays on
		// the client in front, which the cycle log's row shows as a "switched" with the same client as from and to and no
		// stack move: nothing sets it apart from a key that did not work. This note goes before that row (time,note,text: a row of the
		// kind the log has for errors, so the readers of the columns skip it) and counts the clients the key had to choose
		// from, with those left out of the cycle (Shift+click, kept in the profile) and those logged off apart
		private string GroupNameOf(Dictionary<string, int> cycleOrder)
		{
			return (cycleOrder != null) && this._cycleGroupsByOrder.TryGetValue(cycleOrder, out CycleGroupConfiguration configured) ? configured.Name : "";
		}

		private readonly CycleExclusionNotice _cycleExclusionNotice = new CycleExclusionNotice();

		private void WriteNoCycleTargetNote(Dictionary<string, int> cycleOrder, bool isForwards)
		{
			try
			{
				string group = this.GroupNameOf(cycleOrder);
				IntPtr front = this._activeClient.Handle;
				List<IThumbnailView> members = (cycleOrder == null) ? new List<IThumbnailView>()
					: this._thumbnailViews.Values.Where(view => this.CycleKeyContains(cycleOrder, (view.Id, view.Title))).ToList();
				int others = members.Count(view => view.Id != front);
				int othersLeftOut = members.Count(view => (view.Id != front) && view.IsExcludedFromCycleGroup);
				int othersLoggedOff = members.Count(view => (view.Id != front) && !view.IsExcludedFromCycleGroup && view.IsLoggedOff);
				IThumbnailView frontView = this.GetActiveClient();
				string text = $"no other client to go to: group {group} {(isForwards ? "forward" : "backward")}, in front {this._activeClient.Title}"
					+ $" (member {(members.Any(view => view.Id == front) ? "yes" : "no")}, left out {((frontView?.IsExcludedFromCycleGroup ?? false) ? "yes" : "no")}),"
					+ $" clients {this._thumbnailViews.Count}, other members {others}, of them left out {othersLeftOut}, logged off {othersLoggedOff},"
					+ $" vanished {this._vanishedViews.Count}, keep place {(this._cycleGroupsByOrder.TryGetValue(cycleOrder ?? new Dictionary<string, int>(), out CycleGroupConfiguration keep) && keep.KeepPlace ? "on" : "off")}";
				CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",note," + CycleLog.Quote(text));

				frontView?.FlashBorder();

				// Open members left out of the cycle and nothing else to go to: the user is told once (see CycleExclusionNotice)
				if (this._cycleExclusionNotice.Evaluate(group, false, members.Where(view => view.IsExcludedFromCycleGroup).Select(view => view.Title)))
				{
					this._mediator.Publish(new CycleGroupAllExcluded(group)).GetAwaiter().GetResult();
				}
			}
			// Cycle note formatting or exclusion evaluation failure: log to cycle log and continue
			catch (Exception ex)
			{
				CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
			}
		}

		// KeepPlace: each group with it on remembers this client when it is one of its members; groups with it off
		// remember nothing (see FindNextClient). Called whenever the client in front changes: for the client left (so a
		// group whose setting was turned on while its member was in front has that place too), then the new one.
		private void NoteCycleGroupPlaces((IntPtr Handle, string Title) client)
		{
			this.InvalidatePredictionsCache();
			// By the window's title now (see FindNextClient): it may have logged in since it came to the front
			if (this._thumbnailViews.TryGetValue(client.Handle, out IThumbnailView current))
			{
				client = (client.Handle, current.Title);
			}

			foreach (var group in this._cycleGroupsByOrder)
			{
				if (!group.Value.KeepPlace)
				{
					this._cycleGroupPlaces.Remove(group.Key);
				}
				else if (this.CycleKeyContains(group.Key, client))
				{
					this._cycleGroupPlaces[group.Key] = client;
				}
			}
		}
		// Settle time and maximum wait for mouse release before cycle switching (section 1: 20 ms settle
		// gave 0 lost clicks in 53; 60 ms cap was reached 6 times in 11,500 keys on 2026-09-28)
		internal const int CYCLE_MOUSE_RELEASE_SETTLE_MS = 20;
		internal const int CYCLE_MOUSE_RELEASE_MAX_WAIT_MS = 60;

		// Cycle key: switch right away, unless a mouse click on the current client is still in progress
		// (button down, or released less than the settle time ago). Then the switch waits for the user's
		// own release, so the click lands before the client loses focus. One switch per wait: further cycle
		// presses during the wait are dropped (a "did it register?" re-press would otherwise skip a client),
		// and a client picked by its own hotkey or thumbnail cancels the waiting switch (see ThumbnailActivated). A press
		// while a client's own hotkey waits for the release goes after that pick, not dropped (_pickWaiting).
		// Everything runs on the UI thread.
		private async void CycleAfterMouseRelease(bool isForwards, Dictionary<string, int> cycleOrder)
		{
			// Read before the first await: a mouse hotkey's press is acted on in this call, and the switch comes later
			bool byMouse = HotkeyHandler.PressedByMouse;
			long queuedMs = HotkeyHandler.LastQueuedMs;

			// A new key: the prewarm after the last hit waits for this key's switch, which arms it again if it is a hit
			this.CancelPrewarmAfterHit();

			var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
			if (this._cycleWaitingForMouseRelease)
			{
				this._waitPresses++;
				string droppedTarget = "";
				try
				{
					droppedTarget = this.FindNextClient(cycleOrder, isForwards, this._activeClient)?.Client.Value.Title ?? "";
				}
				// A throw while naming the dropped press's target: logged to the cycle log, so the dropped line is still
				// written and the throw doesn't reach the UI message loop on every press during the wait
				catch (Exception ex)
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
				}
				ThumbnailManager.WriteCycleLog(press, null, "", this._waitPresses, this._activeClient.Title, "", "", "", "dropped", queuedMs, null, droppedTarget);
				return;
			}

			this._cycleWaitingForMouseRelease = true;
			this._waitPress = press;
			this._waitPresses = 1;
			this._waitCancelled = false;
			this._waitQueuedMs = queuedMs;
			try
			{
				// A client's own hotkey still waiting for the release (ThumbnailActivated) goes first, and this key goes on
				// from the client it picked. Its wait ends within CYCLE_MOUSE_RELEASE_MAX_WAIT_MS, and so does this one's after it
				PickWaiting pick = this._pickWaiting;
				if (pick != null)
				{
					await pick.Done.Task;
					if (this._waitCancelled)
					{
						return;
					}
				}

				// Inside the try: a throw here must still reach the finally, or the wait flag stays set and every later
				// cycle press is dropped until EVE-O restarts
				this._waitTarget = this.FindNextClient(cycleOrder, isForwards, this._activeClient)?.Client.Value.Title ?? "";
				bool timedOut = await this._mouseReleaseGate.WaitUntilSafeAsync(CYCLE_MOUSE_RELEASE_SETTLE_MS, CYCLE_MOUSE_RELEASE_MAX_WAIT_MS);
				if (this._waitCancelled)
				{
					return;
				}

				DateTime switchTime = this._clock.Now;

				this._windowManager.LastForegroundRefused = false;
				this._lastStackMove = "";
				long switchStart = this._clock.Milliseconds;
				string from = this.CycleNextClientFor(byMouse, isForwards, cycleOrder);
				long switchMs = Math.Max(0, this._clock.Milliseconds - switchStart);

				// Logged only: Windows could refuse a late SetForegroundWindow (foreground lock); not seen in 2,779 switches
				// with keys, and a mouse hotkey's press gets no foreground right (see SwitchActiveClient)
				bool refused = this._windowManager.LastForegroundRefused;
				string foreground = (this._foregroundRefusal.Length > 0) ? this._foregroundRefusal : (refused ? ThumbnailManager.REFUSED : "0");

				ThumbnailManager.WriteCycleLog(press, switchTime, timedOut ? "1" : "0", this._waitPresses,
					from, this._activeClient.Title, foreground, this._lastStackMove, "switched", this._waitQueuedMs, switchMs, this._lastCycleTarget);
			}
			// Cycle logging or post-switch accounting failure: log to cycle log and ensure waiting state cleared
			catch (Exception ex)
			{
				CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
			}
			finally
			{
				this._cycleWaitingForMouseRelease = false;
			}
		}

		// CycleNextClient for a key's press, or for a mouse hotkey's (byMouse, see SwitchActiveClient)
		private string CycleNextClientFor(bool byMouse, bool isForwards, Dictionary<string, int> cycleOrder)
		{
			this._foregroundRefusal = "";
			return this.CycleNextClient(isForwards, cycleOrder, byMouse);
		}

		// A client picked by its own hotkey or thumbnail wins over a cycle press still waiting for the mouse release
		private void CancelWaitingCycle(string pickedClient)
		{
			if (!this._cycleWaitingForMouseRelease || this._waitCancelled)
			{
				return;
			}

			this._waitCancelled = true;
			ThumbnailManager.WriteCycleLog(this._waitPress, this._clock.Now, "", this._waitPresses, this._activeClient.Title, pickedClient, "", "", "cancelled", this._waitQueuedMs, null, this._waitTarget);
		}

		// One line per cycle press. outcome: switched; dropped (a press was already waiting); cancelled (switch_time is
		// when a client was picked by hotkey or thumbnail, to is that client). Also one line per client picked by its own
		// hotkey or thumbnail: outcome picked (see ThumbnailActivated), and cancelled when a later pick came while its own
		// hotkey waited for the mouse release (target is the client of the pick cancelled, see CancelWaitingPick)
		private static void WriteCycleLog((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) press, DateTime? switchTime, string timedOut,
			int presses, string from, string to, string refused, string stack, string outcome,
			long? queuedMs = null, long? switchMs = null, string target = null)
		{
			CycleLog.Write(string.Join(",",
				press.KeyTime.ToString("HH:mm:ss.fff"), switchTime?.ToString("HH:mm:ss.fff") ?? "",
				press.DownAtKey ? "1" : "0", Math.Min(press.SinceReleaseAtKey, 99_999).ToString(),
				switchTime.HasValue ? ((int)(switchTime.Value - press.KeyTime).TotalMilliseconds).ToString() : "", timedOut, presses.ToString(),
				CycleLog.Quote(from), CycleLog.Quote(to), refused, stack, outcome,
				queuedMs.HasValue ? queuedMs.Value.ToString() : "",
				switchMs.HasValue ? switchMs.Value.ToString() : "",
				CycleLog.Quote(target ?? (outcome == "picked" ? to : ""))));
		}
		// Hot-reload reaction (issue #94). Fires on the UI thread as the storage applies the
		// reload; the hotkeys are registered anew after it.
		private void OnConfigurationReloaded()
		{
			this._platform.Post(new Action(() =>
			{
				this.CancelPrewarmAfterHit();
				this.CancelLazyMinimizeRetry();
				this.RefreshOtherPrograms();
				this.RefreshHotkeys();
				this.UpdatePriorityBoost();
				this.ReclampAllThumbnailLocations();
			}));
		}

		public void Start()
		{
			this._thumbnailUpdateTimer.Start();
			// The stack timer and the hold's check run while a window is previewed (ThumbnailManager.IdleTimers.cs)
			this.StartIdleTimers();
			this._hotkeyHold.Start();
			this.WriteExclusionStart();

			// Once for each manager, however often it is started; Stop removes it
			AppDomain.CurrentDomain.ProcessExit -= this.OnProcessExit;
			AppDomain.CurrentDomain.ProcessExit += this.OnProcessExit;

			if (!this._configuredHotkeysRegistered)
			{
				this.RefreshHotkeys();
			}

			// The Profiles page's Write a snapshot asks this manager
			Diagnostics.StateSnapshotFile.Source = this.TakeSnapshot;

			this.RefreshThumbnails();
		}

		public void Stop()
		{
			this._thumbnailUpdateTimer.Stop();
			this.StopIdleTimers();
			this.CancelPrewarmAfterHit();
			this.CancelLazyMinimizeRetry();
			this._prewarmFrontHandover.Clear();
			this._hotkeyHold.Stop();
			this.EndLaunchRoute();
			this.EndGameLog();

			try
			{
				Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= this.OnDisplaySettingsChanged;
				Microsoft.Win32.SystemEvents.PowerModeChanged -= this.OnPowerModeChanged;
				Microsoft.Win32.SystemEvents.SessionSwitch -= this.OnSessionSwitch;
			}
			// SystemEvents may fail to unsubscribe if event source is missing or uninitialized
			catch (Exception)
			{
			}

			if (!this._prewarm.IsEmpty)
			{
				this.DropPrewarm("stopped", this._configuration.MinimizeInactiveClients);
			}

			this.RestoreAllCaptionBars();
			AppDomain.CurrentDomain.ProcessExit -= this.OnProcessExit;

			// A stopped manager is not asked for a snapshot any more; a newer one keeps its place
			if (Diagnostics.StateSnapshotFile.Source?.Target == this)
			{
				Diagnostics.StateSnapshotFile.Source = null;
			}
		}

		// The longest EVE-O's exit waits for the clients' caption bars (RestoreCaptionBarsAtExit)
		private const int CAPTION_EXIT_WAIT_MS = 2000;

		// Raised by an exit that never ran Stop, a crash's too: ExceptionHandler.HandleException ends with Environment.Exit
		private void OnProcessExit(object sender, EventArgs e)
		{
			this.RestoreCaptionBarsAtExit();
		}

		// The clients get back the caption bars EVE-O changed, as Stop gives them back. On a thread of its own, waited for at
		// most CAPTION_EXIT_WAIT_MS: SetWindowLong sends the style messages to the client's thread, so a hung client would hold
		// EVE-O's exit. PriorityBooster's and ClientTransitions' exit handlers run before this one: they subscribe as the
		// manager is made, this one at Start
		internal void RestoreCaptionBarsAtExit()
		{
			try
			{
				if (this._captionStylesChanged.Count == 0)
				{
					return;
				}

				Thread worker = new Thread(this.RestoreAllCaptionBarsAtExit) { IsBackground = true, Name = "CaptionBarExitRestore" };
				worker.Start();
				worker.Join(ThumbnailManager.CAPTION_EXIT_WAIT_MS);
			}
			// A throw out of an exit handler would skip any exit handler registered after this one
			catch (Exception)
			{
			}
		}

		private void RestoreAllCaptionBarsAtExit()
		{
			try
			{
				this.RestoreAllCaptionBars();
			}
			// A crash on another thread runs this while the UI thread may still change the records and the previews (plain
			// dictionaries): a throw here must raise no new crash during the exit
			catch (Exception)
			{
			}
		}

		// The client each key would switch to from the active client, the most likely key first:
		// 1. the cycle keys of the groups the active client is in: the most recently used first, then forward before
		//    backward, then profile order
		// 2. every other key, the most recently used first: the other groups' cycle keys and the clients' own hotkeys
		//    (such as each fleet's FC) once used; picking the client by its thumbnail counts as a use. Cycle keys never
		//    used: forward before backward, then profile order
		// A cycle key's client is worked out by FindNextClient like the key itself, so a prediction is exactly where that
		// key goes. A client's own hotkey has Order null. The ranking is KeyRanking's; this hands it the keys.
		internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients()
		{
			return this.PredictNextClients(this._activeClient);
		}

		// The same, from the given client instead of the active one; cached until inputs change
		internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients((IntPtr Handle, string Title) active)
		{
			if (this._predictionsCache.TryGetValue(active, out var cached))
			{
				return cached;
			}

			this.PredictionsComputationCount++;
			var result = this.ComputePredictions(active);
			this._predictionsCache[active] = result;
			return result;
		}

		internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> ComputePredictions((IntPtr Handle, string Title) active)
		{
			var candidates = new List<KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>>();
			int index = 0;
			foreach (var key in this._cycleKeys)
			{
				var next = this.FindNextClient(key.Order, key.IsForwards, active);
				if ((next != null) && (next.Value.Client.Key != active.Handle))
				{
					candidates.Add(new KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>(
						(key.Order, key.IsForwards, next.Value.Client.Value),
						inGroupOfFront: this.CycleKeyContains(key.Order, active),
						lastUse: this._cycleKeyLastUse.TryGetValue(key, out long used) ? used : 0,
						isClientHotkey: false, isForwards: key.IsForwards, index: index));
				}
				index++;
			}

			// Clients with their own hotkey, once it has been used: the most recently picked ones, no more than a stack can
			// prepare (see KeyRanking.RecentPicks)
			var picks = KeyRanking.RecentPicks(this._thumbnailViews.Values
				.Where(view => (view.Id != active.Handle) && this._clientPickLastUse.ContainsKey(view.Title)
					&& (this._configuration.GetClientHotkey(view.Title) != Keys.None))
				.Select(view => (Item: view, LastUse: this._clientPickLastUse[view.Title], Index: index++)),
				ThumbnailManager.STACK_MAX_DEPTH);
			foreach (var pick in picks)
			{
				candidates.Add(new KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>(
					(null, true, pick.Item),
					inGroupOfFront: false, lastUse: pick.LastUse, isClientHotkey: true, isForwards: true, index: pick.Index));
			}

			return KeyRanking.Rank(candidates);
		}

		// Where the cycle key with this client order and direction goes from the given client: the next member after it,
		// or the first member when the client is not a member or is the last one; with the group's KeepPlace on and the
		// client not a member, the next member after the one last in front of the group instead, while that one is still
		// there. An empty order means every client, in the order EVE-O found them. null = nothing to switch to. The cycle
		// key and PredictNextClients both use this, so a prediction always matches the switch. The rule is
		// CycleKeyTarget's (with CycleGroupResume); this hands it the clients and the group's settings.
		private (KeyValuePair<IntPtr, IThumbnailView> Client, bool FromStart)? FindNextClient(Dictionary<string, int> cycleOrder, bool isForwards, (IntPtr Handle, string Title) active)
		{
			if (cycleOrder == null)
			{
				return null;
			}

			// With "Clients keep their character after logging off" the rules follow each window's key and whether it shows the
			// login screen now (see CycleIdentity); off, they go by title as before
			bool byIdentity = this._keepCharacters;
			List<CycleClient<KeyValuePair<IntPtr, IThumbnailView>>> clients = this._thumbnailViews
				.Select(x => new CycleClient<KeyValuePair<IntPtr, IThumbnailView>>(x.Key, x.Value.Title, x.Value.IsExcludedFromCycleGroup, x,
					byIdentity && this.IsNamelessClient(x.Value), byIdentity ? this._identity.SeenOf(x.Key.ToInt64()) : 0))
				.ToList();
			bool keepPlace = this._cycleGroupsByOrder.TryGetValue(cycleOrder, out CycleGroupConfiguration group) && group.KeepPlace;
			(IntPtr Handle, string Title)? remembered = this._cycleGroupPlaces.TryGetValue(cycleOrder, out var place) ? place : ((IntPtr Handle, string Title)?)null;
			CycleIdentity identity = byIdentity ? new CycleIdentity(this.ReferenceOrders()) : null;

			while (true)
			{
				var target = CycleKeyTarget.Find(cycleOrder, isForwards, active, clients, this.IsSharedEntry, keepPlace, remembered, identity);
				if (target == null)
				{
					return null;
				}

				if (this._windowManager.GetWindowPlacement(target.Value.Client.Key, out _, out _))
				{
					return target;
				}

				if (clients.RemoveAll(c => c.Handle == target.Value.Client.Key) == 0)
				{
					return null;
				}
			}
		}

		// The cycle groups' client orders for the login order: the group whose keys were used last first, then the groups
		// never used, in the profile's order (see CycleIdentity). A group of every client has no order to give
		private List<Dictionary<string, int>> ReferenceOrders()
		{
			return this._cycleGroupsByOrder.Keys
				.Where(order => order.Count > 0)
				.Select(order => (Order: order, LastUse: Math.Max(
					this._cycleKeyLastUse.TryGetValue((order, true), out long forwards) ? forwards : 0,
					this._cycleKeyLastUse.TryGetValue((order, false), out long backwards) ? backwards : 0)))
				.OrderByDescending(group => group.LastUse)
				.Select(group => group.Order)
				.ToList();
		}

		// An EVE client that shows the login screen's title now (or none yet), whatever character it goes by
		private bool IsNamelessClient(IThumbnailView view)
		{
			return !this.IsOtherProgramWindow(view) && WindowIdentity.IsNameless(view.WindowTitle);
		}

		// The window's own title is the login screen's "EVE" now, as against the key it goes by
		private bool ShowsLoginTitle(IThumbnailView view)
		{
			return !this.IsOtherProgramWindow(view) && (view.WindowTitle == DEFAULT_CLIENT_TITLE);
		}

		// A group entry that stands for several windows, by window handle: the nameless "EVE", and a program's name while
		// its windows without an entry go by it (every window mode)
		private bool IsSharedEntry(string entry)
		{
			return (entry == DEFAULT_CLIENT_TITLE) || this.IsSharedName(entry);
		}

		// Is the window a member of the cycle key's group; an empty order stands for every client (see CycleKeyTarget)
		private bool CycleKeyContains(Dictionary<string, int> order, (IntPtr Handle, string Title) client)
		{
			return CycleKeyTarget.IsMember(order, client, this._thumbnailViews.ContainsKey,
				this._keepCharacters ? (Func<IntPtr, bool>)(handle => this._thumbnailViews.TryGetValue(handle, out IThumbnailView view)
					? this.IsNamelessClient(view) : (client.Title == DEFAULT_CLIENT_TITLE)) : null);
		}

	}
}
