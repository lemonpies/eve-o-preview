using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// One row of the Characters page (settings GUI plan 4): a title EVE-O knows, how the window labels it, what is known
	// about it, and its daily per-client settings. The presenter builds the rows from the configuration and pushes them
	// whole (SetCharacters); the view shows them in a grid in virtual mode and hands every edit back one at a time
	public sealed class CharacterRow
	{
		public CharacterRow(string title, string label, KnownCharacterKind kind, bool isOpen, bool hasSettings, bool isExample,
			string alias, Keys hotkey, bool hidePreview, bool neverAutoMinimize, IReadOnlyList<int> cycleGroupPositions)
		{
			this.Title = title;
			this.Label = string.IsNullOrEmpty(label) ? title : label;
			this.Kind = kind;
			this.IsOpen = isOpen;
			this.HasSettings = hasSettings;
			this.IsExample = isExample;
			this.Alias = alias ?? string.Empty;
			this.Hotkey = hotkey;
			this.HidePreview = hidePreview;
			this.NeverAutoMinimize = neverAutoMinimize;
			this.CycleGroupPositions = cycleGroupPositions ?? Array.Empty<int>();
		}

		// The key of every per-client setting: the window's title as EVE-O names it
		public string Title { get; }
		// How the window shows it: the title, or "Wanderer (chrome)" for another program's entry
		public string Label { get; }
		public KnownCharacterKind Kind { get; }
		public bool IsOpen { get; }
		public bool HasSettings { get; }
		public bool IsExample { get; }

		// The daily columns; the view sets them as the user edits a cell, until the presenter pushes the rows again
		public string Alias { get; set; }
		public Keys Hotkey { get; set; }
		public bool HidePreview { get; set; }
		public bool NeverAutoMinimize { get; set; }
		// One per cycle group, in the groups' order: 0 when not a member, else the place (from 1) in the group's cycle order
		public IReadOnlyList<int> CycleGroupPositions { get; }
	}

	public partial interface IMainFormView
	{
		// The rows of the Characters page and the cycle groups (one column each). The hotkey column reports through
		// ClientHotkeyChanged, the hide-preview column through ThumbnailStateChanged, a group column through
		// CycleGroupMembershipChanged (IMainFormView.cs)
		void SetCharacters(IReadOnlyList<CharacterRow> rows, IReadOnlyList<string> cycleGroupNames);

		// Ends an alias edit that is open in the grid without reporting its text: called before the rows of another profile
		// are pushed
		void CancelCharactersEdit();

		// (title, alias): the Alias column; an empty alias clears it
		Action<string, string> CharacterAliasChanged { get; set; }
		// (title, on): the Never auto-minimize column (PriorityClients)
		Action<string, bool> CharacterNeverAutoMinimizeChanged { get; set; }
		// "+ Add character…": a character name typed in; its row is the title "EVE - <name>"
		Action<string> CharacterAddRequested { get; set; }
		// The group editor's "Add member…": (groupIndex, the titles picked, in the order they go to the end of the group)
		Action<int, List<string>> CycleGroupMembersAddRequested { get; set; }
		// The "Groups" checklist (more than MaxCycleGroupColumns groups): (title, the indexes of the groups the client is to be
		// in); every group changed goes in one request
		Action<string, List<int>> CharacterCycleGroupsSet { get; set; }
	}
}
