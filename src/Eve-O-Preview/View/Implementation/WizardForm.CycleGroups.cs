using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// What a line of the Cycle groups screen's list is
	public enum WizardGroupRowKind
	{
		// A group's name
		Group,
		// A character in a group, with its place in the group's cycle order
		Member,
		// The "Left out" heading, and a character in no group
		LeftOutHeading,
		LeftOut
	}

	// A line of the Cycle groups screen's list: the group it belongs to (its place in the profile's groups; -1 for Left out) and the character
	public sealed class WizardGroupRow
	{
		public WizardGroupRow(WizardGroupRowKind kind, int group, string title, string text)
		{
			this.Kind = kind;
			this.Group = group;
			this.Title = title;
			this.Text = text;
		}

		public WizardGroupRowKind Kind { get; }
		public int Group { get; }
		public string Title { get; }
		public string Text { get; }

		public override string ToString()
		{
			return this.Text;
		}
	}

	// The Cycle groups screen, after the character screen of each way and shown only while a character was brought in, typed or is open: the
	// profile's cycle groups as a list (a group's name, then its characters in cycle order), and the characters in no group under "Left out".
	// One group holds the characters brought in to start. The buttons below the list move the character picked up or down, to another group,
	// or out of every group, and add, rename and remove a group (at most WizardFlow.MaxGroups in the wizard). Each edit is reported
	// (GroupEdited) and written at once by the presenter, then the list is asked for again (GroupsRequested). A character in two groups (a
	// profile from before) shows "also in <group>" on its rows. Dragging a character is in WizardForm.CycleGroupsDrag.cs
	public sealed partial class WizardForm
	{
		private const string CharactersKeyPrefix = "MainForm.ContentTabControl.CharactersTabPage.";

		private Label _groupsIntroLabel;
		private Label _groupNameLabel;
		private WizardGroupsModel _groupsModel = new WizardGroupsModel(new List<WizardGroupModel>(), new List<string>());

		public ListBox GroupsList { get; private set; }
		public Button GroupUpButton { get; private set; }
		public Button GroupDownButton { get; private set; }
		public Button GroupMoveToButton { get; private set; }
		public Button GroupLeaveOutButton { get; private set; }
		public Button GroupNewButton { get; private set; }
		public Button GroupRenameButton { get; private set; }
		public Button GroupRemoveButton { get; private set; }
		public TextBox GroupNameBox { get; private set; }

		// The player's edit of the groups (the presenter writes it)
		public Action<WizardGroupEdit> GroupEdited { get; set; }
		// The groups as they are now; null: not known (a wizard without a presenter)
		public Func<WizardGroupsModel> GroupsRequested { get; set; }
		// The characters brought in, typed or open now: the screen is in the steps while there is one
		public Func<IReadOnlyList<string>> CharactersRequested { get; set; }
		// The Cycle keys rows to show; null: leave them as they are
		public Func<IReadOnlyList<WizardGroupKeys>> CycleKeysRequested { get; set; }

		// The line picked in the list, or null
		public WizardGroupRow SelectedGroupRow => this.GroupsList.SelectedItem as WizardGroupRow;

		private void BuildCycleGroupsScreen()
		{
			TableLayoutPanel screen = this.NewScreen(WizardScreenId.CycleGroups, "CycleGroupsScreen");
			this._groupsIntroLabel = this.NewWrappingLabel("GroupsIntroLabel");
			this.GroupsList = new ListBox
			{
				Name = "GroupsList",
				Dock = DockStyle.Fill,
				IntegralHeight = false,
				HorizontalScrollbar = true,
				Margin = new Padding(0, 0, 0, 6)
			};
			this.GroupsList.SelectedIndexChanged += (sender, e) => this.OnGroupRowPicked();
			this.WireGroupsDrag();

			this.GroupUpButton = this.NewGroupsButton("GroupUpButton");
			this.GroupDownButton = this.NewGroupsButton("GroupDownButton");
			this.GroupMoveToButton = this.NewGroupsButton("GroupMoveToButton");
			this.GroupLeaveOutButton = this.NewGroupsButton("GroupLeaveOutButton");
			this.GroupNewButton = this.NewGroupsButton("GroupNewButton");
			this.GroupRenameButton = this.NewGroupsButton("GroupRenameButton");
			this.GroupRemoveButton = this.NewGroupsButton("GroupRemoveButton");
			this._groupNameLabel = new Label { Name = "GroupNameLabel", AutoSize = true, Margin = new Padding(0, 9, 6, 0) };
			this.GroupNameBox = new TextBox { Name = "GroupNameBox", Width = this.LogicalToDeviceUnits(160), Margin = new Padding(0, 6, 6, 0), Enabled = false };

			this.GroupUpButton.Click += (sender, e) => this.EditSelected(WizardGroupAction.MoveUp);
			this.GroupDownButton.Click += (sender, e) => this.EditSelected(WizardGroupAction.MoveDown);
			this.GroupMoveToButton.Click += (sender, e) =>
			{
				ContextMenuStrip menu = this.BuildGroupMoveMenu();
				if (menu.Items.Count == 0)
				{
					menu.Dispose();
					return;
				}

				// Disposed once the click on its item has been handled, not inside the Closed event that comes with it
				menu.Closed += (menuSender, closed) => this.BeginInvoke((Action)menu.Dispose);
				menu.Show(this.GroupMoveToButton, new Point(0, this.GroupMoveToButton.Height));
			};
			this.GroupLeaveOutButton.Click += (sender, e) => this.EditSelected(WizardGroupAction.LeaveOut);
			this.GroupNewButton.Click += (sender, e) => this.AddGroup();
			this.GroupRenameButton.Click += (sender, e) => this.RenameGroup();
			this.GroupRemoveButton.Click += (sender, e) => this.RemoveGroup();

			FlowLayoutPanel moveRow = this.NewRow("GroupsMoveRow");
			moveRow.Controls.Add(this.GroupUpButton);
			moveRow.Controls.Add(this.GroupDownButton);
			moveRow.Controls.Add(this.GroupMoveToButton);
			moveRow.Controls.Add(this.GroupLeaveOutButton);
			// The group buttons are two rows: a row does not wrap inside the screen, so one row of the name box and all three buttons would run
			// past the window's edge in a language with longer words
			FlowLayoutPanel nameRow = this.NewRow("GroupsNameRow");
			nameRow.Controls.Add(this._groupNameLabel);
			nameRow.Controls.Add(this.GroupNameBox);
			nameRow.Controls.Add(this.GroupRenameButton);
			FlowLayoutPanel groupRow = this.NewRow("GroupsGroupRow");
			groupRow.Controls.Add(this.GroupNewButton);
			groupRow.Controls.Add(this.GroupRemoveButton);

			WizardForm.AddRow(screen, this._groupsIntroLabel);
			WizardForm.AddRow(screen, this.GroupsList, true);
			WizardForm.AddRow(screen, moveRow);
			WizardForm.AddRow(screen, nameRow);
			WizardForm.AddRow(screen, groupRow);
			this.BuildLaunchGroupsSection(screen);
			this.UpdateGroupButtons();
		}

		private Button NewGroupsButton(string name)
		{
			Button button = this.NewButton(name);
			button.Margin = new Padding(0, 4, 6, 4);
			return button;
		}

		// The screen is shown: the groups as the presenter has them now (it puts the characters not offered yet at the end of the first group)
		private void PrimeCycleGroups()
		{
			this.ShowGroups(this.GroupsRequested?.Invoke());
			this.ShowLaunchGroups();
		}

		// The list for the groups given, keeping the line picked when it is still there
		public void ShowGroups(WizardGroupsModel model)
		{
			this.ShowGroups(model, null);
		}

		private void ShowGroups(WizardGroupsModel model, Func<WizardGroupRow, bool> pick)
		{
			if (model == null)
			{
				return;
			}

			WizardGroupRow before = this.SelectedGroupRow;
			if (pick == null && before != null)
			{
				pick = row => (row.Kind == before.Kind) && (row.Group == before.Group) && string.Equals(row.Title, before.Title, StringComparison.Ordinal);
			}

			this._groupsModel = model;
			List<WizardGroupRow> rows = this.GroupRowsOf(model);
			this.GroupsList.BeginUpdate();
			this.GroupsList.Items.Clear();
			foreach (WizardGroupRow row in rows)
			{
				this.GroupsList.Items.Add(row);
			}

			this.GroupsList.EndUpdate();
			WizardGroupRow picked = (pick != null) ? rows.FirstOrDefault(pick) : null;
			this.GroupsList.SelectedIndex = (picked != null) ? rows.IndexOf(picked) : -1;
			this.UpdateGroupButtons();
		}

		private List<WizardGroupRow> GroupRowsOf(WizardGroupsModel model)
		{
			List<WizardGroupRow> rows = new List<WizardGroupRow>();
			for (int group = 0; group < model.Groups.Count; group++)
			{
				WizardGroupModel current = model.Groups[group];
				rows.Add(new WizardGroupRow(WizardGroupRowKind.Group, group, null, current.Name));
				for (int place = 0; place < current.Members.Count; place++)
				{
					string title = current.Members[place];
					rows.Add(new WizardGroupRow(WizardGroupRowKind.Member, group, title, "    " + (place + 1) + ". " + title + this.AlsoInText(model, group, title)));
				}
			}

			// An empty heading while a character is dragged, so a drop can take it out of every group
			if ((model.LeftOut.Count > 0) || this._dragOffersLeftOut)
			{
				rows.Add(new WizardGroupRow(WizardGroupRowKind.LeftOutHeading, -1, null, WizardForm.WizardText("GroupsLeftOut", "Left out (in no group)")));
				foreach (string title in model.LeftOut)
				{
					rows.Add(new WizardGroupRow(WizardGroupRowKind.LeftOut, -1, title, "    " + title));
				}
			}

			return rows;
		}

		// " (also in Mining, Scouts)" on a row of a character that is in more than one group; the groups other than the row's
		private string AlsoInText(WizardGroupsModel model, int group, string title)
		{
			List<string> others = new List<string>();
			for (int other = 0; other < model.Groups.Count; other++)
			{
				if ((other != group) && model.Groups[other].Members.Contains(title, StringComparer.Ordinal))
				{
					others.Add(model.Groups[other].Name);
				}
			}

			if (others.Count == 0)
			{
				return string.Empty;
			}

			const string english = "also in {0}";
			return " (" + LocalizationExtensions.Format(LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "AlsoInGroup", english), english, string.Join(", ", others)) + ")";
		}

		private void OnGroupRowPicked()
		{
			WizardGroupRow row = this.SelectedGroupRow;
			if ((row != null) && (row.Group >= 0) && (row.Group < this._groupsModel.Groups.Count))
			{
				this.GroupNameBox.Text = this._groupsModel.Groups[row.Group].Name;
			}

			this.UpdateGroupButtons();
		}

		// What the line picked can do: a character moves within its group, to another group or out of the groups; a group is renamed or removed
		private void UpdateGroupButtons()
		{
			WizardGroupRow row = this.SelectedGroupRow;
			bool member = (row != null) && (row.Kind == WizardGroupRowKind.Member);
			bool inGroup = (row != null) && (row.Group >= 0) && (row.Group < this._groupsModel.Groups.Count);
			IReadOnlyList<string> members = inGroup ? this._groupsModel.Groups[row.Group].Members : new List<string>();
			int place = member ? members.ToList().FindIndex(title => string.Equals(title, row.Title, StringComparison.Ordinal)) : -1;
			this.GroupUpButton.Enabled = member && (place > 0);
			this.GroupDownButton.Enabled = member && (place >= 0) && (place < members.Count - 1);
			this.GroupLeaveOutButton.Enabled = member;
			this.GroupMoveToButton.Enabled = this.GroupMoveTargets().Count > 0;
			this.GroupRenameButton.Enabled = inGroup;
			this.GroupRemoveButton.Enabled = inGroup;
			this.GroupNameBox.Enabled = inGroup;
			if (!inGroup)
			{
				this.GroupNameBox.Text = string.Empty;
			}
		}

		// The groups the character picked can go to: another group than its own, or from Left out any group; none when no line with a
		// character is picked
		private List<int> GroupMoveTargets()
		{
			WizardGroupRow row = this.SelectedGroupRow;
			if ((row == null) || ((row.Kind != WizardGroupRowKind.Member) && (row.Kind != WizardGroupRowKind.LeftOut)))
			{
				return new List<int>();
			}

			return Enumerable.Range(0, this._groupsModel.Groups.Count).Where(group => group != row.Group).ToList();
		}

		// Where the character picked can go (taking it out of its own group). Items are named MoveToGroupMenuItem<group> and, from Left out,
		// AddToGroupMenuItem<group>
		public ContextMenuStrip BuildGroupMoveMenu()
		{
			ContextMenuStrip menu = new ContextMenuStrip { Name = "GroupsMoveMenu" };
			WizardGroupRow row = this.SelectedGroupRow;
			bool left = (row != null) && (row.Kind == WizardGroupRowKind.LeftOut);
			string key = left ? "RowMenuAddTo" : "RowMenuMoveTo";
			string english = left ? "Add to {0}" : "Move to {0}";
			foreach (int group in this.GroupMoveTargets())
			{
				int to = group;
				string title = row.Title;
				int from = row.Group;
				ToolStripMenuItem item = new ToolStripMenuItem
				{
					Name = (left ? "AddToGroupMenuItem" : "MoveToGroupMenuItem") + group,
					Text = LocalizationExtensions.Format(LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + key, english), english, this._groupsModel.Groups[group].Name)
				};
				item.Click += (sender, e) => this.Edit(new WizardGroupEdit(WizardGroupAction.MoveToGroup, title, from, to), r => (r.Kind == WizardGroupRowKind.Member) && (r.Group == to) && (r.Title == title));
				menu.Items.Add(item);
			}

			return menu;
		}

		// Up, Down or Leave out for the character picked; it stays picked where it went
		private void EditSelected(WizardGroupAction action)
		{
			WizardGroupRow row = this.SelectedGroupRow;
			if ((row == null) || (row.Title == null))
			{
				return;
			}

			string title = row.Title;
			int group = row.Group;
			Func<WizardGroupRow, bool> pick = (action == WizardGroupAction.LeaveOut)
				? (r => (r.Kind == WizardGroupRowKind.LeftOut) && (r.Title == title))
				: (Func<WizardGroupRow, bool>)(r => (r.Kind == WizardGroupRowKind.Member) && (r.Group == group) && (r.Title == title));
			this.Edit(new WizardGroupEdit(action, title, group), pick);
		}

		private void AddGroup()
		{
			// The new group is picked, when the wizard made one (a fourth is refused, so no group has that place)
			int added = this._groupsModel.Groups.Count;
			this.Edit(new WizardGroupEdit(WizardGroupAction.NewGroup), r => (r.Kind == WizardGroupRowKind.Group) && (r.Group == added));
		}

		private void RenameGroup()
		{
			WizardGroupRow row = this.SelectedGroupRow;
			if ((row == null) || (row.Group < 0))
			{
				return;
			}

			int group = row.Group;
			this.Edit(new WizardGroupEdit(WizardGroupAction.Rename, null, group, -1, this.GroupNameBox.Text), r => (r.Kind == WizardGroupRowKind.Group) && (r.Group == group));
			// A refused name (another group has it) leaves the box with what the player typed: it shows the group's name again
			if (group < this._groupsModel.Groups.Count)
			{
				this.GroupNameBox.Text = this._groupsModel.Groups[group].Name;
			}
		}

		// Remove: a group with a key asks first (its keys go with it); its characters stay and go to Left out
		private void RemoveGroup()
		{
			WizardGroupRow row = this.SelectedGroupRow;
			if ((row == null) || (row.Group < 0) || (row.Group >= this._groupsModel.Groups.Count))
			{
				return;
			}

			WizardGroupModel group = this._groupsModel.Groups[row.Group];
			if (group.HasKeys)
			{
				const string english = "Remove the cycle group \"{0}\"? Its keys go with it; its characters stay in the profile.";
				string message = LocalizationExtensions.Format(WizardForm.WizardText("GroupsRemoveConfirm", english), english, group.Name);
				if (!this.AskConfirmation(message, WizardForm.WizardText("GroupsRemove", "Remove group"), defaultNo: true))
				{
					return;
				}
			}

			this.Edit(new WizardGroupEdit(WizardGroupAction.Remove, null, row.Group), r => false);
		}

		// Reports the edit, then lists the groups again as the presenter has them
		private void Edit(WizardGroupEdit edit, Func<WizardGroupRow, bool> pick)
		{
			this.GroupEdited?.Invoke(edit);
			this.ShowGroups(this.GroupsRequested?.Invoke(), pick);
			// A group renamed or removed changes which launch groups are offered
			this.ShowLaunchGroups();
		}

		private void RefreshCycleGroupsTexts()
		{
			this._groupsIntroLabel.Text = WizardForm.WizardText("GroupsIntro",
				"Each cycle group has its own pair of cycle keys, which take you through the group's characters in the order shown. The characters brought in start in the first group. Pick a character to move it up or down, to another group, or out of every group (under Left out).");
			this.GroupUpButton.Text = LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "CharacterMoveUpButton", "Move up");
			this.GroupDownButton.Text = LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "CharacterMoveDownButton", "Move down");
			this.GroupMoveToButton.Text = LocalizationExtensions.GetString(WizardForm.CharactersKeyPrefix + "MoveToGroupButton", "Move to group…");
			this.GroupLeaveOutButton.Text = WizardForm.WizardText("GroupsLeaveOut", "Leave out");
			this._groupNameLabel.Text = WizardForm.WizardText("GroupsNameLabel", "Group name:");
			this.GroupRenameButton.Text = WizardForm.WizardText("GroupsRename", "Rename group");
			this.GroupNewButton.Text = WizardForm.WizardText("GroupsNew", "New group");
			this.GroupRemoveButton.Text = WizardForm.WizardText("GroupsRemove", "Remove group");
			this.RefreshLaunchGroupsTexts();
			// The lines hold texts of the language ("also in", the Left out heading)
			this.ShowGroups(this._groupsModel);
		}
	}
}
