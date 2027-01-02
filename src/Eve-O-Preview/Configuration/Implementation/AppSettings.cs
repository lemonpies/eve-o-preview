using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Implementation;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration
{
	// The settings that are for the whole of EVE-O, not for a profile (client-identity design 2.8, 3.9, 3.10): application preferences
	// (Theme, SettingsWindowAlwaysOnTop, SetupWizardShown, ImportedCharacters; LastPage is a legacy key, read so old files
	// load, never written), whether to tell login screens
	// apart by the EVE launcher's log, and what that route learned (LauncherIdentityStore: which character ids are which names,
	// which characters belong to which account). One small JSON file in %APPDATA%\EVE-BridgeView, with a name that doesn't end in .json
	// (so it isn't listed as a profile; see ConfigurationStorage). It is not part of a profile because these settings don't change
	// with the profile and a profile is exported and handed around. It stays on the PC.
	//
	// No WinForms, so unit tests can cover it (tests/unit/LauncherIdentity.Tests).
	public enum AppTheme
	{
		Dark,
		Light,
		FollowWindows
	}

	public sealed partial class AppSettings
	{
		// What the file holds
		private sealed partial class FileData
		{
			// The version of EVE-O that created the file (AppVersionStamp); read back and kept, left out when the file had none
			[JsonProperty(AppVersionStamp.CreatedByKeyName, Order = AppVersionStamp.CreatedByOrder, NullValueHandling = NullValueHandling.Ignore)]
			public string CreatedByVersion { get; set; }
			// The version of EVE-O that last edited the file (AppVersionStamp); not read back, a save writes the running version
			[JsonProperty(AppVersionStamp.KeyName, Order = AppVersionStamp.KeyOrder)]
			public string AppVersion { get; set; }
			[JsonConverter(typeof(LenientEnumConverter))]
			public AppTheme Theme { get; set; } = AppTheme.FollowWindows;
			public bool SettingsWindowAlwaysOnTop { get; set; }
			public bool TellLoginScreensApart { get; set; }
			public bool LauncherBackfillDone { get; set; }
			public bool CheckForUpdates { get; set; } = true;
			// The version the player skipped in the update notice; left out while none was
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public string UpdateSkippedVersion { get; set; }
			// The address an update.json named in its source field, asked beside the built-in ones; left out while none did
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public string UpdateSource { get; set; }
			// Debug mode and the reminder's counts: app-wide, they were a profile's. DebugModeMigrated: the first load after that took
			// them from the active profile (TakeDebugModeFromProfile)
			public bool DebugMode { get; set; }
			// Left out while the reminder has no count running
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public DateTime? DebugModeSince { get; set; }
			public int DebugModeSessions { get; set; }
			public bool DebugModeReminderOff { get; set; }
			public bool DebugModeMigrated { get; set; }
			public LauncherIdentityData LauncherIdentity { get; set; }
			public List<ImportedCharacterEntry> ImportedCharacters { get; set; }
			public bool SetupWizardShown { get; set; }
			// Legacy key (the characters whose game log was not read, a per-character opt-out that is gone; DisableGameLogFeatures stays
			// the app-wide one): read past so an old file's key is not kept as an unknown one and written back; never written, so it is
			// left out when null
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public List<string> GameLogOptedOutCharacters { get; set; }
			// The tab the Characters page's player picked last (true: Cycle groups, false: Available characters); left out while they picked none
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public bool? CharactersGroupsView { get; set; }
			// Legacy key (the page the settings window was left on): read so an old file loads, never written; the window opens on
			// General at every start. Left out when null, so a save never writes the key
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public string LastPage { get; set; }
			// Legacy key (the app-wide switch for advanced options, which is gone): read past so an old file's key is not kept as an unknown
			// one and written back; never written, so it is left out when null
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public bool? ShowAdvancedOptions { get; set; }
			// The keys this version doesn't know (written by a newer EVE-O): kept and written back, so running an older version
			// doesn't drop them
			[JsonExtensionData]
			public IDictionary<string, JToken> UnknownKeys { get; set; }
		}

		// A value of one of the file's enums that this version doesn't know (a newer EVE-O wrote it) reads as the setting's default (null
		// for an optional one), instead of making the whole file unreadable
		private sealed class LenientEnumConverter : StringEnumConverter
		{
			public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
			{
				try
				{
					return base.ReadJson(reader, objectType, existingValue, serializer);
				}
				// An enum name this version doesn't have; the reader stays on that one value, so text that doesn't parse still
				// fails as before
				catch (JsonSerializationException) when (reader.TokenType == JsonToken.String)
				{
					return (Nullable.GetUnderlyingType(objectType) != null) ? null : existingValue ?? Activator.CreateInstance(objectType);
				}
			}
		}

		// The keys of the file this version doesn't know, written back by ToJson (null: none)
		private IDictionary<string, JToken> _unknownKeys;

		// The version that created the file: the running one for settings that start new, what the file said for one read
		private string _createdByVersion = AppVersionStamp.Current;

		private AppTheme _theme = AppTheme.FollowWindows;
		private bool _themeSet;

		// The app-wide color theme (OS default, the default: Windows' own app mode; Light; Dark)
		public AppTheme Theme
		{
			get => this._theme;
			set
			{
				this._theme = value;
				this._themeSet = true;
			}
		}

		private bool _settingsWindowAlwaysOnTop;
		private bool _settingsWindowAlwaysOnTopSet;

		// The settings window stays on top of other windows, and its dialogs and the start's notices with it (the Setup page's Always on top).
		// Off by default. The previews' own setting is a profile's (ShowThumbnailsAlwaysOnTop)
		public bool SettingsWindowAlwaysOnTop
		{
			get => this._settingsWindowAlwaysOnTop;
			set
			{
				this._settingsWindowAlwaysOnTop = value;
				this._settingsWindowAlwaysOnTopSet = true;
			}
		}

		// The player (or the code) set the checkbox since the settings were created: it is not taken from the file later
		private bool _checkboxSet;

		// Tell login screens apart by character IDs found in the launcher log (the launch-line route). Off by default
		public bool TellLoginScreensApart
		{
			get => field;
			set
			{
				field = value;
				this._checkboxSet = true;
			}
		}

		// The launcher's older log files were read once for what they teach (accounts' characters, ids, names; see
		// LauncherBackfillRunner), the first time the route was on. Never read again after that
		public bool LauncherBackfillDone { get; set; }

		private bool _checkForUpdates = true;
		private bool _checkForUpdatesSet;

		// Ask, once at each start, whether a newer version of EVE-O is out (one GET of update.json, see UpdateCheckRun; nothing about the
		// player is sent). On by default. Off while the file's answer is not known (_answersUnknown), unless set since
		public bool CheckForUpdates
		{
			get => this._checkForUpdates && (this._checkForUpdatesSet || !this._answersUnknown);
			set
			{
				this._checkForUpdates = value;
				this._checkForUpdatesSet = true;
			}
		}

		private bool _updateSkippedVersionSet;

		// The version the player chose to skip in the update notice ("8.0.2.89"): that one, and anything older, is not offered again
		public string UpdateSkippedVersion
		{
			get => field;
			set
			{
				field = value;
				this._updateSkippedVersionSet = true;
			}
		}

		private bool _updateSourceSet;

		// The address an update.json named in its source field (on the allowed hosts only, UpdateSources), asked at the next start beside
		// the built-in ones; null while none did
		public string UpdateSource
		{
			get => field;
			set
			{
				field = value;
				this._updateSourceSet = true;
			}
		}

		// The four values below, set by the player or the code since the settings were created (or by the migration): a locked file taken
		// in later does not replace them
		private bool _debugModeSet;
		private bool _debugMode;
		private DateTime? _debugModeSince;
		private int _debugModeSessions;
		private bool _debugModeReminderOff;

		// Debug mode (app-wide by design): the diagnostic CSV logs are written only while it is on (CsvLog's gate). Off by default; it
		// stays on until the player turns it off, and DebugModeReminder asks them now and then. Switching profiles leaves it
		public bool DebugMode
		{
			get => this._debugMode;
			set
			{
				this._debugMode = value;
				this.MarkDebugModeChosen();
			}
		}

		// The reminder's state, and nothing else: when its counts started (UTC: debug mode turned on, or the reminder postponed), the
		// EVE-O sessions started since, and whether the player said never to remind them. Cleared when debug mode is turned off
		public DateTime? DebugModeSince
		{
			get => this._debugModeSince;
			set
			{
				this._debugModeSince = value;
				this.MarkDebugModeChosen();
			}
		}

		public int DebugModeSessions
		{
			get => this._debugModeSessions;
			set
			{
				this._debugModeSessions = value;
				this.MarkDebugModeChosen();
			}
		}

		public bool DebugModeReminderOff
		{
			get => this._debugModeReminderOff;
			set
			{
				this._debugModeReminderOff = value;
				this.MarkDebugModeChosen();
			}
		}

		// Debug mode was a profile's setting earlier: the first load after that took it from the active profile (the file says so)
		public bool DebugModeMigrated { get; set; }

		// A value set by the player or the code is a choice the migration must never speak over, so setting one counts as the migration
		// done: DebugModeMigrated is set where the value is set, the first of the two ways, rather than the migration skipping on
		// _debugModeSet. Skipping alone is not enough: the file is saved with DebugModeMigrated still false, and the next start would
		// migrate over the saved value. It matters when the file was locked at load, which leaves the migration undone for a retry
		private void MarkDebugModeChosen()
		{
			this._debugModeSet = true;
			this.DebugModeMigrated = true;
		}

		// The first load after debug mode became app-wide takes the active profile's value and the reminder's counts, which is what the
		// player last saw in the window, and no other profile's: those are dropped, as a profile no longer holds the keys once it is
		// saved. Once: DebugModeMigrated says so from then on. Text that is no JSON object (no profile, or one that is not read) leaves
		// the defaults. Nothing is taken while this file could not be read: what it holds is not known, and the next start tries again.
		// true: the settings changed and are to be saved
		public bool TakeDebugModeFromProfile(string activeProfileJson)
		{
			if (this.DebugModeMigrated || this._lockedAtLoad || this._unreadable)
			{
				return false;
			}

			this.DebugModeMigrated = true;
			JObject profile = null;
			if (!string.IsNullOrWhiteSpace(activeProfileJson))
			{
				try
				{
					profile = JObject.Parse(activeProfileJson);
				}
				// Not a JSON object: the profile is not valid either, ConfigurationStorage.Load moves it aside and the defaults stand
				catch (JsonException)
				{
				}
			}

			if (profile?.GetValue("DebugMode", StringComparison.OrdinalIgnoreCase) is not JValue { Type: JTokenType.Boolean } on || !(bool)on)
			{
				return true;
			}

			this.DebugMode = true;
			if (profile.GetValue("DebugModeSince", StringComparison.OrdinalIgnoreCase) is JValue { Type: JTokenType.Date } since)
			{
				this.DebugModeSince = (DateTime)since;
			}

			if (profile.GetValue("DebugModeSessions", StringComparison.OrdinalIgnoreCase) is JValue { Value: long sessions })
			{
				this.DebugModeSessions = (int)Math.Clamp(sessions, 0, int.MaxValue);
			}

			if (profile.GetValue("DebugModeReminderOff", StringComparison.OrdinalIgnoreCase) is JValue { Type: JTokenType.Boolean } off)
			{
				this.DebugModeReminderOff = (bool)off;
			}

			return true;
		}

		private bool _setupWizardShownSet;

		// The setup wizard (settings GUI plan 3.10) ran or was left: it does not open by itself again. The Start page's Setup wizard
		// button opens it whatever this says. Off by default
		public bool SetupWizardShown
		{
			get => field;
			set
			{
				field = value;
				this._setupWizardShownSet = true;
			}
		}

		private bool? _charactersGroupsView;
		private bool _charactersGroupsViewSet;

		// The tab the Characters page's player picked last: true Cycle groups, false Available characters, null none yet (the page then
		// follows the profile's cycle groups). Left out of the file while null
		public bool? CharactersGroupsView
		{
			get => this._charactersGroupsView;
			set
			{
				this._charactersGroupsView = value;
				this._charactersGroupsViewSet = true;
			}
		}

		private bool _lastPageSet;

		// Legacy: the page the settings window was left on (its key, such as "CharactersTabPage"), written by older versions. It is read
		// so an old file loads (kept across a reload of the file), but nothing uses it and it is never written: the window opens on
		// General at every start
		public string LastPage
		{
			get => field;
			set
			{
				field = value;
				this._lastPageSet = true;
			}
		}

		// A save failed: it is to be tried again (until one succeeds), whether or not the route is on
		public bool SavePending { get; set; }

		// The path to the settings file on disk
		public string Path { get; set; }

		// Set while the player's file still lies in an old place, which a lock kept it from leaving (ConfigurationStorage): brings it to
		// Path, and false says it is still not there. Until it is, nothing is written at Path and its absence is no answer
		internal Func<bool> BringIn { get; set; }

		private bool TryBringIn()
		{
			return (this.BringIn == null) || this.BringIn();
		}

		// What the route learned. Never null
		public LauncherIdentityStore LauncherIdentity { get; private set; }

		private readonly List<ImportedCharacterEntry> _importedCharacters = new List<ImportedCharacterEntry>();

		// Characters brought in by character import (plan 4.7): (id, tenant) pairs. Names live in LauncherIdentity.
		// Never null.
		public IReadOnlyList<ImportedCharacterEntry> ImportedCharacters => this._importedCharacters;

		public bool AddImportedCharacter(long id, string tenant)
		{
			if ((id <= 1) || string.IsNullOrWhiteSpace(tenant))
			{
				return false;
			}

			string normalizedTenant = tenant.Trim();
			if (this._importedCharacters.Any(entry => (entry.Id == id) && string.Equals(entry.Tenant, normalizedTenant, StringComparison.OrdinalIgnoreCase)))
			{
				return false;
			}

			this._importedCharacters.Add(new ImportedCharacterEntry(id, normalizedTenant));
			return true;
		}

		public void SetImportedCharacters(IEnumerable<ImportedCharacterEntry> entries)
		{
			this._importedCharacters.Clear();
			if (entries == null)
			{
				return;
			}

			foreach (ImportedCharacterEntry entry in entries)
			{
				if (entry != null)
				{
					this.AddImportedCharacter(entry.Id, entry.Tenant);
				}
			}
		}

		public bool RemoveImportedCharacter(long id, string tenant)
		{
			if (string.IsNullOrWhiteSpace(tenant))
			{
				return false;
			}

			string normalizedTenant = tenant.Trim();
			int removed = this._importedCharacters.RemoveAll(entry => (entry.Id == id) && string.Equals(entry.Tenant, normalizedTenant, StringComparison.OrdinalIgnoreCase));
			return removed > 0;
		}

		// The file could not be read as settings, or was not read at all (locked, no access): a copy of it is kept before it is
		// written over, and nothing is written when the copy can't be made (see Save)
		private bool _unreadable;
		// The file was there but could not be opened at load (locked, no access): what it holds is not known yet, and the first
		// save reads it once more and takes it in (see Save)
		private bool _lockedAtLoad;
		// The file was there but not read (locked, no access, or text that is no settings file): the player's answers to the update check
		// and to the game log features are not known, so both read as refused (CheckForUpdates, DisableGameLogFeatures) until the file is
		// read or the player answers again. EVE-O never asks the network or reads EVE's logs on an answer it could not read. Only the
		// session's values: nothing is written for it, and a later save writes what the two read then, the game log's with a mark that it is
		// no answer (GameLogAnswerUnknown)
		private bool _answersUnknown;

		// A read of the file another program holds for a moment (a scanner, a sync client) is tried again this many times, after a short
		// wait that grows with each try, before the file counts as not read
		private const int ReadRetries = 3;
		private const int ReadRetryWaitMs = 50;

		private readonly Lock _saveLock = new Lock();
		// Lives for the process, never disposed
		private readonly ManualResetEventSlim _idleEvent = new ManualResetEventSlim(true);
		private byte[] _pendingBytes;
		private string _pendingPath;
		private bool _workerRunning;
		private int _writeCount;

		// How many times a serialized state was written to disk
		public int WriteCount => this._writeCount;

		// An alternative runner for the worker write (null: Task.Run); for tests
		public Action<Action> RunOnWorker { get; set; }

		// An alternative save implementation (null: writes to disk); for tests
		public Func<string, bool, bool> SaveAction { get; set; }

		// A callback that receives error messages when a write fails
		public Action<string> Log { get; set; }

		// Receives what Log would when no Log is set (the launcher route sets Log only while it runs, and clears it): the settings
		// file's problems are told whether or not that route runs. Set once by ConfigurationStorage, which has the cycle log
		internal static Action<string> FallbackLog { get; set; }

		// A failed write is told once, until a write goes through again: the retry every 30 seconds adds no row of its own
		private bool _failureTold;

		private static void Tell(Action<string> log, string text)
		{
			(log ?? AppSettings.FallbackLog)?.Invoke(text);
		}

		private void TellFailure(string text)
		{
			if (!this._failureTold)
			{
				this._failureTold = true;
				AppSettings.Tell(this.Log, text);
			}
		}

		public AppSettings(Action<string> log = null)
		{
			this.Log = log;
			this.LauncherIdentity = new LauncherIdentityStore(log);
		}

		public string ToJson()
		{
			return JsonConvert.SerializeObject(new FileData
			{
				CreatedByVersion = this._createdByVersion,
				AppVersion = AppVersionStamp.Current,
				Theme = this.Theme,
				SettingsWindowAlwaysOnTop = this.SettingsWindowAlwaysOnTop,
				TellLoginScreensApart = this.TellLoginScreensApart,
				LauncherBackfillDone = this.LauncherBackfillDone,
				DisableGameLogFeatures = this.DisableGameLogFeatures,
				GameLogAnswerUnknown = (this.DisableGameLogFeatures && !this.GameLogRefusalGiven) ? true : null,
				CheckForUpdates = this.CheckForUpdates,
				UpdateSkippedVersion = this.UpdateSkippedVersion,
				UpdateSource = this.UpdateSource,
				DebugMode = this.DebugMode,
				DebugModeSince = this.DebugModeSince,
				DebugModeSessions = this.DebugModeSessions,
				DebugModeReminderOff = this.DebugModeReminderOff,
				DebugModeMigrated = this.DebugModeMigrated,
				LauncherIdentity = this.LauncherIdentity.ToData(),
				ImportedCharacters = this._importedCharacters,
				ImportedCharacterNames = this._importedCharacterNames,
				SetupWizardShown = this.SetupWizardShown,
				CharactersGroupsView = this.CharactersGroupsView,
				UnknownKeys = this._unknownKeys
			}, Formatting.Indented);
		}

		// Text that doesn't read gives the defaults (setting off, nothing learned); unreadable says so
		public static AppSettings FromJson(string json, Action<string> log = null)
		{
			AppSettings settings = new AppSettings(log);
			if (string.IsNullOrWhiteSpace(json))
			{
				return settings;
			}

			try
			{
				FileData data = JsonConvert.DeserializeObject<FileData>(json);
				if (data == null)
				{
					settings._unreadable = true;
					settings._answersUnknown = true;
					AppSettings.Tell(log, "settings file read as nothing (the text is \"null\"): the defaults are used and a copy is kept before it is written over");
					return settings;
				}

				// What the file says, none when it has none: a file that predates the key is not given one
				settings._createdByVersion = data.CreatedByVersion;
				settings._theme = data.Theme;
				settings._settingsWindowAlwaysOnTop = data.SettingsWindowAlwaysOnTop;
				settings.TellLoginScreensApart = data.TellLoginScreensApart;
				settings._checkboxSet = false;
				settings.LauncherBackfillDone = data.LauncherBackfillDone;
				settings.ReadGameLogFeatures(data);
				settings._checkForUpdates = data.CheckForUpdates;
				settings.UpdateSkippedVersion = data.UpdateSkippedVersion;
				settings._updateSkippedVersionSet = false;
				settings.UpdateSource = data.UpdateSource;
				settings._updateSourceSet = false;
				settings._debugMode = data.DebugMode;
				settings._debugModeSince = data.DebugModeSince;
				settings._debugModeSessions = data.DebugModeSessions;
				settings._debugModeReminderOff = data.DebugModeReminderOff;
				settings.DebugModeMigrated = data.DebugModeMigrated;
				settings.SetupWizardShown = data.SetupWizardShown;
				settings._setupWizardShownSet = false;
				settings._charactersGroupsView = data.CharactersGroupsView;
				settings.LastPage = data.LastPage;
				settings._lastPageSet = false;
				settings._unknownKeys = data.UnknownKeys;
				settings.LauncherIdentity = LauncherIdentityStore.FromData(data.LauncherIdentity, log);
				if (data.ImportedCharacters != null)
				{
					settings.SetImportedCharacters(data.ImportedCharacters);
				}

				settings.TakeImportedCharacterNames(data.ImportedCharacterNames);
			}
			// Malformed or partially written JSON: keep unreadable flag so defaults are not saved over it
			catch (JsonException ex)
			{
				settings._unreadable = true;
				settings._answersUnknown = true;
				AppSettings.Tell(log, "settings file is not valid JSON, the defaults are used (the update check and the game log features refused) and a copy is kept before it is written over: " + ex.Message);
			}

			return settings;
		}

		// Reads the file. A missing file gives the defaults; one that can't be read gives them with the two answers refused
		// (_answersUnknown). Reading never creates or changes a file
		public static AppSettings Load(string path, Action<string> log = null)
		{
			for (int attempt = 0; ; attempt++)
			{
				try
				{
					string text = AppSettings.ReadSettingsText(path);
					AppSettings settings = (text == null) ? new AppSettings(log) : AppSettings.FromJson(text, log);
					// A file that is there but empty holds no answer of the player's: nothing is known, which is not "allowed"
					if ((text != null) && string.IsNullOrWhiteSpace(text))
					{
						settings._answersUnknown = true;
						AppSettings.Tell(log, "settings file is empty, the defaults are used (the update check and the game log features refused)");
					}

					settings.Path = path;
					return settings;
				}
				// Another program holds the file for a moment (Windows answers a sharing violation with an IOException): read again after a
				// short wait, a few times, before the file counts as not read
				catch (IOException) when (attempt < AppSettings.ReadRetries)
				{
					Thread.Sleep(AppSettings.ReadRetryWaitMs * (attempt + 1));
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					// The file is there but could not be read just now (locked by another program, no access): these are defaults,
					// not what the file says. Save keeps what the file holds and does not write over it blind.
					AppSettings.Tell(log, $"settings file {System.IO.Path.GetFileName(path)} could not be read at start ({ex.GetType().Name}): the defaults are used (the update check and the game log features refused) and nothing is written over the file until it can be read");
					return new AppSettings(log) { _lockedAtLoad = true, _answersUnknown = true, Path = path };
				}
			}
		}

		// The file's text, or null when its folder is there and the file is not. Anything else throws: File.Exists answers "no
		// file" also for a roaming folder that is offline or one access is denied to, which would read as the player never having
		// refused. A path that isn't fully qualified is one .NET built from an AppData folder it couldn't reach
		private static string ReadSettingsText(string path)
		{
			if (!System.IO.Path.IsPathFullyQualified(path))
			{
				throw new DirectoryNotFoundException("the settings folder could not be reached");
			}

			try
			{
				return File.ReadAllText(path, Encoding.UTF8);
			}
			// The one answer that means "never written"; a missing folder is a DirectoryNotFoundException and goes on
			catch (FileNotFoundException)
			{
				return null;
			}
		}

		// The file could not be opened at load. Once the lock has cleared it is read again, and what it holds is taken in under what
		// was set and learned since: the checkbox (unless it was set since) and the learned table, so the defaults are not
		// written over it. A file that opens but does not parse is kept as a copy by Save, as for any unreadable file. false: it
		// can't be opened still
		private bool TakeInTheFile(string path)
		{
			if (!this.TryBringIn())
			{
				return false;
			}

			string text;
			try
			{
				text = AppSettings.ReadSettingsText(path);
			}
			// Locked file, permission conflict or a folder that can't be reached: reload fails and existing settings stay
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}

			this._lockedAtLoad = false;
			if (text == null)
			{
				// No file in a folder that is there: no answer was kept, as when Load finds no file
				this._answersUnknown = false;
				return true;
			}

			// Empty: the answers stay unknown, so refused
			if (string.IsNullOrWhiteSpace(text))
			{
				return true;
			}

			AppSettings older = AppSettings.FromJson(text);
			if (older._unreadable)
			{
				// Opened but no settings file: the answers stay unknown, so refused, for the session
				this._unreadable = true;
				return true;
			}

			// The file's answers are known now: each one not set since is taken from it below
			this._answersUnknown = false;
			// Who created the file, which a save writes back
			this._createdByVersion = older._createdByVersion;

			if (!this._checkboxSet)
			{
				this.TellLoginScreensApart = older.TellLoginScreensApart;
				this._checkboxSet = false;
			}

			if (!this._themeSet)
			{
				this._theme = older._theme;
			}

			if (!this._settingsWindowAlwaysOnTopSet)
			{
				this._settingsWindowAlwaysOnTop = older._settingsWindowAlwaysOnTop;
			}

			this.LauncherBackfillDone |= older.LauncherBackfillDone;
			this.TakeInGameLogFeatures(older);
			if (!this._checkForUpdatesSet)
			{
				this._checkForUpdates = older._checkForUpdates;
			}

			if (!this._updateSkippedVersionSet)
			{
				this.UpdateSkippedVersion = older.UpdateSkippedVersion;
				this._updateSkippedVersionSet = false;
			}

			if (!this._updateSourceSet)
			{
				this.UpdateSource = older.UpdateSource;
				this._updateSourceSet = false;
			}

			if (!this._debugModeSet)
			{
				this._debugMode = older._debugMode;
				this._debugModeSince = older._debugModeSince;
				this._debugModeSessions = older._debugModeSessions;
				this._debugModeReminderOff = older._debugModeReminderOff;
			}

			this.DebugModeMigrated |= older.DebugModeMigrated;

			if (!this._setupWizardShownSet)
			{
				this.SetupWizardShown = older.SetupWizardShown;
				this._setupWizardShownSet = false;
			}

			if (!this._charactersGroupsViewSet)
			{
				this._charactersGroupsView = older._charactersGroupsView;
			}

			if (!this._lastPageSet)
			{
				this.LastPage = older.LastPage;
				this._lastPageSet = false;
			}

			this.ForgetInTheFileRead(older);
			this.LauncherIdentity.MergeUnder(older.LauncherIdentity.ToData());
			foreach (ImportedCharacterEntry entry in older.ImportedCharacters)
			{
				this.AddImportedCharacter(entry.Id, entry.Tenant);
			}

			this.TakeImportedCharacterNames(older.ImportedCharacterNames);

			// The keys only a newer EVE-O knows, under any this session holds
			foreach (KeyValuePair<string, JToken> pair in older._unknownKeys ?? new Dictionary<string, JToken>())
			{
				this._unknownKeys ??= new Dictionary<string, JToken>();
				this._unknownKeys.TryAdd(pair.Key, pair.Value);
			}
			return true;
		}

		// Writes the file through a temporary one first, flushed to disk, then moved over the target, so a write cut short (a full
		// disk, EVE-O ending, a crash) leaves the old file whole (as ConfigurationStorage writes a profile). false: not written
		// (the caller tries again later). Synchronous writes immediately (default); false serializes on the caller's thread and writes on a worker
		public bool Save(string path, bool synchronous = true)
		{
			try
			{
				if (string.IsNullOrEmpty(path))
				{
					path = this.Path;
				}
				else
				{
					this.Path = path;
				}

				if (string.IsNullOrEmpty(path))
				{
					this.SavePending = true;
					return false;
				}

				if (this.SaveAction != null)
				{
					return this.SaveAction(path, synchronous);
				}

				if (!this.TryBringIn() || (this._lockedAtLoad && !this.TakeInTheFile(path)))
				{
					// Still locked: nothing is written over what the file holds; tried again later
					this.TellFailure($"settings file {System.IO.Path.GetFileName(path)} is still locked: nothing is written over it, and the save is tried again later");
					this.SavePending = true;
					return false;
				}

				if (this._unreadable && File.Exists(path))
				{
					// What could not be read is kept once, not lost to the first save. A file that is still locked can't be copied
					// either: then nothing is written (false, tried again later) rather than writing over what it holds
					// The copy of an earlier episode stays: this one has the time in its name, as a .bad profile has
					string copyPath = path + ".unreadable";
					if (File.Exists(copyPath))
					{
						copyPath = path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unreadable";
					}

					File.Copy(path, copyPath, true);
					AppSettings.Tell(this.Log, $"settings file {System.IO.Path.GetFileName(path)} could not be read: a copy of it is kept as {System.IO.Path.GetFileName(copyPath)}");
				}

				this._unreadable = false;
				byte[] bytes = new UTF8Encoding(false).GetBytes(this.ToJson());

				if (synchronous)
				{
					this.Flush();
					return this.WriteBytesToFile(path, bytes);
				}

				lock (this._saveLock)
				{
					this._pendingBytes = bytes;
					this._pendingPath = path;
					if (!this._workerRunning)
					{
						this._workerRunning = true;
						this._idleEvent.Reset();
						Action work = this.WorkerLoop;
						if (this.RunOnWorker != null)
						{
							this.RunOnWorker(work);
						}
						else
						{
							Task.Run(work);
						}
					}
				}

				return true;
			}
			// Locked or read-only settings file: flag save as pending to retry later
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				this.SavePending = true;
				this.TellFailure("failed: " + ex.GetType().Name + " (saving " + System.IO.Path.GetFileName(path) + ")");
				return false;
			}
		}

		public bool Save(bool synchronous = true) => this.Save(this.Path, synchronous);

		private void WorkerLoop()
		{
			while (true)
			{
				byte[] bytes;
				string path;
				lock (this._saveLock)
				{
					if (this._pendingBytes == null)
					{
						this._workerRunning = false;
						this._idleEvent.Set();
						return;
					}

					bytes = this._pendingBytes;
					path = this._pendingPath;
					this._pendingBytes = null;
					this._pendingPath = null;
				}

				this.WriteBytesToFile(path, bytes);
			}
		}

		private bool WriteBytesToFile(string path, byte[] bytes)
		{
			try
			{
				AtomicFile.WriteAllBytes(path, bytes);
				this.SavePending = false;
				this._failureTold = false;
				Interlocked.Increment(ref this._writeCount);
				return true;
			}
			// Locked or read-only settings file: flag save as pending to retry later
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				this.SavePending = true;
				this.TellFailure("failed: " + ex.GetType().Name + " (saving " + System.IO.Path.GetFileName(path) + ")");
				return false;
			}
		}

		// Waits for any queued worker writes to complete and flush to disk
		public bool Flush()
		{
			this._idleEvent.Wait();
			return !this.SavePending;
		}
	}

	public sealed class ImportedCharacterEntry : IEquatable<ImportedCharacterEntry>
	{
		public long Id { get; set; }
		public string Tenant { get; set; }

		public ImportedCharacterEntry()
		{
		}

		public ImportedCharacterEntry(long id, string tenant)
		{
			this.Id = id;
			this.Tenant = tenant;
		}

		public bool Equals(ImportedCharacterEntry other)
		{
			if (other is null)
			{
				return false;
			}

			return (this.Id == other.Id) && string.Equals(this.Tenant, other.Tenant, StringComparison.OrdinalIgnoreCase);
		}

		public override bool Equals(object obj) => this.Equals(obj as ImportedCharacterEntry);

		public override int GetHashCode()
		{
			unchecked
			{
				return (this.Id.GetHashCode() * 397) ^ (this.Tenant != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(this.Tenant) : 0);
			}
		}
	}
}
