using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
    // NOTE: implements IDisposable so LightInject disposes the watcher with the singleton.
    sealed class ConfigurationStorage : IConfigurationStorage, IDisposable
    {
        private const string CONFIG_FOLDER_NAME = "EVE-O Preview";
        private const string PROFILES_FOLDER_NAME = "Profiles";
        private const string PROFILE_FILE_EXTENSION = ".json";
        private const string DEFAULT_PROFILE_NAME = "Default";
        private const string ACTIVE_PROFILE_POINTER_NAME = "EVE-O-Preview.active-profile";
        // The profile hotkeys (ProfileHotkeyMap), next to the pointer. Not a .json name: that would list it as a profile
        private const string PROFILE_HOTKEYS_NAME = "EVE-O-Preview.profile-hotkeys";
        // The restart record (ClientRecord), next to it, by the same rule: not a .json name
        private const string CLIENT_RECORD_NAME = "EVE-O-Preview.client-record";
        // The settings for the whole of EVE-O (AppSettings), next to it, by the same rule: not a .json name
        private const string APP_SETTINGS_NAME = "EVE-O-Preview.app-settings";
        private const string LEGACY_CONFIG_FILE_NAME = "EVE-O-Preview.json";
        private const int DEBOUNCE_MS = 400;

        private static readonly DefaultContractResolver ProfileContractResolver = new DefaultContractResolver();

        private readonly IAppConfig _appConfig;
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

        public ConfigurationStorage(IAppConfig appConfig, IThumbnailConfiguration thumbnailConfiguration)
        {
            this._appConfig = appConfig;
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
            if (string.IsNullOrEmpty(active) || !File.Exists(this.GetProfilePath(active)))
            {
                active = this.GetProfileNames().FirstOrDefault() ?? DEFAULT_PROFILE_NAME;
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
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        if (attempt < 4)
                        {
                            Thread.Sleep(200);
                        }
                    }
                    catch (Exception)
                    {
                        break;
                    }
                }

                if (!readSucceeded)
                {
                    this._activeProfileUnreadableAtStart = true;
                    string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
                    ApplyRawData(defaults);
                    this._thumbnailConfiguration.ApplyRestrictions();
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
                            string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
                            ApplyRawData(defaults);
                            this._thumbnailConfiguration.ApplyRestrictions();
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

        // Writes to a temporary file first, then moves it over the target, so a write cut short (a full disk, EVE-O ending, a
        // crash) leaves the old file whole instead of an empty or partial one. Throws as File.WriteAllText and File.Move do
        private static void WriteFileAtomic(string path, string content)
        {
            string temporary = path + ".tmp";
            try
            {
                // Flushed to disk before the move: a power cut after the move must not leave an empty file in the profile's place
                using (FileStream stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                File.Move(temporary, path, true);
            }
            catch
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception)
                {
                }

                throw;
            }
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

        #region Profiles
        public IReadOnlyList<string> GetProfileNames()
        {
            string dir = this.GetProfilesDirectory();
            try
            {
                return Directory.GetFiles(dir, "*" + PROFILE_FILE_EXTENSION)
                    .Select(Path.GetFileNameWithoutExtension)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new List<string>();
            }
        }

        // Creates a new profile as a copy of the current live configuration.
        public bool CreateProfile(string name)
        {
            if (!IsValidProfileName(name))
            {
                return false;
            }

            string path = this.GetProfilePath(name);
            if (File.Exists(path))
            {
                return false;
            }

            string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
            try
            {
                ConfigurationStorage.WriteFileAtomic(path, rawData);
                this.ForgetProfileHotkey(name);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public bool DeleteProfile(string name)
        {
            // Never delete the active profile or the last remaining one.
            if (string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string path = this.GetProfilePath(name);
            if (!File.Exists(path) || this.GetProfileNames().Count <= 1)
            {
                return false;
            }

            try
            {
                File.Delete(path);
                this.ForgetProfileHotkey(name);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Loads another profile into the live configuration and re-points the watcher.
        public bool SwitchProfile(string name)
        {
            string path = this.GetProfilePath(name);
            if (!File.Exists(path))
            {
                return false;
            }

            string rawData;
            lock (_ioSyncRoot)
            {
                try
                {
                    rawData = File.ReadAllText(path);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // Held or being replaced by an editor at this moment: no switch (the caller says so)
                    return false;
                }
            }

            if (!IsValidConfig(rawData))
            {
                return false;
            }

            try
            {
                ApplyRawData(rawData);
            }
            catch (Exception)
            {
                // The file read as a profile a moment ago, so this is not expected: no switch, as for an invalid file
                return false;
            }

            this._activeProfileUnreadableAtStart = false;
            this._activeProfileName = name;
            _lastWrittenHash = ComputeHash(rawData);
            this.WriteActiveProfilePointer(name);
            this.StartWatching(path);

            // An edit saved between the read above and the new watcher raised no event: read the file again for it
            if (this.HasUnappliedEdit())
            {
                ConfigurationStorage.ArmDebounce(_debounceTimer);
            }

            // The profile hotkeys file, read again at each switch as at the start (a hand edit of it shows then)
            this._profileHotkeysUnreadable = !this._profileHotkeys.Load(this.GetProfileHotkeysPath());

            return true;
        }

        // Resets the active profile's live configuration to factory defaults and saves it.
        public void ResetActiveProfileToDefaults()
        {
            string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
            ThumbnailConfiguration loaded = ParseProfile(defaults);
            CopyProfileData(loaded, this._thumbnailConfiguration);
            this.Save(true);
        }

        // Writes the current live configuration to an arbitrary file the user picked.
        public bool ExportProfile(string destinationPath)
        {
            string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
            try
            {
                ConfigurationStorage.WriteFileAtomic(destinationPath, rawData);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Imports an external config file as a NEW profile (named from the file, de-duplicated).
        // Returns the new profile name, or null on failure. Old-format files are accepted and
        // migrate to the new schema when the profile is activated.
        public string ImportProfile(string sourcePath)
        {
            string rawData;
            try
            {
                rawData = File.ReadAllText(sourcePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }

            if (!IsValidConfig(rawData))
            {
                return null;
            }

            string baseName = Path.GetFileNameWithoutExtension(sourcePath);
            if (!IsValidProfileName(baseName))
            {
                baseName = "Imported";
            }

            string name = baseName;
            int suffix = 2;
            while (File.Exists(this.GetProfilePath(name)))
            {
                name = baseName + " (" + suffix + ")";
                suffix++;
            }

            try
            {
                ConfigurationStorage.WriteFileAtomic(this.GetProfilePath(name), rawData);
                this.ForgetProfileHotkey(name);
                return name;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        // Every profile's settings: the live ones for the active profile, the file's for the others. A profile that can't
        // be read is left out. For the conflict checks of the profile hotkeys.
        public IReadOnlyList<KeyValuePair<string, IThumbnailConfiguration>> GetProfileConfigurations()
        {
            List<KeyValuePair<string, IThumbnailConfiguration>> configurations = new List<KeyValuePair<string, IThumbnailConfiguration>>();
            foreach (string name in this.GetProfileNames())
            {
                if (string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
                {
                    configurations.Add(new KeyValuePair<string, IThumbnailConfiguration>(name, this._thumbnailConfiguration));
                    continue;
                }

                try
                {
                    string rawData;
                    lock (_ioSyncRoot)
                    {
                        rawData = File.ReadAllText(this.GetProfilePath(name));
                    }

                    configurations.Add(new KeyValuePair<string, IThumbnailConfiguration>(name, ParseProfile(rawData)));
                }
                catch (Exception)
                {
                }
            }

            return configurations;
        }
        #endregion

        #region Profile hotkeys
        // Profile name -> key text, for the profiles that exist, named as their files are
        public IReadOnlyDictionary<string, string> GetProfileHotkeys()
        {
            return this.GetProfileNames()
                .Select(name => new KeyValuePair<string, string>(name, this._profileHotkeys.Get(name)))
                .Where(entry => entry.Value != null)
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        }

        // Sets a profile's key, or clears it (null). The file is written only when the mapping changed: players who set
        // no profile hotkey never get one
        public bool SetProfileHotkey(string profileName, string hotkey)
        {
            if (!File.Exists(this.GetProfilePath(profileName)) || !this._profileHotkeys.Set(profileName, hotkey))
            {
                return false;
            }

            this.SaveProfileHotkeys();
            return true;
        }

        private void ForgetProfileHotkey(string profileName)
        {
            if (this._profileHotkeys.Remove(profileName))
            {
                this.SaveProfileHotkeys();
            }
        }

        // Also drops the keys of profiles deleted outside EVE-O, since it writes anyway
        private void SaveProfileHotkeys()
        {
            this._profileHotkeys.RemoveMissing(name => File.Exists(this.GetProfilePath(name)));
            string path = this.GetProfileHotkeysPath();
            try
            {
                if (this._profileHotkeysUnreadable)
                {
                    File.Copy(path, path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                    this._profileHotkeysUnreadable = false;
                }

                this._profileHotkeys.Save(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        #endregion

        #region Hot reload (issue #94)
        // On the window thread, from Load and SwitchProfile
        private void StartWatching(string filename)
        {
            string dir = Path.GetDirectoryName(filename);
            string name = Path.GetFileName(filename);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return;
            }

            // Another file gets a timer of its own, and the old one is let go with any debounce it has pending: an edit
            // of the profile switched away from is never read from the new profile's file, nor applied to it. A load of
            // the same file keeps the timer, and so an edit that is waiting for quiet.
            bool sameFile = _debounceTimer != null && string.Equals(filename, _watchedPath, StringComparison.OrdinalIgnoreCase);
            if (!sameFile)
            {
                _debounceTimer?.Dispose();
                Timer timer = null;
                timer = new Timer(_ => OnDebouncedChange(timer, filename), null, Timeout.Infinite, Timeout.Infinite);
                _debounceTimer = timer;
                _watchedPath = filename;
            }

            // The same file watched already: the watcher is kept too, so no change is lost between two watchers
            if (sameFile && _watcher != null)
            {
                return;
            }

            // Re-point the watcher (the active profile file can change when switching profiles).
            Timer debounceTimer = _debounceTimer;
            _watcher?.Dispose();
            _watcher = new FileSystemWatcher(dir, name)
            {
                // FileName matters: many editors save atomically via temp-file + rename.
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
            };
            _watcher.Changed += (sender, e) => ArmDebounce(debounceTimer);
            _watcher.Created += (sender, e) => ArmDebounce(debounceTimer);
            _watcher.Renamed += (sender, e) => ArmDebounce(debounceTimer);
            _watcher.EnableRaisingEvents = true;
        }

        // Editors fire several events per save; coalesce them and wait for quiet. A timer let go meanwhile (another
        // profile activated, or EVE-O closing) is left alone.
        private static void ArmDebounce(Timer timer)
        {
            try
            {
                timer.Change(DEBOUNCE_MS, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        // On the timer's thread: reads the file the timer was made for. The check and the apply are left to the window
        // thread, where the profile switches, loads and saves run, so they happen one at a time.
        private void OnDebouncedChange(Timer timer, string filename)
        {
            string rawData;
            string lastWrittenHash;

            lock (_ioSyncRoot)
            {
                try
                {
                    if (!File.Exists(filename))
                    {
                        return;
                    }

                    rawData = File.ReadAllText(filename);
                }
                catch (IOException)
                {
                    // Still locked by the editor — retry shortly.
                    ArmDebounce(timer);
                    return;
                }
                catch (UnauthorizedAccessException)
                {
                    // The same: a file an editor is replacing can't be opened for a moment.
                    ArmDebounce(timer);
                    return;
                }

                // This content is the result of our own Save() — not an external edit.
                lastWrittenHash = _lastWrittenHash;
                if (ComputeHash(rawData) == lastWrittenHash)
                {
                    return;
                }
            }

            // Validate BEFORE mutating the live config (same philosophy as issue #15).
            if (!TryParseProfile(rawData, out string error))
            {
                // An editor that writes slowly leaves a half-written file for a moment: look once more after another
                // debounce, and tell only if it is the same file and still unreadable (a changed file has its own event)
                Thread.Sleep(DEBOUNCE_MS);
                lock (_ioSyncRoot)
                {
                    try
                    {
                        if (File.ReadAllText(filename) != rawData)
                        {
                            return;
                        }
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        return;
                    }
                }

                CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"reload rejected for {Path.GetFileName(filename)}: {error}"));

                // Until the file is fixed no save is made, so the user is told (on the window thread, like a reload)
                this._dispatcher.BeginInvoke(new Action(() => this.RejectReload(timer, filename, error)));
                return;
            }

            // Queued: the timer's thread never waits for the window thread.
            this._dispatcher.BeginInvoke(new Action(() => this.ApplyReload(timer, filename, rawData, lastWrittenHash)));
        }

        // On the window thread: applies what OnDebouncedChange read, if the file is still the active profile's and
        // hasn't been saved or loaded since.
        private void ApplyReload(Timer timer, string filename, string rawData, string lastWrittenHash)
        {
            try
            {
                // Another profile was activated since the read: the edit stays in its own file, loaded with its profile.
                // The new profile's HasUnappliedEdit compares its own file with what was loaded from it.
                if (timer != _debounceTimer
                    || !string.Equals(filename, this.GetProfilePath(this._activeProfileName), StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Saved, loaded or reset since the read, which may have written over it: read the file again.
                if (_lastWrittenHash != lastWrittenHash)
                {
                    ArmDebounce(timer);
                    return;
                }

                ApplyRawData(rawData);
                _lastWrittenHash = ComputeHash(rawData);
                this._activeProfileUnreadableAtStart = false;
            }
            catch (Exception)
            {
                return; // keep the previous good config
            }

            this.ConfigurationReloaded?.Invoke();
        }

        // On the window thread: tells of an edit that can't be read, if the file is still the active profile's
        private void RejectReload(Timer timer, string filename, string error)
        {
            if (timer != _debounceTimer
                || !string.Equals(filename, this.GetProfilePath(this._activeProfileName), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            this.ConfigurationReloadRejected?.Invoke(error);
        }

        // Whether the JSON is a profile a load applies: it is read as the load reads it, so an empty, blank or "null" file
        // (which Json.NET deserializes to null, without an error) isn't one
        private static bool IsValidConfig(string rawData)
        {
            return TryParseProfile(rawData, out _);
        }

        // As IsValidConfig, with Json.NET's message when it isn't (it names the line and position)
        private static bool TryParseProfile(string rawData, out string error)
        {
            try
            {
                ParseProfile(rawData);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
        #endregion

        #region Restart record
        public IReadOnlyList<ClientRecordEntry> LoadClientRecord()
        {
            try
            {
                return ClientRecord.Load(this.GetClientRecordPath());
            }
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
                ClientRecord.Save(this.GetClientRecordPath(), record);
                return true;
            }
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
        private string GetConfigDirectory()
        {
            // SpecialFolder.ApplicationData is cross-platform under .NET 8:
            //   Windows -> %APPDATA%, Linux -> ~/.config, Windows-on-Wine -> prefix AppData.
            string baseDir = Program.UseAppdata ?
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), CONFIG_FOLDER_NAME): AppContext.BaseDirectory;
            try
            {
                Directory.CreateDirectory(baseDir);
            }
            catch (IOException)
            { 
            }
			return baseDir;
        }

        private string GetProfilesDirectory()
        {
            string dir = Path.Combine(this.GetConfigDirectory(), PROFILES_FOLDER_NAME);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private string GetProfilePath(string name)
        {
            return Path.Combine(this.GetProfilesDirectory(), name + PROFILE_FILE_EXTENSION);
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
                return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
            }
            catch (IOException)
            {
                return null;
            }
        }

        private void WriteActiveProfilePointer(string name)
        {
            try
            {
                File.WriteAllText(this.GetActiveProfilePointerPath(), name);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A read-only pointer file ends no switch (it used to end EVE-O)
            }
        }

        // One-time lift of a single legacy config into Profiles\Default.json.
        private void MigrateToProfiles(string profilesDir)
        {
            if (Directory.GetFiles(profilesDir, "*" + PROFILE_FILE_EXTENSION).Any())
            {
                return;
            }

            string legacyName = string.IsNullOrEmpty(this._appConfig.ConfigFileName)
                ? LEGACY_CONFIG_FILE_NAME
                : this._appConfig.ConfigFileName;
            string legacyAppData = Path.Combine(this.GetConfigDirectory(), legacyName);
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
            catch (IOException)
            {
            }
        }
        #endregion

        private static bool IsValidProfileName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && (name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        }

        private static string ComputeHash(string text)
        {
            using SHA256 sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        public void Dispose()
        {
            _watcher?.Dispose();
            _debounceTimer?.Dispose();
            _debounceTimer = null; // a reload still queued for the window thread is dropped
        }
    }
}