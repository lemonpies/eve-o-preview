using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The other programs' settings: how the windows of the programs in ExecutablesToPreview other than EVE's are found and
	// named (entries, the Preview setting), and moving settings from a window title to an entry's name. A part of its own,
	// with the types it uses (OtherProgramConfiguration, ClientKeyMove) in files of their own.
	sealed partial class ThumbnailConfiguration
	{
		// Written only when a program has been set up in the Other programs tab. A profile without it: every listed program
		// behaves as "main window only (as before)"
		[JsonProperty("OtherPrograms")]
		public List<OtherProgramConfiguration> OtherPrograms { get; set; }

		public bool ShouldSerializeOtherPrograms() => (this.OtherPrograms != null) && (this.OtherPrograms.Count > 0);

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

		public OtherProgramPreview GetOtherProgramPreview(string processName)
		{
			return OtherProgramPreviews.Effective(this.GetOtherProgram(processName)?.Preview ?? OtherProgramPreview.MainWindowOnly);
		}

		internal readonly struct ClientSettingEntry
		{
			public readonly string Name;
			public readonly Func<string, bool> Has;
			public readonly Func<string, string, bool> Move;

			public ClientSettingEntry(string name, Func<string, bool> has, Func<string, string, bool> move)
			{
				this.Name = name;
				this.Has = has;
				this.Move = move;
			}
		}

		// The 15 per-client settings in the exact move order. Both HasClientSettings and MoveClientSettings
		// iterate this table so a setting added here cannot be present in one and missed in the other.
		internal IEnumerable<ClientSettingEntry> GetClientSettings()
		{
			// 1. ClientHotkey: dictionary mapping client to hotkey string.
			yield return new ClientSettingEntry(
				nameof(this.ClientHotkey),
				client => this.ClientHotkey?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.ClientHotkey, from, to));

			// 2. DisableThumbnail: dictionary mapping client to hidden flag.
			// Difference: Move uses MoveHidden so a hidden preview (true) wins over leftover not hidden (false).
			yield return new ClientSettingEntry(
				nameof(this.DisableThumbnail),
				client => this.DisableThumbnail?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.MoveHidden(this.DisableThumbnail, from, to));

			// 3. FlatLayout: dictionary mapping client to Point.
			yield return new ClientSettingEntry(
				nameof(this.FlatLayout),
				client => this.FlatLayout?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.FlatLayout, from, to));

			// 4. PerClientLayout: nested dictionary mapping active client to layout per preview client.
			// Difference: Has checks both outer key and inner dictionary keys; MoveNested moves both.
			yield return new ClientSettingEntry(
				nameof(this.PerClientLayout),
				client => this.PerClientLayout?.Any(layout => (layout.Key == client) || (layout.Value?.ContainsKey(client) ?? false)) ?? false,
				(from, to) => ClientKeyMove.MoveNested(this.PerClientLayout, from, to));

			// 5. ClientLayout: dictionary mapping client to ClientLayout (Point).
			yield return new ClientSettingEntry(
				nameof(this.ClientLayout),
				client => this.ClientLayout?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.ClientLayout, from, to));

			// 6. PerClientActiveClientHighlightColor: dictionary mapping client to ARGB int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientActiveClientHighlightColor),
				client => this.PerClientActiveClientHighlightColor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientActiveClientHighlightColor, from, to));

			// 7. PerClientPreventPreviewColor: dictionary mapping client to ARGB int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientPreventPreviewColor),
				client => this.PerClientPreventPreviewColor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientPreventPreviewColor, from, to));

			// 8. PerClientCoreAffinity: dictionary mapping client to affinity mask int.
			yield return new ClientSettingEntry(
				nameof(this.PerClientCoreAffinity),
				client => this.PerClientCoreAffinity?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientCoreAffinity, from, to));

			// 9. PerClientAliases: dictionary mapping client to alias string.
			yield return new ClientSettingEntry(
				nameof(this.PerClientAliases),
				client => this.PerClientAliases?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientAliases, from, to));

			// 10. PerClientPreventPreviews: dictionary mapping client to bool.
			yield return new ClientSettingEntry(
				nameof(this.PerClientPreventPreviews),
				client => this.PerClientPreventPreviews?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientPreventPreviews, from, to));

			// 11. PerClientThumbnailSize: dictionary mapping client to Size.
			yield return new ClientSettingEntry(
				nameof(this.PerClientThumbnailSize),
				client => this.PerClientThumbnailSize?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientThumbnailSize, from, to));

			// 12. PerClientZoomAnchor: dictionary mapping client to ZoomAnchor enum.
			yield return new ClientSettingEntry(
				nameof(this.PerClientZoomAnchor),
				client => this.PerClientZoomAnchor?.ContainsKey(client) ?? false,
				(from, to) => ClientKeyMove.Move(this.PerClientZoomAnchor, from, to));

			// 13. PriorityClients: list of clients with priority.
			// Difference: Has checks list membership via Contains; Move uses MoveListItem.
			yield return new ClientSettingEntry(
				nameof(this.PriorityClients),
				client => this.PriorityClients?.Contains(client) ?? false,
				(from, to) => ClientKeyMove.MoveListItem(this.PriorityClients, from, to));

			// 14. PriorityBoostAlwaysCpu: list of clients with CPU boost always enabled.
			// Difference: Has checks list membership via Contains; Move uses MoveListItem.
			yield return new ClientSettingEntry(
				nameof(this.PriorityBoostAlwaysCpu),
				client => this.PriorityBoostAlwaysCpu?.Contains(client) ?? false,
				(from, to) => ClientKeyMove.MoveListItem(this.PriorityBoostAlwaysCpu, from, to));

			// 15. CycleGroups: list of cycle groups, each with a ClientsOrder dictionary.
			// Difference: Has checks whether any group contains the client in ClientsOrder;
			// Move iterates all groups and moves the member in each group's ClientsOrder.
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
				});
		}

		public bool HasClientSettings(string client)
		{
			if (string.IsNullOrEmpty(client))
			{
				return false;
			}

			return this.GetClientSettings().Any(setting => setting.Has(client));
		}

		// Every per-client setting: cycle membership (same place in each group), own hotkey, hidden preview, preview places,
		// window position, colours, alias, fake preview, size, zoom anchor, core affinity, priority lists. A setting the new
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

			return moved;
		}

		partial void CleanOtherProgramsRestrictions()
		{
			this.OtherPrograms?.RemoveAll(r => r == null);
		}
	}
}
