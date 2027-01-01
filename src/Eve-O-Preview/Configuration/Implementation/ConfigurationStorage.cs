using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace EveOPreview.Configuration.Implementation
{
	// Dispose releases the watcher and its timer. Nothing disposes the container, so in EVE-O they last as long as the process.
	sealed partial class ConfigurationStorage : IConfigurationStorage, IDisposable
	{
		internal const string CONFIG_FOLDER_NAME = "EVE-BridgeView";
		internal const string PROFILES_FOLDER_NAME = "Profiles";
		internal const string PROFILE_FILE_EXTENSION = ".json";
		private const string DEFAULT_PROFILE_NAME = "Default";
		internal const string ACTIVE_PROFILE_POINTER_NAME = "EVE-O-Preview.active-profile";
		// The profile hotkeys (ProfileHotkeyMap), next to the pointer. Not a .json name: that would list it as a profile
		internal const string PROFILE_HOTKEYS_NAME = "EVE-O-Preview.profile-hotkeys";
		// The restart record (ClientRecord), next to it, by the same rule: not a .json name
		private const string CLIENT_RECORD_NAME = "EVE-O-Preview.client-record";
		// The settings for the whole of EVE-O (AppSettings), next to it, by the same rule: not a .json name
		private const string APP_SETTINGS_NAME = "EVE-O-Preview.app-settings";
		private const string LEGACY_CONFIG_FILE_NAME = "EVE-O-Preview.json";
		private const int DEBOUNCE_MS = 400;
		private const int MID_WRITE_RETRY_MS = 200;

		private static readonly DefaultContractResolver ProfileContractResolver = new DefaultContractResolver();

		private readonly IThumbnailConfiguration _thumbnailConfiguration;
		private readonly ProfileHotkeyMap _profileHotkeys = new ProfileHotkeyMap();
		// The mapping's file couldn't be read: a copy is kept before it's written over
		private bool _profileHotkeysUnreadable;
		private readonly Lock _ioSyncRoot = new Lock();

		private FileSystemWatcher _watcher;
		// Reads the watched file once it's quiet. One timer per file: it reads only the file it was made for
		private Timer _debounceTimer;
		private string _watchedPath;
		private string _lastWrittenHash;
		private string _activeProfileName;
		// The window thread, where a reload is checked and applied (see ApplyReload)
		private readonly UiThread _uiThread;
		private bool _disposed;

		// Runs before the start-up decision (DecideUseAppdata), so before the first read of the settings file as well
		static ConfigurationStorage()
		{
			AppSettings.FallbackLog = text => LogRow("error", "app settings: " + text);
		}

		public ConfigurationStorage(IThumbnailConfiguration thumbnailConfiguration)
		{
			this._thumbnailConfiguration = thumbnailConfiguration;
			this._activeProfileName = DEFAULT_PROFILE_NAME;

			// Created on the window thread, as MainFormPresenter's dependency (like ThumbnailManager's dispatcher)
			this._uiThread = new UiThread();
		}

		/// <summary>
		/// Raised on the window thread after the active profile file is edited externally and
		/// successfully reloaded (issue #94).
		/// </summary>
		public event Action ConfigurationReloaded;

		/// <summary>
		/// Raised on the window thread after a configuration save succeeds.
		/// </summary>
		public event Action ConfigurationSaved;

		/// <summary>
		/// Raised on the window thread each time the write of the profile file fails.
		/// </summary>
		public event Action ConfigurationSaveFailed;

		/// <summary>
		/// Raised on the window thread when the active profile file is edited externally but can't be read as a profile.
		/// The edit isn't applied and no save is made until it is fixed; the text says what is wrong and where.
		/// </summary>
		public event Action<string> ConfigurationReloadRejected;

		public string ActiveProfileName => this._activeProfileName;
		public bool ActiveProfileCorruptedAtStart => this._activeProfileCorruptedAtStart;
		public bool ActiveProfileUnreadableAtStart => this._activeProfileUnreadableAtStart;
		// Set by the first Load only: no profile file existed, so the active profile was written from the defaults (a first run)
		public bool ProfileCreatedFromDefaultsAtStart => this._profileCreatedFromDefaultsAtStart;
		// What the first start does (FirstStartDecision); Nothing unless the first Load created the profile from the defaults
		public FirstStartDecision FirstStart => this._firstStart;
		private FirstStartDecision _firstStart = FirstStartDecision.Nothing;
		private bool _activeProfileCorruptedAtStart;
		private bool _activeProfileUnreadableAtStart;
		private bool _profileCreatedFromDefaultsAtStart;
		// Volatile: the session block reads it on the log's writer thread
		private volatile bool _loadedOnce;
		private string _currentConfiguration = "";
		// A save that keeps failing, or keeps being skipped, gives one log row for the streak, not one per call
		private bool _saveFailureLogged;
		private bool _saveSkipLogged;

		// The wait between Load's two reads of a profile that read as invalid (a writer may be half-way through it). A seam:
		// the unit tests write the finished file inside it instead of racing a thread against the wait
		internal Action RetryReadPause { get; set; } = () => Thread.Sleep(MID_WRITE_RETRY_MS);

		// One row in the cycle log, in its time,error|note,"text" form. File names, not paths, unless the folder is the news
		private static void LogRow(string kind, string text)
		{
			string shown = CsvLog.Cut(text, 400);
			Action<string, string> sink = ConfigurationStorage.RowSink;
			if (sink != null)
			{
				sink(kind, shown);
				return;
			}

			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + "," + kind + "," + CycleLog.Quote(shown));
		}

		// Test seam: gets (kind, text) of each row instead of the cycle log, so a test reads the rows without a log file. Set only
		// by tests that run one after another (the ConfigurationStorage collection)
		internal static Action<string, string> RowSink { get; set; }

		public void Load()
		{
			// The block that opens each debug log says which profile's settings the run has (LogSessionHeader), read from the one
			// configuration every load copies into. Wired only where the debug gate is (Program.Main sets it): a test process that
			// builds a storage writes no log file and takes no block
			if (CsvLog.DebugModeOn != null)
			{
				IThumbnailConfiguration loaded = this._thumbnailConfiguration;
				// The block is built on the log's writer thread at its first row, which may come before this Load has finished
				CsvLog.SessionBlock = () => LogSessionHeader.Build(loaded, this._loadedOnce);
			}

			this._activeProfileCorruptedAtStart = false;
			this._activeProfileUnreadableAtStart = false;
			// A new load starts a new streak of failed or skipped saves
			this._saveFailureLogged = false;
			this._saveSkipLogged = false;
			this.CancelSaveRetry();
			string profilesDir = this.GetProfilesDirectory();

			this.MigrateAppSettings();
			// Debug mode is app-wide: the configuration every load copies into reads and writes it in these settings
			this._thumbnailConfiguration.AppWide = this.AppSettings;

			string active = this.ReadActiveProfilePointer(out bool pointerUnreadable);
			if (string.IsNullOrEmpty(active) || !IsValidProfileName(active) || !File.Exists(this.GetProfilePath(active)))
			{
				IReadOnlyList<string> profileNames = this.GetProfileNames();
				active = profileNames.Count > 0 ? profileNames[0] : DEFAULT_PROFILE_NAME;
			}
			this._activeProfileName = active;

			string activePath = this.GetProfilePath(this._activeProfileName);
			this.TakeDebugModeFromActiveProfile(activePath);

			if (File.Exists(activePath))
			{
				string rawData = null;
				bool readSucceeded = false;
				string readFailure = null;
				for (int attempt = 0; attempt < 5; attempt++)
				{
					try
					{
						// A file over the size limit is unreadable: EVE-O starts from the defaults
						if (!TryReadProfileText(activePath, out rawData))
						{
							readFailure = "the file is larger than " + (MaxProfileFileBytes / (1024 * 1024)) + " MB";
							break;
						}

						readSucceeded = true;
						break;
					}
					// File locked by external editor or backup tool: retry up to 5 times
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						readFailure = "still locked after 5 tries (" + ex.GetType().Name + ": " + ex.Message + ")";
						if (attempt < 4)
						{
							Thread.Sleep(200);
						}
					}
					// Non-IO or unexpected failure reading profile JSON: treat as unreadable
					catch (Exception ex)
					{
						readFailure = ex.GetType().Name + ": " + ex.Message;
						break;
					}
				}

				if (!readSucceeded)
				{
					LogRow("error", $"profile {Path.GetFileName(activePath)} unreadable at start, so the defaults are used and saving is held: {readFailure}");
					this._activeProfileUnreadableAtStart = true;
					this.ApplyDefaults();
				}
				else
				{
					// Only the data check (ParseProfile: Json.NET's read and the restriction pass) decides that the file is not a profile.
					// Applying a profile that passed it is EVE-O's own code: what that throws is a fault of the code, not of the file, so it
					// is not caught here and never sends a valid profile to .bad (it ends EVE-O through ExceptionHandler, with a dump, and
					// the file stays as it is)
					ThumbnailConfiguration parsed = null;
					bool valid = (rawData != null) && TryParseProfile(rawData, out parsed, out _);
					if (!valid)
					{
						// Retry read once more after 200 ms before calling the file malformed (mid-write protection)
						this.RetryReadPause();
						string retryData;
						try
						{
							// null when the file has grown over the size limit
							TryReadProfileText(activePath, out retryData);
						}
						// The file was locked or went away between the two reads: it stays not valid, as the first read found it
						catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
						{
							retryData = null;
						}

						if ((retryData != null) && TryParseProfile(retryData, out parsed, out _))
						{
							rawData = retryData;
							valid = true;
							LogRow("note", $"profile {Path.GetFileName(activePath)} was not valid at the first read and was at the second (a write was under way)");
						}
					}

					if (valid)
					{
						this.ApplyParsed(parsed);
						_lastWrittenHash = ComputeHash(rawData);
					}
					else
					{
						string badPath = Path.Combine(profilesDir, this._activeProfileName + ".bad");
						if (File.Exists(badPath))
						{
							// The .bad of an earlier start stays: this one has the time in its name
							badPath = Path.Combine(profilesDir, this._activeProfileName + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bad");
						}

						bool moveSucceeded = false;
						string moveFailure = null;
						try
						{
							File.Move(activePath, badPath, true);
							moveSucceeded = true;
						}
						// Quarantine move failed: startup must continue with defaults regardless
						catch (Exception ex)
						{
							moveFailure = ex.GetType().Name + ": " + ex.Message;
						}

						if (moveSucceeded)
						{
							LogRow("error", $"profile {Path.GetFileName(activePath)} is not a valid profile: moved to {Path.GetFileName(badPath)}, and a default profile written");
							this._activeProfileCorruptedAtStart = true;
							string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
							ThumbnailConfiguration loaded = ParseProfile(defaults);
							loaded.Language = LanguageOfDamagedProfile(rawData) ?? loaded.Language;
							this.HoldGameLogRefusal(loaded);
							CopyProfileData(loaded, this._thumbnailConfiguration);
							this._thumbnailConfiguration.ApplyRestrictions();
							this.Save(true);
						}
						else
						{
							// If move to .bad fails, do not overwrite original file: treat like unreadable at start
							LogRow("error", $"profile {Path.GetFileName(activePath)} is not a valid profile and could not be moved to {Path.GetFileName(badPath)}, so it stays as it is, the defaults are used and saving is held: {moveFailure}");
							this._activeProfileUnreadableAtStart = true;
							this.ApplyDefaults(LanguageOfDamagedProfile(rawData));
						}
					}
				}
			}
			else
			{
				// Nothing on disk: write a default profile from the current (default) configuration.
				// Only the first Load says it is a first run: a later Load (a profile deleted by hand, say) is not one
				LogRow("note", $"profile {Path.GetFileName(activePath)} not found: written from the defaults ({(this._loadedOnce ? "a later load" : "first start")})");
				if (!this._loadedOnce)
				{
					this._profileCreatedFromDefaultsAtStart = true;
					this._previewSizeUnchosen = true;
					this.TakeMainMonitorShape();
					this._firstStart = ConfigurationStorage.DecideFirstStart(profilesDir);
					// The wizard-shown flag is per PC, but a first start is per profiles folder: this folder has not had its wizard
					if (this.AppSettings.SetupWizardShown)
					{
						this.AppSettings.SetupWizardShown = false;
					}
				}

				this._thumbnailConfiguration.ApplyRestrictions();
				this.HoldGameLogRefusal(this._thumbnailConfiguration);
				this.Save(true);
				if (!this._loadedOnce)
				{
					this._firstStartDefaultHash = this._lastWrittenHash;
				}
			}

			this._loadedOnce = true;

			// A pointer that couldn't be read still names the player's profile: the one picked instead is not written over it
			if (!pointerUnreadable)
			{
				this.WriteActiveProfilePointer(this._activeProfileName);
			}

			this._unreadableAtStartStamp = this._activeProfileUnreadableAtStart ? ConfigurationStorage.FileStamp(activePath) : default;
			this.StartWatching(activePath);

			// An outside edit saved while this load ran raised no event on the new watcher: read the file again for it
			if (this.HasUnappliedEdit())
			{
				ConfigurationStorage.ArmDebounce(_debounceTimer);
			}

			this._profileHotkeysUnreadable = !this._profileHotkeys.Load(this.GetProfileHotkeysPath());
		}

		// Debug mode was a profile's setting earlier. The first load after that takes the active profile's value, with the reminder's
		// counts, into the app settings (AppSettings.TakeDebugModeFromProfile) and the other profiles' values are dropped. The settings
		// are saved only when the profile was there to read, so a first start (no profile yet) writes no settings file here
		private void TakeDebugModeFromActiveProfile(string activePath)
		{
			AppSettings settings = this.AppSettings;
			if (settings.DebugModeMigrated)
			{
				return;
			}

			string text = null;
			try
			{
				if (File.Exists(activePath))
				{
					TryReadProfileText(activePath, out text);
				}
			}
			// The profile is locked: Load reads it again just below and tells how that went; the migration waits for the next start
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return;
			}

			if (settings.TakeDebugModeFromProfile(text) && (text != null))
			{
				this.SaveAppSettings();
			}
		}

		public bool IsDirty()
		{
			string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
			return !string.Equals(rawData, _currentConfiguration, StringComparison.Ordinal);
		}

		public void Save()
		{
			this.Save(false);
		}

		public void Save(bool force)
		{
			string filename = this.GetProfilePath(this._activeProfileName);
			ProfileFileState state = this._activeProfileUnreadableAtStart ? ProfileFileState.Same : this.CheckProfileFile();
			this.RereadHeldEdit(state);
			if (this._activeProfileUnreadableAtStart || (state != ProfileFileState.Same))
			{
				// A held save says so once, until a save goes through again
				if (!this._saveSkipLogged)
				{
					this._saveSkipLogged = true;
					LogRow("note", $"saving {Path.GetFileName(filename)} is held: " + (this._activeProfileUnreadableAtStart ? "the profile was unreadable at start"
						: (state == ProfileFileState.Unreadable) ? "the file can't be read now (another program holds it)"
						: "the file was changed outside EVE-O and the change is not applied"));
				}

				// Nothing tells when a lock ends (no file event), so the save asks again by itself
				if (state == ProfileFileState.Unreadable)
				{
					this.ScheduleSaveRetry();
				}

				return;
			}

			this._saveSkipLogged = false;
			// The file is ours again: the same broken text put back later is a new edit
			this._rejectedHash = null;
			this.CancelSaveRetry();
			if (!force && !this.IsDirty())
			{
				return;
			}

			string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);

			lock (_ioSyncRoot)
			{
				string previousHash = _lastWrittenHash;
				string previousConfiguration = _currentConfiguration;
				try
				{
					// Record the hash *before* writing so the watcher recognises this write
					// as our own and doesn't treat it as an external edit (issue #94).
					_lastWrittenHash = ComputeHash(rawData);
					ConfigurationStorage.WriteFileAtomic(filename, rawData);
					_currentConfiguration = rawData;
					if (this._saveFailureLogged)
					{
						this._saveFailureLogged = false;
						LogRow("note", $"saving {Path.GetFileName(filename)} works again");
					}

					this._uiThread.Post(() => this.ConfigurationSaved?.Invoke());
				}
				// The profile file is locked by another process or this user can't write it: the stored state goes back
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					_currentConfiguration = previousConfiguration;

					// Only this write failure says so to the window (the held saves above say "Saving paused")
					string failed = this._activeProfileName;
					this._uiThread.Post(() => this.RaiseSaveFailed(failed));

					// One row for a streak of failures
					if (!this._saveFailureLogged)
					{
						this._saveFailureLogged = true;
						LogRow("error", $"profile {Path.GetFileName(filename)} not saved, and the changes since the last save are not on disk: {ex.GetType().Name}: {ex.Message}");
					}

					// The write is atomic (WriteFileAtomic), so the file is as it was
					_lastWrittenHash = previousHash;
				}
			}
		}

		// An edit the watcher did not report (it broke, or its folder was renamed away) would hold every save from here on
		private void RereadHeldEdit(ProfileFileState state)
		{
			if (state != ProfileFileState.Edited)
			{
				return;
			}

			Timer timer = _debounceTimer;
			FileSystemWatcher watcher = _watcher;
			if (this.RereadUnappliedEdit(timer))
			{
				this._uiThread.Post(() => this.ReplaceWatcher(watcher, timer));
			}
		}

		// Loads a profile's JSON into the live configuration. Every setting the JSON leaves out takes its default: the
		// file omits several settings while they are at their default (DefaultValueHandling.Ignore, ShouldSerialize...),
		// and an older or hand-edited file may lack others. Populating the live object directly would keep the previous
		// profile's values for those.
		private void ApplyRawData(string rawData)
		{
			// Build the profile on a fresh configuration first. If the JSON can't be read, the live one stays as it was.
			this.ApplyParsed(ParseProfile(rawData));
		}

		// Test seam: called with a profile that passed the data check, just before it is applied. Null in production; a test makes it
		// throw to stand for a fault in the code that applies a profile (the start-up load must not send the file to .bad for it)
		internal Action<ThumbnailConfiguration> ApplyingProfile { get; set; }

		// Applies a profile ParseProfile built into the live configuration
		private void ApplyParsed(ThumbnailConfiguration loaded)
		{
			this.ApplyingProfile?.Invoke(loaded);

			// Older profiles were seeded with example characters; they are taken out once here, and a save writes the profile
			// without them (the "dirty" text below is taken after, so the removal alone does not trigger a save)
			loaded.RemoveExampleCharacters();
			// Before the "dirty" text too: the switches taken off alone do not trigger a save
			this.HoldGameLogRefusal(loaded);

			// The live object is shared with the other services, so it can't be replaced: copy the profile into it.
			CopyProfileData(loaded, this._thumbnailConfiguration);

			// Store current configuration for dirty processing: EVE-O's own serialization of what was loaded rather than
			// the file text, so "dirty" means "changed since loaded" also for a file not written by EVE-O itself.
			_currentConfiguration = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
		}

		// What a refusal switches off in a profile: Status markers, System name, DPS meter, Wormhole class and the Dotlan button. Keep the
		// character is not among them: it reads no log, so it works on while the features are refused
		internal static void TurnGameLogFeaturesOff(IThumbnailConfiguration configuration)
		{
			configuration.GameLogEnabled = false;
			configuration.GameLogSystemName = false;
			configuration.GameLogDamageMeterEnabled = false;
			configuration.GameLogWormholeClass = false;
			configuration.DotlanButtonEnabled = false;
		}

		// A profile that becomes the live one, or is made new, has the game log features off while the player's refusal stands. Not in
		// ReplaceActiveProfile: a whole file brought in is replaced before its own answer, which may lift the refusal, is applied
		private void HoldGameLogRefusal(IThumbnailConfiguration configuration)
		{
			if (this.AppSettings.GameLogRefusalGiven)
			{
				ConfigurationStorage.TurnGameLogFeaturesOff(configuration);
			}
		}

		private void ApplyDefaults(string language = null)
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			defaults.Language = language ?? defaults.Language;
			ApplyRawData(JsonConvert.SerializeObject(defaults, Formatting.Indented));
			this._thumbnailConfiguration.ApplyRestrictions();
		}

		// The window's language as a damaged profile's text still names it; null when it can't be found
		private static string LanguageOfDamagedProfile(string rawData)
		{
			Match match = Regex.Match(rawData ?? string.Empty, "\"Language\"\\s*:\\s*\"([A-Za-z]{2,3}(?:-[A-Za-z0-9]{2,8})?)\"", RegexOptions.IgnoreCase);
			return match.Success ? match.Groups[1].Value : null;
		}

		// Writes to a temporary file first, then moves it over the target, so a write cut short (a full disk, EVE-O ending, a
		// crash) leaves the old file whole instead of an empty or partial one. Throws as File.WriteAllText and File.Move do
		private static void WriteFileAtomic(string path, string content)
		{
			AtomicFile.WriteAllText(path, content, new UTF8Encoding(false));
		}

		// A profile's JSON as a configuration of its own, validated
		internal static ThumbnailConfiguration ParseProfile(string rawData)
		{
			JsonSerializerSettings jsonSerializerSettings = new JsonSerializerSettings
			{
				ObjectCreationHandling = ObjectCreationHandling.Replace
			};

			// A new object says it was created now; a file says who created it, or nothing when it predates the stamp
			ThumbnailConfiguration loaded = new ThumbnailConfiguration { CreatedByVersion = null };
			// An older file's cycle group keys are only those it holds: never the constructor's F13 to F16
			loaded.ClearLegacyCycleGroupKeys();
			if (IsLegacyUnversionedConfig(rawData))
			{
				loaded.ConfigVersion = 0;
			}
			JsonConvert.PopulateObject(rawData, loaded, jsonSerializerSettings);

			// Validate data after loading it.
			loaded.ApplyRestrictions();
			return loaded;
		}

		// Copies every member a profile file can hold, the same members Json.NET reads and writes, so a setting added
		// later is covered. [JsonIgnore] members are runtime state (e.g. BackgroundMinimizeUsed) and stay as they are.
		private static bool IsLegacyUnversionedConfig(string rawData)
		{
			if (string.IsNullOrEmpty(rawData))
			{
				return false;
			}

			if (rawData.IndexOf("ConfigVersion", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return false;
			}

			return rawData.IndexOf("CycleGroup1", StringComparison.OrdinalIgnoreCase) >= 0
				|| rawData.IndexOf("CycleGroup2", StringComparison.OrdinalIgnoreCase) >= 0
				|| rawData.IndexOf("CycleGroup3", StringComparison.OrdinalIgnoreCase) >= 0
				|| rawData.IndexOf("CycleGroup4", StringComparison.OrdinalIgnoreCase) >= 0
				|| rawData.IndexOf("CycleGroup5", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static void CopyProfileData(ThumbnailConfiguration source, IThumbnailConfiguration target)
		{
			JsonObjectContract contract = (JsonObjectContract)ProfileContractResolver.ResolveContract(typeof(ThumbnailConfiguration));
			List<JsonProperty> members = contract.Properties
				.Where(property => !property.Ignored && property.Readable && property.Writable)
				.ToList();

			// Plain values first, then collections and other objects.
			foreach (JsonProperty property in members.OrderBy(property => property.PropertyType.IsValueType ? 0 : 1))
			{
				property.ValueProvider.SetValue(target, property.ValueProvider.GetValue(source));
			}
		}

		#region Restart record
		public IReadOnlyList<ClientRecordEntry> LoadClientRecord()
		{
			try
			{
				return ClientRecord.Load(this.GetClientRecordPath());
			}
			// The path helper creates the Profiles folder and can throw; unreadable or missing file returns empty list
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return new List<ClientRecordEntry>();
			}
		}

		// Written when a window's character changes or a window with one closes (never for a log-off), and not at all while
		// nothing is kept. It is a convenience: a record that can't be written is left out, and false says so, so the
		// caller tries again at a later refresh
		public bool SaveClientRecord(IReadOnlyList<ClientRecordEntry> record)
		{
			try
			{
				return ClientRecord.Save(this.GetClientRecordPath(), record);
			}
			// The path helper creates the Profiles folder and can throw; save failure returns false so caller retries
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}
		#endregion

		#region App-wide settings
		private AppSettings _appSettings;
		// An old settings file that is there but could not be brought to AppData (a lock). Until it is, nothing is written
		// there: a new file would shadow the player's answers for good
		private string _oldSettingsLeftBehind;

		public AppSettings AppSettings
		{
			get
			{
				if (this._appSettings == null)
				{
					this.MigrateAppSettings();
					// Load tells a file or folder that can't be reached from no file, and throws for neither. A file left behind
					// is read where it lies: while locked, it gives both answers as refused. It is never written there
					AppSettings settings = AppSettings.Load(this._oldSettingsLeftBehind ?? GetAppSettingsPath());
					if (this._oldSettingsLeftBehind != null)
					{
						settings.Path = GetAppSettingsPath();
						settings.BringIn = this.BringInOldSettings;
					}

					this._appSettings = settings;
				}

				return this._appSettings;
			}
		}

		// Every save asks this first (AppSettings.BringIn), also one that does not come through SaveAppSettings
		private bool BringInOldSettings()
		{
			if (this._oldSettingsLeftBehind != null)
			{
				this.MigrateAppSettings();
			}

			return this._oldSettingsLeftBehind == null;
		}

		public bool SaveAppSettings()
		{
			try
			{
				return this.AppSettings.Save(GetAppSettingsPath());
			}
			// The path helper creates the AppData folder and can throw; failed save sets SavePending and returns false
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				this.AppSettings.SavePending = true;
				LogRow("error", "app settings not saved, the settings folder could not be reached: " + ex.GetType().Name);
				return false;
			}
		}

		// Not loaded yet means nothing was saved or failed: asking does not load the file
		public bool AppSettingsSavePending => (this._appSettings != null) && this._appSettings.SavePending;
		#endregion

		#region Paths & migration (issues #94 / #128 / profiles)
		public static StorageLocationSource StorageSource { get; internal set; } = StorageLocationSource.ApplicationDirectory;

		public string ProfilesDirectory => this.GetProfilesDirectory();
		public string AppSettingsDirectory => ConfigurationStorage.GetAppSettingsDirectory();
		StorageLocationSource IConfigurationStorage.StorageSource => StorageSource;

		internal static string AppDataDirectoryOverride { get; set; }
		internal static string ExeDirectoryOverride { get; set; }

		// Also the crash dump's fallback folder (ExceptionHandler.DumpFolders), so a test copy's override moves the dump with it
		internal static string GetAppDataDirectory()
		{
			return AppDataDirectoryOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		}

		private static string GetExeDirectory()
		{
			return ExeDirectoryOverride ?? AppContext.BaseDirectory;
		}

		private static bool TryProbeFolderWritable(string folder)
		{
			try
			{
				string testFile = Path.Combine(folder, ".eveo-write-test." + Guid.NewGuid().ToString("N"));
				File.WriteAllText(testFile, "test");
				File.Delete(testFile);
				return true;
			}
			// A folder this user can't write to, or a file locked meanwhile: the folder counts as not writable
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				return false;
			}
		}

		private static string GetConfigDirectory()
		{
			// SpecialFolder.ApplicationData is cross-platform under .NET 8:
			//   Windows -> %APPDATA%, Linux -> ~/.config, Windows-on-Wine -> prefix AppData.
			string baseDir = Program.UseAppdata ?
				Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME) : GetExeDirectory();
			try
			{
				Directory.CreateDirectory(baseDir);
			}
			// The start-up decision (DecideUseAppdata) normally avoids this; the catch keeps a folder that can't be created from crashing a load or save, whose callees then fall back or report false
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
			return baseDir;
		}

		public string GetProfilesDirectory()
		{
			string dir = Path.Combine(ConfigurationStorage.GetConfigDirectory(), PROFILES_FOLDER_NAME);
			try
			{
				Directory.CreateDirectory(dir);
			}
			// The start-up decision (DecideUseAppdata) normally avoids this; the catch keeps a folder that can't be created from crashing a load or save, whose callees then fall back or report false
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
			return dir;
		}

		private string GetProfilePath(string name)
		{
			if (!IsValidProfileName(name))
			{
				throw new ArgumentException("Invalid profile name", nameof(name));
			}

			string profilesDir = Path.GetFullPath(this.GetProfilesDirectory());
			string combined = Path.GetFullPath(Path.Combine(profilesDir, name + PROFILE_FILE_EXTENSION));

			string prefix = profilesDir.EndsWith(Path.DirectorySeparatorChar.ToString())
				? profilesDir
				: profilesDir + Path.DirectorySeparatorChar;

			if (!combined.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				throw new ArgumentException("Profile path escapes profiles directory", nameof(name));
			}

			return combined;
		}

		private string GetProfileHotkeysPath()
		{
			return Path.Combine(this.GetProfilesDirectory(), PROFILE_HOTKEYS_NAME);
		}

		private string GetClientRecordPath()
		{
			return Path.Combine(this.GetProfilesDirectory(), CLIENT_RECORD_NAME);
		}

		internal static string GetAppSettingsDirectory()
		{
			string dir = Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME);
			try
			{
				Directory.CreateDirectory(dir);
			}
			// Directory creation failure (e.g. read-only AppData or access denied) is caught; callees fall back or report false
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
			return dir;
		}

		internal static string GetAppSettingsPath()
		{
			return Path.Combine(GetAppSettingsDirectory(), APP_SETTINGS_NAME);
		}

		// Where GetAppSettingsPath points, without creating the folder: the profile import compares a path with it
		internal static string AppSettingsPathUncreated => Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME, APP_SETTINGS_NAME);

		private string GetActiveProfilePointerPath()
		{
			return Path.Combine(this.GetProfilesDirectory(), ACTIVE_PROFILE_POINTER_NAME);
		}

		private void WriteActiveProfilePointer(string name)
		{
			try
			{
				AtomicFile.WriteAllText(this.GetActiveProfilePointerPath(), name);
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				// A read-only pointer file ends no switch (it used to end EVE-O)
			}
		}


		// One-time migration of existing app-settings into %APPDATA%\EVE-BridgeView.
		// Never overwrites an existing file in AppData.
		internal void MigrateAppSettings()
		{
			this._oldSettingsLeftBehind = null;
			this.TryMigrateAppSettings(GetAppSettingsPath());
		}

		private void TryMigrateAppSettings(string targetPath)
		{
			try
			{
				if (File.Exists(targetPath))
				{
					return;
				}

				// The folder of the name up to 9.0.0 comes first, as at the start (DecideUseAppdata), which told of a failed copy already
				this._oldSettingsLeftBehind = BringInLegacyAppSettings(Path.GetDirectoryName(targetPath), false);
				if (this._oldSettingsLeftBehind != null || File.Exists(targetPath))
				{
					return;
				}

				// Then look in the active profiles folder (e.g. Profiles\EVE-O-Preview.app-settings)
				string activeProfilesDir = this.GetProfilesDirectory();
				string activeCandidate = Path.Combine(activeProfilesDir, APP_SETTINGS_NAME);

				if (File.Exists(activeCandidate))
				{
					try
					{
						File.Move(activeCandidate, targetPath);
						return;
					}
					// If moving fails (e.g. read-only folder or permission conflict), copy instead
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
						if (!File.Exists(targetPath))
						{
							try
							{
								File.Copy(activeCandidate, targetPath, false);
							}
							// Copy failure: the file stays where it is and nothing is written at the new place
							catch (Exception copyEx) when (copyEx is IOException || copyEx is UnauthorizedAccessException)
							{
								this._oldSettingsLeftBehind = activeCandidate;
							}
						}
						return;
					}
				}

				// If not in active profiles folder and AppData profiles is in use (e.g. AppData fallback),
				// check the exe folder's Profiles. That folder isn't writable then, so copy instead of moving.
				string exeProfilesDir = Path.Combine(GetExeDirectory(), PROFILES_FOLDER_NAME);
				string exeCandidate = Path.Combine(exeProfilesDir, APP_SETTINGS_NAME);

				if (!string.Equals(Path.GetFullPath(activeProfilesDir), Path.GetFullPath(exeProfilesDir), StringComparison.OrdinalIgnoreCase)
					&& File.Exists(exeCandidate))
				{
					// In AppData fallback (unwritable exe folder), copy without deleting source.
					// If writable (e.g. voluntary --userappdata), try moving first.
					if (!TryProbeFolderWritable(exeProfilesDir))
					{
						try
						{
							File.Copy(exeCandidate, targetPath, false);
						}
						// Fallback copy failure: the file stays where it is and nothing is written at the new place
						catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
						{
							this._oldSettingsLeftBehind = exeCandidate;
						}
					}
					else
					{
						try
						{
							File.Move(exeCandidate, targetPath);
						}
						// If move fails unexpectedly, fall back to copy
						catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
						{
							if (!File.Exists(targetPath))
							{
								try
								{
									File.Copy(exeCandidate, targetPath, false);
								}
								// Fallback copy failure: the file stays where it is and nothing is written at the new place
								catch (Exception copyEx) when (copyEx is IOException || copyEx is UnauthorizedAccessException)
								{
									this._oldSettingsLeftBehind = exeCandidate;
								}
							}
						}
					}
				}
			}
			// Catch protects against I/O or permission errors during path resolution or folder inspection
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
			}
		}
		#endregion

		internal static bool IsValidProfileName(string name) => ProfileNames.IsValid(name);

		private static string ComputeHash(string text)
		{
			return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
		}

		public void Dispose()
		{
			this._disposed = true;
			this.CancelSaveRetry();
			this._watcherRetryTimer?.Dispose();
			_watcher?.Dispose();
			_debounceTimer?.Dispose();
			_debounceTimer = null; // a reload still queued for the window thread is dropped
		}
	}
}