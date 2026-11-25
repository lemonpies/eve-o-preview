using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Implementation.CharacterImport;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// Character import (settings GUI plan 4.7, 4.8, step 12c). The dialog opens empty; nothing is listed until the user clicks
	// Look (only when the user starts it, file names only). The setup wizard's Characters screen asks for Look itself when it is
	// first shown: the player started it by ticking the way that says it lists and looks the names up, and pressing Next. Look
	// runs the CharacterImporter (the listing seam, never a file opened) and loads the rows into a CharacterImportService on the
	// identity store, which names them from what the store knows and, while the app-wide ESI setting is on, from CCP's ESI through
	// its own scheduler (2 s pacing; ids only). The ticked, named rows go to AppSettings.ImportedCharacters (ids and tenants; the
	// names are the store's), the app settings file is saved, and the Characters page shows them (KnownCharacters.List). Ids never
	// reach a log: the service logs counts only, and the presenter one row per walk (counts, cut short, the folders not listed and
	// why).
	public partial class MainFormPresenter
	{
		// How often the lookup is asked while the dialog is open and names are missing (the scheduler paces the requests itself)
		internal static readonly TimeSpan CharacterImportTickInterval = TimeSpan.FromSeconds(1);

		// The import in progress, from Look until the dialog closes; null otherwise
		private CharacterImportService _characterImport;
		private CharacterImportResult _characterImportFound;
		private string _characterImportRoot = string.Empty;
		private CancellationTokenSource _characterImportTicks;

		// Test seams: the listing (null: the real folder walk, CharacterImporter.RealListing), the lookup (null:
		// CCP's ESI, CharacterImportService.RealLookup; both set by Program.Main only, so a test without them gets an error), the clock the
		// scheduler paces by, and a sink for the import's log lines (RealCharacterImportLog; null: not logged)
		internal ICharacterImportDirectoryListing CharacterImportListing { get; set; }
		internal ICharacterNameLookup CharacterImportLookup { get; set; }
		internal Func<DateTime> CharacterImportClock { get; set; } = () => DateTime.UtcNow;
		internal Action<string> CharacterImportLog { get; set; } = MainFormPresenter.RealCharacterImportLog;

		// The identity log, for the import's lines. Only Program.Main sets it, before the presenter is made, so a test writes no log
		// file unless it sets a sink of its own
		internal static Action<string> RealCharacterImportLog { get; set; }

		// The folder walk runs off the UI thread (security pass 4, SC3); a test seam, a field: the default
		// starts the work on the thread pool, a test runs it in place
		internal Action<Action> CharacterImportScanRunner = work => Task.Run(work);

		// A walk is on its way; its number tells a late answer (the dialog closed, or listed again) from the current one
		private bool _characterImportScanning;
		private int _characterImportScan;

		private void InitCharacterImport()
		{
			this.View.CharacterImportRequested = this.UserEdit(this.OpenCharacterImport);
			this.View.CharacterImportLookRequested = this.UserEdit(this.LookForCharacters);
			this.View.CharacterImportLookupChanged = this.UserEdit<bool>(this.EditCharacterImportLookup);
			this.View.CharacterImportTicksChanged = this.UserEdit<IReadOnlyList<ImportedCharacterEntry>>(this.SetCharacterImportTicks);
			this.View.CharacterImportNameTyped = this.UserEdit<long, string, string>(this.SetCharacterImportName);
			this.View.CharacterImportBringInRequested = this.UserEdit(this.BringInCharacters);
			this.View.CharacterImportContinueRequested = this.UserEdit(this.ContinueCharacterImport);
			this.View.CharacterImportClosed = this.EndCharacterImport;
		}

		// "Import characters…": the dialog, with nothing listed. Modal: returns when it closes. Every "Import characters…" of the settings
		// window comes here (the Start page, the Characters page and its column's button): while the game log features are refused it asks
		// first, and going back opens nothing
		private void OpenCharacterImport()
		{
			if (!this.ConfirmGameLogFeaturesBack(GameLogFeatureDoor.ImportCharacters))
			{
				return;
			}

			this.View.ShowCharacterImport(this.CharacterImportStateOf());
		}

		// Look: the file names are listed now, once, and the rows loaded; the lookup is asked at once when it is on
		private void LookForCharacters()
		{
			if (this._characterImportScanning)
			{
				return;
			}

			// The listing the importer would take itself, kept here so the walk row can say which folders it could not list
			ICharacterImportDirectoryListing listing = this.CharacterImportListing ?? CharacterImporter.RealListing?.Invoke();
			CharacterImporter importer = new CharacterImporter(listing);
			this._characterImportRoot = importer.RootDirectory;
			this._characterImportScanning = true;
			int scan = ++this._characterImportScan;
			this.View.SetCharacterImport(this.CharacterImportStateOf());
			Action<string> log = this.CharacterImportLog;
			this.CharacterImportScanRunner(() =>
			{
				CharacterImportResult found;
				string failure = null;
				try
				{
					found = importer.DiscoverCharacters();
				}
				// An exception that escapes a thread-pool thread ends EVE-O: a walk that fails lists nothing, as a folder that can't be listed does
				catch (Exception exception)
				{
					found = new CharacterImportResult(Array.Empty<DiscoveredCharacter>(), 0, 0);
					failure = exception.GetType().Name;
				}

				log?.Invoke(MainFormPresenter.DescribeCharacterImportWalk(found, (listing as CharacterImportDirectoryListing)?.NotListed, failure));

				if (this._dispatcher.CheckAccess())
				{
					this.FinishLookForCharacters(scan, found);
				}
				else
				{
					this._dispatcher.BeginInvoke(new Action(() => this.FinishLookForCharacters(scan, found)));
				}
			});
		}

		// The walk's row: what it found, whether it was cut short, the folders it could not list by the exception's type, and the
		// exception that ended it. Counts and type names only, never a path or an id: a denied or missing EVE folder and a walk that
		// failed are told from "no characters found"
		internal static string DescribeCharacterImportWalk(CharacterImportResult found, IReadOnlyDictionary<string, int> notListed, string failure)
		{
			string row = $"Import: walk listed {found.SettingsFoldersCount} settings folders, {found.TotalFilesCount} character files, {found.Count} characters"
				+ (found.Truncated ? ", cut short" : string.Empty);
			if ((notListed != null) && (notListed.Count > 0))
			{
				row += "; not listed: " + string.Join(", ", notListed.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => $"{entry.Value} {entry.Key}"));
			}
			if (failure != null)
			{
				row += "; failed: " + failure;
			}
			return row;
		}

		// The walk's answer, on the UI thread: dropped when the dialog closed since (EndCharacterImport) or the walk is not the current one
		private void FinishLookForCharacters(int scan, CharacterImportResult found)
		{
			if (!this._characterImportScanning || (scan != this._characterImportScan))
			{
				return;
			}

			this._characterImportScanning = false;
			this._characterImportFound = found;

			this.StopCharacterImportTicks();
			this._characterImport?.Stop();
			AppSettings app = this._configurationStorage.AppSettings;
			this._characterImport = new CharacterImportService(app.LauncherIdentity, this._characterImportFound, this.CharacterImportLookup,
				() => this.CharacterImportClock(), this.PostToUi, this.CharacterImportLog, this.CharacterImportLookupAllowed(app.LookUpCharacterNames));

			this.LockKnownImportRows();
			this.TickCharacterImport();
			this.ScheduleCharacterImportTick();
		}

		// The lookup's answer comes from its own thread: the service applies it on the UI thread, where the presenter lives, and
		// the panel then follows (names that arrived, a failure, nothing more to ask). An answer for an import that was closed or
		// listed again is dropped by the service (Stop) and changes nothing here
		private void PostToUi(Action action)
		{
			if (this._dispatcher.CheckAccess())
			{
				action();
				this.LockKnownImportRows();
				this.PushCharacterImport();
			}
			else
			{
				this._dispatcher.BeginInvoke(new Action(() => this.PostToUi(action)));
			}
		}

		// Open and known characters are ticked and stay so (plan 4.7: they are on the page already, nothing to decide)
		private void LockKnownImportRows()
		{
			if (this._characterImport == null)
			{
				return;
			}

			foreach (ImportCharacterRow row in this._characterImport.Rows)
			{
				CharacterImportRowStatus status = this.CharacterImportStatusOf(row);
				if ((status == CharacterImportRowStatus.OpenNow) || (status == CharacterImportRowStatus.OnThePage))
				{
					row.IsTicked = true;
				}
			}
		}

		// What is known about a found character: its client is open, it is a row of the Characters page already (a setting, the
		// launcher's names, an earlier import), it has no name yet, or it is new
		private CharacterImportRowStatus CharacterImportStatusOf(ImportCharacterRow row)
		{
			if (!row.HasName)
			{
				return CharacterImportRowStatus.NoName;
			}

			string title = KnownCharacters.TitleOfName(row.Name.Trim());
			if (this.OpenClientTitles().Contains(title, StringComparer.OrdinalIgnoreCase))
			{
				return CharacterImportRowStatus.OpenNow;
			}

			return this.KnownCharacterTitles().Contains(title, StringComparer.OrdinalIgnoreCase) ? CharacterImportRowStatus.OnThePage : CharacterImportRowStatus.New;
		}

		// The titles the Characters page lists now
		private List<string> KnownCharacterTitles()
		{
			List<string> open = this.OpenClientTitles();
			IReadOnlyList<KnownCharacter> known = (this._configuration is ThumbnailConfiguration profile)
				? KnownCharacters.List(profile, this._configurationStorage.AppSettings, open)
				: KnownCharacters.List(open, null, null, null);
			return known.Select(character => character.Title).Concat(this.AddedCharacterTitles()).ToList();
		}

		private void PushCharacterImport()
		{
			if (this._characterImport != null)
			{
				this.View.SetCharacterImport(this.CharacterImportStateOf());
			}
		}

		// Everything the panel shows, from the service and the scheduler
		private CharacterImportState CharacterImportStateOf()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			CharacterImportState state = new CharacterImportState
			{
				LookupOn = app.LookUpCharacterNames,
				RootPath = this._characterImportRoot,
				Scanning = this._characterImportScanning
			};

			CharacterImportService service = this._characterImport;
			if ((service == null) || (this._characterImportFound == null))
			{
				return state;
			}

			state.Listed = true;
			state.FileNameCount = this._characterImportFound.TotalFilesCount;
			state.FolderCount = this._characterImportFound.SettingsFoldersCount;
			state.ListTruncated = this._characterImportFound.Truncated;
			state.NamedCount = service.NamedCount;
			state.TotalCount = service.TotalCount;
			state.Rows = service.Rows.Select(row => new CharacterImportRowView(row.CharacterId, row.Tenant, row.Name, row.Discovered.SettingsProfiles, this.CharacterImportStatusOf(row), row.IsTicked)).ToList();

			// The ids ESI can be asked for: the tranquility tenant's rows without a name
			int unnamedTranquility = service.Rows.Count(row => !row.HasName && string.Equals(row.Tenant, DiscoveredCharacter.TenantTranquility, StringComparison.OrdinalIgnoreCase));
			CharacterNameLookupScheduler scheduler = service.Scheduler;
			if (!service.LookUpCharacterNames)
			{
				state.Phase = CharacterImportLookupPhase.Off;
			}
			else if (scheduler.InFlight || ((scheduler.Failures == 0) && scheduler.HasIdsToAsk))
			{
				state.Phase = CharacterImportLookupPhase.Asking;
				state.AskingCount = unnamedTranquility;
			}
			else if (scheduler.Failures > 0)
			{
				state.Phase = CharacterImportLookupPhase.Failed;
			}
			else if (unnamedTranquility > 0)
			{
				state.Phase = CharacterImportLookupPhase.NotKnown;
				state.NotKnownCount = unnamedTranquility;
			}
			else
			{
				state.Phase = CharacterImportLookupPhase.Done;
			}

			return state;
		}

		// The panel's ESI box, ticked by the player: while the game log features are refused it asks first (the panel opens only after its
		// own door asked, but the wizard's first page can refuse them again behind it). No unticks the box and saves nothing
		private void EditCharacterImportLookup(bool on)
		{
			if (on && !this._configurationStorage.AppSettings.LookUpCharacterNames && !this.ConfirmGameLogFeaturesBack(GameLogFeatureDoor.ImportCharacters))
			{
				this.View.SetCharacterImport(this.CharacterImportStateOf());
				return;
			}

			this.SaveCharacterImportLookup(on);
		}

		// The panel's ESI box: the app-wide setting, saved at once, the Login screens… window's box set to it (the view's value, set under a push, so its
		// own save path doesn't run), and the lookup asked when it went on
		private void SaveCharacterImportLookup(bool on)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			if (app.LookUpCharacterNames != on)
			{
				app.LookUpCharacterNames = on;
				this.SaveAppSettingsOrWarn();
				using (this.PushingToView())
				{
					this.View.LookUpCharacterNames = on;
				}
			}

			if (this._characterImport != null)
			{
				this._characterImport.LookUpCharacterNames = this.CharacterImportLookupAllowed(on);
				this.TickCharacterImport();
				this.ScheduleCharacterImportTick();
			}
		}

		// The import's lookup asks ESI only while its setting is on and the player has not refused the game log features
		// (AppSettings.DisableGameLogFeatures). The refusal is read here, where the import's lookup is switched, and the setting itself is
		// left as the player set it
		private bool CharacterImportLookupAllowed(bool on)
		{
			return on && !this._configurationStorage.AppSettings.DisableGameLogFeatures;
		}

		// One round of the lookup (the scheduler decides whether a request is due), then the panel follows
		internal void TickCharacterImport()
		{
			if (this._characterImport == null)
			{
				return;
			}

			this._characterImport.Tick();
			this.LockKnownImportRows();
			this.PushCharacterImport();
		}

		// While the dialog is open, the lookup is on and names are missing, the lookup is asked every CharacterImportTickInterval,
		// on the UI thread (as the preview size's delayed save is)
		private void ScheduleCharacterImportTick()
		{
			this.StopCharacterImportTicks();
			CharacterImportService service = this._characterImport;
			// Without a UI synchronization context (a presenter made on a plain thread) there is no safe place to run the tick on: the
			// lookup is then asked only when the user acts in the panel
			if ((service == null) || !service.LookUpCharacterNames || (service.NamedCount == service.TotalCount) || (SynchronizationContext.Current == null))
			{
				return;
			}

			this._characterImportTicks = new CancellationTokenSource();
			CancellationToken token = this._characterImportTicks.Token;
			_ = Task.Delay(MainFormPresenter.CharacterImportTickInterval, token).ContinueWith(task =>
			{
				if (!task.IsCanceled && !token.IsCancellationRequested && ReferenceEquals(service, this._characterImport))
				{
					this.TickCharacterImport();
					this.ScheduleCharacterImportTick();
				}
			}, TaskScheduler.FromCurrentSynchronizationContext());
		}

		private void StopCharacterImportTicks()
		{
			this._characterImportTicks?.Cancel();
			this._characterImportTicks?.Dispose();
			this._characterImportTicks = null;
		}

		// The ticks after a change in the panel: the rows named are ticked, the others not; open and known rows stay ticked
		private void SetCharacterImportTicks(IReadOnlyList<ImportedCharacterEntry> ticked)
		{
			if (this._characterImport == null)
			{
				return;
			}

			HashSet<ImportedCharacterEntry> set = new HashSet<ImportedCharacterEntry>(ticked ?? Array.Empty<ImportedCharacterEntry>());
			foreach (ImportCharacterRow row in this._characterImport.Rows)
			{
				row.IsTicked = set.Contains(new ImportedCharacterEntry(row.CharacterId, row.Tenant));
			}

			this.LockKnownImportRows();
			this.PushCharacterImport();
		}

		// A name typed for a row without one: into the identity store as a looked-up name would go (CharacterImportService.SetName)
		private void SetCharacterImportName(long id, string tenant, string name)
		{
			ImportCharacterRow row = this._characterImport?.Rows.FirstOrDefault(candidate => (candidate.CharacterId == id) && string.Equals(candidate.Tenant, tenant, StringComparison.OrdinalIgnoreCase));
			if (row == null)
			{
				return;
			}

			this._characterImport.SetName(row, name);
			this.LockKnownImportRows();
			this.PushCharacterImport();
		}

		// Bring in: refused while a ticked row has no name (the panel's button is greyed then too)
		private void BringInCharacters()
		{
			if ((this._characterImport == null) || !this._characterImport.CanBringIn)
			{
				return;
			}

			this.FinishCharacterImport();
		}

		// Continue without the rest: the ticked rows without a name are left out, and the lookup stops asking
		private void ContinueCharacterImport()
		{
			if (this._characterImport == null)
			{
				return;
			}

			foreach (ImportCharacterRow row in this._characterImport.Rows.Where(row => row.IsTicked && !row.HasName))
			{
				row.IsTicked = false;
			}

			this.FinishCharacterImport();
		}

		// The ticked, named rows go to the app-wide imported list (the names are in the store already), both saved in the app
		// settings file; the dialog closes; the Characters page shows the new rows and says how many came (plan 4.8 item 6)
		private void FinishCharacterImport()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			HashSet<ImportedCharacterEntry> before = new HashSet<ImportedCharacterEntry>(app.ImportedCharacters);
			List<string> newTitles = this._characterImport.Rows
				.Where(row => row.IsTicked && row.HasName && !before.Contains(new ImportedCharacterEntry(row.CharacterId, row.Tenant)))
				.Select(row => KnownCharacters.TitleOfName(row.Name.Trim()))
				.OrderBy(title => title, StringComparer.CurrentCultureIgnoreCase)
				.ToList();
			// The ticked, named rows in the import's order: what the setup wizard's screen 3 offers as one cycle group
			List<string> tickedTitles = this._characterImport.Rows
				.Where(row => row.IsTicked && row.HasName)
				.Select(row => KnownCharacters.TitleOfName(row.Name.Trim()))
				.ToList();

			if (!this._characterImport.BringIn(app))
			{
				return;
			}

			int added = app.ImportedCharacters.Count - before.Count;
			this.StopCharacterImportTicks();
			this._characterImport.Stop();
			// The imported list and the names the store learned: one save of the app settings file
			this.SaveAppSettingsOrWarn();
			this.View.CloseCharacterImport();
			this.PushCharactersToView();
			if (this._wizardOpen)
			{
				// The panel is the wizard's screen 2: the Characters page is not shown behind it
				this.WizardImported(tickedTitles);
			}
			else if (added > 0)
			{
				this.View.ShowCharactersImported(added, newTitles.FirstOrDefault());
				this.CheckFirstOpenCycleGroupSetup();
			}
		}

		// The dialog closed, any way: a lookup on its way is dropped, nothing more is asked
		private void EndCharacterImport()
		{
			this.StopCharacterImportTicks();
			this._characterImport?.Stop();
			this._characterImport = null;
			this._characterImportFound = null;
			// A walk still on its way is dropped when it answers
			this._characterImportScanning = false;
			this._characterImportScan++;
		}
	}
}
