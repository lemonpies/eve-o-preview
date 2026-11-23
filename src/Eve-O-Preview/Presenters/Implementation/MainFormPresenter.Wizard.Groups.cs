using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's Cycle groups screen and the Cycle keys rows. The groups are the profile's own: every edit of the screen is written at
	// once through the cycle group methods of the Characters page (AddCycleGroup, AddCycleGroupMembers, RenumberCycleGroupMembership,
	// SaveCycleGroupMembership, RenameCycleGroup, RemoveCycleGroup), and the screen asks for the groups again after each edit and whenever it
	// is shown. The groups the wizard made in this run are the ones that get the default keys when their boxes are empty; a group the profile
	// had keeps what it has. The standalone "Bring characters in" screen has none of this
	public partial class MainFormPresenter
	{
		// The groups the wizard made in this run (by reference): only such a group gets the default pair, on Next or as the wizard closes
		private readonly HashSet<CycleGroupConfiguration> _wizardGroupsMade = new HashSet<CycleGroupConfiguration>();
		// The pair each of them got (the Done screen, or the message as the wizard closes, names it), in the order it was given
		private readonly List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> _wizardGivenKeys = new List<(CycleGroupConfiguration, Keys, Keys)>();
		// The characters the Cycle groups screen has offered: placed in a group when they came, or left out by the player. A character that
		// is not in it is new: it goes to the end of the first group
		private readonly HashSet<string> _wizardGroupsOffered = new HashSet<string>(StringComparer.Ordinal);

		// The characters the profile's groups held when the screen was shown or an edit took one out, in the order they were first seen
		private readonly List<string> _wizardGroupMemberTitles = new List<string>();

		private void InitWizardGroups()
		{
			this.View.WizardGroupEdited = this.UserEdit<WizardGroupEdit>(this.WizardEditGroups);
			this.View.WizardGroupsRequested = this.WizardGroupsEnter;
			this.View.WizardCharactersRequested = this.WizardCharacterTitles;
			this.View.WizardCycleKeysRequested = this.WizardCycleKeysRows;
			this.WireLaunchGroups(this.View as ILaunchGroupsView);
		}

		// A wizard session starts, or the profile changed under it: no group is the wizard's, nothing was offered, nobody was told. The
		// characters brought in or typed went into the profile that was left: the Cycle groups screen does not offer them to the profile
		// brought in
		private void ResetWizardGroups()
		{
			this._wizardBroughtIn = new List<string>();
			this._wizardGroupsMade.Clear();
			this._wizardGivenKeys.Clear();
			this._wizardGroupsOffered.Clear();
			this._wizardGroupMemberTitles.Clear();
			this._wizardDefaultKeysTold = false;
			// The launcher's logs are read again when the next run's Cycle groups screen asks
			this._wizardLaunchGroups = null;
		}

		// The characters brought in, typed or open: the import's and the names typed (in the order they came), the clients open since the
		// wizard opened, and the clients open now, in that order. The screen is in the wizard's steps while there is one
		private IReadOnlyList<string> WizardCharacterTitles()
		{
			List<string> titles = this._wizardBroughtIn.Distinct(StringComparer.Ordinal).ToList();
			foreach (string title in this._wizardImportTitles.Concat(this.OpenClientTitles()))
			{
				if (!titles.Contains(title, StringComparer.Ordinal))
				{
					titles.Add(title);
				}
			}

			return titles;
		}

		// The screen is shown or asked again: the characters it has not offered yet join the end of the first group in the order they
		// came, and every group of the profile is listed with the characters in none
		private WizardGroupsModel WizardGroupsEnter()
		{
			this.WizardOfferNewCharacters();
			List<string> characters = this.WizardCharacterTitles().ToList();
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			this.WizardRememberMembers(groups);
			foreach (string title in this._wizardGroupMemberTitles)
			{
				if (!characters.Contains(title, StringComparer.Ordinal))
				{
					characters.Add(title);
				}
			}

			List<WizardGroupModel> models = groups.Select(group => new WizardGroupModel(group.Name, this.WizardGroupHasKeys(group), MainFormPresenter.WizardMembersOf(group))).ToList();
			HashSet<string> placed = new HashSet<string>(models.SelectMany(model => model.Members), StringComparer.Ordinal);
			return new WizardGroupsModel(models, characters.Where(title => !placed.Contains(title)).ToList());
		}

		// The members of the profile's groups are characters of the screen even when they are not open and were not brought in: one that is
		// left out, or whose group goes, still shows under Left out
		private void WizardRememberMembers(IEnumerable<CycleGroupConfiguration> groups)
		{
			foreach (CycleGroupConfiguration group in groups)
			{
				foreach (string title in MainFormPresenter.WizardMembersOf(group))
				{
					if (!this._wizardGroupMemberTitles.Contains(title, StringComparer.Ordinal))
					{
						this._wizardGroupMemberTitles.Add(title);
					}
				}
			}
		}

		private bool WizardGroupHasKeys(CycleGroupConfiguration group)
		{
			return (this.FirstHotkey(group.ForwardHotkeys) != Keys.None) || (this.FirstHotkey(group.BackwardHotkeys) != Keys.None);
		}

		// A group's members in cycle order (lowest place first)
		private static List<string> WizardMembersOf(CycleGroupConfiguration group)
		{
			return (group.ClientsOrder ?? new Dictionary<string, int>()).OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key).ToList();
		}

		private void WizardOfferNewCharacters()
		{
			List<string> fresh = this.WizardCharacterTitles().Where(title => !this._wizardGroupsOffered.Contains(title)).ToList();
			if (fresh.Count == 0)
			{
				return;
			}

			foreach (string title in fresh)
			{
				this._wizardGroupsOffered.Add(title);
			}

			// A character a group of the profile holds already stays where it is
			List<string> unplaced = fresh.Where(title => !this.CycleGroups.Any(group => (group.ClientsOrder != null) && group.ClientsOrder.ContainsKey(title))).ToList();
			if ((unplaced.Count == 0) || this.WizardLeavesGroupingToPlayer())
			{
				return;
			}

			if ((this.CycleGroups.Count == 0) && (this.MakeWizardGroup("Group 1") == null))
			{
				return;
			}

			this.AddCycleGroupMembers(0, unplaced);
		}

		// (the Decision 21): after a profile was brought in, the wizard neither makes a group nor fills one while that profile has cycle
		// groups of its own or the launcher's groups are offered on the screen: the new characters stay under Left out, for the player to
		// place or to take with a launch group. Only a profile with neither gets the one group the wizard makes. The group the wizard
		// made in this run is not the profile's, so it does not count
		private bool WizardLeavesGroupingToPlayer()
		{
			if (this._wizardImportedProfile == null)
			{
				return false;
			}

			// The screen offers the launch groups only where a view takes them (WireLaunchGroups)
			return this.CycleGroups.Any(group => !this._wizardGroupsMade.Contains(group)) || ((this._launchGroupsView != null) && (this.WizardLaunchGroupOffers().Count > 0));
		}

		// A group the wizard makes: without keys, so Next on the Cycle keys screen (or leaving the wizard) gives it the default pair. null:
		// it was not made
		private CycleGroupConfiguration MakeWizardGroup(string name)
		{
			int before = this.CycleGroups.Count;
			this.AddCycleGroup(name);
			if (this.CycleGroups.Count <= before)
			{
				return null;
			}

			CycleGroupConfiguration group = this.CycleGroups[this.CycleGroups.Count - 1];
			this._wizardGroupsMade.Add(group);
			this._configuration.CycleGroupSetupOffered = true;
			this._configurationStorage.Save();
			return group;
		}

		// An edit of the Cycle groups screen, written at once
		private void WizardEditGroups(WizardGroupEdit edit)
		{
			switch (edit.Action)
			{
				case WizardGroupAction.MoveUp:
					this.WizardMoveMember(edit.Group, edit.Title, -1);
					break;
				case WizardGroupAction.MoveDown:
					this.WizardMoveMember(edit.Group, edit.Title, 1);
					break;
				case WizardGroupAction.MoveToGroup:
					this.WizardMoveToGroup(edit.Group, edit.ToGroup, edit.Title);
					break;
				case WizardGroupAction.Drop:
					this.WizardDrop(edit);
					break;
				case WizardGroupAction.LeaveOut:
					this.WizardLeaveOut(edit.Title);
					break;
				case WizardGroupAction.NewGroup:
					this.WizardNewGroup();
					break;
				case WizardGroupAction.Rename:
					this.RenameCycleGroup(edit.Group, edit.Name);
					break;
				case WizardGroupAction.Remove:
					this.WizardRemoveGroup(edit.Group);
					break;
			}
		}

		// The character moves one place in the group's cycle order (the members take the group's places in the new order)
		private void WizardMoveMember(int index, string title, int offset)
		{
			if ((index < 0) || (index >= this.CycleGroups.Count))
			{
				return;
			}

			List<string> members = MainFormPresenter.WizardMembersOf(this.CycleGroups[index]);
			int at = members.IndexOf(title);
			int target = at + offset;
			if ((at < 0) || (target < 0) || (target >= members.Count))
			{
				return;
			}

			members[at] = members[target];
			members[target] = title;
			this.RenumberCycleGroupMembership(index, members);
		}

		// The character leaves its group and goes last in the other (from -1: it was left out, so it only joins)
		private void WizardMoveToGroup(int from, int to, string title)
		{
			if ((to < 0) || (to >= this.CycleGroups.Count) || (from == to) || string.IsNullOrEmpty(title))
			{
				return;
			}

			if ((from >= 0) && (from < this.CycleGroups.Count))
			{
				this.SaveCycleGroupMembership(from, title, false);
			}

			this.SaveCycleGroupMembership(to, title, true);
		}

		// A drag: the character joins the target group at the place given (leaving its own group unless Keep), and the members take the group's
		// places in that order (CycleGroupPositions.Reorder, through RenumberCycleGroupMembership), so typed gaps stay
		private void WizardDrop(WizardGroupEdit edit)
		{
			int count = this.CycleGroups.Count;
			if ((edit.ToGroup < 0) || (edit.ToGroup >= count) || string.IsNullOrEmpty(edit.Title))
			{
				return;
			}

			if (!edit.Keep && (edit.Group >= 0) && (edit.Group < count) && (edit.Group != edit.ToGroup))
			{
				this.SaveCycleGroupMembership(edit.Group, edit.Title, false);
			}

			CycleGroupConfiguration target = this.CycleGroups[edit.ToGroup];
			if ((target.ClientsOrder == null) || !target.ClientsOrder.ContainsKey(edit.Title))
			{
				this.SaveCycleGroupMembership(edit.ToGroup, edit.Title, true);
			}

			List<string> members = MainFormPresenter.WizardMembersOf(target);
			if (!members.Remove(edit.Title))
			{
				return;
			}

			members.Insert(Math.Min(Math.Max(edit.Index, 0), members.Count), edit.Title);
			this.RenumberCycleGroupMembership(edit.ToGroup, members);
		}

		// The character is in no group any more: it leaves every group it is in, and stays out when the screen is shown again
		private void WizardLeaveOut(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			this._wizardGroupsOffered.Add(title);
			this.WizardRememberMembers(this.CycleGroups);
			for (int index = 0; index < this.CycleGroups.Count; index++)
			{
				CycleGroupConfiguration group = this.CycleGroups[index];
				if ((group.ClientsOrder != null) && group.ClientsOrder.ContainsKey(title))
				{
					this.SaveCycleGroupMembership(index, title, false);
				}
			}
		}

		// A group named "Group <n>" with the lowest n no group has. The wizard makes up to WizardFlow.MaxGroups; one more is refused and
		// the player is told
		private void WizardNewGroup()
		{
			if (this.CycleGroups.Count >= WizardFlow.MaxGroups)
			{
				string english = "The wizard makes up to {0} cycle groups. More groups can be added on the Characters page.";
				this.View.ShowMessage(MainFormPresenter.WizardText("GroupsFull", english, WizardFlow.MaxGroups));
				return;
			}

			int number = 1;
			while (this.CycleGroupNameInUse("Group " + number, -1))
			{
				number++;
			}

			this.MakeWizardGroup("Group " + number);
		}

		// The group goes; its characters stay in the profile (in another group of theirs, else under Left out)
		private void WizardRemoveGroup(int index)
		{
			if ((index < 0) || (index >= this.CycleGroups.Count))
			{
				return;
			}

			this.WizardRememberMembers(this.CycleGroups);
			this._wizardGroupsMade.Remove(this.CycleGroups[index]);
			this.RemoveCycleGroup(index);
		}

		// The Cycle keys rows: one per group of the profile. The screen has WizardFlow.MaxGroups rows and says so when the profile has more
		private IReadOnlyList<WizardGroupKeys> WizardCycleKeysRows()
		{
			return this.CycleGroups
				.Select(group => new WizardGroupKeys(group.Name, this.FirstHotkey(group.ForwardHotkeys), this.FirstHotkey(group.BackwardHotkeys))).ToList();
		}

		private void PushWizardCycleKeys()
		{
			using (this.PushingToView())
			{
				this.View.SetWizardCycleKeys(this.WizardCycleKeysRows());
			}
		}

		// The group a Cycle keys row works on: the row's place in the profile's groups. A profile without a group has one row, and a key
		// pressed in it makes "Group 1" (a key the player emptied makes none). -1: no group there
		private int WizardKeysGroupIndex(int row, bool createIfMissing)
		{
			if ((row >= 0) && (row < this.CycleGroups.Count) && (row < WizardFlow.MaxGroups))
			{
				return row;
			}

			if ((row != 0) || (this.CycleGroups.Count > 0) || !createIfMissing)
			{
				return -1;
			}

			return (this.MakeWizardGroup("Group 1") != null) ? 0 : -1;
		}

		// The Done screen's lines on the groups: each group of the profile with its characters and first keys. false: the Cycle groups screen
		// was not shown (no character), so the Cycle keys line of the first group stands
		private bool AddWizardGroupsSummary(List<string> lines)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if ((this._wizardGroupsOffered.Count == 0) || (groups.Count == 0))
			{
				return false;
			}

			foreach (CycleGroupConfiguration group in groups)
			{
				int characters = (group.ClientsOrder != null) ? group.ClientsOrder.Count : 0;
				string forward = this._configuration.KeyToString(this.FirstHotkey(group.ForwardHotkeys));
				string back = this._configuration.KeyToString(this.FirstHotkey(group.BackwardHotkeys));
				lines.Add((groups.Count == 1)
					? MainFormPresenter.WizardText("SummaryGroup", "Cycle group: {0} characters, forward {1}, back {2}", characters, forward, back)
					: MainFormPresenter.WizardText("SummaryGroupNamed", "Cycle group {0}: {1} characters, forward {2}, back {3}", group.Name, characters, forward, back));
			}

			return true;
		}
	}
}
