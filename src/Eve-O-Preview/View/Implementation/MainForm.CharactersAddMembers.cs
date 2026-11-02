using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Characters" page, part 7: what the groups view does to a group's members. "Add member…" in a group's header (the picker that
	// the group editor had before the Hotkeys page went, 88aaf1818), the group's menu (the gear) and the menu of a character's row
	// (Move to group…, Also add to…, Remove from…). Every change goes to the presenter as a request, which saves it and pushes the rows
	// again
	public partial class MainForm
	{
		// The profile load the open "Add member…" picker was built in: a profile switch while it is open drops what it picked
		private int _addMembersPickLoad;

		// A character in the "Add member…" list: its title (the key the group saves) and how it shows
		private sealed class AddMemberListItem
		{
			public AddMemberListItem(string title, string label)
			{
				this.Title = title;
				this.Label = label;
			}

			public string Title { get; }
			public string Label { get; }
			public override string ToString() => this.Label;
		}

		// The characters that aren't in the group, as the picker lists them (the page's order)
		internal IReadOnlyList<CharacterRow> CycleGroupMemberCandidates(int groupIndex)
		{
			return this._characterRows.Where(row => MainForm.CyclePositionOf(row, groupIndex) == 0).ToList();
		}

		// "Add member…": a checklist of the characters not in the group. The ticked ones join the end of the group in the order they were
		// ticked (tickOrder, kept up to date as the ticks change)
		internal DialogBase BuildAddMembersDialog(string groupName, IReadOnlyList<CharacterRow> candidates, out CheckedListBox list, out List<string> tickOrder)
		{
			this._addMembersPickLoad = this._charactersProfileLoads;
			DialogBase dialog = this.CreateDialog(LocalizationExtensions.Format(this.CharactersText("AddMembersTitle", "Add members to {0}"), "Add members to {0}", groupName), new Size(360, 330));
			Label prompt = new Label
			{
				Text = this.CharactersText("AddMembersPrompt", "Tick the characters to add; they go to the end of the group in the order you tick them:"),
				Location = new Point(9, 10),
				Size = new Size(340, 48)
			};
			CheckedListBox members = new CheckedListBox { Location = new Point(12, 62), Size = new Size(336, 212), IntegralHeight = false, CheckOnClick = true };
			foreach (CharacterRow row in candidates ?? Array.Empty<CharacterRow>())
			{
				members.Items.Add(new AddMemberListItem(row.Title, row.Label));
			}

			List<string> ticked = new List<string>();
			members.ItemCheck += (sender, e) =>
			{
				string title = ((AddMemberListItem)members.Items[e.Index]).Title;
				if (e.NewValue == CheckState.Checked)
				{
					ticked.Add(title);
				}
				else
				{
					ticked.Remove(title);
				}
			};

			dialog.Controls.Add(prompt);
			dialog.Controls.Add(members);
			dialog.AddDialogButtons(290);
			dialog.ResumeLayout(false);
			dialog.PerformLayout();

			this.StyleSettingsPopup(dialog);
			this.ThemeSettingsPopup(dialog);

			list = members;
			tickOrder = ticked;
			return dialog;
		}

		// "Add member…" of a group: the picker, then the request
		internal void PromptAddMembers(int groupIndex)
		{
			if ((groupIndex < 0) || (groupIndex >= this._cycleGroupNames.Count))
			{
				return;
			}

			string groupName = this._cycleGroupNames[groupIndex];
			IReadOnlyList<CharacterRow> candidates = this.CycleGroupMemberCandidates(groupIndex);
			if (candidates.Count == 0)
			{
				this.ShowMessage(LocalizationExtensions.Format(this.CharactersText("AddMembersNone", "Every character is in {0} already."), "Every character is in {0} already.", groupName));
				return;
			}

			List<string> titles;
			using (DialogBase dialog = this.BuildAddMembersDialog(groupName, candidates, out _, out List<string> tickOrder))
			{
				if (this.ShowModalDialog(dialog) != DialogResult.OK)
				{
					return;
				}

				titles = tickOrder.ToList();
			}

			this.ApplyAddMembers(groupIndex, titles, this._addMembersPickLoad);
		}

		// The picked titles go to the end of the group as one request, in a grid event (a push of the rows meanwhile waits for it). Nothing
		// is sent when none was picked, or when the profile was switched while the picker was open
		internal void ApplyAddMembers(int groupIndex, IReadOnlyList<string> titles, int loadOfPicker)
		{
			if ((titles.Count == 0) || (loadOfPicker != this._charactersProfileLoads))
			{
				return;
			}

			List<string> picked = titles.ToList();
			this.InCharactersGridEvent(() => this.CycleGroupMembersAddRequested?.Invoke(groupIndex, picked));
		}

		// The menu of a group's gear (and of a right click on its header): Add member…, the group's keys, Rename, Move group up and down,
		// Resume where it left off, Remove, and Add new group… (the menu of the group's column header in the List view, with the group's own entries added)
		internal ContextMenuStrip BuildGroupSectionMenu(int groupIndex)
		{
			ContextMenuStrip menu = this.BuildCycleGroupHeaderMenu(groupIndex);
			menu.Name = "CharactersGroupSectionMenu";

			ToolStripMenuItem addMember = new ToolStripMenuItem
			{
				Name = "AddMemberMenuItem",
				Text = this.CharactersText("AddMemberLink", "Add member…")
			};
			addMember.Click += (s, e) => this.RunAfterClick(() => this.PromptAddMembers(groupIndex));

			ToolStripMenuItem moveUp = new ToolStripMenuItem
			{
				Name = "MoveGroupUpMenuItem",
				Text = this.CharactersText("GroupMenuMoveUp", "Move group up"),
				Enabled = groupIndex > 0
			};
			moveUp.Click += (s, e) => this.CycleGroupMoveRequested?.Invoke(groupIndex, -1);

			ToolStripMenuItem moveDown = new ToolStripMenuItem
			{
				Name = "MoveGroupDownMenuItem",
				Text = this.CharactersText("GroupMenuMoveDown", "Move group down"),
				Enabled = groupIndex < this._cycleGroupNames.Count - 1
			};
			moveDown.Click += (s, e) => this.CycleGroupMoveRequested?.Invoke(groupIndex, 1);

			// The group's choice to go on where it left off (the Cycle groups window's check box), shown as it was last pushed
			bool keepsPlace = this.GroupKeepsPlace(groupIndex);
			ToolStripMenuItem resume = new ToolStripMenuItem
			{
				Name = "ResumeGroupMenuItem",
				Text = this.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox", "Resume where this group left off"),
				ToolTipText = this.TabText("CharactersTabPage", "CycleGroupKeepPlaceCheckBox.ToolTip", MainForm.CycleKeepPlaceToolTipText),
				Checked = keepsPlace,
				CheckOnClick = false
			};
			resume.Click += (s, e) => this.CycleGroupKeepPlaceChanged?.Invoke(groupIndex, !keepsPlace);

			// The menu holds Configure hotkeys…, Rename, Remove, a separator and Add new group…: Add member… goes first, the resume
			// choice after the keys, the moves after Rename
			menu.Items.Insert(0, addMember);
			menu.Items.Insert(2, resume);
			menu.Items.Insert(4, moveUp);
			menu.Items.Insert(5, moveDown);
			return menu;
		}

		// The menu of a character's row in the Groups view: where it can go from the group it is listed under. A character in no group can
		// only be added; in a group it can move to another (which takes it out of this one), be added to another as well, or be taken out
		internal ContextMenuStrip BuildCharacterGroupMenu(CharacterGridItem item)
		{
			CharacterRow row = item.Row;
			int from = item.GroupIndex;
			List<int> current = this.GroupIndexesOf(row).ToList();
			ContextMenuStrip menu = new ContextMenuStrip { Name = "CharactersRowGroupMenu" };
			List<int> free = Enumerable.Range(0, this._cycleGroupNames.Count).Where(group => !current.Contains(group)).ToList();

			if (from < 0)
			{
				foreach (int group in free)
				{
					menu.Items.Add(this.NewCharacterGroupMenuItem("AddToGroupMenuItem" + group, "RowMenuAddTo", "Add to {0}", group, row, current.Concat(new[] { group })));
				}

				return menu;
			}

			foreach (int group in free)
			{
				menu.Items.Add(this.NewCharacterGroupMenuItem("MoveToGroupMenuItem" + group, "RowMenuMoveTo", "Move to {0}", group, row, current.Where(other => other != from).Concat(new[] { group })));
			}

			if (free.Count > 0)
			{
				menu.Items.Add(new ToolStripSeparator());
			}

			foreach (int group in free)
			{
				menu.Items.Add(this.NewCharacterGroupMenuItem("AlsoAddToGroupMenuItem" + group, "RowMenuAlsoAdd", "Also add to {0}", group, row, current.Concat(new[] { group })));
			}

			if (free.Count > 0)
			{
				menu.Items.Add(new ToolStripSeparator());
			}

			menu.Items.Add(this.NewCharacterGroupMenuItem("RemoveFromGroupMenuItem", "RowMenuRemove", "Remove from {0}", from, row, current.Where(other => other != from)));
			return menu;
		}

		// An item that puts the character in exactly the groups given when clicked; its text names the group
		private ToolStripMenuItem NewCharacterGroupMenuItem(string name, string key, string english, int groupIndex, CharacterRow row, IEnumerable<int> groupsAfter)
		{
			ToolStripMenuItem menuItem = new ToolStripMenuItem
			{
				Name = name,
				Text = LocalizationExtensions.Format(this.CharactersText(key, english), english, this._cycleGroupNames[groupIndex])
			};
			List<int> after = groupsAfter.OrderBy(group => group).ToList();
			menuItem.Click += (s, e) => this.ApplyCharacterGroups(row, after);
			return menuItem;
		}

		// The character is to be in exactly these groups: one request, in a grid event, and only when that differs from its groups now
		internal void ApplyCharacterGroups(CharacterRow row, IReadOnlyList<int> groups)
		{
			if (this.GroupIndexesOf(row).SequenceEqual(groups))
			{
				return;
			}

			List<int> picked = groups.ToList();
			this.InCharactersGridEvent(() => this.CharacterCycleGroupsSet?.Invoke(row.Title, picked));
		}
	}
}
