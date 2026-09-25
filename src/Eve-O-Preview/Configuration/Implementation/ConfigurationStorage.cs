using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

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
        private const string LEGACY_CONFIG_FILE_NAME = "EVE-O-Preview.json";
        private const int DEBOUNCE_MS = 400;

        private static readonly DefaultContractResolver ProfileContractResolver = new DefaultContractResolver();

        private readonly IAppConfig _appConfig;
        private readonly IThumbnailConfiguration _thumbnailConfiguration;
        private readonly IProfileHotkeys _profileHotkeys;
        private readonly object _ioSyncRoot = new object();

        private FileSystemWatcher _watcher;
        private System.Threading.Timer _debounceTimer;
        private string _lastWrittenHash;
        private string _activeProfileName;

        public ConfigurationStorage(IAppConfig appConfig, IThumbnailConfiguration thumbnailConfiguration)
        {
            this._appConfig = appConfig;
            this._thumbnailConfiguration = thumbnailConfiguration;
            this._profileHotkeys = new ProfileHotkeys();
            this._activeProfileName = DEFAULT_PROFILE_NAME;
        }

        /// <summary>
        /// Raised on a background thread after the active profile file is edited externally and
        /// successfully reloaded. Subscribers MUST marshal to the UI thread before re-registering
        /// hotkeys / refreshing thumbnails (issue #94).
        /// </summary>
        public event Action ConfigurationReloaded;

        public string ActiveProfileName => this._activeProfileName;
        private string _currentConfiguration = "";

        public void Load()
        {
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
                string rawData = File.ReadAllText(activePath);
                ApplyRawData(rawData);
                _lastWrittenHash = ComputeHash(rawData);
            }
            else
            {
                // Nothing on disk: write a default profile from the current (default) configuration.
                this._thumbnailConfiguration.ApplyRestrictions();
                this.Save();
            }

            this.WriteActiveProfilePointer(this._activeProfileName);
            this.StartWatching(activePath);
            this._profileHotkeys.Load(this.GetProfileHotkeysPath());
        }

        public bool IsDirty()
		{
			string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
			return !string.Equals(rawData, _currentConfiguration, StringComparison.Ordinal);
		}

		public void Save()
        {
            string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
            _currentConfiguration = rawData;

            string filename = this.GetProfilePath(this._activeProfileName);

            lock (_ioSyncRoot)
            {
                try
                {
                    // Record the hash *before* writing so the watcher recognises this write
                    // as our own and doesn't treat it as an external edit (issue #94).
                    _lastWrittenHash = ComputeHash(rawData);
                    File.WriteAllText(filename, rawData);
                }
                catch (IOException)
                {
                    // Ignore error if for some reason the updated config cannot be written down.
                }
            }
        }

        // Loads a profile's JSON into the live configuration. Every setting the JSON leaves out takes its default: the
        // file omits several settings while they are at their default (DefaultValueHandling.Ignore, ShouldSerialize...),
        // and an older or hand-edited file may lack others. Populating the live object directly would keep the previous
        // profile's values for those.
        private void ApplyRawData(string rawData)
        {
            JsonSerializerSettings jsonSerializerSettings = new JsonSerializerSettings
            {
                ObjectCreationHandling = ObjectCreationHandling.Replace
            };

            // Build the profile on a fresh configuration first. If the JSON can't be read, the live one stays as it was.
            ThumbnailConfiguration loaded = new ThumbnailConfiguration();
            JsonConvert.PopulateObject(rawData, loaded, jsonSerializerSettings);

            // Validate data after loading it.
            loaded.ApplyRestrictions();

            // The live object is shared with the other services, so it can't be replaced: copy the profile into it.
            CopyProfileData(loaded, this._thumbnailConfiguration);

            // Store current configuration for dirty processing: EVE-O's own serialization of what was loaded rather than
            // the file text, so "dirty" means "changed since loaded" also for a file not written by EVE-O itself.
            _currentConfiguration = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
        }

        // Copies every member a profile file can hold, the same members Json.NET reads and writes, so a setting added
        // later is covered. [JsonIgnore] members are runtime state (e.g. BackgroundMinimizeUsed) and stay as they are.
        private static void CopyProfileData(ThumbnailConfiguration source, IThumbnailConfiguration target)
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
            catch (IOException)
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
                File.WriteAllText(path, rawData);
                return true;
            }
            catch (IOException)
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
                this._profileHotkeys.DeleteProfile(name);
                this.SaveProfileHotkeys();
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public bool RenameProfile(string oldName, string newName)
        {
            if (!IsValidProfileName(newName))
            {
                return false;
            }

            string oldPath = this.GetProfilePath(oldName);
            string newPath = this.GetProfilePath(newName);
            if (!File.Exists(oldPath) || File.Exists(newPath))
            {
                return false;
            }

            try
            {
                File.Move(oldPath, newPath);
            }
            catch (IOException)
            {
                return false;
            }

            if (string.Equals(this._activeProfileName, oldName, StringComparison.OrdinalIgnoreCase))
            {
                this._activeProfileName = newName;
                this.WriteActiveProfilePointer(newName);
                this.StartWatching(newPath);
            }

            this._profileHotkeys.RenameProfile(oldName, newName);
            this.SaveProfileHotkeys();
            return true;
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
                catch (IOException)
                {
                    return false;
                }
            }

            if (!IsValidConfig(rawData))
            {
                return false;
            }

            ApplyRawData(rawData);
            this._activeProfileName = name;
            _lastWrittenHash = ComputeHash(rawData);
            this.WriteActiveProfilePointer(name);
            this.StartWatching(path);

            return true;
        }

        // Resets the active profile's live configuration to factory defaults and saves it.
        public void ResetActiveProfileToDefaults()
        {
            string defaults = JsonConvert.SerializeObject(new ThumbnailConfiguration(), Formatting.Indented);
            ApplyRawData(defaults);
            this.Save();
        }

        // Writes the current live configuration to an arbitrary file the user picked.
        public bool ExportProfile(string destinationPath)
        {
            string rawData = JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented);
            try
            {
                File.WriteAllText(destinationPath, rawData);
                return true;
            }
            catch (IOException)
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
            catch (IOException)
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
                File.WriteAllText(this.GetProfilePath(name), rawData);
                this._profileHotkeys.DeleteProfile(name);
                this.SaveProfileHotkeys();
                return name;
            }
            catch (IOException)
            {
                return null;
            }
        }

        #region Profile Hotkeys
        public IReadOnlyDictionary<string, Keys> GetProfileHotkeys()
        {
            return this._profileHotkeys.GetAll();
        }

        public Keys GetProfileHotkey(string profileName)
        {
            return this._profileHotkeys.GetHotkey(profileName);
        }

        public void SetProfileHotkey(string profileName, Keys hotkey)
        {
            this._profileHotkeys.SetHotkey(profileName, hotkey);
            this.SaveProfileHotkeys();
        }

        private void SaveProfileHotkeys()
        {
            try
            {
                this._profileHotkeys.Save(this.GetProfileHotkeysPath());
            }
            catch (IOException)
            {
            }
        }
        #endregion
        #endregion

        #region Hot reload (issue #94)
        private void StartWatching(string filename)
        {
            string dir = Path.GetDirectoryName(filename);
            string name = Path.GetFileName(filename);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return;
            }

            if (_debounceTimer == null)
            {
                _debounceTimer = new System.Threading.Timer(_ => OnDebouncedChange(), null, Timeout.Infinite, Timeout.Infinite);
            }

            // Re-point the watcher (the active profile file can change when switching profiles).
            _watcher?.Dispose();
            _watcher = new FileSystemWatcher(dir, name)
            {
                // FileName matters: many editors save atomically via temp-file + rename.
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
            };
            _watcher.Changed += OnRawChange;
            _watcher.Created += OnRawChange;
            _watcher.Renamed += OnRawChange;
            _watcher.EnableRaisingEvents = true;
        }

        // Editors fire several events per save; coalesce them and wait for quiet.
        private void OnRawChange(object sender, FileSystemEventArgs e)
        {
            _debounceTimer?.Change(DEBOUNCE_MS, Timeout.Infinite);
        }

        private void OnDebouncedChange()
        {
            string filename = this.GetProfilePath(this._activeProfileName);
            string rawData;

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
                    _debounceTimer?.Change(DEBOUNCE_MS, Timeout.Infinite);
                    return;
                }

                // This content is the result of our own Save() — not an external edit.
                if (ComputeHash(rawData) == _lastWrittenHash)
                {
                    return;
                }
            }

            // Validate BEFORE mutating the live config (same philosophy as issue #15).
            if (!IsValidConfig(rawData))
            {
                return;
            }

            try
            {
                ApplyRawData(rawData);
                _lastWrittenHash = ComputeHash(rawData);
            }
            catch (Exception)
            {
                return; // keep the previous good config
            }

            this.ConfigurationReloaded?.Invoke();
        }

        private static bool IsValidConfig(string rawData)
        {
            try
            {
                JsonConvert.DeserializeObject<ThumbnailConfiguration>(rawData);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }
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
            return Path.Combine(this.GetProfilesDirectory(), "profile-hotkeys.json");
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
            catch (IOException)
            {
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
        }
    }
}