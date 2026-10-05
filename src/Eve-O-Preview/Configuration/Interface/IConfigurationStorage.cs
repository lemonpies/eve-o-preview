using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration
{
    public interface IConfigurationStorage
    {
        void Load();
        void Save();
        void Save(bool force);

        // Raised after an external edit to the active profile file is reloaded into the live
        // config. Fires on the UI thread, where the reload is applied (issue #94).
        event Action ConfigurationReloaded;

        // --- Profiles ---
        string ActiveProfileName { get; }
        bool ActiveProfileCorruptedAtStart { get; }
        bool ActiveProfileUnreadableAtStart { get; }
        IReadOnlyList<string> GetProfileNames();
        bool CreateProfile(string name);
        bool DeleteProfile(string name);
        bool SwitchProfile(string name);
        void ResetActiveProfileToDefaults();
        bool ExportProfile(string destinationPath);
        string ImportProfile(string sourcePath);
        bool IsDirty();
        bool HasUnappliedEdit();
        IReadOnlyList<KeyValuePair<string, IThumbnailConfiguration>> GetProfileConfigurations();

        // --- Profile hotkeys: one mapping for all profiles, profile name -> key text ---
        IReadOnlyDictionary<string, string> GetProfileHotkeys();
        bool SetProfileHotkey(string profileName, string hotkey);

        // --- The restart record: the character each EVE client window had, for the next start of EVE-O (see ClientRecord) ---
        IReadOnlyList<ClientRecordEntry> LoadClientRecord();
        // false: not written (the caller tries again later)
        bool SaveClientRecord(IReadOnlyList<ClientRecordEntry> record);
    }
}