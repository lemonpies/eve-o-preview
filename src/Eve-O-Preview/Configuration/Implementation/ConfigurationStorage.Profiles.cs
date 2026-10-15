using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
    sealed partial class ConfigurationStorage
    {
        #region Profiles
        public IReadOnlyList<string> GetProfileNames()
        {
            string dir = this.GetProfilesDirectory();
            try
            {
                return Directory.GetFiles(dir, "*" + PROFILE_FILE_EXTENSION)
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(IsValidProfileName)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            // Profile directory unreadable or access denied: return empty list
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
            // Disk full or profile directory inaccessible: creation fails
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public bool DeleteProfile(string name)
        {
            if (!IsValidProfileName(name))
            {
                return false;
            }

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
            // Profile file locked or read-only during deletion: delete fails
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        // Loads another profile into the live configuration and re-points the watcher.
        public bool SwitchProfile(string name)
        {
            if (!IsValidProfileName(name))
            {
                return false;
            }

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
            // Profile export write failure or permission denied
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
            // Imported profile source file locked, missing, or unreadable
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
            // Imported profile destination write error or permission denied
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
                // Corrupted or unreadable profile file is omitted from the configurations list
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
            if (!IsValidProfileName(profileName) || !File.Exists(this.GetProfilePath(profileName)) || !this._profileHotkeys.Set(profileName, hotkey))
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
            // Profile hotkeys backup copy or save failed due to file lock or I/O error
            catch (IOException)
            {
            }
            // Permission denied writing profile hotkeys backup or file
            catch (UnauthorizedAccessException)
            {
            }
        }
        #endregion
    }
}
