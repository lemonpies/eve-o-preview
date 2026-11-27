using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard's Cycle groups screen. the screen is the settings window's Characters page, lent to it, so a group made, filled,
	// ordered, renamed or removed there goes through the page's own presenter methods, as it does in the settings window. What is the
	// wizard's own: whether the screen is in the steps (WizardCharacterTitles, the group count), the groups found in the launcher's logs or
	// in a profile brought in, each with a tick (MainFormPresenter.LaunchGroups.cs), and the groups the wizard made from a tick in this run,
	// which get the default keys when they still have none on Next or as the wizard closes; a group the profile had keeps what it has. The
	// wizard makes no group of its own. The standalone "Bring characters in" screen has none of this
	public partial class MainFormPresenter
	{
		// The groups the wizard made in this run (by reference): only such a group gets the default pair, on Next or as the wizard closes
		private readonly HashSet<CycleGroupConfiguration> _wizardGroupsMade = new HashSet<CycleGroupConfiguration>();
		// The pair each of them got (the Done screen, or the message as the wizard closes, names it), in the order it was given
		private readonly List<(CycleGroupConfiguration Group, Keys Forward, Keys Backward)> _wizardGivenKeys = new List<(CycleGroupConfiguration, Keys, Keys)>();
		// The Cycle groups screen was shown in this run (it asked for the groups it offers): the Done screen lists the groups then
		private bool _wizardGroupsScreenShown;

		private void InitWizardGroups()
		{
			this.View.WizardCharactersRequested = this.WizardCharacterTitles;
			this.View.WizardGroupCountRequested = () => this.CycleGroups.Count;
			this.WireLaunchGroups(this.View as ILaunchGroupsView);
		}

		// A wizard session starts, or the profile changed under it: no group is the wizard's, nobody was told. The characters brought in or
		// typed went into the profile that was left: the Cycle groups screen does not count them for the profile brought in
		private void ResetWizardGroups()
		{
			this._wizardBroughtIn = new List<string>();
			this._wizardGroupsMade.Clear();
			this._wizardGivenKeys.Clear();
			this._wizardGroupsScreenShown = false;
			this._wizardDefaultKeysTold = false;
			// The launcher's logs are read again when the next run's Cycle groups screen asks, and what was ticked or brought in was this
			// run's
			this._wizardLaunchGroups = null;
			this._wizardTickedLaunchGroups.Clear();
			this._wizardImportedGroups.Clear();
			this._wizardFirstGroup = null;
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

		// A group the wizard makes from a tick: without keys, so Next on the Cycle groups screen (or leaving the wizard) gives it the
		// default pair while it still has none. null: it was not made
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
