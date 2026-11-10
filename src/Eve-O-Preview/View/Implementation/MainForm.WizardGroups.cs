using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// A launch group of the EVE launcher offered as a cycle group: its name, the characters a cycle group of it gets (those with a known
	// name, as their window titles, in cycle order), and every character seen in it as the player reads it (its name, or its id when no name
	// is known)
	public sealed class LaunchGroupOffer
	{
		public LaunchGroupOffer(string name, IReadOnlyList<string> titles, IReadOnlyList<string> labels)
		{
			this.Name = name;
			this.Titles = titles;
			this.Labels = labels;
		}

		public string Name { get; }
		public IReadOnlyList<string> Titles { get; }
		public IReadOnlyList<string> Labels { get; }

		// "Mining: Alpha Pilot, Bravo Pilot, 2100000003": the line of the tick box list
		public override string ToString()
		{
			return this.Name + ": " + string.Join(", ", this.Labels);
		}
	}

	// the offer of the launcher's launch groups, on the wizard's Cycle groups screen and behind the Cycle groups window's "Add from
	// launcher…". A view of its own beside IMainFormView, whose files the task does not change; the presenter wires it when its view is one
	// (MainFormPresenter.WireLaunchGroups). PromptLaunchGroups runs its window through ShowModalDialog (ModalDialogSeam in a test)
	public interface ILaunchGroupsView
	{
		// The Cycle groups screen asks for the launch groups to offer whenever it lists its groups
		Func<IReadOnlyList<LaunchGroupOffer>> WizardLaunchGroupsRequested { get; set; }
		// The groups ticked on that screen, to become cycle groups
		Action<IReadOnlyList<LaunchGroupOffer>> WizardLaunchGroupsTaken { get; set; }
		// The Cycle groups window's "Add from launcher…"
		Action LaunchGroupsAddRequested { get; set; }
		// The window with a tick box for each group: the groups ticked on OK, null on Cancel
		IReadOnlyList<LaunchGroupOffer> PromptLaunchGroups(IReadOnlyList<LaunchGroupOffer> offers);
	}

	// The setup wizard's Cycle groups screen and the Cycle keys rows: what the presenter answers the screens with, and the player's
	// edits it hears
	public partial class MainForm : ILaunchGroupsView
	{
		public Action<WizardGroupEdit> WizardGroupEdited { get; set; }
		public Func<WizardGroupsModel> WizardGroupsRequested { get; set; }
		public Func<IReadOnlyList<string>> WizardCharactersRequested { get; set; }
		public Func<IReadOnlyList<WizardGroupKeys>> WizardCycleKeysRequested { get; set; }
		public Func<IReadOnlyList<LaunchGroupOffer>> WizardLaunchGroupsRequested { get; set; }
		public Action<IReadOnlyList<LaunchGroupOffer>> WizardLaunchGroupsTaken { get; set; }

		private void WireWizardGroups(WizardForm wizard)
		{
			wizard.GroupEdited = edit => this.WizardGroupEdited?.Invoke(edit);
			wizard.GroupsRequested = () => this.WizardGroupsRequested?.Invoke();
			wizard.CharactersRequested = () => this.WizardCharactersRequested?.Invoke() ?? Array.Empty<string>();
			wizard.CycleKeysRequested = () => this.WizardCycleKeysRequested?.Invoke();
			wizard.LaunchGroupsRequested = () => this.WizardLaunchGroupsRequested?.Invoke() ?? Array.Empty<LaunchGroupOffer>();
			wizard.LaunchGroupsTaken = picked => this.WizardLaunchGroupsTaken?.Invoke(picked);
		}

		public void SetWizardCycleKeys(IReadOnlyList<WizardGroupKeys> keys)
		{
			this._wizard?.ShowCycleKeys(keys);
		}
	}
}
