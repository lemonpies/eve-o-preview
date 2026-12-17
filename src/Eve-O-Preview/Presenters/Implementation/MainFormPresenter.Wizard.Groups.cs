using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's Characters page screen ('s Cycle groups screen). the screen is the settings window's Characters page, lent to it, so a
	// group made, filled, ordered, renamed or removed there goes through the page's own presenter methods, as it does in the settings window.
	// What is the wizard's own: the characters brought in, typed or open (WizardCharacterTitles, the first group it offers), and the groups
	// found in the launcher's logs or in a profile brought in, each with a tick (MainFormPresenter.LaunchGroups.cs). A group made from a tick
	// has no keys until the player sets them. The wizard makes no group of its own
	public partial class MainFormPresenter
	{
		// The Cycle groups screen was shown in this run (it asked for the groups it offers): the Done screen lists the groups then
		private bool _wizardGroupsScreenShown;

		private void InitWizardGroups()
		{
			this.WireLaunchGroups(this.View as ILaunchGroupsView);
		}

		// A wizard session starts, or the profile changed under it: no group is the wizard's. The characters brought in or typed went
		// into the profile that was left: the Cycle groups screen does not count them for the profile brought in
		private void ResetWizardGroups()
		{
			this._wizardBroughtIn = new List<string>();
			this._wizardGroupsScreenShown = false;
			// The launcher's logs are read again when the next run's Cycle groups screen asks, and what was ticked or brought in was this
			// run's
			this._wizardLaunchGroups = null;
			this._wizardTickedLaunchGroups.Clear();
			this._wizardImportedGroups.Clear();
			this._wizardFirstGroup = null;
		}

		// The characters brought in, typed or open: the import's and the names typed (in the order they came), the clients open since the
		// wizard opened, and the clients open now, in that order: the first group the screen offers (WizardFirstGroupOffer)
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

		// A group the wizard makes from a tick, without keys. null: it was not made
		private CycleGroupConfiguration MakeWizardGroup(string name)
		{
			int before = this.CycleGroups.Count;
			this.AddCycleGroup(name);
			if (this.CycleGroups.Count <= before)
			{
				return null;
			}

			CycleGroupConfiguration group = this.CycleGroups[this.CycleGroups.Count - 1];
			this._configuration.CycleGroupSetupOffered = true;
			this._configurationStorage.Save();
			return group;
		}

		// The Done screen's lines on the groups: each group of the profile with its characters and first keys. false: the Cycle groups screen
		// was not shown, or the profile has no group, so the Cycle keys line of the first group stands
		private bool AddWizardGroupsSummary(List<string> lines)
		{
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			if (!this._wizardGroupsScreenShown || (groups.Count == 0))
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
