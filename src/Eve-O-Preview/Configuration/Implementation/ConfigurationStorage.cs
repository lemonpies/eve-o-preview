using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace EveOPreview.Configuration.Implementation
{
    // NOTE: implements IDisposable so LightInject disposes the watcher with the singleton.
    sealed partial class ConfigurationStorage : IConfigurationStorage, IDisposable
    {
        internal const string CONFIG_FOLDER_NAME = "EVE-O Preview";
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

        private static readonly DefaultContractResolver ProfileContractResolver = new DefaultContractResolver();

        private readonly IThumbnailConfiguration _thumbnailConfiguration;
        private readonly ProfileHotkeyMap _profileHotkeys = new ProfileHotkeyMap();
        // The mapping's file couldn't be read: a copy is kept before it's written over
        private bool _profileHotkeysUnreadable;
        private readonly object _ioSyncRoot = new object();

        private FileSystemWatcher _watcher;
        // Reads the watched file once it's quiet. One timer per file: it reads only the file it was made for
        private Timer _debounceTimer;
        private string _watchedPath;
        private string _lastWrittenHash;
        private string _activeProfileName;
        // The window thread, where a reload is checked and applied (see ApplyReload)
        private readonly Dispatcher _dispatcher;

        public ConfigurationStorage(IThumbnailConfiguration thumbnailConfiguration)
        {
            this._thumbnailConfiguration = thumbnailConfiguration;
            this._activeProfileName = DEFAULT_PROFILE_NAME;

            // Created on the window thread, as MainFormPresenter's dependency (like ThumbnailManager's dispatcher)
            this._dispatcher = Dispatcher.CurrentDispatcher;
        }

        /// <summary>
        /// Raised on the window thread after the active profile file is edited externally and
        /// successfully reloaded (issue #94).
        /// </summary>
        public event Action ConfigurationReloaded;

        /// <summary>
        /// Raised on the window thread when the active profile file is edited externally but can't be read as a profile.
        /// The edit isn't applied and no save is made until it is fixed; the text says what is wrong and where.
        /// </summary>
        public event Action<string> ConfigurationReloadRejected;

        public string ActiveProfileName => this._activeProfileName;
        public bool ActiveProfileCorruptedAtStart => this._activeProfileCorruptedAtStart;
        public bool ActiveProfileUnreadableAtStart => this._activeProfileUnreadableAtStart;
        private bool _activeProfileCorruptedAtStart;
        private bool _activeProfileUnreadableAtStart;
        private string _currentConfiguration = "";

        public void Load()
        {
            this._activeProfileCorruptedAtStart = false;
            this._activeProfileUnreadableAtStart = false;
            string profilesDir = this.GetProfilesDirectory();

            this.MigrateToProfiles(profilesDir);

            string active = this.ReadActiveProfilePointer();
            if (string.IsNullOrEmpty(active) || !IsValidProfileName(active) || !File.Exists(this.GetProfilePath(active)))
            {
                IReadOnlyList<string> profileNames = this.GetProfileNames();
                active = profileNames.Count > 0 ? profileNames[0] : DEFAULT_PROFILE_NAME;
            }
            this._activeProfileName = active;

            string activePath = this.GetProfilePath(this._activeProfileName);

            if (File.Exists(activePath))
            {
                string rawData = null;
                bool readSucceeded = false;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        rawData = File.ReadAllText(activePath);
                        readSucceeded = true;
                        break;
                    }
                    // File locked by external editor or backup tool: retry up to 5 times
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        if (attempt < 4)
                        {
                            Thread.Sleep(200);
                        }
                    }
                    // Non-IO or unexpected failure reading profile JSON: treat as unreadable
                    catch (Exception)
                    {
                        break;
                    }
                }

                if (!readSucceeded)
                {
                    this._activeProfileUnreadableAtStart = true;
                    this.ApplyDefaults();
                }
                else
                {
                    bool valid = rawData != null && IsValidConfig(rawData);
                    if (valid)
                    {
                        try
                        {
                            ApplyRawData(rawData);
                            _lastWrittenHash = ComputeHash(rawData);
                        }
                        // Malformed JSON or invalid profile structure: proceed to retry or quarantine
                        catch (Exception)
                        {
                            valid = false;
                        }
                    }

                    if (!valid)
                    {
                        // Retry read once more after 200 ms before calling the file malformed (mid-write protection)
                        try
                        {
                            Thread.Sleep(200);
                            string retryData = File.ReadAllText(activePath);
                            if (retryData != null && IsValidConfig(retryData))
                            {
                                ApplyRawData(retryData);
                                _lastWrittenHash = ComputeHash(retryData);
                                valid = true;
                            }
                        }
                        // Second read attempt failed while waiting for mid-write to finish
                        catch (Exception)
                        {
                        }
                    }

                    if (!valid)
                    {
                        string badPath = Path.Combine(profilesDir, this._activeProfileName + ".bad");
                        if (File.Exists(badPath))
                        {
                            // The .bad of an earlier start stays: this one has the time in its name
                            badPath = Path.Combine(profilesDir, this._activeProfileName + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bad");
                        }

                        bool moveSucceeded = false;
                        try
                        {
                            File.Move(activePath, badPath, true);
                            moveSucceeded = true;
                        }
                        // Quarantine move failed: startup must continue with defaults regardless
                        catch (Exception)
                        {
                        }

                        if (moveSucceeded)
                        {
                            this._activeProfileCorruptedAtStart = true;
                            string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
                            ThumbnailConfiguration loaded = ParseProfile(defaults);
                            CopyProfileData(loaded, this._thumbnailConfiguration);
                            this._thumbnailConfiguration.ApplyRestrictions();
                            this.Save(true);
                        }
                        else
                        {
                            // If move to .bad fails, do not overwrite original file: treat like unreadable at start
                            this._activeProfileUnreadableAtStart = true;
                            this.ApplyDefaults();
                        }
                    }
                }
            }
            else
            {
                // Nothing on disk: write a default profile from the current (default) configuration.
                this._thumbnailConfiguration.ApplyRestrictions();
                this.Save(true);
            }

            this.WriteActiveProfilePointer(this._activeProfileName);
            this.StartWatching(activePath);
            this._profileHotkeysUnreadable = !this._profileHotkeys.Load(this.GetProfileHotkeysPath());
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
			if (this._activeProfileUnreadableAtStart || this.HasUnappliedEdit() || (!force && !this.IsDirty()))
			{
				return;
			}

			string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
			string filename = this.GetProfilePath(this._activeProfileName);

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
				}
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					_currentConfiguration = previousConfiguration;

					// If the write threw, check whether the file on disk was untouched or partially written/truncated.
					try
					{
						if (File.Exists(filename))
						{
							string diskContent = File.ReadAllText(filename);
							string diskHash = ComputeHash(diskContent);
							if (!IsValidConfig(diskContent))
							{
								// The write failed partway, leaving a partial or corrupted file.
								// Adopt its hash as _lastWrittenHash so:
								// 1) The watcher recognizes this event as our own write and does not reload the broken file as an outside edit.
								// 2) HasUnappliedEdit() evaluates to false instead of permanently blocking future saves.
								// 3) IsDirty() remains true, allowing the next Save() to repair the file.
								_lastWrittenHash = diskHash;
							}
							else
							{
								// The file on disk is valid JSON (e.g. untouched with previousHash, or an outside edit).
								_lastWrittenHash = previousHash;
							}
						}
						else
						{
							_lastWrittenHash = previousHash;
						}
					}
					catch
					{
						// File I/O or access error while inspecting the disk file after a failed write.
						_lastWrittenHash = previousHash;
					}

					// Ignore error if for some reason the updated config cannot be written down.
				}
			}
		}

        // True when the active profile's file was changed outside EVE-O and the change isn't applied: the reload still
        // waits for quiet, or the file can't be read as a profile. A save now would write over that edit
        public bool HasUnappliedEdit()
        {
            string filename = this.GetProfilePath(this._activeProfileName);
            lock (_ioSyncRoot)
            {
                try
                {
                    return File.Exists(filename) && (ComputeHash(File.ReadAllText(filename)) != _lastWrittenHash);
                }
                catch (IOException)
                {
                    return true; // still being written
                }
                // File locked or inaccessible during change check: treat as changed to recheck next cycle
                catch (UnauthorizedAccessException)
                {
                    return true;
                }
            }
        }

        // Loads a profile's JSON into the live configuration. Every setting the JSON leaves out takes its default: the
        // file omits several settings while they are at their default (DefaultValueHandling.Ignore, ShouldSerialize...),
        // and an older or hand-edited file may lack others. Populating the live object directly would keep the previous
        // profile's values for those.
        private void ApplyRawData(string rawData)
        {
            // Build the profile on a fresh configuration first. If the JSON can't be read, the live one stays as it was.
            ThumbnailConfiguration loaded = ParseProfile(rawData);

            // The live object is shared with the other services, so it can't be replaced: copy the profile into it.
            CopyProfileData(loaded, this._thumbnailConfiguration);

            // Store current configuration for dirty processing: EVE-O's own serialization of what was loaded rather than
            // the file text, so "dirty" means "changed since loaded" also for a file not written by EVE-O itself.
            _currentConfiguration = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
        }

        private void ApplyDefaults()
        {
            string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
            ApplyRawData(defaults);
            this._thumbnailConfiguration.ApplyRestrictions();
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

            ThumbnailConfiguration loaded = new ThumbnailConfiguration();
            JsonConvert.PopulateObject(rawData, loaded, jsonSerializerSettings);

            // Validate data after loading it.
            loaded.ApplyRestrictions();
            return loaded;
        }

        // Copies every member a profile file can hold, the same members Json.NET reads and writes, so a setting added
        // later is covered. [JsonIgnore] members are runtime state (e.g. BackgroundMinimizeUsed) and stay as they are.
        internal static void CopyProfileData(ThumbnailConfiguration source, IThumbnailConfiguration target)
        {
            JsonObjectContract contract = (JsonObjectContract)ProfileContractResolver.ResolveContract(typeof(ThumbnailConfiguration));
            List<JsonProperty> members = contract.Properties
                .Where(property => !property.Ignored && property.Readable && property.Writable)
                .ToList();

            // Plain values first, then collections and other objects: the setters of EnableClientLayoutTracking and
            // EnablePerClientThumbnailLayouts clear the current layouts, which must be the old ones, not the new ones.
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

        public AppSettings AppSettings
        {
            get
            {
                if (this._appSettings == null)
                {
                    try
                    {
                        this._appSettings = AppSettings.Load(this.GetAppSettingsPath());
                    }
                    // The path helper creates the Profiles folder and can throw; unreadable or locked file falls back to default settings
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        this._appSettings = new AppSettings();
                    }
                }

                return this._appSettings;
            }
        }

        public bool SaveAppSettings()
        {
            try
            {
                return this.AppSettings.Save(this.GetAppSettingsPath());
            }
            // The path helper creates the Profiles folder and can throw; failed save sets SavePending and returns false
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                this.AppSettings.SavePending = true;
                return false;
            }
        }

        // Not loaded yet means nothing was saved or failed: asking does not load the file
        public bool AppSettingsSavePending => (this._appSettings != null) && this._appSettings.SavePending;
        #endregion

        #region Paths & migration (issues #94 / #128 / profiles)
        /// <summary>
        /// Decides at start-up where configuration lives. If --userappdata was passed, or if the
        /// Profiles folder next to the exe cannot be created or written to, AppData is used.
        /// When falling back to AppData and the AppData Profiles folder does not exist yet,
        /// any existing *.json profiles next to the exe are copied to AppData once without
        /// moving or deleting anything in the exe folder.
        /// </summary>
        public static bool DecideUseAppdata(bool userAppdataRequested, string exeDirectory = null, string appDataProfilesDirectory = null)
        {
            if (userAppdataRequested)
            {
                return true;
            }

            string baseDir = exeDirectory ?? AppContext.BaseDirectory;
            string exeProfilesDir = Path.Combine(baseDir, PROFILES_FOLDER_NAME);

            bool isWritable = false;
            try
            {
                // A file named Profiles where the directory should be cannot be used as a folder
                if (!File.Exists(exeProfilesDir))
                {
                    if (!Directory.Exists(exeProfilesDir))
                    {
                        Directory.CreateDirectory(exeProfilesDir);
                    }

                    if (Directory.Exists(exeProfilesDir))
                    {
                        // Probe write/delete twice with fresh names before concluding unwritable (cheap, no sleep)
                        isWritable = TryProbeFolderWritable(exeProfilesDir) || TryProbeFolderWritable(exeProfilesDir);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                isWritable = false;
            }

            if (isWritable)
            {
                return false;
            }

            // Fallback to AppData: copy existing profiles if folder exists and AppData Profiles does not exist yet
            try
            {
                if (Directory.Exists(exeProfilesDir))
                {
                    string targetDir = appDataProfilesDirectory ?? Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        CONFIG_FOLDER_NAME,
                        PROFILES_FOLDER_NAME);

                    if (!Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);

                        foreach (string sourceFile in Directory.GetFiles(exeProfilesDir, "*" + PROFILE_FILE_EXTENSION))
                        {
                            string fileName = Path.GetFileName(sourceFile);
                            string destFile = Path.Combine(targetDir, fileName);
                            if (!File.Exists(destFile))
                            {
                                File.Copy(sourceFile, destFile, false);
                            }
                        }

                        // Also copy the active-profile pointer and the profile-hotkeys file if present, never overwriting
                        string[] companionFiles = { ACTIVE_PROFILE_POINTER_NAME, PROFILE_HOTKEYS_NAME };
                        foreach (string companion in companionFiles)
                        {
                            string sourceFile = Path.Combine(exeProfilesDir, companion);
                            string destFile = Path.Combine(targetDir, companion);
                            if (File.Exists(sourceFile) && !File.Exists(destFile))
                            {
                                File.Copy(sourceFile, destFile, false);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                // Non-fatal: if copying fails, still proceed with AppData
            }

            return true;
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
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), CONFIG_FOLDER_NAME): AppContext.BaseDirectory;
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

        private string GetProfilesDirectory()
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

        private string GetAppSettingsPath()
        {
            return Path.Combine(this.GetProfilesDirectory(), APP_SETTINGS_NAME);
        }

        private string GetActiveProfilePointerPath()
        {
            return Path.Combine(this.GetProfilesDirectory(), ACTIVE_PROFILE_POINTER_NAME);
        }

        private string ReadActiveProfilePointer()
        {
            string path = this.GetActiveProfilePointerPath();
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                string name = File.ReadAllText(path).Trim();
                return IsValidProfileName(name) ? name : null;
            }
            // Active profile pointer locked or unreadable: fallback to null (default profile)
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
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

        // One-time lift of a single legacy config into Profiles\Default.json.
        private void MigrateToProfiles(string profilesDir)
        {
            if (Directory.GetFiles(profilesDir, "*" + PROFILE_FILE_EXTENSION).Length > 0)
            {
                return;
            }

            string legacyName = LEGACY_CONFIG_FILE_NAME;
            string legacyAppData = Path.Combine(ConfigurationStorage.GetConfigDirectory(), legacyName);
            string legacyExe = Path.Combine(AppContext.BaseDirectory, legacyName);
            string defaultPath = this.GetProfilePath(DEFAULT_PROFILE_NAME);

            try
            {
                if (File.Exists(legacyAppData))
                {
                    File.Copy(legacyAppData, defaultPath);
                }
                else if (File.Exists(legacyExe))
                {
                    File.Copy(legacyExe, defaultPath);
                }
                // else: no legacy file — Load() will create the default profile from defaults.
            }
            // Legacy config copy failure: Load() will create default profile from defaults
            catch (IOException)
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
            _watcher?.Dispose();
            _debounceTimer?.Dispose();
            _debounceTimer = null; // a reload still queued for the window thread is dropped
        }
    }
}