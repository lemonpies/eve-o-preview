using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The other programs' settings: how the windows of the programs in ExecutablesToPreview other than EVE's are found and
	// named (their entries), and moving settings from a window title to an entry's name; the table of
	// per-client settings it moves also answers the Characters page (who is known, who has settings, Forget). A part of its
	// own, with the types it uses (OtherProgramConfiguration, ClientKeyMove, ClientKeyRemove, KnownCharacters) in files of
	// their own.
	sealed partial class ThumbnailConfiguration
	{
		// One record for each listed program but EVE's; a program without one gets it when the profile is loaded (OtherProgramMigration)
		[JsonProperty("OtherPrograms", Order = 3022)]
		public List<OtherProgramConfiguration> OtherPrograms { get; set; }

		public bool ShouldSerializeOtherPrograms() => (this.OtherPrograms != null) && (this.OtherPrograms.Count > 0);

		// PriorityClients: the clients that are never minimized, by window title
		public IReadOnlyList<string> GetPriorityClients()
		{
			return (this.PriorityClients ?? new List<string>()).ToList();
		}

		public IReadOnlyList<string> GetExecutablesToPreview()
		{
			return (this.ExecutablesToPreview ?? new List<string>()).ToList();
		}

		public bool AddExecutableToPreview(string processName)
		{
			if (string.IsNullOrWhiteSpace(processName))
			{
				return false;
			}

			if (this.ExecutablesToPreview == null)
			{
				this.ExecutablesToPreview = new List<string>();
			}

			if (this.IsExecutableToPreview(processName.Trim()))
			{
				return false;
			}

			this.ExecutablesToPreview.Add(processName.Trim());
			return true;
		}

		// Its record goes with it
		public bool RemoveExecutableToPreview(string processName)
		{
			if ((this.ExecutablesToPreview == null) || string.IsNullOrWhiteSpace(processName))
			{
				return false;
			}

			int removed = this.ExecutablesToPreview.RemoveAll(name => string.Equals(name, processName.Trim(), StringComparison.OrdinalIgnoreCase));
			this.OtherPrograms?.RemoveAll(record => (record == null) || string.Equals(record.Executable, processName.Trim(), StringComparison.OrdinalIgnoreCase));
			return removed > 0;
		}

		public OtherProgramConfiguration GetOtherProgram(string processName)
		{
			return (this.OtherPrograms ?? new List<OtherProgramConfiguration>())
				.FirstOrDefault(record => (record != null) && string.Equals((record.Executable ?? "").Trim(), (processName ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
		}

		internal readonly struct ClientSettingEntry
		{
			public readonly string Name;
			public readonly Func<string, bool> Has;
			// null for the two settings a move doesn't take along (see GetAllClientSettings)
			public readonly Func<string, string, bool> Move;
			// The titles the setting holds, each once (a copy: the setting may be changed while it is read)
			public readonly Func<IReadOnlyList<string>> Keys;
			// (title, apply): how many places of the setting hold the title (see ClientRemoval.Removed), taken out with apply
			public readonly Func<string, bool, int> Remove;

			public ClientSettingEntry(string name, Func<string, bool> has, Func<string, string, bool> move, Func<IReadOnlyList<string>> keys, Func<string, bool, int> remove)
			{
				this.Name = name;
				this.Has = has;
				this.Move = move;
				this.Keys = keys;
				this.Remove = remove;
			}
		}

		// The 19 per-client settings in the exact move order. Both HasClientSettings and MoveClientSettings
		// iterate this table so a setting added here cannot be present in one and missed in the other.
		// Keys and Remove serve the Characters page (GetAllClientSettings).
		internal IEnumerable<ClientSettingEntry> GetClientSettings()
		{
			// 1. ClientHotkey: dictionary mapping client to hotkey string.
			yield return new ClientSettingEntry(
				nameof(this.ClientHotkey),
				client => this.ClientHotkey?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.ClientHotkey, from, to),
				() => ThumbnailConfiguration.KeysOf(this.ClientHotkey),
				(client, apply) => ClientKeyRemove.Remove(this.ClientHotkey, client, apply));

			// 2. DisableThumbnail: dictionary mapping client to hidden flag.
			// Difference: Move uses MoveHidden so a hidden preview (true) wins over leftover not hidden (false).
			yield return new ClientSettingEntry(
				nameof(this.DisableThumbnail),
				client => this.DisableThumbnail?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.MoveHidden(this.DisableThumbnail, from, to),
				() => ThumbnailConfiguration.KeysOf(this.DisableThumbnail),
				(client, apply) => ClientKeyRemove.Remove(this.DisableThumbnail, client, apply));

			// 3. FlatLayout: dictionary mapping client to Point.
			yield return new ClientSettingEntry(
				nameof(this.FlatLayout),
				client => this.FlatLayout?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.FlatLayout, from, to),
				() => ThumbnailConfiguration.KeysOf(this.FlatLayout),
				(client, apply) => ClientKeyRemove.Remove(this.FlatLayout, client, apply));

			// 4. PerClientLayout: nested dictionary mapping active client to layout per preview client.
			// Difference: Has checks both outer key and inner dictionary keys; MoveNested moves both, and so do Keys and
			// RemoveNested.
			yield return new ClientSettingEntry(
				nameof(this.PerClientLayout),
				client => this.PerClientLayout?.Any(layout => (layout.Key == client) || (layout.Value?.ContainsKey(client) ?? false)) ?? false,
				(from, to) => ClientKeyMove.MoveNested(this.PerClientLayout, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientLayout)
					.Concat(this.PerClientLayout?.Values.SelectMany(layout => ThumbnailConfiguration.KeysOf(layout)) ?? Enumerable.Empty<string>())
					.Distinct(StringComparer.Ordinal).ToList(),
				(client, apply) => ClientKeyRemove.RemoveNested(this.PerClientLayout, client, apply));

			// 5. ClientLayout: dictionary mapping client to ClientLayout (Point).
			yield return new ClientSettingEntry(
				nameof(this.ClientLayout),
				client => this.ClientLayout?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.ClientLayout, from, to),
				() => ThumbnailConfiguration.KeysOf(this.ClientLayout),
				(client, apply) => ClientKeyRemove.Remove(this.ClientLayout, client, apply));

			// 6. PerClientActiveClientHighlightColor: dictionary mapping client to ARGB int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientActiveClientHighlightColor),
				client => this.PerClientActiveClientHighlightColor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientActiveClientHighlightColor, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientActiveClientHighlightColor),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientActiveClientHighlightColor, client, apply));

			// 7. PerClientPreventPreviewColor: dictionary mapping client to ARGB int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientPreventPreviewColor),
				client => this.PerClientPreventPreviewColor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientPreventPreviewColor, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientPreventPreviewColor),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientPreventPreviewColor, client, apply));

			// 7b. PerClientPreventPreviewImage: dictionary mapping client to its overwrite image file (empty: the colour, no image).
			yield return new ClientSettingEntry(
				nameof(this.PerClientPreventPreviewImage),
				client => this.PerClientPreventPreviewImage?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientPreventPreviewImage, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientPreventPreviewImage),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientPreventPreviewImage, client, apply));

			// 8. PerClientCoreAffinity: dictionary mapping client to affinity mask int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientCoreAffinity),
				client => this.PerClientCoreAffinity?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientCoreAffinity, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientCoreAffinity),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientCoreAffinity, client, apply));

			// 9. PerClientHideName: dictionary mapping client to "the preview does not show the character's name".
			yield return new ClientSettingEntry(
				nameof(this.PerClientHideName),
				client => this.PerClientHideName?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientHideName, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientHideName),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientHideName, client, apply));

			// 9b. PerClientLabels: dictionary mapping client to its label string.
			yield return new ClientSettingEntry(
				nameof(this.PerClientLabels),
				client => this.PerClientLabels?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientLabels, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientLabels),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientLabels, client, apply));

			// 10. PerClientPreventPreviews: dictionary mapping client to bool.
			yield return new ClientSettingEntry(
				nameof(this.PerClientPreventPreviews),
				client => this.PerClientPreventPreviews?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientPreventPreviews, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientPreventPreviews),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientPreventPreviews, client, apply));

			// 11. PerClientThumbnailSize: dictionary mapping client to Size.
			yield return new ClientSettingEntry(
				nameof(this.PerClientThumbnailSize),
				client => this.PerClientThumbnailSize?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientThumbnailSize, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientThumbnailSize),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientThumbnailSize, client, apply));

			// 12. PerClientZoomAnchor: dictionary mapping client to ZoomAnchor enum.
			yield return new ClientSettingEntry(
				nameof(this.PerClientZoomAnchor),
				client => this.PerClientZoomAnchor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientZoomAnchor, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PerClientZoomAnchor),
				(client, apply) => ClientKeyRemove.Remove(this.PerClientZoomAnchor, client, apply));

			// 13. PriorityClients: list of clients with priority.
			// Difference: Has checks list membership via Contains; Move uses MoveListItem.
			yield return new ClientSettingEntry(
				nameof(this.PriorityClients),
				client => this.PriorityClients?.Contains(client) ?? false,
				(from, to) => ClientKeyMove.MoveListItem(this.PriorityClients, from, to),
				() => ThumbnailConfiguration.KeysOf(this.PriorityClients),
				(client, apply) => ClientKeyRemove.RemoveListItem(this.PriorityClients, client, apply));

			// 14. CycleGroups: list of cycle groups, each with a ClientsOrder dictionary.
			// Difference: Has checks whether any group contains the client in ClientsOrder;
			// Move iterates all groups and moves the member in each group's ClientsOrder.
			// Remove takes the member out of every group; the other members keep their positions (RemoveMember).
			yield return new ClientSettingEntry(
				nameof(this.CycleGroups),
				client => this.CycleGroups?.Any(group => group?.ClientsOrder?.ContainsKey(client) ?? false) ?? false,
				(from, to) =>
				{
					bool groupMoved = false;
					foreach (CycleGroupConfiguration group in this.CycleGroups ?? new List<CycleGroupConfiguration>())
					{
						groupMoved |= ClientKeyMove.MoveMember(group?.ClientsOrder, from, to);
					}
					return groupMoved;
				},
				() => (this.CycleGroups ?? new List<CycleGroupConfiguration>())
					.SelectMany(group => ThumbnailConfiguration.KeysOf(group?.ClientsOrder))
					.Distinct(StringComparer.Ordinal).ToList(),
				(client, apply) => (this.CycleGroups ?? new List<CycleGroupConfiguration>()).Sum(group => ClientKeyRemove.RemoveMember(group?.ClientsOrder, client, apply)));

			// 15. PerClientRefusedMarkers: dictionary mapping client to the markers it does not show.
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientRefusedMarkers), this.PerClientRefusedMarkers);

			// 16. PerClientHideSystemName: dictionary mapping client to "the preview does not show the system name".
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideSystemName), this.PerClientHideSystemName);

			// 17. PerClientNoLoginSupport: dictionary mapping client to "left out of login screen support".
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientNoLoginSupport), this.PerClientNoLoginSupport);

			// 18 to 25. The More settings window's own entries: opacity, zoom factor, the label, highlight, DPS meter, wormhole class and status
			// markers hides, the refused bleeds
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientOpacity), this.PerClientOpacity);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientZoomFactor), this.PerClientZoomFactor);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideLabel), this.PerClientHideLabel);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideHighlight), this.PerClientHideHighlight);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideDamageMeter), this.PerClientHideDamageMeter);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideWormholeClass), this.PerClientHideWormholeClass);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientHideStatusMarkers), this.PerClientHideStatusMarkers);
			yield return ThumbnailConfiguration.EntryOf(nameof(this.PerClientRefusedBleeds), this.PerClientRefusedBleeds);
		}

		// A per-client setting that is one dictionary keyed by title (never null: a null written to the profile reads as empty)
		private static ClientSettingEntry EntryOf<T>(string name, Dictionary<string, T> map)
		{
			return new ClientSettingEntry(
				name,
				client => map.ContainsKey(client),
				(from, to) => ClientKeyMove.Move(map, from, to),
				() => ThumbnailConfiguration.KeysOf(map),
				(client, apply) => ClientKeyRemove.Remove(map, client, apply));
		}

		// Every per-client setting (29): the 27 above, then the two a move doesn't take along (no Move), since a move of them
		// would change what "New entry from window..." does: the cycle exclusions, and the login-screen preset, whose entries are
		// character names without "EVE - " (Keys gives their titles; Has and Remove take a title and compare its name in any
		// case, as MainFormPresenter.ListedFor does). The Characters page's one table (settings GUI plan 4.1): who is known,
		// who has settings, and Forget
		internal IEnumerable<ClientSettingEntry> GetAllClientSettings()
		{
			foreach (ClientSettingEntry setting in this.GetClientSettings())
			{
				yield return setting;
			}

			// 23. CycleGroupExclusions: dictionary mapping client to "left out of the cycle keys".
			yield return new ClientSettingEntry(
				nameof(this.CycleGroupExclusions),
				client => this.CycleGroupExclusions.ContainsKey(client),
				null,
				() => ThumbnailConfiguration.KeysOf(this.CycleGroupExclusions),
				(client, apply) => ClientKeyRemove.Remove(this.CycleGroupExclusions, client, apply));

			// 24. LoginScreenCharacters: list of character names, compared trimmed and in any case.
			yield return new ClientSettingEntry(
				nameof(this.LoginScreenCharacters),
				client => ClientKeyRemove.RemoveName(this.LoginScreenCharacters, KnownCharacters.NameOfTitle(client), false) > 0,
				null,
				() => (this.LoginScreenCharacters ?? new List<string>()).Where(name => !string.IsNullOrWhiteSpace(name))
					.Select(name => KnownCharacters.TitleOfName(name.Trim())).Distinct(StringComparer.Ordinal).ToList(),
				(client, apply) => ClientKeyRemove.RemoveName(this.LoginScreenCharacters, KnownCharacters.NameOfTitle(client), apply));
		}

		// The keys of a dictionary of clients, as a copy
		private static IReadOnlyList<string> KeysOf<T>(IDictionary<string, T> map)
		{
			return (map == null) ? new List<string>() : map.Keys.ToList();
		}

		// The members of a list of clients, each once, as a copy
		private static IReadOnlyList<string> KeysOf(IList<string> list)
		{
			return (list ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList();
		}

		public bool HasClientSettings(string client)
		{
			if (string.IsNullOrEmpty(client))
			{
				return false;
			}

			return this.GetClientSettings().Any(setting => setting.Has(client));
		}

		// Anything saved under this title in any of the 21 per-client settings (the Characters page's "has settings").
		// HasClientSettings asks the 19 a move takes along, for "New entry from window..."
		public bool HasAnyClientSetting(string client)
		{
			if (string.IsNullOrEmpty(client))
			{
				return false;
			}

			return this.GetAllClientSettings().Any(setting => setting.Has(client));
		}

		// Every title the 21 per-client settings hold, each once, in the table's order (KnownCharacters adds the open clients
		// and the launcher's names)
		public IReadOnlyList<string> GetClientSettingTitles()
		{
			return this.GetAllClientSettings().SelectMany(setting => setting.Keys()).Distinct(StringComparer.Ordinal).ToList();
		}

		// Forget (settings GUI plan 4.1): the title leaves all 21 per-client settings of this profile. Refused for an open
		// client (isOpen, the caller's), whose settings would be written again as it is used. The launcher identity store is
		// not touched: a name it knows comes back as a row without settings while the launcher-log route is on. The caller
		// saves the profile and refreshes the hotkeys, as after any cycle group edit
		public ClientRemoval ForgetClient(string client, bool isOpen)
		{
			if (isOpen)
			{
				return new ClientRemoval(client, true, null);
			}

			if (!string.IsNullOrEmpty(client))
			{
				this.CharacterOrder?.Remove(client);
			}

			return this.RemoveClient(client, true);
		}

		// What ForgetClient would take out, for its confirmation; changes nothing
		public ClientRemoval CountClientSettings(string client)
		{
			return this.RemoveClient(client, false);
		}

		// The example characters older profiles were seeded with (KnownCharacters.IsExample) leave all 21 settings, as ForgetClient
		// takes one title out. Run when a profile is loaded (ConfigurationStorage.ApplyRawData): nothing records examples any more.
		// Returns how many titles it took out; the caller saves
		public int RemoveExampleCharacters()
		{
			List<string> examples = this.GetClientSettingTitles().Concat(this.CharacterOrder ?? new List<string>()).Where(KnownCharacters.IsExample).Distinct(StringComparer.Ordinal).ToList();
			foreach (string title in examples)
			{
				this.ForgetClient(title, false);
			}

			return examples.Count;
		}

		private ClientRemoval RemoveClient(string client, bool apply)
		{
			List<KeyValuePair<string, int>> removed = new List<KeyValuePair<string, int>>();
			if (!string.IsNullOrEmpty(client))
			{
				foreach (ClientSettingEntry setting in this.GetAllClientSettings())
				{
					int count = setting.Remove(client, apply);
					if (count > 0)
					{
						removed.Add(new KeyValuePair<string, int>(setting.Name, count));
					}
				}

				if (apply)
				{
					LegacyWindowTitles.LetGo(this.OtherPrograms, client);
				}
			}

			return new ClientRemoval(client, false, removed);
		}

		// Every per-client setting: cycle membership (same place in each group), own hotkey, hidden preview, preview places,
		// window position, colours, name and label, fake preview, size, zoom anchor, core affinity, priority lists. A setting the new
		// name has already stays, and so does the old name's for that setting; a hidden preview wins over a leftover "not
		// hidden". Never from or to a name an EVE client has
		public bool MoveClientSettings(string from, string to)
		{
			if (EveOPreview.Services.WindowIdentity.LooksLikeEve(from) || EveOPreview.Services.WindowIdentity.LooksLikeEve(to))
			{
				return false;
			}

			bool moved = false;
			foreach (ClientSettingEntry setting in this.GetClientSettings())
			{
				moved |= setting.Move(from, to);
			}

			if (this.CharacterOrder != null)
			{
				int idx = this.CharacterOrder.IndexOf(from);
				if (idx >= 0)
				{
					if (this.CharacterOrder.Contains(to))
					{
						this.CharacterOrder.RemoveAt(idx);
					}
					else
					{
						this.CharacterOrder[idx] = to;
					}

					moved = true;
				}
			}

			return moved;
		}

		partial void CleanOtherProgramsRestrictions()
		{
			// A null in a hand-edited list is no program
			this.ExecutablesToPreview?.RemoveAll(name => name == null);
			this.OtherPrograms?.RemoveAll(r => r == null);
			this.BringOtherProgramsUpToDate(this.GetClientSettingTitles());
		}

		// Also run by an import on the file's values as they are, with the titles of the restricted ones, so that it doesn't report a new form
		// as a changed value
		internal void BringOtherProgramsUpToDate(IReadOnlyList<string> settingTitles)
		{
			List<OtherProgramConfiguration> records = (this.OtherPrograms ?? new List<OtherProgramConfiguration>()).Where(record => record != null).ToList();
			OtherProgramMigration.BringUpToDate(this.GetExecutablesToPreview(), records, settingTitles);
			if (records.Count > 0)
			{
				this.OtherPrograms = records;
			}
		}
	}
}
