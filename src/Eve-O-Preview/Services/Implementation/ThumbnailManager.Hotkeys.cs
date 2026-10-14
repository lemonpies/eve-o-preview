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

		private sealed class ApplicationHotkeySpec
		{
			public Keys Key { get; set; }
			public string Name { get; set; }
			public HotkeyDisableMode Toggles { get; set; }
			public HandledEventHandler Action { get; set; }
			public (Dictionary<string, int> Order, bool IsForwards)? CycleInfo { get; set; }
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
						Action = (s, e) => { this.ToggleHideAllPreviews(); e.Handled = true; }
					});
				}
			}

			return list;
		}

		// Re-applies all hotkeys from the current (possibly reloaded) configuration.
		public void RefreshHotkeys()
		{
			this.ConfigureHotkeyHold();

			// Collect wanted application hotkeys (first occurrence of each key wins)
			Dictionary<Keys, ApplicationHotkeySpec> wantedApp = new Dictionary<Keys, ApplicationHotkeySpec>();
			foreach (ApplicationHotkeySpec spec in this.GetConfiguredApplicationHotkeys())
			{
				if (!wantedApp.TryGetValue(spec.Key, out ApplicationHotkeySpec existing))
				{
					wantedApp[spec.Key] = spec;
				}
				else
				{
					string keyName = this._configuration?.KeyToString(spec.Key) ?? spec.Key.ToString();
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for {spec.Name}: {existing.Name} holds it"));
				}
			}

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

			// Rule: a key that moves between owners is released before its new owner takes it.
			// 1. Release application hotkeys that are no longer wanted as application hotkeys,
			//    or whose Toggles mode changed (hold state must be re-applied).
			List<HotkeyHandler> keptAppHandlers = new List<HotkeyHandler>();
			foreach (HotkeyHandler handler in this._cycleClientHotkeyHandlers)
			{
				if (wantedApp.TryGetValue(handler.KeyCode, out ApplicationHotkeySpec spec) && (handler.Toggles == spec.Toggles))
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
					catch { }
				}
			}

			// 2. Release client hotkeys whose key changed, is no longer wanted,
			//    is wanted by an application hotkey, or is wanted by another client.
			Dictionary<Keys, IntPtr> clientKeyFirstOwner = new Dictionary<Keys, IntPtr>();
			foreach (var kvp in wantedClientHotkeys)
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
					catch { }
					this._registeredClientHotkeys.Remove(view.Id);
				}
			}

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
				var newHandler = new HotkeyHandler(spec.Key) { Name = spec.Name, Toggles = spec.Toggles };
				newHandler.Pressed += spec.Action;

				if (this.RegisterApplicationHotkey(newHandler))
				{
					if (spec.CycleInfo != null && !this._cycleKeys.Contains(spec.CycleInfo.Value))
					{
						this._cycleKeys.Add(spec.CycleInfo.Value);
					}
				}
			}

			// Register client hotkeys that are not yet registered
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
					string keyName = this._configuration?.KeyToString(wantedKey) ?? wantedKey.ToString();
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for client {view.Title}: {appOwner.Name} holds it"));
					continue;
				}

				if (clientKeyFirstOwner.TryGetValue(wantedKey, out IntPtr owner) && owner != view.Id)
				{
					string keyName = this._configuration?.KeyToString(wantedKey) ?? wantedKey.ToString();
					string ownerTitle = this._thumbnailViews.TryGetValue(owner, out IThumbnailView ov) ? ov.Title : owner.ToString();
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for client {view.Title}: client {ownerTitle} holds it"));
					continue;
				}

				if (view.RegisterHotkey(wantedKey))
				{
					this._registeredClientHotkeys[view.Id] = wantedKey;
				}
				else
				{
					this._registeredClientHotkeys.Remove(view.Id);
				}
			}

			// Update cycle groups and places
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

			this._configuredHotkeysRegistered = true;
			this.InvalidatePredictionsCache();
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

		// A client's own hotkey, by its name. A name several windows share has it on one of them only: the first to come,
		// then the next when that one goes or changes its name (previousKey: the name it had, when it changes)
		private void RegisterClientHotkey(IThumbnailView view, string previousKey = null)
		{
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
					return;
				}

				this._sharedHotkeyHolders[view.Title] = view.Id;
			}

			Keys hotkey = this._configuration.GetClientHotkey(view.Title);
			if (view.RegisterHotkey(hotkey))
			{
				this._registeredClientHotkeys[view.Id] = hotkey;
			}
			else
			{
				this._registeredClientHotkeys.Remove(view.Id);
			}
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
				&& this.IsSharedHotkeyView(view));
			if (next != null)
			{
				this._sharedHotkeyHolders[key] = next.Id;
				Keys hotkey = this._configuration.GetClientHotkey(key);
				if (next.RegisterHotkey(hotkey))
				{
					this._registeredClientHotkeys[next.Id] = hotkey;
				}
				else
				{
					this._registeredClientHotkeys.Remove(next.Id);
				}
			}
		}

		// A preview whose hotkey is shared between windows: the login title "EVE", or a shared other-program window
		private bool IsSharedHotkeyView(IThumbnailView view)
		{
			return (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view);
		}
	}
}
