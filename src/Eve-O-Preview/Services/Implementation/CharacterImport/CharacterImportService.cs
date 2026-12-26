using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	/// <summary>
	/// Non-UI character import service (step 12b).
	/// Coordinates character identity resolution and persistence between discovered rows,
	/// the identity store, ESI name lookup, and app settings.
	/// The rows are named in a staging store that starts with the names the live one knows; the live store only learns
	/// the rows that are brought in (BringIn), so a scan that is closed, or a row left unticked, leaves nothing in the app settings.
	/// </summary>
	public sealed class CharacterImportService
	{
		private readonly LauncherIdentityStore _live;
		private readonly LauncherIdentityStore _staging;
		private readonly ICharacterNameLookup _lookup;
		private readonly Func<DateTime> _utcNow;
		private readonly Action<Action> _postToUi;
		private readonly Action<string> _log;
		private readonly List<ImportCharacterRow> _rows = new List<ImportCharacterRow>();
		private readonly CharacterNameLookupScheduler _scheduler;
		private bool _lookUpCharacterNames;
		private bool _stopped;

		// CCP's ESI name lookup, for a service made without a lookup of its own. Only Program.Main sets it, as EVE-O starts; a test
		// process never runs Main, so a test that forgets its fake gets an error and never reaches the network
		internal static Func<ICharacterNameLookup> RealLookup { get; set; }

		public CharacterImportService(
			LauncherIdentityStore live,
			IEnumerable<DiscoveredCharacter> discoveredCharacters = null,
			ICharacterNameLookup lookup = null,
			Func<DateTime> utcNow = null,
			Action<Action> postToUi = null,
			Action<string> log = null,
			bool lookUpCharacterNames = false,
			Func<bool> otherLookupInFlight = null)
		{
			this._live = live ?? throw new ArgumentNullException(nameof(live));
			this._staging = live.NamesOnly();
			this._lookup = lookup ?? CharacterImportService.RealLookup?.Invoke()
				?? throw new InvalidOperationException("No name lookup: EVE-O's start provides CCP's ESI, a test passes its own");
			this._utcNow = utcNow ?? (() => DateTime.UtcNow);
			this._postToUi = postToUi ?? (action => action());
			this._log = log;
			this._lookUpCharacterNames = lookUpCharacterNames;

			Action<Action> wrappedPostToUi = action =>
			{
				this._postToUi(() =>
				{
					action();
					this.SyncNamesFromStore();
				});
			};

			// otherLookupInFlight: a request of another lookup is on its way (the launch route's, or an import's closed since). This one
			// waits for its answer, which may name the same ids: they are never asked for twice at a time
			this._scheduler = new CharacterNameLookupScheduler(
				this._staging,
				this._lookup,
				this._utcNow,
				wrappedPostToUi,
				(eventName, detail) => this._log?.Invoke($"{eventName}: {detail}"),
				() => this.NameLookupAllowed && ((otherLookupInFlight == null) || !otherLookupInFlight()),
				TimeSpan.FromSeconds(2));

			if (discoveredCharacters != null)
			{
				this.Load(discoveredCharacters);
			}
		}

		public IReadOnlyList<ImportCharacterRow> Rows => this._rows;

		public bool NameLookupAllowed
		{
			get => this._lookUpCharacterNames;
			set => this._lookUpCharacterNames = value;
		}

		public bool IsStopped => this._stopped;

		public CharacterNameLookupScheduler Scheduler => this._scheduler;

		public int NamedCount => this._rows.Count(r => r.HasName);

		public int TotalCount => this._rows.Count;

		public string ProgressText => $"{this.NamedCount} of {this.TotalCount} named";

		public event Action<int, int> ProgressChanged;

		public void Load(IEnumerable<DiscoveredCharacter> discoveredCharacters)
		{
			this._rows.Clear();
			if (discoveredCharacters == null)
			{
				return;
			}

			var tranquilityIds = new List<long>();
			var unknownTenantIds = new Dictionary<string, List<long>>(StringComparer.OrdinalIgnoreCase);

			// Two server folders of one server can hold the same character: one row per server and id, naming both folders' settings
			var rowAt = new Dictionary<(string Tenant, long Id), int>();

			foreach (DiscoveredCharacter discovered in discoveredCharacters)
			{
				if ((discovered == null) || (discovered.CharacterId <= 1))
				{
					continue;
				}

				bool tranquility = string.Equals(discovered.Tenant, DiscoveredCharacter.TenantTranquility, StringComparison.OrdinalIgnoreCase);
				string effectiveTenant = tranquility ? DiscoveredCharacter.TenantTranquility : CharacterImportService.ExtractTenant(discovered.ServerFolder);
				(string, long) identity = ((effectiveTenant ?? string.Empty).ToUpperInvariant(), discovered.CharacterId);
				if (rowAt.TryGetValue(identity, out int at))
				{
					ImportCharacterRow first = this._rows[at];
					var joined = new DiscoveredCharacter(first.ServerFolder, first.Discovered.Tenant, first.CharacterId,
						first.Discovered.SettingsProfiles.Union(discovered.SettingsProfiles, StringComparer.OrdinalIgnoreCase).ToList());
					this._rows[at] = new ImportCharacterRow(joined, first.Tenant, first.Name);
					continue;
				}

				rowAt[identity] = this._rows.Count;
				if (tranquility)
				{
					tranquilityIds.Add(discovered.CharacterId);
				}
				else
				{
					if (!string.IsNullOrWhiteSpace(effectiveTenant))
					{
						if (!unknownTenantIds.TryGetValue(effectiveTenant, out List<long> ids))
						{
							ids = new List<long>();
							unknownTenantIds[effectiveTenant] = ids;
						}

						ids.Add(discovered.CharacterId);
					}
				}

				string name = null;
				if (!string.IsNullOrWhiteSpace(effectiveTenant) && this._staging.TryGetCharacterName(effectiveTenant, discovered.CharacterId, out string existingName))
				{
					name = existingName;
				}

				var row = new ImportCharacterRow(discovered, effectiveTenant, name);
				this._rows.Add(row);
			}

			if (tranquilityIds.Count > 0)
			{
				this._staging.AddUnnamed(DiscoveredCharacter.TenantTranquility, tranquilityIds);
			}

			foreach (KeyValuePair<string, List<long>> pair in unknownTenantIds)
			{
				this._staging.AddUnnamed(pair.Key, pair.Value);
			}

			this.SyncNamesFromStore();
			this._log?.Invoke($"Import: loaded {this._rows.Count} characters ({this.NamedCount} named)");
		}

		public static string ExtractTenant(string serverFolder)
		{
			if (string.IsNullOrWhiteSpace(serverFolder))
			{
				return null;
			}

			string trimmed = serverFolder.Trim();
			int lastUnderscore = trimmed.LastIndexOf('_');
			if ((lastUnderscore >= 0) && (lastUnderscore < trimmed.Length - 1))
			{
				return trimmed.Substring(lastUnderscore + 1);
			}

			return trimmed;
		}

		public void Tick()
		{
			if (this._stopped)
			{
				return;
			}

			// First the names the live store learned since (a client's title, the launch route's own lookup): they are not asked for again
			this.SyncNamesFromStore();
			if (this.NameLookupAllowed)
			{
				this._scheduler.Tick();
			}

			this.SyncNamesFromStore();
		}

		public void Stop()
		{
			this._stopped = true;
			this._scheduler.Stop();
			this._log?.Invoke("Import: name lookup stopped");
		}

		public bool SetName(ImportCharacterRow row, string name)
		{
			if ((row == null) || string.IsNullOrWhiteSpace(row.Tenant))
			{
				return false;
			}

			if (!LauncherIdentityStore.IsUsableName(name))
			{
				return false;
			}

			string trimmedName = name.Trim();
			if (!this._staging.LearnLookedUpName(row.Tenant, row.CharacterId, trimmedName, this._utcNow().Date))
			{
				return false;
			}

			row.Name = trimmedName;
			this.OnProgressChanged();
			return true;
		}

		public void SyncNamesFromStore()
		{
			bool changed = false;
			foreach (ImportCharacterRow row in this._rows)
			{
				if (!row.HasName && !string.IsNullOrWhiteSpace(row.Tenant))
				{
					if (this._staging.TryGetCharacterName(row.Tenant, row.CharacterId, out string name))
					{
						row.Name = name;
						changed = true;
					}
					else if (this._live.TryGetCharacterName(row.Tenant, row.CharacterId, out string learned))
					{
						this._staging.LearnLookedUpName(row.Tenant, row.CharacterId, learned, this._utcNow().Date);
						row.Name = learned;
						changed = true;
					}
				}
			}

			if (changed)
			{
				this.OnProgressChanged();
			}
		}

		public bool CanBringIn => !this._rows.Any(row => row.IsTicked && !row.HasName);

		public bool BringIn(AppSettings settings)
		{
			ArgumentNullException.ThrowIfNull(settings);

			if (!this.CanBringIn)
			{
				return false;
			}

			int count = 0;
			foreach (ImportCharacterRow row in this._rows.Where(r => r.IsTicked && r.HasName))
			{
				// The one place the live store learns of a scan. It refuses a name another id was given since the scan (names are unique in
				// EVE): the row then has no name of its own there, and an imported id without a name is no row of the Characters page
				if (!this._live.TryGetCharacterName(row.Tenant, row.CharacterId, out string _)
					&& !this._live.LearnLookedUpName(row.Tenant, row.CharacterId, row.Name, this._utcNow().Date))
				{
					continue;
				}

				if (settings.AddImportedCharacter(row.CharacterId, row.Tenant))
				{
					count++;
				}
			}

			this._log?.Invoke($"Import: brought in {count} characters");
			return true;
		}

		private void OnProgressChanged()
		{
			this.ProgressChanged?.Invoke(this.NamedCount, this.TotalCount);
		}
	}
}
