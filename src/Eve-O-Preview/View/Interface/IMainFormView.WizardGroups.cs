using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// What the wizard's Cycle groups screen asks for. The group and the character are named by the screen's own rows: the group by its
	// place in the profile's groups, the character by its window title
	public enum WizardGroupAction
	{
		// The character moves one place earlier or later in the group
		MoveUp,
		MoveDown,
		// The character leaves Group and joins ToGroup (Group -1: it was left out, so it only joins)
		MoveToGroup,
		// The character was dragged to ToGroup (Group -1: it was left out), to the place Index among that group's other characters; Keep:
		// it stays in Group as well (Ctrl). A drag to Left out is LeaveOut
		Drop,
		// The character is in no group any more
		LeaveOut,
		NewGroup,
		// Group gets Name
		Rename,
		Remove
	}

	public readonly struct WizardGroupEdit
	{
		public WizardGroupEdit(WizardGroupAction action, string title = null, int group = -1, int toGroup = -1, string name = null, int index = 0, bool keep = false)
		{
			this.Index = index;
			this.Keep = keep;
			this.Action = action;
			this.Title = title;
			this.Group = group;
			this.ToGroup = toGroup;
			this.Name = name;
		}

		public WizardGroupAction Action { get; }
		public string Title { get; }
		public int Group { get; }
		public int ToGroup { get; }
		public string Name { get; }
		// Drop: the place among the target group's characters without the dragged one (0 first); too large: last
		public int Index { get; }
		// Drop: the character stays in the group it came from
		public bool Keep { get; }
	}

	// A cycle group as the Cycle groups screen lists it: its name, whether it has a key, and its members in cycle order
	public sealed class WizardGroupModel
	{
		public WizardGroupModel(string name, bool hasKeys, IReadOnlyList<string> members)
		{
			this.Name = name;
			this.HasKeys = hasKeys;
			this.Members = members;
		}

		public string Name { get; }
		public bool HasKeys { get; }
		public IReadOnlyList<string> Members { get; }
	}

	// Every cycle group of the profile, and the characters in none of them (the screen's "Left out" section)
	public sealed class WizardGroupsModel
	{
		public WizardGroupsModel(IReadOnlyList<WizardGroupModel> groups, IReadOnlyList<string> leftOut)
		{
			this.Groups = groups;
			this.LeftOut = leftOut;
		}

		public IReadOnlyList<WizardGroupModel> Groups { get; }
		public IReadOnlyList<string> LeftOut { get; }
	}

	// One cycle group's row on the Cycle keys screen: its name and its first keys (None: an empty box)
	public readonly struct WizardGroupKeys
	{
		public WizardGroupKeys(string name, Keys forward, Keys backward)
		{
			this.Name = name;
			this.Forward = forward;
			this.Backward = backward;
		}

		public string Name { get; }
		public Keys Forward { get; }
		public Keys Backward { get; }
	}

	public partial interface IMainFormView
	{
		// The Cycle groups screen: an edit of the player's (the presenter writes it through the cycle group methods of the Characters page)
		Action<WizardGroupEdit> WizardGroupEdited { get; set; }
		// The screen asks for its groups whenever it is shown or has been edited: the presenter first puts the characters it has not offered
		// yet at the end of the first group (making "Group 1" when the profile has none), then answers with every group and the characters left out
		Func<WizardGroupsModel> WizardGroupsRequested { get; set; }
		// The titles of the characters brought in, typed or open now (the Cycle groups screen is in the wizard's steps only while there is one)
		Func<IReadOnlyList<string>> WizardCharactersRequested { get; set; }
		// The Cycle keys screen asks for one row per cycle group of the profile (at most WizardFlow.MaxGroups) whenever it is shown
		Func<IReadOnlyList<WizardGroupKeys>> WizardCycleKeysRequested { get; set; }
		// The Cycle keys rows as they are set now (after a key was refused, or the pair was given)
		void SetWizardCycleKeys(IReadOnlyList<WizardGroupKeys> keys);
	}
}
