using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Services.Implementation;

namespace EveOPreview.Presenters
{
	// The EVE launcher's launch groups as the Import cycle groups window's launcher tab offers them (MainFormPresenter.CycleGroupsImport.cs, the
	// setup wizard's Step 3 Import… included): read from the launcher's log files, read only, through the reader the identity route uses
	// (LauncherLogReader.ReadAll), and of each "Queued client" block only its group and characterId (LaunchGroups). A character's name is what
	// EVE-O knows already (the identity store, with the names of the opt-in ESI lookup)
	public partial class MainFormPresenter
	{
		// How long one reading of the launcher's logs may take, and the largest file it reads. The reading runs on the window thread when the
		// player scans, so both are small: a file over the cap is not read for this offer (the identity route's own reading, in the background,
		// has the larger cap)
		internal static readonly TimeSpan LaunchGroupsReadLimit = TimeSpan.FromSeconds(1);
		internal const long LaunchGroupsMaxFileBytes = 8L * 1024 * 1024;
		private const string LaunchGroupsDefaultTenant = "tranquility";

		// Test seam: where the launch groups come from (null: the launcher's log files, read when asked). A test gives made-up groups
		internal Func<IReadOnlyList<LaunchGroup>> LaunchGroupsSource { get; set; }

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

		// The tenants a character's name is looked up in: Tranquility first, then every other the identity store has an account of
		private List<string> LaunchGroupTenants(LauncherIdentityStore store)
		{
			List<string> tenants = new List<string> { MainFormPresenter.LaunchGroupsDefaultTenant };
			foreach (string tenant in (store?.Accounts() ?? new List<LauncherAccountInfo>()).Select(account => account.Tenant))
			{
				if (!string.IsNullOrEmpty(tenant) && !tenants.Contains(tenant, StringComparer.OrdinalIgnoreCase))
				{
					tenants.Add(tenant);
				}
			}

			return tenants;
		}

		// A launch group character's name as EVE-O knows it (the identity store, with the names of the opt-in ESI lookup), or null
		private static string LaunchCharacterName(LauncherIdentityStore store, List<string> tenants, long id)
		{
			foreach (string tenant in tenants)
			{
				if ((store != null) && store.TryGetCharacterName(tenant, id, out string name) && !string.IsNullOrWhiteSpace(name))
				{
					return name.Trim();
				}
			}

			return null;
		}
	}
}
