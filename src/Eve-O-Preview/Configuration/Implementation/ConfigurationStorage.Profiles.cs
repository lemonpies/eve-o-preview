using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EveOPreview.Configuration.Import;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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

		// A profile that starts from the defaults keeps the window's language: the switch to it applies its Language, and the
		// constructor's en-US would turn the whole window English. The player's refusal of the game log features stands in it too
		private ThumbnailConfiguration NewDefaultConfigurationInCurrentLanguage()
		{
			ThumbnailConfiguration defaults = new ThumbnailConfiguration();
			string language = this._thumbnailConfiguration?.Language;
			if (!string.IsNullOrWhiteSpace(language))
			{
				defaults.Language = language;
			}

			this.HoldGameLogRefusal(defaults);
			return defaults;
		}

		// Creates a new profile with default settings (no characters, hotkeys, or cycle groups) in the window's current language.
		public bool CreateProfile(string name)
		{
			string rawData = JsonConvert.SerializeObject(this.NewDefaultConfigurationInCurrentLanguage(), Formatting.Indented);
			return this.CreateProfileInternal(name, rawData);
		}

		// Creates a new profile as a copy of the current live configuration.
		public bool DuplicateProfile(string name)
		{
			// The live configuration is the defaults, not the profile: a copy of it would pass for the player's settings
			if (this._activeProfileUnreadableAtStart)
			{
				LogRow("note", $"profile {name} not created: the profile it copies was unreadable at start");
				return false;
			}

			// The copy is a new file: it is created now, by the running version, whoever created the profile it was copied from
			JObject copy = JObject.Parse(JsonConvert.SerializeObject(this._thumbnailConfiguration, Formatting.Indented));
			copy.Remove(AppVersionStamp.CreatedByKeyName);
			copy.AddFirst(new JProperty(AppVersionStamp.CreatedByKeyName, AppVersionStamp.Current));
			return this.CreateProfileInternal(name, copy.ToString(Formatting.Indented));
		}

		private bool CreateProfileInternal(string name, string rawData)
		{
			if (!IsValidProfileName(name))
			{
				LogRow("note", $"profile not created: \"{name}\" is not a valid profile name");
				return false;
			}

			string path = this.GetProfilePath(name);
			if (File.Exists(path))
			{
				LogRow("note", $"profile {name} not created: it exists already");
				return false;
			}

			try
			{
				ConfigurationStorage.WriteFileAtomic(path, rawData);
				this.ForgetProfileHotkey(name);
				LogRow("note", $"profile {name} created");
				return true;
			}
			// Disk full or profile directory inaccessible: creation fails
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				LogRow("error", $"profile {name} not created: {e.GetType().Name}: {e.Message}");
				return false;
			}
		}

		public bool RenameProfile(string oldName, string newName)
		{
			if (!IsValidProfileName(oldName) || !IsValidProfileName(newName))
			{
				LogRow("note", $"profile \"{oldName}\" not renamed to \"{newName}\": not a valid profile name");
				return false;
			}

			if (string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
			{
				LogRow("note", $"profile {oldName} not renamed: the new name is the same");
				return false;
			}

			string oldPath = this.GetProfilePath(oldName);
			string newPath = this.GetProfilePath(newName);

			if (!File.Exists(oldPath) || File.Exists(newPath))
			{
				LogRow("note", $"profile {oldName} not renamed to {newName}: " + (File.Exists(oldPath) ? "the new name is taken" : "the profile is not there"));
				return false;
			}

			bool isActive = string.Equals(oldName, this._activeProfileName, StringComparison.OrdinalIgnoreCase);

			lock (_ioSyncRoot)
			{
				try
				{
					File.Move(oldPath, newPath);
				}
				// Profile file locked, in use, or permission denied: rename fails
				catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
				{
					LogRow("error", $"profile {oldName} not renamed to {newName}: {e.GetType().Name}: {e.Message}");
					return false;
				}

				LogRow("note", $"profile {oldName} renamed to {newName}");
				if (isActive)
				{
					this._activeProfileName = newName;
					this.WriteActiveProfilePointer(newName);
					this.StartWatching(newPath);

					// An outside edit saved during the rename raised no event on the new watcher: read the file again for it
					if (this.HasUnappliedEdit())
					{
						ConfigurationStorage.ArmDebounce(_debounceTimer);
					}
				}

				string hotkey = this._profileHotkeys.Get(oldName);
				if (hotkey != null)
				{
					this._profileHotkeys.Remove(oldName);
					this._profileHotkeys.Set(newName, hotkey);
					this.SaveProfileHotkeys();
				}
			}

			return true;
		}

		public bool DeleteProfile(string name)
		{
			if (!IsValidProfileName(name))
			{
				LogRow("note", $"profile not deleted: \"{name}\" is not a valid profile name");
				return false;
			}

			// Never delete the active profile or the last remaining one.
			if (string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				LogRow("note", $"profile {name} not deleted: it is the active profile");
				return false;
			}

			string path = this.GetProfilePath(name);
			if (!File.Exists(path) || this.GetProfileNames().Count <= 1)
			{
				LogRow("note", $"profile {name} not deleted: " + (File.Exists(path) ? "it is the last one" : "it is not there"));
				return false;
			}

			try
			{
				File.Delete(path);
				this.ForgetProfileHotkey(name);
				LogRow("note", $"profile {name} deleted");
				return true;
			}
			// Profile file locked or read-only during deletion: delete fails
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				LogRow("error", $"profile {name} not deleted: {e.GetType().Name}: {e.Message}");
				return false;
			}
		}

		// Loads another profile into the live configuration and re-points the watcher.
		public bool SwitchProfile(string name)
		{
			if (!IsValidProfileName(name))
			{
				LogRow("error", $"switch to profile \"{name}\" failed: not a valid profile name");
				return false;
			}

			string path = this.GetProfilePath(name);
			if (!File.Exists(path))
			{
				LogRow("error", $"switch to profile {name} failed: the file is not there");
				return false;
			}

			string rawData;
			lock (_ioSyncRoot)
			{
				try
				{
					// A file over the size limit is no profile to switch to
					if (!TryReadProfileText(path, out rawData))
					{
						LogRow("error", $"switch to profile {name} failed: the file is larger than {MaxProfileFileBytes / (1024 * 1024)} MB");
						return false;
					}
				}
				catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
				{
					// Held or being replaced by an editor at this moment: no switch (the caller says so)
					LogRow("error", $"switch to profile {name} failed: the file could not be read: {e.GetType().Name}: {e.Message}");
					return false;
				}
			}

			// The reason is kept for the log row: Json.NET's message names the line and position
			if (!TryParseProfile(rawData, out string parseError))
			{
				LogRow("error", $"switch to profile {name} failed: the file is not a valid profile: {parseError}");
				return false;
			}

			try
			{
				ApplyRawData(rawData);
			}
			catch (Exception e)
			{
				// The file read as a profile a moment ago, so this is not expected: no switch, as for an invalid file
				LogRow("error", $"switch to profile {name} failed: the profile could not be applied: {e.GetType().Name}: {e.Message}");
				return false;
			}

			this.PreviewSizeChosen();
			this._activeProfileUnreadableAtStart = false;
			this._saveFailureLogged = false;
			this._saveSkipLogged = false;
			// A retry pending for the profile left goes with it, so a held save of this one starts its own
			this.CancelSaveRetry();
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

		// Resets the active profile's live configuration to factory defaults and saves it. The language stays: it is how the window reads.
		// false: as for ReplaceActiveProfile
		public bool ResetActiveProfileToDefaults()
		{
			return this.ReplaceActiveProfile(this.NewDefaultConfigurationInCurrentLanguage());
		}

		// Puts another configuration in the place of the active profile's live one and saves it (a reset, or a file imported into the profile).
		// false: saving is held (the profile was unreadable at the start, or its file has a change from outside or can't be read now), so
		// nothing was replaced: the live settings would say one thing and the file another, and the reload of that change would undo it
		public bool ReplaceActiveProfile(IThumbnailConfiguration configuration)
		{
			ProfileFileState state = this.CheckProfileFile();
			if (this._activeProfileUnreadableAtStart || (state != ProfileFileState.Same))
			{
				LogRow("note", $"profile {this._activeProfileName} not replaced: saving it is held");
				this.RereadHeldEdit(state);
				return false;
			}

			ThumbnailConfiguration loaded = ParseProfile(JsonConvert.SerializeObject(configuration, Formatting.Indented));
			// As a profile loaded from its file (ApplyParsed): no example characters
			loaded.RemoveExampleCharacters();
			// This is no new file: the profile keeps the version that created it (none when it predates the stamp)
			if (this._thumbnailConfiguration is ThumbnailConfiguration live)
			{
				loaded.CreatedByVersion = live.CreatedByVersion;
			}

			CopyProfileData(loaded, this._thumbnailConfiguration);
			this.Save(true);
			return true;
		}

		// Writes the current live configuration to an arbitrary file the user picked.
		public bool ExportProfile(string destinationPath)
		{
			// As for DuplicateProfile: the defaults are not the profile
			if (this._activeProfileUnreadableAtStart)
			{
				LogRow("note", $"profile {this._activeProfileName} not exported: it was unreadable at start");
				return false;
			}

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

		// Imports an external config file as a NEW profile (named by ProfileImportReader.ProfileNameOf, de-duplicated).
		// Uses tolerant reader so only EVE-O's own keys are saved; source file is never modified.
		public string ImportProfile(string sourcePath)
		{
			ProfileImportReport report = ProfileImportReader.Read(sourcePath);
			if (!report.IsValidProfile)
			{
				ProfileImportLog.WriteRefusal(sourcePath, report.RefusalReason);
				return null;
			}

			string baseName = !string.IsNullOrEmpty(report.DefaultProfileName)
				? report.DefaultProfileName
				: ProfileImportReader.ProfileNameOf(sourcePath);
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

			ThumbnailConfiguration config = report.CreateConfiguration(null);
			string result = this.ImportProfile(sourcePath, config, name);
			if (result != null)
			{
				ProfileImportLog.Write(sourcePath, result, report.KeptCount, report.ChangedCount, report.DroppedCount, "imported");
			}

			return result;
		}

		public string ImportProfile(string sourcePath, IThumbnailConfiguration configuration, string targetProfileName)
		{
			// The import's own log (ProfileImportLog) has a row for an import that worked or was refused as a file; a save that
			// failed is told here, in the cycle log, with the file it was for
			string sourceName = Path.GetFileName(sourcePath);
			if (configuration == null || !IsValidProfileName(targetProfileName))
			{
				LogRow("error", $"import of {sourceName} not saved: \"{targetProfileName}\" is not a valid profile name");
				ProfileImportLog.WriteFailure(sourcePath, targetProfileName, configuration == null ? "no settings to save" : "not a valid profile name");
				return null;
			}

			string path = this.GetProfilePath(targetProfileName);
			if (File.Exists(path))
			{
				LogRow("error", $"import of {sourceName} not saved: the profile {targetProfileName} exists already");
				ProfileImportLog.WriteFailure(sourcePath, targetProfileName, "the profile exists already");
				return null;
			}

			// The import is not a creation: the file keeps the created-by it came with, and one that had none gets none. The settings
			// object carries the running version by default, which would claim this EVE-O created a profile it only found
			JObject imported = JObject.Parse(JsonConvert.SerializeObject(configuration, Formatting.Indented));
			imported.Remove(AppVersionStamp.CreatedByKeyName);
			string createdBy = ReadCreatedBy(sourcePath);
			if (createdBy != null)
			{
				imported.AddFirst(new JProperty(AppVersionStamp.CreatedByKeyName, createdBy));
			}


			string rawData = imported.ToString(Formatting.Indented);
			try
			{
				ConfigurationStorage.WriteFileAtomic(path, rawData);
				this.ForgetProfileHotkey(targetProfileName);
				return targetProfileName;
			}
			// Imported profile destination write error or permission denied
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				LogRow("error", $"import of {sourceName} not saved as {targetProfileName}: {e.GetType().Name}: {e.Message}");
				ProfileImportLog.WriteFailure(sourcePath, targetProfileName, "the write failed: " + e.GetType().Name);
				return null;
			}
		}

		// The created-by of a file about to be imported: null when it has none, is too big, can't be read or isn't a JSON object
		private static string ReadCreatedBy(string sourcePath)
		{
			try
			{
				if (!TryReadProfileText(sourcePath, out string text))
				{
					return null;
				}

				JToken stamp = (JToken.Parse(text) as JObject)?[AppVersionStamp.CreatedByKeyName];
				return (stamp?.Type == JTokenType.String) ? (string)stamp : null;
			}
			// A source that vanished, is locked or isn't JSON has no created-by to keep: the import goes on without one
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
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
						// Over the size limit: left out like an unreadable profile
						if (!TryReadProfileText(this.GetProfilePath(name), out rawData))
						{
							continue;
						}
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
		// A hotkey save that keeps failing gives one log row for the streak
		private bool _hotkeySaveFailureLogged;

		/// <summary>
		/// Raised on the caller's thread each time the write of the profile hotkeys file fails; true for the first failure of a
		/// streak, which the next write that goes through ends (the flag of the log row).
		/// </summary>
		public event Action<bool> ProfileHotkeysSaveFailed;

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

		// Test seam: lists the profile files of a folder for the save's clean-up of hotkeys, so a test can make the folder
		// unreachable without touching the file system
		internal Func<string, string[]> ProfileFileLister { get; set; } = dir => Directory.GetFiles(dir, "*" + PROFILE_FILE_EXTENSION);

		// Test seam: replaces the write of the hotkey file (null: the map's own save), so a test can make it throw without
		// holding a file
		internal Action<string> ProfileHotkeysWriter { get; set; }

		// The profile names that are there, or null when the folder can't be listed (missing, denied, a drive that is away):
		// then nothing is known about any profile, and File.Exists would say "gone" for all of them
		private HashSet<string> ListExistingProfileNames()
		{
			try
			{
				return new HashSet<string>(this.ProfileFileLister(this.GetProfilesDirectory()).Select(Path.GetFileNameWithoutExtension), StringComparer.OrdinalIgnoreCase);
			}
			// The profiles folder can't be listed: no profile is known to be gone
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return null;
			}
		}

		// Also drops the keys of profiles known to be deleted outside EVE-O, since it writes anyway. A folder that can't be
		// listed drops nothing
		private void SaveProfileHotkeys()
		{
			string path = this.GetProfileHotkeysPath();
			try
			{
				// A file the last load could not open (another program held it) is read now and its keys taken in under the ones set
				// since, so those few are never written alone over it. Still held: this throws, and nothing is written
				if (this._profileHotkeys.NotReadAtLoad)
				{
					this._profileHotkeysUnreadable = !this._profileHotkeys.TakeInTheFile(path);
				}

				HashSet<string> existing = this.ListExistingProfileNames();
				this._profileHotkeys.RemoveMissing(name => existing == null ? (bool?)null : existing.Contains(name));
				if (this._profileHotkeysUnreadable)
				{
					File.Copy(path, path + ".unreadable-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
					this._profileHotkeysUnreadable = false;
				}

				(this.ProfileHotkeysWriter ?? this._profileHotkeys.Save)(path);
				if (this._hotkeySaveFailureLogged)
				{
					this._hotkeySaveFailureLogged = false;
					LogRow("note", $"saving {Path.GetFileName(path)} works again");
				}
			}
			// Profile hotkeys backup copy or save failed due to file lock or I/O error
			catch (IOException e)
			{
				this.ReportHotkeySaveFailure(path, e);
			}
			// Permission denied writing profile hotkeys backup or file
			catch (UnauthorizedAccessException e)
			{
				this.ReportHotkeySaveFailure(path, e);
			}
		}

		// The log row (one for a streak), and the window is told each time, with whether this failure starts the streak: the
		// status line says so each time, and the tray notice once
		private void ReportHotkeySaveFailure(string path, Exception e)
		{
			bool startsStreak = !this._hotkeySaveFailureLogged;
			this.LogHotkeySaveFailure(path, e);
			this.ProfileHotkeysSaveFailed?.Invoke(startsStreak);
		}

		// The cycle log row for a hotkey file that was not written: one row for a streak of failures, as for a profile file.
		// The file on disk is whole as before (the write goes through a temporary file)
		private void LogHotkeySaveFailure(string path, Exception e)
		{
			if (this._hotkeySaveFailureLogged)
			{
				return;
			}

			this._hotkeySaveFailureLogged = true;
			LogRow("error", $"profile hotkeys not saved, and the change since the last save is not on disk: {Path.GetFileName(path)}: {e.GetType().Name}: {e.Message}");
		}
		#endregion
	}
}
