using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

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
		public string CycleNextClient(bool isForwards, Dictionary<string, int> cycleOrder)
		{
			// Remembered so the clients the cycle keys would switch to next can be prepared (see PredictNextClients)
			this._cycleKeyLastUse[(cycleOrder, isForwards)] = ++this._keyUses;
			this.InvalidatePredictionsCache();

			// A client the user brought to the front since EVE-O's last look: the key goes on from it
			this.FollowForegroundAtKey("key");
			string from = this._activeClient.Title;

			var next = this.FindNextClient(cycleOrder, isForwards, this._activeClient);
			this._lastCycleTarget = next?.Client.Value.Title ?? "";
			if ((next == null) || (next.Value.Client.Key == this._activeClient.Handle))
			{
				this.WriteNoCycleTargetNote(cycleOrder, isForwards);
			}
			else
			{
				this._cycleExclusionNotice.Evaluate(this.GroupNameOf(cycleOrder), true, null);
			}

			if (next == null)
			{
				// unable to select anything !
				return from;
			}

			if ((next.Value.Client.Key == this._activeClient.Handle) && (this._windowManager.GetForegroundWindowHandle() == this._activeClient.Handle))
			{
				return from;
			}

			this.SetActive(next.Value.Client);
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
                    _ = this._mediator.Publish(new CycleGroupAllExcluded(group));
                }
            }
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

        // Registers forward/back hotkeys for every configured cycle group, plus minimize-all.
        private void RegisterConfiguredCycleHotkeys()
        {
            this._cycleGroupsByOrder.Clear();
            this.InvalidatePredictionsCache();
            if (this._configuration.CycleGroups != null)
            {
                foreach (CycleGroupConfiguration group in this._configuration.CycleGroups)
                {
                    if ((group.ClientsOrder != null) && !this._cycleGroupsByOrder.ContainsKey(group.ClientsOrder))
                    {
                        this._cycleGroupsByOrder.Add(group.ClientsOrder, group);
                    }

                    RegisterCycleClientHotkey(group.ForwardHotkeys?.Select(x => this._configuration.StringToKey(x)), true, group.ClientsOrder, group.Name);
                    RegisterCycleClientHotkey(group.BackwardHotkeys?.Select(x => this._configuration.StringToKey(x)), false, group.ClientsOrder, group.Name);
                }
            }

            // Places of groups that are gone (a profile switch, a removed group) or have KeepPlace off are forgotten
            foreach (Dictionary<string, int> order in this._cycleGroupPlaces.Keys.ToList())
            {
                if (!this._cycleGroupsByOrder.TryGetValue(order, out CycleGroupConfiguration group) || !group.KeepPlace)
                {
                    this._cycleGroupPlaces.Remove(order);
                }
            }
        }

        public void RegisterCycleClientHotkey(IEnumerable<Keys> keys, bool isForwards, Dictionary<string, int> cycleOrder, string groupName = null)
        {
            if (keys == null)
            {
                return;
            }

            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    continue;
                }

                var newHandler = new HotkeyHandler(hotkey) { Name = $"cycle group {groupName ?? "default"} {(isForwards ? "forward" : "backward")}" };
                newHandler.Pressed += (object s, HandledEventArgs e) =>
                {
                    this.CycleAfterMouseRelease(isForwards, cycleOrder);
                    e.Handled = true;
                };

                if (this.RegisterApplicationHotkey(newHandler))
                {
                    // A key in use: the client it would switch to is prepared too (see PredictNextClients)
                    if ((cycleOrder != null) && !this._cycleKeys.Contains((cycleOrder, isForwards)))
                    {
                        this._cycleKeys.Add((cycleOrder, isForwards));
                    }
                }
            }
        }

        private bool RegisterApplicationHotkey(HotkeyHandler handler)
        {
            if (handler.Register())
            {
                this._cycleClientHotkeyHandlers.Add(handler);
                return true;
            }

            string keyName = this._configuration?.KeyToString(handler.KeyCode) ?? handler.KeyCode.ToString();
            CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for {handler.Name}"));
            handler.Dispose();
            return false;
        }

        // Cycle key: switch right away, unless a mouse click on the current client is still in progress
        // (button down, or released less than the settle time ago). Then the switch waits for the user's
        // own release, so the click lands before the client loses focus. One switch per wait: further cycle
        // presses during the wait are dropped (a "did it register?" re-press would otherwise skip a client),
        // and a client picked by its own hotkey or thumbnail cancels the waiting switch (see ThumbnailActivated).
        // Everything runs on the UI thread.
        private async void CycleAfterMouseRelease(bool isForwards, Dictionary<string, int> cycleOrder)
        {
            // Read before the first await: a mouse hotkey's press is acted on in this call, and the switch comes later
            bool byMouse = HotkeyHandler.PressedByMouse;
            long queuedMs = HotkeyHandler.LastQueuedMs;

            // A new key: the prewarm after the last hit waits for this key's switch, which arms it again if it is a hit
            this.CancelPrewarmAfterHit();

            if (!this._configuration.CycleWaitForMouseRelease)
            {
                var pressNoWait = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
                this._windowManager.LastForegroundRefused = false;
                this._lastStackMove = "";
                long switchStart = this._clock.Milliseconds;
                string fromNoWait = this.CycleNextClientFor(byMouse, isForwards, cycleOrder);
                long switchMs = Math.Max(0, this._clock.Milliseconds - switchStart);
                bool refusedNoWait = this._windowManager.LastForegroundRefused;
                string foregroundNoWait = (this._foregroundRefusal.Length > 0) ? this._foregroundRefusal : (refusedNoWait ? ThumbnailManager.REFUSED : "0");
                ThumbnailManager.WriteCycleLog(pressNoWait, pressNoWait.KeyTime, "", 1, fromNoWait, this._activeClient.Title, foregroundNoWait, this._lastStackMove, "switched", queuedMs, switchMs, this._lastCycleTarget);
                return;
            }

            var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
            if (this._isWaitingForMouseRelease)
            {
                this._waitPresses++;
                string droppedTarget = this.FindNextClient(cycleOrder, isForwards, this._activeClient)?.Client.Value.Title ?? "";
                ThumbnailManager.WriteCycleLog(press, null, "", this._waitPresses, this._activeClient.Title, "", "", "", "dropped", queuedMs, null, droppedTarget);
                return;
            }

            this._isWaitingForMouseRelease = true;
            this._waitPress = press;
            this._waitPresses = 1;
            this._waitCancelled = false;
            this._waitQueuedMs = queuedMs;
            this._waitTarget = this.FindNextClient(cycleOrder, isForwards, this._activeClient)?.Client.Value.Title ?? "";
            try
            {
                bool timedOut = await this._mouseReleaseGate.WaitUntilSafeAsync(this._configuration.CycleMouseReleaseSettleMs, this._configuration.CycleMouseReleaseMaxWaitMs);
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
            catch (Exception ex)
            {
                CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
            }
            finally
            {
                this._isWaitingForMouseRelease = false;
            }
        }

        // CycleNextClient for a key's press, or for a mouse hotkey's (byMouse, see SwitchActiveClient)
        private string CycleNextClientFor(bool byMouse, bool isForwards, Dictionary<string, int> cycleOrder)
        {
            this._foregroundRefusal = "";
            this._mousePress = byMouse;
            try
            {
                return this.CycleNextClient(isForwards, cycleOrder);
            }
            finally
            {
                this._mousePress = false;
            }
        }

        // A client picked by its own hotkey or thumbnail wins over a cycle press still waiting for the mouse release
        private void CancelWaitingCycle(string pickedClient)
        {
            if (!this._isWaitingForMouseRelease || this._waitCancelled)
            {
                return;
            }

            this._waitCancelled = true;
            ThumbnailManager.WriteCycleLog(this._waitPress, this._clock.Now, "", this._waitPresses, this._activeClient.Title, pickedClient, "", "", "cancelled", this._waitQueuedMs, null, this._waitTarget);
        }

        // One line per cycle press. outcome: switched; dropped (a press was already waiting); cancelled (switch_time is
        // when a client was picked by hotkey or thumbnail, to is that client). Also one line per client picked by its own
        // hotkey or thumbnail: outcome picked (see ThumbnailActivated)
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

        public void RegisterMinimizeAllClientsHotkey(IEnumerable<Keys> keys)
        {
            if (keys == null)
            {
                return;
            }

            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    continue;
                }

                var newHandler = new HotkeyHandler(hotkey) { Name = "minimize all" };
                newHandler.Pressed += (object s, HandledEventArgs e) =>
                {
                    this.MinimizeAllClients();
                    e.Handled = true;
                };

                this.RegisterApplicationHotkey(newHandler);
            }
        }

		public void RegisterRefreshMinimizedClientsHotkey(IEnumerable<Keys> keys)
		{
			if (keys == null)
			{
				return;
			}

			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(hotkey) { Name = "refresh minimized" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this.RefreshMinimizedClients();
					e.Handled = true;
				};

				this.RegisterApplicationHotkey(newHandler);
			}
		}
		public void RegisterToggleHideAllPreviewsHotkey(IEnumerable<Keys> keys)
		{
			if (keys == null)
			{
				return;
			}

			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(hotkey) { Name = "hide all previews" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this.ToggleHideAllPreviews();
					e.Handled = true;
				};

				this.RegisterApplicationHotkey(newHandler);
			}
		}

		// Applies the profile to the hotkey hold: the CaretDisable and ContextualDisable settings, and whether a
		// toggle-hotkeys hotkey exists
		private void ConfigureHotkeyHold()
		{
			bool hasGlobalToggle = (this._configuration.ToggleHotkeysHotkeys ?? new List<string>()).Any(x => this._configuration.StringToKey(x) != Keys.None);
			this._hotkeyHold.Configure(this._configuration.CaretDisable, this._configuration.ContextualDisable, hasGlobalToggle);
		}

		// The toggle-hotkeys hotkey: turns GlobalDisable on and off (see HotkeyHold)
		private void RegisterToggleHotkeysHotkey()
		{
			foreach (Keys hotkey in (this._configuration.ToggleHotkeysHotkeys ?? new List<string>()).Select(x => this._configuration.StringToKey(x)))
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(hotkey) { Toggles = HotkeyDisableMode.GlobalDisable, Name = "toggle hotkeys" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this._hotkeyHold.ToggleGlobal();
					e.Handled = true;
				};

				this.RegisterApplicationHotkey(newHandler);
			}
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

		// Re-applies all hotkeys from the current (possibly reloaded) configuration.
		public void RefreshHotkeys()
		{
			// Tear down existing cycle / minimize-all hotkeys.
			foreach (HotkeyHandler handler in this._cycleClientHotkeyHandlers)
			{
				try
				{
					handler.Unregister();
					handler.Dispose();
				}
				catch { }
			}
			this._cycleClientHotkeyHandlers.Clear();
			this._cycleKeys.Clear();
			this.InvalidatePredictionsCache();

			// Every client's own hotkey is let go too, before any hotkey is registered again. A key that moves between
			// clients, or from a client to a cycle group, would otherwise still be held by its old owner when the new one
			// asks for it, and Windows refuses it. Registered one client at a time, a switch back from a profile that gave
			// F14 to T3 left T1's F14 refused while T3 still held it, and T3 then let it go: dead until the next reload
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				try
				{
					view.UnregisterHotkey();
				}
				catch { }
			}

			this.ConfigureHotkeyHold();

			this.RegisterToggleHotkeysHotkey();

			// Re-register cycle / minimize-all hotkeys; while hotkeys are off they are held back (see HotkeyHold)
			this.RegisterConfiguredCycleHotkeys();

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			this._configuredHotkeysRegistered = true;

			// Re-apply per-client hotkeys to existing thumbnails (all let go above); a name several windows share on one of
			// them (see RegisterClientHotkey)
			this._sharedHotkeyHolders.Clear();
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				this.RegisterClientHotkey(view);
			}
		}

		public void Start()
        {
            this._thumbnailUpdateTimer.Start();
            this._stackTimer.Start();
            this._hotkeyHold.Start();
            this.WriteExclusionStart();

            if (!this._configuredHotkeysRegistered)
            {
                this.ConfigureHotkeyHold();

                RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
                RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
                RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));
                this.RegisterToggleHotkeysHotkey();

                this.RegisterConfiguredCycleHotkeys();
                this._configuredHotkeysRegistered = true;
            }

            this.RefreshThumbnails();
        }

        public void Stop()
        {
            this._thumbnailUpdateTimer.Stop();
            this._stackTimer.Stop();
            this.CancelPrewarmAfterHit();
            this.CancelLazyMinimizeRetry();
            this._prewarmRestoreTimer.Stop();
            this._prewarmFrontHandover.Clear();
            this._hotkeyHold.Stop();
            this.EndLaunchRoute();

            try
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= this.OnDisplaySettingsChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged -= this.OnPowerModeChanged;
                Microsoft.Win32.SystemEvents.SessionSwitch -= this.OnSessionSwitch;
            }
            catch (Exception)
            {
            }

            if (!this._prewarm.IsEmpty)
            {
                this.DropPrewarm("stopped", this._configuration.MinimizeInactiveClients);
            }
        }

        // A client's own hotkey, by its name. A name several windows share has it on one of them only: the first to come,
        // then the next when that one goes or changes its name (previousKey: the name it had, when it changes)
        private void RegisterClientHotkey(IThumbnailView view, string previousKey = null)
        {
            if ((previousKey != null) && this._sharedHotkeyHolders.TryGetValue(previousKey, out IntPtr previousHolder) && (previousHolder == view.Id))
            {
                this._sharedHotkeyHolders.Remove(previousKey);
                view.UnregisterHotkey();
                this.HandOnSharedHotkey(previousKey);
            }

            if (this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared)
            {
                if (this._sharedHotkeyHolders.TryGetValue(view.Title, out IntPtr holder) && (holder != view.Id)
                    && this._thumbnailViews.TryGetValue(holder, out IThumbnailView holderView) && (holderView.Title == view.Title))
                {
                    view.UnregisterHotkey();
                    return;
                }

                this._sharedHotkeyHolders[view.Title] = view.Id;
            }

            view.RegisterHotkey(this._configuration.GetClientHotkey(view.Title));
        }

        // The window leaving held its shared name's hotkey: another window of that name takes it
        private void HandOnSharedHotkey(IThumbnailView leaving)
        {
            if (this._sharedHotkeyHolders.TryGetValue(leaving.Title, out IntPtr holder) && (holder == leaving.Id))
            {
                this._sharedHotkeyHolders.Remove(leaving.Title);
                this.HandOnSharedHotkey(leaving.Title);
            }
        }

        private void HandOnSharedHotkey(string key)
        {
            IThumbnailView next = this._thumbnailViews.Values.FirstOrDefault(view => (view.Title == key)
                && this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared);
            if (next != null)
            {
                this._sharedHotkeyHolders[key] = next.Id;
                next.RegisterHotkey(this._configuration.GetClientHotkey(key));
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
