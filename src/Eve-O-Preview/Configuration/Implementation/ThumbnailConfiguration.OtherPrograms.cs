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

		public bool HasClientSettings(string client)
		{
			if (string.IsNullOrEmpty(client))
			{
				return false;
			}

			return (this.ClientHotkey?.ContainsKey(client) ?? false)
				|| (this.DisableThumbnail?.ContainsKey(client) ?? false)
				|| (this.FlatLayout?.ContainsKey(client) ?? false)
				|| (this.PerClientLayout?.Any(layout => (layout.Key == client) || (layout.Value?.ContainsKey(client) ?? false)) ?? false)
				|| (this.ClientLayout?.ContainsKey(client) ?? false)
				|| (this.PerClientActiveClientHighlightColor?.ContainsKey(client) ?? false)
				|| (this.PerClientPreventPreviewColor?.ContainsKey(client) ?? false)
				|| (this.PerClientCoreAffinity?.ContainsKey(client) ?? false)
				|| (this.PerClientAliases?.ContainsKey(client) ?? false)
				|| (this.PerClientPreventPreviews?.ContainsKey(client) ?? false)
				|| (this.PerClientThumbnailSize?.ContainsKey(client) ?? false)
				|| (this.PerClientZoomAnchor?.ContainsKey(client) ?? false)
				|| (this.PriorityClients?.Contains(client) ?? false)
				|| (this.PriorityBoostAlwaysCpu?.Contains(client) ?? false)
				|| (this.CycleGroups?.Any(group => group?.ClientsOrder?.ContainsKey(client) ?? false) ?? false);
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
			moved |= ClientKeyMove.Move(this.ClientHotkey, from, to);
			moved |= ClientKeyMove.MoveHidden(this.DisableThumbnail, from, to);
			moved |= ClientKeyMove.Move(this.FlatLayout, from, to);
			moved |= ClientKeyMove.MoveNested(this.PerClientLayout, from, to);
			moved |= ClientKeyMove.Move(this.ClientLayout, from, to);
			moved |= ClientKeyMove.Move(this.PerClientActiveClientHighlightColor, from, to);
			moved |= ClientKeyMove.Move(this.PerClientPreventPreviewColor, from, to);
			moved |= ClientKeyMove.Move(this.PerClientCoreAffinity, from, to);
			moved |= ClientKeyMove.Move(this.PerClientAliases, from, to);
			moved |= ClientKeyMove.Move(this.PerClientPreventPreviews, from, to);
			moved |= ClientKeyMove.Move(this.PerClientThumbnailSize, from, to);
			moved |= ClientKeyMove.Move(this.PerClientZoomAnchor, from, to);
			moved |= ClientKeyMove.MoveListItem(this.PriorityClients, from, to);
			moved |= ClientKeyMove.MoveListItem(this.PriorityBoostAlwaysCpu, from, to);
			foreach (CycleGroupConfiguration group in this.CycleGroups ?? new List<CycleGroupConfiguration>())
			{
				moved |= ClientKeyMove.MoveMember(group?.ClientsOrder, from, to);
			}

			return moved;
		}

		partial void CleanOtherProgramsRestrictions()
		{
			this.OtherPrograms?.RemoveAll(r => r == null);
		}
	}
}
