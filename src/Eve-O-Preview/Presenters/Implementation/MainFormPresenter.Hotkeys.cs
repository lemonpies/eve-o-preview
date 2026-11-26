using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		// The keys another application holds that the player was told of (InitHotkeyClashNotice)
		private readonly Services.HotkeyClashNotice _hotkeyClashNotice = new Services.HotkeyClashNotice();

		// Tells the player which profile hotkeys a profile's own keys take after an import or Reset to Defaults: while that
		// profile is active, those keys do its own work, and those profile hotkeys are left out (see SyncProfileHotkeys)
		private void ShowProfileHotkeysTaken(string profileName, IThumbnailConfiguration configuration)
		{
			if (configuration == null)
			{
				return;
			}

			List<(Keys Key, string Use)> own = MainFormPresenter.HotkeysOf(configuration).ToList();
			List<string> taken = new List<string>();
			foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
			{
				Keys hotkey = this._configuration.StringToKey(entry.Value);
				if ((hotkey != Keys.None) && !string.Equals(entry.Key, profileName, StringComparison.OrdinalIgnoreCase) && own.Any(used => used.Key == hotkey))
				{
					taken.Add(MainFormPresenter.ProfileHotkeyText("TakenItem", "{0} (switches to \"{1}\")", this._configuration.KeyToString(hotkey), entry.Key));
				}
			}

			if (taken.Count > 0)
			{
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("TakenByProfile",
					"Profile \"{0}\" uses keys that switch to other profiles: {1}. While it is active, those keys do its own work, and those profile hotkeys don't work.",
					profileName, string.Join(", ", taken)));
			}
		}

		// Why a key can't be a profile's key, or null: another profile's key, or a key any profile uses itself
		private string FindProfileHotkeyConflict(Keys hotkey, string profileName)
		{
			string keyText = this._configuration.KeyToString(hotkey);
			foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
			{
				if (!string.Equals(entry.Key, profileName, StringComparison.OrdinalIgnoreCase) && (this._configuration.StringToKey(entry.Value) == hotkey))
				{
					return MainFormPresenter.ProfileHotkeyText("InUseByProfile", "{0} already switches to profile \"{1}\".", keyText, entry.Key);
				}
			}

			foreach (KeyValuePair<string, IThumbnailConfiguration> profile in this._configurationStorage.GetProfileConfigurations())
			{
				string use = MainFormPresenter.HotkeysOf(profile.Value).Where(used => used.Key == hotkey).Select(used => used.Use).FirstOrDefault();
				if (use != null)
				{
					return MainFormPresenter.ProfileHotkeyText("InUseInProfile", "{0} is already used in profile \"{1}\": {2}.", keyText, profile.Key, use);
				}
			}

			return null;
		}

		// What holds a key as a profile's switch key, as a message (the profile it switches to), or null
		private string ProfileHotkeyHolder(Keys hotkey)
		{
			if (hotkey == Keys.None)
			{
				return null;
			}

			foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
			{
				if (this._configuration.StringToKey(entry.Value) == hotkey)
				{
					return MainFormPresenter.ProfileHotkeyText("InUseByProfile", "{0} already switches to profile \"{1}\".",
						this._configuration.KeyToString(hotkey), entry.Key);
				}
			}

			return null;
		}

		// Every hotkey a profile's settings use, with what it does
		private static IEnumerable<(Keys Key, string Use)> HotkeysOf(IThumbnailConfiguration configuration)
		{
			return MainFormPresenter.HotkeySlotsOf(configuration).Select(slot => (slot.Key, slot.Use));
		}

		// Every hotkey a profile's settings use, with what it does and the list it is in: Owner is that list (the object the
		// configuration holds; a list editor on the Hotkeys page leaves its own keys out), or null for a client's own key.
		// ClientTitle is the client title for a client's hotkey, or null for other hotkeys.
		private static IEnumerable<(Keys Key, string Use, List<string> Owner, string ClientTitle)> HotkeySlotsOf(IThumbnailConfiguration configuration)
		{
			foreach (KeyValuePair<string, Keys> client in configuration.GetClientHotkeys())
			{
				yield return (client.Value, MainFormPresenter.ProfileHotkeyText("UseClient", "the hotkey of client \"{0}\"", client.Key), null, client.Key);
			}

			foreach (CycleGroupConfiguration group in (configuration.CycleGroups ?? new List<CycleGroupConfiguration>()).Where(group => group != null))
			{
				foreach (string key in group.ForwardHotkeys ?? new List<string>())
				{
					yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText("UseCycleForward", "cycle group \"{0}\", forward", group.Name), group.ForwardHotkeys, null);
				}

				foreach (string key in group.BackwardHotkeys ?? new List<string>())
				{
					yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText("UseCycleBackward", "cycle group \"{0}\", backward", group.Name), group.BackwardHotkeys, null);
				}
			}

			foreach ((List<string> keys, string name, string english) in new[] {
				(configuration.MinimizeAllClientsHotkeys, "UseMinimizeAll", "Minimize all clients"),
				(configuration.RefreshMinimizedClientsHotkeys, "UseRefreshAll", "Refresh all clients"),
				(configuration.ToggleHideAllPreviewsHotkeys, "UseHideAllPreviews", "Hide all previews (toggle)"),
				(configuration.ToggleHotkeysHotkeys, "UseToggleHotkeys", "Toggle hotkeys") })
			{
				foreach (string key in keys ?? new List<string>())
				{
					yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText(name, english), keys, null);
				}
			}

			// The Dotlan button's two actions' keys: one key each, in no list, so a box refuses a key the other action has. The intel
			// button's paste key the same way. Each is held whether its button is on or off, so turning it on finds it free
			foreach ((string key, string name, string english) in new[] {
				(configuration.IntelClipboardHotkey, "UseIntelClipboard", "Intel, the copied text"),
				(configuration.DotlanSystemHotkey, "UseDotlanSystem", "Dotlan, the current system"),
				(configuration.DotlanClipboardHotkey, "UseDotlanClipboard", "Dotlan, the copied system name") })
			{
				if (!string.IsNullOrEmpty(key))
				{
					yield return (configuration.StringToKey(key), MainFormPresenter.ProfileHotkeyText(name, english), null, null);
				}
			}
		}

		private static string ProfileHotkeyText(string name, string english, params object[] args)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ProfileHotkey." + name, english), english, args);
		}

		// Registers every hotkey anew, whenever the active profile's own keys may have changed (an edit in the Hotkeys tab,
		// a profile switch, Reset to Defaults, a reload of the edited file), in an order where neither kind finds its key
		// taken by the other: only profile hotkeys whose key the new configuration now uses itself are let go first,
		// then the active profile's own are registered (ThumbnailManager), then new/changed profile hotkeys are registered,
		// leaving out the keys the active profile uses. An unchanged profile hotkey is kept registered throughout.
		private async Task RefreshAllHotkeys()
		{
			HashSet<Keys> ownHotkeys = MainFormPresenter.HotkeysOf(this._configuration).Select(own => own.Key).ToHashSet();
			List<string> profilesToRelease = new List<string>();
			foreach (KeyValuePair<string, HotkeyHandler> entry in this._profileHotkeyHandlers)
			{
				if (ownHotkeys.Contains(entry.Value.KeyCode))
				{
					profilesToRelease.Add(entry.Key);
				}
			}

			foreach (string profileName in profilesToRelease)
			{
				this._profileHotkeyHandlers[profileName].Dispose();
				this._profileHotkeyHandlers.Remove(profileName);
			}

			// The Dotlan actions' keys and the intel paste's key that changed go the same way, before the manager registers; SyncProfileHotkeys
			// registers the new ones
			this.ReleaseChangedDotlanHotkeys();
			this.ReleaseChangedIntelHotkey();
			await this._mediator.Send(new RefreshHotkeys());
			this.SyncProfileHotkeys();
		}

		// Registers one handler per profile key, from the mapping as loaded. On its own when only the mapping changed, and
		// at the start before StartService registers the active profile's own; otherwise through RefreshAllHotkeys. A key
		// the active profile uses itself is left to that profile. The Profiles and Hotkeys tabs refuse such a key, so it
		// comes from a hand edit, an import or Reset to Defaults (the last two say so); it's logged, as is a key another
		// application holds. Unchanged profile hotkeys keep their existing handlers and registrations.
		private void SyncProfileHotkeys()
		{
			List<(Keys Key, string Use)> ownHotkeys = MainFormPresenter.HotkeysOf(this._configuration).ToList();
			Dictionary<string, Keys> wanted = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);

			foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
			{
				Keys hotkey = this._configuration.StringToKey(entry.Value);
				if (hotkey == Keys.None)
				{
					continue;
				}

				string profileName = entry.Key;
				string use = ownHotkeys.Where(own => own.Key == hotkey).Select(own => own.Use).FirstOrDefault();
				if (use != null)
				{
					HotkeyHold.LogNotRegistered(entry.Value, "profile " + profileName, "the active profile uses it: " + use);
					continue;
				}

				wanted[profileName] = hotkey;
			}

			// Dispose handlers no longer wanted or whose key changed
			List<string> toRemove = new List<string>();
			foreach (KeyValuePair<string, HotkeyHandler> entry in this._profileHotkeyHandlers)
			{
				if (!wanted.TryGetValue(entry.Key, out Keys wantedKey) || (entry.Value.KeyCode != wantedKey))
				{
					entry.Value.Dispose();
					toRemove.Add(entry.Key);
				}
			}

			foreach (string name in toRemove)
			{
				this._profileHotkeyHandlers.Remove(name);
			}

			// Register new handlers (unchanged ones are kept, still registered under the same id)
			foreach (KeyValuePair<string, Keys> entry in wanted)
			{
				if (this._profileHotkeyHandlers.ContainsKey(entry.Key))
				{
					continue;
				}

				string profileName = entry.Key;
				Keys hotkey = entry.Value;
				HotkeyHandler handler = new HotkeyHandler(hotkey) { Name = "profile " + profileName };
				handler.Pressed += (sender, e) =>
				{
					this.OnProfileHotkeyPressed(profileName);
					e.Handled = true;
				};

				if (!handler.Register())
				{
					string held = MainFormPresenter.ProfileHotkeyRefusal(hotkey, HotkeyHandler.HolderOf(hotkey)?.Name);
					this._configurationStorage.GetProfileHotkeys().TryGetValue(profileName, out string rawKey);
					HotkeyHold.LogNotRegistered(rawKey ?? this._configuration.KeyToString(hotkey), "profile " + profileName, held);
					handler.Dispose();
					continue;
				}

				this._profileHotkeyHandlers[profileName] = handler;
			}

			// The Dotlan button's two actions' keys and the intel button's paste key, the profile's own, registered with the profile keys'
			// every sync
			this.SyncDotlanHotkeys();
			this.SyncIntelHotkey();
		}

		// Why Register refused a profile key. It refuses only for EVE-O's own reasons: a key another application holds is
		// registered all the same, held back, and HotkeyHandler logs that itself. So another hotkey of EVE-O has the key (holder:
		// its Name, or null when it has none or none is found), or the key can't be a hotkey
		internal static string ProfileHotkeyRefusal(Keys hotkey, string holder)
		{
			string refusal = HotkeyText.RefusalReason(hotkey);
			if (refusal != null)
			{
				return refusal;
			}

			string what = HotkeyText.IsMouseHotkey(hotkey & Keys.KeyCode) ? "that button with the same modifiers" : "that key with the same modifiers";
			return "another hotkey of EVE-O has " + what + ((holder != null) ? ": " + holder : string.Empty);
		}

		private void UnregisterProfileHotkeys()
		{
			foreach (HotkeyHandler handler in this._profileHotkeyHandlers.Values)
			{
				handler.Dispose();
			}

			this._profileHotkeyHandlers.Clear();
			this.UnregisterDotlanHotkeys();
			this.UnregisterIntelHotkey();
		}

		// Keys another application holds, of every kind of hotkey (the profile's, the profile hotkeys, the clients'): told once
		// per key in a tray notice (see HotkeyClashNotice). Set up in the constructor, before the first hotkey registers (Activate)
		private void InitHotkeyClashNotice()
		{
			HotkeyHandler.Clashed = this.OnHotkeyClashed;
			HotkeyHandler.RegisteredWithWindows = this._hotkeyClashNotice.Registered;
		}

		// A clash can be found on the key-press path (a hold change at the press): the notice is posted for later, so a balloon
		// never delays the switch, and the keys found until then go in the one notice
		private void OnHotkeyClashed(string key)
		{
			if (this._hotkeyClashNotice.Clashed(key))
			{
				this._dispatcher.BeginInvoke(new Action(this.ShowHotkeyClashNotice));
			}
		}

		private void ShowHotkeyClashNotice()
		{
			IReadOnlyList<string> keys = this._hotkeyClashNotice.Take();
			if (keys.Count == 0)
			{
				return;
			}

			const string english = "Another application holds these hotkeys, so they don't work: {0}. They start working as soon as it lets them go.";
			this.View.ShowNotice(LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.HotkeysHeldElsewhere", english), english, string.Join(", ", keys)));
		}
	}
}
