using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// a new cycle group asks for its keys, or Skip. The Cycle groups window's Add and the "Set up a cycle group?" offer (CheckFirstOpenCycleGroupSetup) ask right after the name
	// (PromptCycleGroupKeys); in the setup wizard, Next on the Cycle groups screen is that answer for a group it made from a tick (WizardGroupsNext). Skip, or both boxes left empty,
	// gives the lowest free pair of F13 to F24 (CycleGroupDefaultKeys: Fx forward, Control+Fx back), and the player is told which keys the group got and that they can go on mouse
	// buttons. A key set in a box gives exactly that key. Imported and existing groups, a profile reset and the legacy CycleGroup1 to 5 entries are not touched. the Characters page's
	// New group button and a drop of characters on it ask one question for the name, the keys and Keep place (CreateCycleGroupAsking, PromptNewCycleGroup); by design its header menus'
	// "Add new group…" asks that question too. An empty name gives "Cycle group N" by the next free number, the keys are read and refused as above, and the dropped characters are the
	// group's first members in the order they were listed
	public partial class MainFormPresenter
	{
		private const string NewGroupKeysNoticeEnglish = "Cycle group \"{0}\" got {1} forward and {2} back. Most keyboards have no F13 to F24 keys: in your mouse's own software you can put these keys on mouse buttons, which then take you through the group.";
		private const string GenericCycleGroupNameEnglish = "Cycle group {0}";

		// The Cycle groups window's Add: the name, then its keys
		private async void AddCycleGroupAsking(string name)
		{
			string groupName = this.NewCycleGroupName(name);
			if (groupName == null)
			{
				return;
			}

			int loads = this._profileLoads;
			CycleGroupKeysChoice choice = this.AskNewCycleGroupKeys(groupName);
			// Another profile was loaded while the window was open: the group was asked for in a profile that is no longer the active one
			if (loads != this._profileLoads)
			{
				return;
			}

			CycleGroupConfiguration group = new CycleGroupConfiguration { Name = groupName };
			this.CycleGroups.Add(group);
			(Keys Forward, Keys Backward)? given = this.SetNewCycleGroupKeys(group, choice);
			this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
			this._configurationStorage.Save();
			this.TellDefaultCycleKeys(group, given);
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// The Characters page's New group and its header menus' "Add new group…": one question for the name, the keys and Keep place, then
		// the group with the dropped characters (none for the button and the menus) as its first members, 1 to n in the order they were
		// listed. Cancel makes no group. An empty name is the next free generic one; a taken name is refused by the question itself
		// (NewCycleGroupNameProblem), and checked again here in case the groups changed while it was open. The keys go the way of every new
		// group's (SetNewCycleGroupKeys)
		private async void CreateCycleGroupAsking(List<string> memberTitles)
		{
			int loads = this._profileLoads;
			string genericName = this.NextFreeGenericCycleGroupName();
			List<string> members = (memberTitles ?? new List<string>()).Where(title => !string.IsNullOrEmpty(title)).Distinct(StringComparer.Ordinal).ToList();
			NewCycleGroupChoice choice = this.View.PromptNewCycleGroup(genericName, members.Count, this.NewGroupEmptyKeysHint(),
				(isForward, key, otherBoxKey) => this.RefuseNewCycleGroupKey(null, isForward, key, otherBoxKey), this.NewCycleGroupNameProblem);
			// Cancelled, or another profile was loaded while the window was open: the group was asked for in a profile that is no longer the active one
			if ((choice == null) || (loads != this._profileLoads))
			{
				return;
			}

			string groupName = (choice.Name.Length == 0) ? genericName : choice.Name;
			if (this.CycleGroupNameInUse(groupName, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(groupName));
				return;
			}

			CycleGroupConfiguration group = new CycleGroupConfiguration { Name = groupName, KeepPlace = choice.KeepPlace };
			for (int i = 0; i < members.Count; i++)
			{
				group.ClientsOrder[members[i]] = i + 1;
			}

			this.CycleGroups.Add(group);
			(Keys Forward, Keys Backward)? given = this.SetNewCycleGroupKeys(group, choice.Keys);
			this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
			this._configurationStorage.Save();
			this.TellDefaultCycleKeys(group, given);
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// "Cycle group N" by the next free number: the lowest N no group is called, in any case, so a group removed
		// frees its number and no two groups share a name. Among Count + 1 candidates one is free
		private string NextFreeGenericCycleGroupName()
		{
			int number = 1;
			string name = MainFormPresenter.CharactersText("GenericCycleGroupName", MainFormPresenter.GenericCycleGroupNameEnglish, number);
			while (this.CycleGroupNameInUse(name, -1))
			{
				number++;
				name = MainFormPresenter.CharactersText("GenericCycleGroupName", MainFormPresenter.GenericCycleGroupNameEnglish, number);
			}

			return name;
		}

		// Why a name typed into the New group question can't be the group's: another group has it (HP-04). Null: it can; an empty
		// name is the generic one, which is free
		private string NewCycleGroupNameProblem(string name)
		{
			string trimmed = (name ?? string.Empty).Trim();
			return ((trimmed.Length > 0) && this.CycleGroupNameInUse(trimmed, -1)) ? MainFormPresenter.CycleGroupNameInUseText(trimmed) : null;
		}

		// What the New group question's two key boxes give when both are left empty: the lowest free default pair, or no keys
		private string NewGroupEmptyKeysHint()
		{
			(Keys Forward, Keys Backward)? pair = this.FreeDefaultCycleKeys();
			return pair.HasValue
				? MainFormPresenter.CharactersText("NewGroupEmptyKeysHint", "With both key boxes empty the group gets {0} forward and {1} back.",
					this._configuration.KeyToString(pair.Value.Forward), this._configuration.KeyToString(pair.Value.Backward))
				: MainFormPresenter.CharactersText("NewGroupEmptyKeysHintNone",
					"With both key boxes empty the group gets no keys: every pair from F13 to F24 is in use. You can set its keys later in the group's settings.");
		}

		// The window with the two boxes: it says what Skip gives, and every key pressed into a box is checked (RefuseNewCycleGroupKey)
		private CycleGroupKeysChoice AskNewCycleGroupKeys(string groupName)
		{
			(Keys Forward, Keys Backward)? pair = this.FreeDefaultCycleKeys();
			string skipHint = pair.HasValue
				? MainFormPresenter.CharactersText("NewGroupKeysSkipHint", "Skip, or OK with both boxes empty, gives the group {0} forward and {1} back.",
					this._configuration.KeyToString(pair.Value.Forward), this._configuration.KeyToString(pair.Value.Backward))
				: MainFormPresenter.CharactersText("NewGroupKeysSkipHintNone",
					"Skip, or OK with both boxes empty, leaves the group without keys: every pair from F13 to F24 is in use. You can set its keys later in the Cycle groups window.");
			return this.View.PromptCycleGroupKeys(groupName, skipHint, (isForward, key, otherBoxKey) => this.RefuseNewCycleGroupKey(groupName, isForward, key, otherBoxKey))
				?? CycleGroupKeysChoice.Skip;
		}

		// A key for a box of the new group: refused when something else holds it, as every hotkey box refuses it (RefusalOfKey: a cycle
		// group's key, a global hotkey, a character's key, a profile's switch key), or when the other box has it (named as the new group's
		// other direction). The message says what holds it. true: refused. A null groupName is a group that does not exist yet and whose
		// name is still being typed (the New group question): the other box is then "this new group", with no name in it
		private bool RefuseNewCycleGroupKey(string groupName, bool isForward, Keys key, Keys otherBoxKey)
		{
			if (key == Keys.None)
			{
				return false;
			}

			string otherBox;
			if (groupName == null)
			{
				otherBox = isForward
					? MainFormPresenter.ProfileHotkeyText("UseNewGroupBackward", "this new group, backward")
					: MainFormPresenter.ProfileHotkeyText("UseNewGroupForward", "this new group, forward");
			}
			else
			{
				otherBox = isForward
					? MainFormPresenter.ProfileHotkeyText("UseCycleBackward", "cycle group \"{0}\", backward", groupName)
					: MainFormPresenter.ProfileHotkeyText("UseCycleForward", "cycle group \"{0}\", forward", groupName);
			}

			string holder = (key == otherBoxKey)
				? MainFormPresenter.ProfileHotkeyText("InUseAs", "{0} is already used for {1}.", this._configuration.KeyToString(key), otherBox)
				: this.RefusalOfKey(null, null, key);
			if (holder == null)
			{
				return false;
			}

			this.View.ShowMessage(holder);
			return true;
		}

		// The lowest free pair of F13 to F24, a key counting as held when a hotkey box would refuse it (RefusalOfKey); null when none is free
		private (Keys Forward, Keys Backward)? FreeDefaultCycleKeys()
		{
			return CycleGroupDefaultKeys.FirstFreePair(CycleGroupDefaultKeys.Candidates().Where(key => this.RefusalOfKey(null, null, key) != null));
		}

		// The keys of a new group, which is in the list already, with none: the default pair for Skip or two empty boxes (its pair, or null
		// when no pair is free), else exactly what the boxes held, each checked again as a box checks it (null: no default was given)
		private (Keys Forward, Keys Backward)? SetNewCycleGroupKeys(CycleGroupConfiguration group, CycleGroupKeysChoice choice)
		{
			if ((choice == null) || choice.TakesDefaultKeys)
			{
				return this.GiveDefaultCycleKeys(group);
			}

			Keys forward = this.RefuseNewCycleGroupKey(group.Name, true, choice.Forward, Keys.None) ? Keys.None : choice.Forward;
			Keys backward = this.RefuseNewCycleGroupKey(group.Name, false, choice.Backward, forward) ? Keys.None : choice.Backward;
			group.ForwardHotkeys = this.CycleKeyList(forward);
			group.BackwardHotkeys = this.CycleKeyList(backward);
			return null;
		}

		// The default pair on a group, one key each way (the caller saves). Null, and the group unchanged, when no pair is free
		private (Keys Forward, Keys Backward)? GiveDefaultCycleKeys(CycleGroupConfiguration group)
		{
			(Keys Forward, Keys Backward)? pair = this.FreeDefaultCycleKeys();
			if (pair.HasValue)
			{
				group.ForwardHotkeys = this.CycleKeyList(pair.Value.Forward);
				group.BackwardHotkeys = this.CycleKeyList(pair.Value.Backward);
			}

			return pair;
		}

		private List<string> CycleKeyList(Keys key)
		{
			return (key == Keys.None) ? new List<string>() : new List<string> { this._configuration.KeyToString(key) };
		}

		// The player is told which keys a group got by itself, and that most keyboards have none of them
		private void TellDefaultCycleKeys(CycleGroupConfiguration group, (Keys Forward, Keys Backward)? given)
		{
			if (given.HasValue)
			{
				this.View.ShowMessage(this.DefaultCycleKeysNotice(group.Name, given.Value));
			}
		}

		private string DefaultCycleKeysNotice(string groupName, (Keys Forward, Keys Backward) keys)
		{
			return MainFormPresenter.CharactersText("NewGroupKeysNotice", MainFormPresenter.NewGroupKeysNoticeEnglish, groupName,
				this._configuration.KeyToString(keys.Forward), this._configuration.KeyToString(keys.Backward));
		}
	}
}
