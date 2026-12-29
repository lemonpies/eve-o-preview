using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration
{
	public enum ProfileFileState
	{
		Same,
		Edited,
		Unreadable
	}

	public interface IConfigurationStorage
	{
		void Load();
		void Save();
		void Save(bool force);

		// Raised after an external edit to the active profile file is reloaded into the live
		// config. Fires on the UI thread, where the reload is applied (issue #94).
		event Action ConfigurationReloaded;

		// Raised after a save of the configuration succeeds.
		event Action ConfigurationSaved;

		// Raised, on the same thread, when the edited file can't be read as a profile: the edit isn't applied and nothing is
		// saved until it is fixed. The text says what is wrong and where.
		event Action<string> ConfigurationReloadRejected;

		// Raised, on the same thread, each time the write of the profile file fails (locked, or can't be written): the changes since the
		// last save are not on disk. Not raised for a save that is held (those say "Saving paused"). A default member: fakes need not say
		event Action ConfigurationSaveFailed
		{
			add { }
			remove { }
		}

		// Raised, on the caller's thread (the window's: a hotkey is set or a profile made, deleted or imported there), each time the write of the
		// profile hotkeys file fails: the change since the last save is not on disk, and the file that is there is whole. The argument is true
		// for the first failure of a streak, which ends with a write that goes through. A default member: fakes need not say
		event Action<bool> ProfileHotkeysSaveFailed
		{
			add { }
			remove { }
		}

		// The exit left edits unsaved: leaves a note on disk (a marker file next to the profile pointer) for the next start. Never throws
		void NoteUnsavedExit() { }

		// The profile name the note of an earlier exit names, or null when there is none; taking it removes the note
		string TakeUnsavedExitNote() => null;

		// --- Profiles ---
		string ActiveProfileName { get; }
		bool ActiveProfileCorruptedAtStart { get; }
		bool ActiveProfileUnreadableAtStart { get; }
		// The first Load found no profile file at all (no Profiles\*.json and no legacy file to lift) and wrote the active profile
		// from the defaults: a first run. An upgrade has profiles, so it is false there (settings GUI plan 3.10, the setup wizard).
		// A default member: implementations that never start from nothing need not say
		bool ProfileCreatedFromDefaultsAtStart => false;
		// What the first start does: run the wizard, offer a config of 9.x.x.x or newer found elsewhere, or nothing (not a first start).
		// The wizard-shown flag is not part of it (the presenter checks it). A default member, like the one above
		FirstStartDecision FirstStart => ProfileCreatedFromDefaultsAtStart ? FirstStartDecision.RunWizard : FirstStartDecision.Nothing;
		// "Use it" on the offer of a found config: brings in the whole set of the file's folder (never overwriting), makes the
		// offered profile active, replaces the untouched Default. Returns the active profile's name, or null when it did not work
		string UseFoundConfig(string foundPath) => null;
		// "Keep them, set up anew" on the offer: keeps the found profile available in the profile list (not active); returns the
		// kept profile's name, or null when it did not work
		string KeepFoundConfig(string foundPath) => null;
		// "Delete them" on the offer: sends the found profile file(s) to the Recycle Bin (never hard-deleted). Returns true on success
		bool DeleteFoundConfig(string foundPath) => false;
		// Cleans up the untouched default profile on first start if the wizard closed without a choice, allowing the offer again
		void CleanUpUntouchedFirstStartDefault() { }
		// The Default a first start made from the defaults is still as it was written, in the file and in memory, and active: the
		// offer's "Use it" replaces it, and closing the wizard without a choice removes it. False on any other start. While it
		// holds, the thumbnail manager saves no placed preview's spot. A default member, like the one above
		bool IsFirstStartDefaultUntouched() => false;
		// The profile was made from the defaults at this start and nobody has chosen its preview size since: no size, shape or ratio lock
		// picked, no whole configuration brought in, no profile switch. While it holds, the wizard suggests a size and each client's preview
		// has the client's own shape (ThumbnailManager.FirstRunSizes.cs). False on any start but a first one. A default member, like the one above
		bool PreviewSizeUnchosen => false;
		// Ends it, for the rest of this run
		void PreviewSizeChosen() { }
		// The wizard's opt-out of the AppData default (profiles next to the exe, "portable"): copies the profiles now in use to the Profiles
		// folder next to the exe and writes the marker file there; the running EVE-O switches there at once. Refused, with nothing changed,
		// when that folder cannot be written, or holds EVE-O files already and the player didn't say to replace them (replace: they are
		// deleted first). A default member: implementations without the choice refuse
		Implementation.PortableResult EnablePortable(bool replace = false) => Implementation.PortableResult.ExeFolderNotWritable;
		// The profiles already in the Profiles folder next to the exe, by name (a default member: none)
		IReadOnlyList<string> PortableProfileNames() => Array.Empty<string>();
		IReadOnlyList<string> GetProfileNames();
		bool CreateProfile(string name);
		bool DuplicateProfile(string name);
		// a copy of any profile (the Profiles page's Duplicate copies the selected one), and the icon of any profile: the active one's is the
		// live IconName, another one's is in its file (written with its other content and encoding kept). Default members: a storage without them
		// copies only the active profile and knows no other profile's icon
		bool DuplicateProfile(string sourceName, string name) =>
			(string.IsNullOrEmpty(sourceName) || string.Equals(sourceName, this.ActiveProfileName, StringComparison.OrdinalIgnoreCase)) && this.DuplicateProfile(name);
		string GetProfileIcon(string profileName) => null;
		bool SetProfileIcon(string profileName, string iconName) => false;
		bool RenameProfile(string oldName, string newName);
		bool DeleteProfile(string name);
		bool SwitchProfile(string name);
		// false, here and for ReplaceActiveProfile: saving the active profile is held (ActiveProfileUnreadableAtStart, HasUnappliedEdit), and nothing changed
		bool ResetActiveProfileToDefaults();
		// Another configuration in the place of the active profile's, saved: a file imported into the profile
		bool ReplaceActiveProfile(IThumbnailConfiguration configuration);
		bool ExportProfile(string destinationPath);
		string ImportProfile(string sourcePath);
		string ImportProfile(string sourcePath, IThumbnailConfiguration configuration, string targetProfileName);
		IReadOnlyList<Import.DiscoveredConfigFile> DiscoverImportableFiles();
		bool IsDirty();
		bool HasUnappliedEdit();

		// As HasUnappliedEdit, telling a change from outside apart from a file that can't be read at this moment
		ProfileFileState CheckProfileFile() => this.HasUnappliedEdit() ? ProfileFileState.Edited : ProfileFileState.Same;
		IReadOnlyList<KeyValuePair<string, IThumbnailConfiguration>> GetProfileConfigurations();

		// --- Profile hotkeys: one mapping for all profiles, profile name -> key text ---
		IReadOnlyDictionary<string, string> GetProfileHotkeys();
		bool SetProfileHotkey(string profileName, string hotkey);

		// --- The restart record: the character each EVE client window had, for the next start of EVE-O (see ClientRecord) ---
		IReadOnlyList<ClientRecordEntry> LoadClientRecord();
		// false: not written (the caller tries again later)
		bool SaveClientRecord(IReadOnlyList<ClientRecordEntry> record);

		// --- The settings for the whole of EVE-O, not a profile: app-wide preferences and launcher identity (see AppSettings) ---
		// Read from its file at the first ask (a missing file gives the defaults; reading creates nothing)
		AppSettings AppSettings { get; }
		// false: not written (a locked or read-only folder); the caller tries again later
		bool SaveAppSettings();
		// A save failed and is to be tried again (the thumbnail manager does, at its refresh, until one succeeds). Asking does not
		// read the file
		bool AppSettingsSavePending { get; }

		// --- Storage folder locations and selection reason ---
		string ProfilesDirectory => string.Empty;
		string AppSettingsDirectory => string.Empty;
		StorageLocationSource StorageSource => StorageLocationSource.ApplicationDirectory;
	}
}
