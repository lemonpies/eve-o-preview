using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// the EVE launcher's launch groups offered as cycle groups, on the setup wizard's Characters page screen and behind the Cycle groups window's "Add from launcher…" and the Characters page's Import
	// launch groups. The groups come from the launcher's log files, read only, through the reader the identity route uses (LauncherLogReader.ReadAll), and of each "Queued client" block only its group
	// and characterId (LaunchGroups). A character's name is what EVE-O knows already (the identity store, with the names of the opt-in ESI lookup); one without a name shows as its id and is not added.
	// A group a cycle group already has the name of is not offered. A ticked group becomes a cycle group with its characters in the launcher's order, and its keys by the existing rule: a wizard group
	// gets the default pair when Next on the wizard's Cycle groups screen or its close gives one (MakeWizardGroup), a window group gets it at once (GiveDefaultCycleKeys). After that it is a cycle
	// group like any other: nothing changes it by itself. (the wizard spec of 2026-11-21, items 5 and 6): on the wizard's screen a tick makes the group and taking it off removes the group the tick
	// made, and the cycle groups of a profile brought in are offered the same way, ticked as they came in
	public partial class MainFormPresenter
	{
		// How long one reading of the launcher's logs may take, and the largest file it reads. The reading runs on the window thread when the
		// player opens the screen or the window, so both are small: a file over the cap is not read for this offer (the identity route's
		// own reading, in the background, has the larger cap)
		internal static readonly TimeSpan LaunchGroupsReadLimit = TimeSpan.FromSeconds(1);
		internal const long LaunchGroupsMaxFileBytes = 8L * 1024 * 1024;
		private const string LaunchGroupsDefaultTenant = "tranquility";

		// Test seam: where the launch groups come from (null: the launcher's log files, read when asked). A test gives made-up groups
		internal Func<IReadOnlyList<LaunchGroup>> LaunchGroupsSource { get; set; }

		private ILaunchGroupsView _launchGroupsView;
		// The groups read for this wizard run: its Cycle groups screen asks again after every edit
		private IReadOnlyList<LaunchGroup> _wizardLaunchGroups;
		// The cycle group each launch group's tick made in this wizard run (by the launch group's name); the tick shows while it is a group
		private readonly Dictionary<string, CycleGroupConfiguration> _wizardTickedLaunchGroups = new Dictionary<string, CycleGroupConfiguration>(StringComparer.Ordinal);
		// The cycle groups of the profile brought in, as it came in (by reference): each is offered with a tick that takes it out and puts
		// it back
		private readonly List<CycleGroupConfiguration> _wizardImportedGroups = new List<CycleGroupConfiguration>();
		// The group the first-group offer's tick made in this wizard run (null: none)
		private CycleGroupConfiguration _wizardFirstGroup;

		// Test seam as well: the window wires itself (InitWizardGroups); a test's guarded view is an IMainFormView only, so the test gives
		// its form here
		internal void WireLaunchGroups(ILaunchGroupsView view)
		{
			this._launchGroupsView = view;
			if (view == null)
			{
				return;
			}

			view.WizardFoundGroupsRequested = this.WizardFoundGroupOffers;
			view.WizardFoundGroupTicked = this.UserEdit<LaunchGroupOffer, bool>(this.WizardTickFoundGroup);
			view.LaunchGroupsAddRequested = this.UserEdit(this.AddLaunchGroupsAsking);
		}

		private IReadOnlyList<LaunchGroup> ReadLaunchGroups()
		{
			if (this.LaunchGroupsSource != null)
			{
				return this.LaunchGroupsSource();
			}

			LauncherBackfill read = new LauncherLogReader(LauncherLogReader.DefaultFolder())
				.ReadAll(MainFormPresenter.LaunchGroupsMaxFileBytes, MainFormPresenter.LaunchGroupsReadLimit, () => DateTime.UtcNow);
			return LaunchGroups.Build(read.Files.SelectMany(file => file.Queued));
		}

		// What the player is offered: every group no cycle group has the name of, with at least one character EVE-O knows the name of (a one-member cycle group cycles nothing until a second joins it; the player is told).
		// offerTaken: a group whose name a cycle group has is offered too (the wizard's tick made that group)
		private List<LaunchGroupOffer> LaunchGroupOffers(IReadOnlyList<LaunchGroup> groups, bool offerTaken = false)
		{
			LauncherIdentityStore store = this._configurationStorage.AppSettings?.LauncherIdentity;
			List<string> tenants = new List<string> { MainFormPresenter.LaunchGroupsDefaultTenant };
			foreach (string tenant in (store?.Accounts() ?? new List<LauncherAccountInfo>()).Select(account => account.Tenant))
			{
				if (!string.IsNullOrEmpty(tenant) && !tenants.Contains(tenant, StringComparer.OrdinalIgnoreCase))
				{
					tenants.Add(tenant);
				}
			}

			List<LaunchGroupOffer> offers = new List<LaunchGroupOffer>();
			foreach (LaunchGroup group in groups ?? new List<LaunchGroup>())
			{
				if (!offerTaken && this.CycleGroupNameInUse(group.Name, -1))
				{
					continue;
				}

				List<string> titles = new List<string>();
				List<string> labels = new List<string>();
				foreach (long id in group.CharacterIds)
				{
					string name = null;
					foreach (string tenant in tenants)
					{
						if ((store != null) && store.TryGetCharacterName(tenant, id, out name))
						{
							break;
						}
					}

					string title = string.IsNullOrWhiteSpace(name) ? null : KnownCharacters.TitleOfName(name.Trim());
					if (title == null)
					{
						labels.Add(id.ToString(CultureInfo.InvariantCulture));
					}
					else if (!titles.Contains(title, StringComparer.Ordinal))
					{
						titles.Add(title);
						labels.Add(name.Trim());
					}
				}

				if (titles.Count >= 1)
				{
					offers.Add(new LaunchGroupOffer(group.Name, titles, labels));
				}
			}

			return offers;
		}

		// The profile brought in is the active one now: its cycle groups are the ones its ticks offer
		private void WizardNoteImportedGroups()
		{
			this._wizardImportedGroups.Clear();
			this._wizardImportedGroups.AddRange(this.CycleGroups);
		}

		// What the wizard's Characters page screen offers, asked whenever it lists them: the groups of the profile brought in, ticked while
		// each is a cycle group of the profile, then the launch groups, ticked while the group a tick made is one, the others as
		// LaunchGroupOffers leaves them. the screen is always in the steps, so while the game log features are refused the launcher's logs
		// are not read for this list at all (the page's Import launch groups asks first, AddLaunchGroupsAsking)
		private IReadOnlyList<LaunchGroupOffer> WizardFoundGroupOffers()
		{
			this._wizardGroupsScreenShown = true;
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			List<LaunchGroupOffer> offers = this._wizardImportedGroups.Select(group =>
			{
				List<string> titles = MainFormPresenter.MembersInOrder(group);
				return new LaunchGroupOffer(group.Name, titles, titles.Select(KnownCharacters.NameOfTitle).ToList(), LaunchGroupSource.BroughtIn, groups.Contains(group));
			}).ToList();

			if (this._launchGroupsView == null)
			{
				return offers;
			}

			if (!this._configurationStorage.AppSettings.DisableGameLogFeatures)
			{
				this.AddWizardLaunchGroupOffers(offers, groups);
			}

			LaunchGroupOffer first = this.WizardFirstGroupOffer(groups);
			if (first != null)
			{
				offers.Add(first);
			}

			return offers;
		}

		// The launch groups of the launcher's logs, read once in a wizard run, after the offers there are
		private void AddWizardLaunchGroupOffers(List<LaunchGroupOffer> offers, List<CycleGroupConfiguration> groups)
		{
			if (this._wizardLaunchGroups == null)
			{
				this._wizardLaunchGroups = this.ReadLaunchGroups();
			}

			// In the launcher's order whatever a group's tick, so a tick never moves a row under the player's next click
			HashSet<string> imported = new HashSet<string>(offers.Select(offer => offer.Name), StringComparer.OrdinalIgnoreCase);
			foreach (LaunchGroup launch in this._wizardLaunchGroups)
			{
				if (this._wizardTickedLaunchGroups.TryGetValue(launch.Name, out CycleGroupConfiguration made) && groups.Contains(made))
				{
					// A tick made it: offered ticked, with the characters it came with, whatever the group was called since
					LaunchGroupOffer offer = this.LaunchGroupOffers(new[] { launch }, offerTaken: true).FirstOrDefault();
					if (offer != null)
					{
						offers.Add(new LaunchGroupOffer(offer.Name, offer.Titles, offer.Labels, LaunchGroupSource.Launcher, true));
					}
				}
				else if (!imported.Contains(launch.Name))
				{
					offers.AddRange(this.LaunchGroupOffers(new[] { launch }));
				}
			}
		}

		// The first group the wizard offers (the brief's "the first group it offers to make"): the characters brought in, typed or open, as
		// one group, while the profile has no group; unticked until the player ticks it. It stays offered, ticked, while the group its tick
		// made is a cycle group. Last in the list, so it going away after another group's tick moves no row above it
		private LaunchGroupOffer WizardFirstGroupOffer(List<CycleGroupConfiguration> groups)
		{
			List<string> titles = this.WizardCharacterTitles().ToList();
			if (titles.Count == 0)
			{
				return null;
			}

			string name = MainFormPresenter.CharactersText("CycleGroupDefaultName", "Group 1");
			if ((this._wizardFirstGroup != null) && groups.Contains(this._wizardFirstGroup))
			{
				return new LaunchGroupOffer(this._wizardFirstGroup.Name, MainFormPresenter.MembersInOrder(this._wizardFirstGroup),
					MainFormPresenter.MembersInOrder(this._wizardFirstGroup).Select(KnownCharacters.NameOfTitle).ToList(), LaunchGroupSource.FirstGroup, true);
			}

			return (groups.Count == 0)
				? new LaunchGroupOffer(name, titles, titles.Select(KnownCharacters.NameOfTitle).ToList(), LaunchGroupSource.FirstGroup)
				: null;
		}

		// A group's members in cycle order (lowest place first)
		private static List<string> MembersInOrder(CycleGroupConfiguration group)
		{
			return (group.ClientsOrder ?? new Dictionary<string, int>()).OrderBy(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key).ToList();
		}

		// A tick set or taken off on the wizard's screen, written at once. A launch group: a group the wizard makes, its characters in the
		// launcher's order (a name another group has is refused and said), or, untick, the group that tick made goes. A group of the profile
		// brought in: it goes, or comes back as it was
		private void WizardTickFoundGroup(LaunchGroupOffer offer, bool ticked)
		{
			if (offer == null)
			{
				return;
			}

			if (offer.Source == LaunchGroupSource.BroughtIn)
			{
				this.WizardTickImportedGroup(offer.Name, ticked);
				return;
			}

			bool first = offer.Source == LaunchGroupSource.FirstGroup;
			CycleGroupConfiguration made = null;
			if (first)
			{
				made = this._wizardFirstGroup;
			}
			else
			{
				this._wizardTickedLaunchGroups.TryGetValue(offer.Name, out made);
			}

			int index = (made != null) ? this.CycleGroups.IndexOf(made) : -1;
			if (!ticked)
			{
				if (first)
				{
					this._wizardFirstGroup = null;
				}
				else
				{
					this._wizardTickedLaunchGroups.Remove(offer.Name);
				}

				if (index >= 0)
				{
					this._wizardGroupsMade.Remove(made);
					this.RemoveCycleGroup(index);
				}

				return;
			}

			if (index >= 0)
			{
				return;
			}

			if (this.CycleGroupNameInUse(offer.Name, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(offer.Name));
				return;
			}

			CycleGroupConfiguration group = this.MakeWizardGroup(offer.Name);
			if (group != null)
			{
				if (first)
				{
					this._wizardFirstGroup = group;
				}
				else
				{
					this._wizardTickedLaunchGroups[offer.Name] = group;
				}

				this.AddCycleGroupMembers(this.CycleGroups.IndexOf(group), offer.Titles.ToList());
			}
		}

		private async void WizardTickImportedGroup(string name, bool ticked)
		{
			CycleGroupConfiguration group = this._wizardImportedGroups.FirstOrDefault(found => string.Equals(found.Name, name, StringComparison.Ordinal));
			if (group == null)
			{
				return;
			}

			int index = this.CycleGroups.IndexOf(group);
			if (!ticked)
			{
				if (index >= 0)
				{
					this.RemoveCycleGroup(index);
				}

				return;
			}

			if (index >= 0)
			{
				return;
			}

			if (this.CycleGroupNameInUse(group.Name, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(group.Name));
				return;
			}

			// Back in its place among the groups it came with (a group made since stays after them)
			int place = this._wizardImportedGroups.Take(this._wizardImportedGroups.IndexOf(group)).Count(this.CycleGroups.Contains);
			this.NoteCycleGroups(MainFormPresenter.CycleGroupsChangedElsewhere);
			this.CycleGroups.Insert(place, group);
			this.NoteCycleGroups("wizard: group brought in again");
			this._selectedCycleGroupIndex = place;
			this._configurationStorage.Save();
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}

		// The Cycle groups window's "Add from launcher…" and the Characters page's Import launch groups (one path): the groups to offer, the
		// player's ticks, then each ticked one a cycle group with its characters and the lowest free pair of F13 to F24 (the player is told
		// which). the launcher's logs are among the game log features the wizard's first page refuses, so while they are refused it asks first
		// (naming the button); yes lifts the refusal and reads them, no reads nothing
		private async void AddLaunchGroupsAsking()
		{
			if (!this.ConfirmGameLogFeaturesBack(() => this._launchGroupsView?.PromptLaunchGroupsGameLogFeaturesBack() ?? false))
			{
				return;
			}

			List<LaunchGroupOffer> offers = this.LaunchGroupOffers(this.ReadLaunchGroups());
			if (offers.Count == 0)
			{
				this.View.ShowMessage(MainFormPresenter.CharactersText("LaunchGroupsNone",
					"The EVE launcher's logs show no launch group to add: none was found, each is a cycle group already, or EVE-O knows none of its characters by name."));
				return;
			}

			int loads = this._profileLoads;
			IReadOnlyList<LaunchGroupOffer> picked = this._launchGroupsView?.PromptLaunchGroups(offers);
			// Another profile was loaded while the window was open: the groups were picked for a profile that is no longer the active one
			if ((picked == null) || (picked.Count == 0) || (loads != this._profileLoads))
			{
				return;
			}

			List<string> notices = new List<string>();
			bool added = false;
			foreach (LaunchGroupOffer offer in picked)
			{
				if (this.CycleGroupNameInUse(offer.Name, -1))
				{
					this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(offer.Name));
					continue;
				}

				CycleGroupConfiguration group = new CycleGroupConfiguration { Name = offer.Name };
				if (group.ClientsOrder == null)
				{
					group.ClientsOrder = new Dictionary<string, int>();
				}

				foreach (string title in offer.Titles)
				{
					MainFormPresenter.AddCycleGroupMember(group, title);
				}

				this.CycleGroups.Add(group);
				(Keys Forward, Keys Backward)? given = this.GiveDefaultCycleKeys(group);
				if (given.HasValue)
				{
					notices.Add(this.DefaultCycleKeysNotice(group.Name, given.Value));
				}

				this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
				added = true;
			}

			if (!added)
			{
				return;
			}

			this._configurationStorage.Save();
			if (notices.Count > 0)
			{
				this.View.ShowMessage(string.Join(Environment.NewLine + Environment.NewLine, notices));
			}

			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();
		}
	}
}
