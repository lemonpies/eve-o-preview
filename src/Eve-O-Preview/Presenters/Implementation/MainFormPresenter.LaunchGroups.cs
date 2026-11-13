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
	// the EVE launcher's launch groups offered as cycle groups, on the setup wizard's Cycle groups screen and behind the Cycle groups
	// window's "Add from launcher…". The groups come from the launcher's log files, read only, through the reader the identity route uses
	// (LauncherLogReader.ReadAll), and of each "Queued client" block only its group and characterId (LaunchGroups). A character's name is
	// what EVE-O knows already (the identity store, with the names of the opt-in ESI lookup); one without a name shows as its id and is not
	// added. A group a cycle group already has the name of is not offered. A ticked group becomes a cycle group with its characters in the
	// launcher's order, and its keys by the existing rule: a wizard group gets the default pair when the wizard's Cycle keys step or its
	// close gives one (MakeWizardGroup), a window group gets it at once (GiveDefaultCycleKeys). After that it is a cycle group like any
	// other: nothing changes it by itself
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

		// Test seam as well: the window wires itself (InitWizardGroups); a test's guarded view is an IMainFormView only, so the test gives
		// its form here
		internal void WireLaunchGroups(ILaunchGroupsView view)
		{
			this._launchGroupsView = view;
			if (view == null)
			{
				return;
			}

			view.WizardLaunchGroupsRequested = this.WizardLaunchGroupOffers;
			view.WizardLaunchGroupsTaken = this.UserEdit<IReadOnlyList<LaunchGroupOffer>>(this.WizardTakeLaunchGroups);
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

		// What the player is offered: every group no cycle group has the name of, with at least one character EVE-O knows the name of (a one-member cycle group cycles nothing until a second joins it; the player is told)
		private List<LaunchGroupOffer> LaunchGroupOffers(IReadOnlyList<LaunchGroup> groups)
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
				if (this.CycleGroupNameInUse(group.Name, -1))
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

		private IReadOnlyList<LaunchGroupOffer> WizardLaunchGroupOffers()
		{
			if (this._wizardLaunchGroups == null)
			{
				this._wizardLaunchGroups = this.ReadLaunchGroups();
			}

			return this.LaunchGroupOffers(this._wizardLaunchGroups);
		}

		// The groups ticked on the wizard's screen: each a group the wizard makes (up to WizardFlow.MaxGroups, as New group), its characters
		// in the launcher's order, written at once
		private void WizardTakeLaunchGroups(IReadOnlyList<LaunchGroupOffer> picked)
		{
			foreach (LaunchGroupOffer offer in picked ?? new List<LaunchGroupOffer>())
			{
				if (this.CycleGroups.Count >= WizardFlow.MaxGroups)
				{
					string english = "The wizard makes up to {0} cycle groups. More groups can be added on the Characters page.";
					this.View.ShowMessage(MainFormPresenter.WizardText("GroupsFull", english, WizardFlow.MaxGroups));
					return;
				}

				if (this.CycleGroupNameInUse(offer.Name, -1))
				{
					this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(offer.Name));
					continue;
				}

				CycleGroupConfiguration group = this.MakeWizardGroup(offer.Name);
				if (group != null)
				{
					this.AddCycleGroupMembers(this.CycleGroups.IndexOf(group), offer.Titles.ToList());
				}
			}
		}

		// The Cycle groups window's "Add from launcher…": the groups to offer, the player's ticks, then each ticked one a cycle group with
		// its characters and the lowest free pair of F13 to F24 (the player is told which)
		private async void AddLaunchGroupsAsking()
		{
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
