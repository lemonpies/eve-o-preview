using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	sealed partial class ThumbnailManager
	{
		private readonly Dictionary<IntPtr, Keys> _registeredClientHotkeys = new Dictionary<IntPtr, Keys>();
		// The hotkeys that failed to register since the last registration of them all (RefreshHotkeys), by what each is for, as the
		// cycle log writes them: the state snapshot lists them. A client's own key that registers later is taken off
		private readonly Dictionary<string, string> _hotkeyFailures = new Dictionary<string, string>(StringComparer.Ordinal);

		private sealed class ApplicationHotkeySpec
		{
			public Keys Key { get; set; }
			public string Name { get; set; }
			public HotkeyDisableMode Toggles { get; set; }
			// One action per press, the keyboard's repeats dropped (HotkeyHandler.NoRepeat): a hotkey that flips something or acts on every client
			public bool NoRepeat { get; set; }
			public HandledEventHandler Action { get; set; }
			public (Dictionary<string, int> Order, bool IsForwards)? CycleInfo { get; set; }
		}

		// Off only by the toggle-hotkeys hotkey or the tray menu's Hotkeys on row (the typing and outside rules don't untick it)
		public bool HotkeysOn => !this._hotkeyHold.IsToggledOff;

		// The tray menu's Hotkeys on row: as the toggle-hotkeys hotkey
		public void ToggleHotkeys()
		{
			this._hotkeyHold.ToggleGlobal();
		}

		private List<ApplicationHotkeySpec> GetConfiguredApplicationHotkeys()
		{
			var list = new List<ApplicationHotkeySpec>();

			foreach (Keys hotkey in (this._configuration.ToggleHotkeysHotkeys ?? new List<string>()).Select(x => this._configuration.StringToKey(x)))
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				list.Add(new ApplicationHotkeySpec
				{
					Key = hotkey,
					Name = "toggle hotkeys",
					Toggles = HotkeyDisableMode.GlobalDisable,
					NoRepeat = true,
					Action = (s, e) => { this._hotkeyHold.ToggleGlobal(); e.Handled = true; }
				});
			}

			if (this._configuration.CycleGroups != null)
			{
				foreach (CycleGroupConfiguration group in this._configuration.CycleGroups)
				{
					if (group.ForwardHotkeys != null)
					{
						foreach (string keyStr in group.ForwardHotkeys)
						{
							Keys hotkey = this._configuration.StringToKey(keyStr);
							if (hotkey == Keys.None)
							{
								continue;
							}

							var order = group.ClientsOrder;
							list.Add(new ApplicationHotkeySpec
							{
								Key = hotkey,
								Name = $"cycle group {group.Name ?? "default"} forward",
								Toggles = HotkeyDisableMode.None,
								Action = (s, e) => { this.CycleAfterMouseRelease(true, order); e.Handled = true; },
								CycleInfo = (order, true)
							});
						}
					}

					if (group.BackwardHotkeys != null)
					{
						foreach (string keyStr in group.BackwardHotkeys)
						{
							Keys hotkey = this._configuration.StringToKey(keyStr);
							if (hotkey == Keys.None)
							{
								continue;
							}

							var order = group.ClientsOrder;
							list.Add(new ApplicationHotkeySpec
							{
								Key = hotkey,
								Name = $"cycle group {group.Name ?? "default"} backward",
								Toggles = HotkeyDisableMode.None,
								Action = (s, e) => { this.CycleAfterMouseRelease(false, order); e.Handled = true; },
								CycleInfo = (order, false)
							});
						}
					}
				}
			}

			if (this._configuration.MinimizeAllClientsHotkeys != null)
			{
				foreach (string keyStr in this._configuration.MinimizeAllClientsHotkeys)
				{
					Keys hotkey = this._configuration.StringToKey(keyStr);
					if (hotkey == Keys.None)
					{
						continue;
					}

					list.Add(new ApplicationHotkeySpec
					{
						Key = hotkey,
						Name = "minimize all",
						Toggles = HotkeyDisableMode.None,
						NoRepeat = true,
						Action = (s, e) => { this.MinimizeAllClients(); e.Handled = true; }
					});
				}
			}

			if (this._configuration.RefreshMinimizedClientsHotkeys != null)
			{
				foreach (string keyStr in this._configuration.RefreshMinimizedClientsHotkeys)
				{
					Keys hotkey = this._configuration.StringToKey(keyStr);
					if (hotkey == Keys.None)
					{
						continue;
					}

					list.Add(new ApplicationHotkeySpec
					{
						Key = hotkey,
						Name = "refresh minimized",
						Toggles = HotkeyDisableMode.None,
						Action = (s, e) => { this.RefreshMinimizedClients(); e.Handled = true; }
					});
				}
			}

			if (this._configuration.ToggleHideAllPreviewsHotkeys != null)
			{
				foreach (string keyStr in this._configuration.ToggleHideAllPreviewsHotkeys)
				{
					Keys hotkey = this._configuration.StringToKey(keyStr);
					if (hotkey == Keys.None)
					{
						continue;
					}

					list.Add(new ApplicationHotkeySpec
					{
						Key = hotkey,
						Name = "hide all previews",
						Toggles = HotkeyDisableMode.None,
						NoRepeat = true,
						Action = (s, e) => { this.ToggleHideAllPreviews(); e.Handled = true; }
					});
				}
			}

			return list;
		}

		// Re-applies all hotkeys from the current (possibly reloaded) configuration.
		public void RefreshHotkeys()
		{
			// The extra combinations are brought in line once, with the hotkeys as they are at the end
			HotkeyHandler.BeginBatch();
			try
			{
				this.ConfigureHotkeyHold();
				HotkeyHandler.TakeHeldModifiers(this._configuration.SwitchKeysWithHeldModifiers);
				// A character's combination stays the character's while it isn't logged in
				HotkeyHandler.SetReservedCombinations(this._configuration.GetClientHotkeys().Select(client => client.Value));
				this._hotkeyFailures.Clear();

				Dictionary<Keys, ApplicationHotkeySpec> wantedApp = this.CollectWantedApplicationHotkeys();
				Dictionary<IntPtr, Keys> wantedClientHotkeys = this.WorkOutWantedClientHotkeys();
				List<HotkeyHandler> keptAppHandlers = this.ReleaseApplicationHotkeys(wantedApp);
				Dictionary<Keys, IntPtr> clientKeyFirstOwner = this.ReleaseClientHotkeys(wantedApp, wantedClientHotkeys);
				this.RegisterApplicationHotkeys(wantedApp, keptAppHandlers);
				this.RegisterClientHotkeys(wantedApp, wantedClientHotkeys, clientKeyFirstOwner);
				this.UpdateCycleGroupsAndPlaces();
			}
			finally
			{
				HotkeyHandler.EndBatch();
			}

			this._configuredHotkeysRegistered = true;
			this.InvalidatePredictionsCache();
		}

		// Collect wanted application hotkeys (first occurrence of each key wins)
		private Dictionary<Keys, ApplicationHotkeySpec> CollectWantedApplicationHotkeys()
		{
			Dictionary<Keys, ApplicationHotkeySpec> wantedApp = new Dictionary<Keys, ApplicationHotkeySpec>();
			foreach (ApplicationHotkeySpec spec in this.GetConfiguredApplicationHotkeys())
			{
				if (!wantedApp.TryGetValue(spec.Key, out ApplicationHotkeySpec existing))
				{
					wantedApp[spec.Key] = spec;
				}
				else
				{
					string keyName = this._configuration.KeyToString(spec.Key) ?? spec.Key.ToString();
					this.WriteHotkeyFailure($"{keyName} for {spec.Name}", $"{existing.Name} holds it");
				}
			}

			return wantedApp;
		}

		// Clean up stale client registrations and work out wanted client hotkeys
		private Dictionary<IntPtr, Keys> WorkOutWantedClientHotkeys()
		{
			// Clean up stale client registrations
			HashSet<IntPtr> currentViewIds = new HashSet<IntPtr>(this._thumbnailViews.Keys);
			List<IntPtr> staleIds = this._registeredClientHotkeys.Keys.Where(id => !currentViewIds.Contains(id)).ToList();
			foreach (IntPtr id in staleIds)
			{
				this._registeredClientHotkeys.Remove(id);
			}

			// Work out wanted client hotkeys
			Dictionary<IntPtr, Keys> wantedClientHotkeys = new Dictionary<IntPtr, Keys>();
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				if (this.IsSharedHotkeyView(view))
				{
					if (this._sharedHotkeyHolders.TryGetValue(view.Title, out IntPtr holder) && (holder != view.Id)
						&& this._thumbnailViews.TryGetValue(holder, out IThumbnailView holderView) && (holderView.Title == view.Title))
					{
						wantedClientHotkeys[view.Id] = Keys.None;
						continue;
					}

					this._sharedHotkeyHolders[view.Title] = view.Id;
				}

				wantedClientHotkeys[view.Id] = this._configuration.GetClientHotkey(view.Title);
			}

			return wantedClientHotkeys;
		}

		// Rule: a key that moves between owners is released before its new owner takes it.
		// 1. Release application hotkeys that are no longer wanted as application hotkeys,
		//    or whose Toggles mode changed (hold state must be re-applied),
		//    or whose NoRepeat changed (Windows takes it with the registration),
		//    or that became or stopped being a cycle key (only those take extra combinations).
		private List<HotkeyHandler> ReleaseApplicationHotkeys(Dictionary<Keys, ApplicationHotkeySpec> wantedApp)
		{
			List<HotkeyHandler> keptAppHandlers = new List<HotkeyHandler>();
			foreach (HotkeyHandler handler in this._cycleClientHotkeyHandlers)
			{
				if (wantedApp.TryGetValue(handler.KeyCode, out ApplicationHotkeySpec spec) && (handler.Toggles == spec.Toggles)
					&& (handler.NoRepeat == spec.NoRepeat) && (handler.IsCycleGroupKey == (spec.CycleInfo != null)))
				{
					keptAppHandlers.Add(handler);
				}
				else
				{
					try
					{
						handler.Unregister();
						handler.Dispose();
					}
					// Best-effort unregister: window handle may already be destroyed
					catch { }
				}
			}

			return keptAppHandlers;
		}

		// 2. Release client hotkeys whose key changed, is no longer wanted,
		//    is wanted by an application hotkey, or is wanted by another client.
		private Dictionary<Keys, IntPtr> ReleaseClientHotkeys(
			Dictionary<Keys, ApplicationHotkeySpec> wantedApp,
			Dictionary<IntPtr, Keys> wantedClientHotkeys)
		{
			// Of the clients that want one key, a logged-in character comes before a login screen that still goes by its last one
			Dictionary<Keys, IntPtr> clientKeyFirstOwner = new Dictionary<Keys, IntPtr>();
			foreach (var kvp in wantedClientHotkeys.OrderByDescending(wanted => this.IsLoggedInCharacter(this._thumbnailViews[wanted.Key])))
			{
				if (kvp.Value != Keys.None && !clientKeyFirstOwner.ContainsKey(kvp.Value))
				{
					clientKeyFirstOwner[kvp.Value] = kvp.Key;
				}
			}

			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				bool hasCurrent = this._registeredClientHotkeys.TryGetValue(view.Id, out Keys currentKey);
				Keys wantedKey = wantedClientHotkeys.TryGetValue(view.Id, out Keys wk) ? wk : Keys.None;

				bool isConflicted = (wantedKey != Keys.None)
					&& (wantedApp.ContainsKey(wantedKey)
						|| (clientKeyFirstOwner.TryGetValue(wantedKey, out IntPtr owner) && owner != view.Id));

				if (hasCurrent && (currentKey != wantedKey || wantedKey == Keys.None || isConflicted))
				{
					try
					{
						view.UnregisterHotkey();
					}
					// Best-effort unregister: window handle may already be destroyed
					catch { }
					this._registeredClientHotkeys.Remove(view.Id);
				}
			}

			return clientKeyFirstOwner;
		}

		// Re-bind kept application hotkeys and register new application hotkeys
		private void RegisterApplicationHotkeys(
			Dictionary<Keys, ApplicationHotkeySpec> wantedApp,
			List<HotkeyHandler> keptAppHandlers)
		{
			// Re-bind kept application hotkeys
			this._cycleClientHotkeyHandlers.Clear();
			this._cycleKeys.Clear();
			HashSet<Keys> handledAppKeys = new HashSet<Keys>();

			foreach (HotkeyHandler handler in keptAppHandlers)
			{
				ApplicationHotkeySpec spec = wantedApp[handler.KeyCode];
				handler.Rebind(spec.Action);
				handler.Name = spec.Name;
				handler.Toggles = spec.Toggles;

				this._cycleClientHotkeyHandlers.Add(handler);
				if (spec.CycleInfo != null && !this._cycleKeys.Contains(spec.CycleInfo.Value))
				{
					this._cycleKeys.Add(spec.CycleInfo.Value);
				}
				handledAppKeys.Add(spec.Key);
			}

			// Register new application hotkeys
			foreach (KeyValuePair<Keys, ApplicationHotkeySpec> pair in wantedApp)
			{
				if (handledAppKeys.Contains(pair.Key))
				{
					continue;
				}

				ApplicationHotkeySpec spec = pair.Value;
				var newHandler = new HotkeyHandler(spec.Key) { Name = spec.Name, Toggles = spec.Toggles, NoRepeat = spec.NoRepeat, IsCycleGroupKey = spec.CycleInfo != null };
				newHandler.Pressed += spec.Action;

				if (this.RegisterApplicationHotkey(newHandler))
				{
					if (spec.CycleInfo != null && !this._cycleKeys.Contains(spec.CycleInfo.Value))
					{
						this._cycleKeys.Add(spec.CycleInfo.Value);
					}
				}
			}
		}

		// Register client hotkeys that are not yet registered
		private void RegisterClientHotkeys(
			Dictionary<Keys, ApplicationHotkeySpec> wantedApp,
			Dictionary<IntPtr, Keys> wantedClientHotkeys,
			Dictionary<Keys, IntPtr> clientKeyFirstOwner)
		{
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				Keys wantedKey = wantedClientHotkeys.TryGetValue(view.Id, out Keys wk) ? wk : Keys.None;
				if (wantedKey == Keys.None)
				{
					continue;
				}

				if (this._registeredClientHotkeys.TryGetValue(view.Id, out Keys currentKey) && currentKey == wantedKey)
				{
					// Unchanged, still registered
					continue;
				}

				// Check if another client or app took it
				if (wantedApp.TryGetValue(wantedKey, out ApplicationHotkeySpec appOwner))
				{
					string keyName = this._configuration.KeyToString(wantedKey) ?? wantedKey.ToString();
					this.WriteHotkeyFailure($"{keyName} for client {view.Title}", $"{appOwner.Name} holds it", "client " + view.Title);
					continue;
				}

				if (clientKeyFirstOwner.TryGetValue(wantedKey, out IntPtr owner) && owner != view.Id)
				{
					string keyName = this._configuration.KeyToString(wantedKey) ?? wantedKey.ToString();
					string ownerTitle = this._thumbnailViews.TryGetValue(owner, out IThumbnailView ov) ? ov.Title : owner.ToString();
					this.WriteHotkeyFailure($"{keyName} for client {view.Title}", $"client {ownerTitle} holds it", "client " + view.Title);
					continue;
				}

				this.NoteClientHotkey(view, wantedKey, view.RegisterHotkey(wantedKey));
			}
		}

		// Update cycle groups and places
		private void UpdateCycleGroupsAndPlaces()
		{
			this._cycleGroupsByOrder.Clear();
			if (this._configuration.CycleGroups != null)
			{
				foreach (CycleGroupConfiguration group in this._configuration.CycleGroups)
				{
					if ((group.ClientsOrder != null) && !this._cycleGroupsByOrder.ContainsKey(group.ClientsOrder))
					{
						this._cycleGroupsByOrder.Add(group.ClientsOrder, group);
					}
				}
			}

			foreach (Dictionary<string, int> order in this._cycleGroupPlaces.Keys.ToList())
			{
				if (!this._cycleGroupsByOrder.TryGetValue(order, out CycleGroupConfiguration group) || !group.KeepPlace)
				{
					this._cycleGroupPlaces.Remove(order);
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
			this.WriteHotkeyFailure($"{keyName} for {handler.Name}", null);
			handler.Dispose();
			return false;
		}

		// A hotkey that failed to register: the cycle log's error row ("failed to register hotkey <key> for <what>", and ": <why>" when
		// known), and the snapshot's note of it under noteKey (a client's own key goes by the client: NoteClientHotkey takes it off)
		private void WriteHotkeyFailure(string keyFor, string why, string noteKey = null)
		{
			string text = (why == null) ? keyFor : keyFor + ": " + why;
			CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote("failed to register hotkey " + text));
			this._hotkeyFailures[noteKey ?? keyFor] = text;
		}

		// A client's own hotkey after its registration: held as registered, or noted as failed for the snapshot (the view writes the
		// cycle log's row itself); no key is no failure
		private void NoteClientHotkey(IThumbnailView view, Keys hotkey, bool registered)
		{
			string keyFor = "client " + view.Title;
			if (registered)
			{
				this._registeredClientHotkeys[view.Id] = hotkey;
				this._hotkeyFailures.Remove(keyFor);
				return;
			}

			this._registeredClientHotkeys.Remove(view.Id);
			if (hotkey != Keys.None)
			{
				string keyName = this._configuration.KeyToString(hotkey) ?? hotkey.ToString();
				this._hotkeyFailures[keyFor] = $"{keyName} for {keyFor}: not registered";
			}
		}

		// The snapshot's note of a client's own hotkey that failed goes when no preview holds that name any more (the client closed,
		// or took another name); a name another window still has keeps it, that window may be the one that failed
		private void ForgetClientHotkeyFailure(string title)
		{
			if (!this._thumbnailViews.Values.Any(view => view.Title == title))
			{
				this._hotkeyFailures.Remove("client " + title);
			}
		}

		// Applies the profile to the hotkey hold: the CaretDisable and ContextualDisable settings
		private void ConfigureHotkeyHold()
		{
			this._hotkeyHold.Configure(this._configuration.CaretDisable, this._configuration.ContextualDisable);
		}

		// A client's own hotkey, by its name. A name several windows share has it on one of them only: the first to come,
		// then the next when that one goes or changes its name (previousKey: the name it had, when it changes)
		private void RegisterClientHotkey(IThumbnailView view, string previousKey = null)
		{
			bool isRenamed = (previousKey != null) && (previousKey != view.Title);
			if (isRenamed)
			{
				this.ForgetClientHotkeyFailure(previousKey);
			}

			this._registeredClientHotkeys.TryGetValue(view.Id, out Keys freed);

			if ((previousKey != null) && this._sharedHotkeyHolders.TryGetValue(previousKey, out IntPtr previousHolder) && (previousHolder == view.Id))
			{
				this._sharedHotkeyHolders.Remove(previousKey);
				view.UnregisterHotkey();
				this._registeredClientHotkeys.Remove(view.Id);
				this.HandOnSharedHotkey(previousKey);
			}

			if (this.IsSharedHotkeyView(view))
			{
				if (this._sharedHotkeyHolders.TryGetValue(view.Title, out IntPtr holder) && (holder != view.Id)
					&& this._thumbnailViews.TryGetValue(holder, out IThumbnailView holderView) && (holderView.Title == view.Title))
				{
					view.UnregisterHotkey();
					this._registeredClientHotkeys.Remove(view.Id);
					if (isRenamed)
					{
						// The character's own key it had goes on all the same: another character may share it
						this.HandOnClientHotkey(freed);
					}

					return;
				}

				this._sharedHotkeyHolders[view.Title] = view.Id;
			}

			Keys hotkey = this._configuration.GetClientHotkey(view.Title);
			IThumbnailView loginScreen = this.IsLoggedInCharacter(view) ? this.LoginScreenWithHotkey(hotkey) : null;
			if (loginScreen != null)
			{
				loginScreen.UnregisterHotkey();
				this._registeredClientHotkeys.Remove(loginScreen.Id);
			}

			this.NoteClientHotkey(view, hotkey, view.RegisterHotkey(hotkey));
			if (isRenamed && (freed != hotkey))
			{
				this.HandOnClientHotkey(freed);
			}
		}

		// The window that held a character's own key let it go: another preview with that key, which was refused it while it was
		// held, takes it, a logged-in character first. Two windows under one title, or two characters that share a key (the
		// characters of one account may)
		private void HandOnClientHotkey(Keys freed)
		{
			if (freed == Keys.None)
			{
				return;
			}

			IThumbnailView next = this.WaitingForHotkey(freed).OrderByDescending(this.IsLoggedInCharacter).FirstOrDefault();
			if (next != null)
			{
				this.NoteClientHotkey(next, freed, next.RegisterHotkey(freed));
			}
		}

		// A window logged off, or its character logged in again, and it goes by the same name as before ("Clients keep their character
		// after logging off"). Of the characters that share a key the logged-in one has it, not the login screen of another: the login
		// screen hands it on, and the character that is back takes it from one
		private void FollowLogInWithHotkey(IThumbnailView view)
		{
			Keys hotkey = this._configuration.GetClientHotkey(view.Title);
			if (this.IsLoggedInCharacter(view))
			{
				if (this.LoginScreenWithHotkey(hotkey) != null)
				{
					this.RegisterClientHotkey(view);
				}

				return;
			}

			if (this._registeredClientHotkeys.TryGetValue(view.Id, out Keys held) && this.WaitingForHotkey(held).Any(this.IsLoggedInCharacter))
			{
				view.UnregisterHotkey();
				this._registeredClientHotkeys.Remove(view.Id);
				this.HandOnClientHotkey(held);
			}
		}

		// The previews whose own key this is and that don't hold it, as another preview does
		private IEnumerable<IThumbnailView> WaitingForHotkey(Keys hotkey)
		{
			return this._thumbnailViews.Values.Where(view => !this.IsSharedHotkeyView(view)
				&& !this._registeredClientHotkeys.ContainsKey(view.Id) && (this._configuration.GetClientHotkey(view.Title) == hotkey));
		}

		// The login screen that still goes by a character and holds this key, or null
		private IThumbnailView LoginScreenWithHotkey(Keys hotkey)
		{
			return this._thumbnailViews.Values.FirstOrDefault(view => view.IsLoggedOff
				&& this._registeredClientHotkeys.TryGetValue(view.Id, out Keys held) && (held == hotkey));
		}

		// An EVE client with its character logged in: not a login screen, whether it goes by "EVE" or by a character, nor another program
		private bool IsLoggedInCharacter(IThumbnailView view)
		{
			return !view.IsLoggedOff && (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE) && !this.IsOtherProgramWindow(view);
		}

		// The window leaving held its shared name's hotkey: another window of that name takes it
		private void HandOnSharedHotkey(IThumbnailView leaving)
		{
			this.ForgetClientHotkeyFailure(leaving.Title);
			if (this._sharedHotkeyHolders.TryGetValue(leaving.Title, out IntPtr holder) && (holder == leaving.Id))
			{
				this._sharedHotkeyHolders.Remove(leaving.Title);
				this.HandOnSharedHotkey(leaving.Title);
			}
		}

		private void HandOnSharedHotkey(string key)
		{
			IThumbnailView next = this._thumbnailViews.Values.FirstOrDefault(view => (view.Title == key)
				&& this.IsSharedHotkeyView(view));
			if (next != null)
			{
				this._sharedHotkeyHolders[key] = next.Id;
				Keys hotkey = this._configuration.GetClientHotkey(key);
				this.NoteClientHotkey(next, hotkey, next.RegisterHotkey(hotkey));
			}
		}

		// A preview whose hotkey is shared between windows: the login title "EVE", or a shared other-program window
		private bool IsSharedHotkeyView(IThumbnailView view)
		{
			return (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view);
		}
	}
}
