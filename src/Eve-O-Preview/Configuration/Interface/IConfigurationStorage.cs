using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration
{
    public interface IConfigurationStorage
    {
        void Load();
        void Save();

        // Raised after an external edit to the active profile file is reloaded into the live
        // config. Fires on the UI thread, where the reload is applied (issue #94).
        event Action ConfigurationReloaded;

        // --- Profiles ---
        string ActiveProfileName { get; }
        // Goes up at every load of a profile into the live configuration (a load, a switch, a reset, a reloaded hand edit)
        int LoadGeneration { get; }
        IReadOnlyList<string> GetProfileNames();
        bool CreateProfile(string name);
        bool DeleteProfile(string name);
        bool SwitchProfile(string name);
        void ResetActiveProfileToDefaults();
        bool ExportProfile(string destinationPath);
        string ImportProfile(string sourcePath);
        bool IsDirty();
        bool HasUnappliedEdit();
        // A dated copy of the active profile's file next to it; its path, or null if it couldn't be written
        string BackupActiveProfile();
        IReadOnlyList<KeyValuePair<string, IThumbnailConfiguration>> GetProfileConfigurations();

        // --- Profile hotkeys: one mapping for all profiles, profile name -> key text ---
        IReadOnlyDictionary<string, string> GetProfileHotkeys();
        bool SetProfileHotkey(string profileName, string hotkey);
    }
}