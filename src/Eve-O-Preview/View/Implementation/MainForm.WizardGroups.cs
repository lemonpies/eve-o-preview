using System;
using System.Collections.Generic;

namespace EveOPreview.View
{
	// The setup wizard's Cycle groups screen and the Cycle keys rows: what the presenter answers the screens with, and the player's
	// edits it hears
	public partial class MainForm
	{
		public Action<WizardGroupEdit> WizardGroupEdited { get; set; }
		public Func<WizardGroupsModel> WizardGroupsRequested { get; set; }
		public Func<IReadOnlyList<string>> WizardCharactersRequested { get; set; }
		public Func<IReadOnlyList<WizardGroupKeys>> WizardCycleKeysRequested { get; set; }

		private void WireWizardGroups(WizardForm wizard)
		{
			wizard.GroupEdited = edit => this.WizardGroupEdited?.Invoke(edit);
			wizard.GroupsRequested = () => this.WizardGroupsRequested?.Invoke();
			wizard.CharactersRequested = () => this.WizardCharactersRequested?.Invoke() ?? Array.Empty<string>();
			wizard.CycleKeysRequested = () => this.WizardCycleKeysRequested?.Invoke();
		}

		public void SetWizardCycleKeys(IReadOnlyList<WizardGroupKeys> keys)
		{
			this._wizard?.ShowCycleKeys(keys);
		}
	}
}
