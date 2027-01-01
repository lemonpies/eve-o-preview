using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EveOPreview.Configuration.Implementation
{
	// The first start (wizard redesign, decisions 1 and 2). It is a first start when the first Load found no profile in the
	// folder this start uses. Then: a profile of EVE-O 9.x.x.x or newer in the other place is offered ("use it or run the
	// wizard"); a profile of an older EVE-O or of another program is never taken over by itself (it can be imported on purpose,
	// DiscoverImportableFiles), except that "use it" and "keep them" copy every *.json of the folder the offered file sits in, older
	// stamps included (CopyProfileFiles); otherwise the wizard runs.
	sealed partial class ConfigurationStorage
	{
		private static FirstStartDecision DecideFirstStart(string profilesDir)
		{
			FoundConfig found = ConfigurationStorage.FindConfigOfNineOrNewer(profilesDir, GetExeDirectory(), GetAppDataDirectory());
			IReadOnlyList<string> older = ConfigurationStorage.FindOlderConfigs(profilesDir, GetExeDirectory(), GetAppDataDirectory());
			return new FirstStartDecision((found == null) ? FirstStartAction.RunWizard : FirstStartAction.OfferFoundConfig, found, older);
		}

		// Older configs, listed and never taken over: the legacy EVE-O-Preview.json / "EVE-O Preview.json" next to the exe and in
		// %APPDATA%\EVE-BridgeView and %APPDATA%\EVE-O Preview (the folder's name up to 9.0.0), and the profile files of the Profiles folders
		// next to the exe and in those two (except the one this start uses) that carry no
		// stamp of 9 or newer. Read only; the same places as FindConfigOfNineOrNewer plus the two legacy names
		internal static IReadOnlyList<string> FindOlderConfigs(string usedProfilesDir, string exeDirectory, string appDataDirectory)
		{
			List<string> result = new List<string>();
			string appDataConfigDir = Path.Combine(appDataDirectory, CONFIG_FOLDER_NAME);
			string legacyConfigDir = Path.Combine(appDataDirectory, LEGACY_CONFIG_FOLDER_NAME);
			foreach (string folder in new[] { exeDirectory, appDataConfigDir, legacyConfigDir })
			{
				foreach (string name in new[] { LEGACY_CONFIG_FILE_NAME, LEGACY_SPACE_CONFIG_FILE_NAME })
				{
					string path = Path.Combine(folder, name);
					if (File.Exists(path) && !result.Contains(path, StringComparer.OrdinalIgnoreCase))
					{
						result.Add(path);
					}
				}
			}

			string used = Path.GetFullPath(usedProfilesDir).TrimEnd(Path.DirectorySeparatorChar);
			foreach (string place in new[] { exeDirectory, appDataConfigDir, legacyConfigDir }.Select(folder => Path.Combine(folder, PROFILES_FOLDER_NAME)))
			{
				if (string.Equals(Path.GetFullPath(place).TrimEnd(Path.DirectorySeparatorChar), used, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				try
				{
					foreach (string file in Directory.Exists(place) ? Directory.GetFiles(place, "*" + PROFILE_FILE_EXTENSION) : Array.Empty<string>())
					{
						try
						{
							// A symbolic link, or a file over the size limit, is not listed
							if (!IsReparsePoint(file) && TryReadProfileText(file, out string older) && !AppVersionStamp.IsFirstPublicOrNewer(AppVersionStamp.ReadFrom(older)))
							{
								result.Add(file);
							}
						}
						// A file that is locked or cannot be read is not listed
						catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
						{
						}
					}
				}
				// A folder that cannot be listed has nothing to list
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
				}
			}

			return result;
		}

		private string _firstStartDefaultHash;

		// CleanUpUntouchedFirstStartDefault deleted the untouched Default of this run (see IsFirstStartDefaultUntouched)
		private bool _firstStartDefaultRemoved;

		// "Use it" on the offer: brings in the found config's whole set, the folder of the file offered, without overwriting
		// anything (profiles, the profile hotkeys, the client record), makes the offered profile the active one, and replaces
		// the untouched Default that this start made from the defaults. A found Default.json keeps its name and takes the place of
		// the untouched Default; with a Default the user already changed, the offered profile comes in under a free name
		// instead. The found folder is only read. Returns the active profile's name; null when it did not work (the caller
		// runs the wizard)
		public string UseFoundConfig(string foundPath)
		{
			string profilesDir = this.GetProfilesDirectory();
			string offered = Path.GetFileNameWithoutExtension(foundPath);
			string sourceDir = Path.GetDirectoryName(Path.GetFullPath(foundPath));
			string refusal = FoundConfigRefusal(foundPath, offered, sourceDir, profilesDir);
			if (refusal != null)
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not brought in: {refusal}");
				return null;
			}

			bool defaultUntouched = this.IsFirstStartDefaultUntouched();
			string foundDefault = Path.Combine(sourceDir, DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION);
			bool replaceDefaultByFound = defaultUntouched && File.Exists(foundDefault);
			// Nothing is copied before the offered file, and a found Default that would replace the untouched one, read as profiles:
			// a failure at SwitchProfile after the copy would have replaced the user's Default for nothing
			if (!IsReadableProfileFile(foundPath))
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not brought in: the file is not a readable profile (locked, too large or not valid)");
				return null;
			}

			if (replaceDefaultByFound && !IsReadableProfileFile(foundDefault))
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not brought in: the {DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION} next to it is not a readable profile, and would replace the untouched one");
				return null;
			}

			bool offeredNameTaken = File.Exists(this.GetProfilePath(offered)) && !(replaceDefaultByFound && string.Equals(offered, DEFAULT_PROFILE_NAME, StringComparison.OrdinalIgnoreCase));
			string defaultPath = this.GetProfilePath(DEFAULT_PROFILE_NAME);
			byte[] untouchedDefault = null;
			try
			{
				if (replaceDefaultByFound)
				{
					untouchedDefault = File.ReadAllBytes(defaultPath);
					AtomicFile.Copy(foundDefault, defaultPath, true);
					LogFoundConfig($"the untouched {DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION} was replaced by the one found next to {Path.GetFileName(foundPath)}", "note");
				}
			}
			// The untouched Default could not be read or replaced: nothing is brought in, the caller runs the wizard
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not brought in: the untouched {DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION} could not be replaced: {ex.GetType().Name}: {ex.Message}");
				return null;
			}

			// A Default the user already changed stays, and CopyProfileFiles never overwrites it: the found Default comes in under a free
			// name, as Keep does, unless it is the offered file itself or unreadable
			bool importFoundDefault = !replaceDefaultByFound
				&& !string.Equals(offered, DEFAULT_PROFILE_NAME, StringComparison.OrdinalIgnoreCase)
				&& File.Exists(foundDefault)
				&& IsReadableProfileFile(foundDefault);

			// The found hotkeys file is copied only when this start has none, and then it is keyed to the found profiles' own names
			HashSet<string> existedBefore = new HashSet<string>(this.GetProfileNames(), StringComparer.OrdinalIgnoreCase);
			if (replaceDefaultByFound)
			{
				// The found Default takes the untouched one's place under the same name: its key is the found one's, not a stale one
				existedBefore.Remove(DEFAULT_PROFILE_NAME);
			}

			bool hotkeysCopied = File.Exists(Path.Combine(sourceDir, PROFILE_HOTKEYS_NAME)) && !File.Exists(this.GetProfileHotkeysPath());
			bool copyComplete = CopyProfileFiles(sourceDir, profilesDir);
			// A copy that stopped part-way (logged by CopyProfileFiles) is no brought-in set: the profiles may be there without their keys
			string target = !copyComplete ? null : (offeredNameTaken ? this.CopyFoundProfile(foundPath) : offered);
			if ((target == null) || !this.SwitchProfile(target))
			{
				// The copy or the switch has written its own row with the cause
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not brought in: " + (!copyComplete ? "copying the set stopped part-way" : (target == null) ? "it could not be saved as a profile" : $"the switch to {target} failed"));
				if (untouchedDefault != null)
				{
					RestoreUntouchedDefault(defaultPath, untouchedDefault);
				}

				return null;
			}

			string importedDefault = null;
			if (importFoundDefault)
			{
				// After the switch worked, so a failed switch leaves no extra profile; a failure here costs only that one profile
				importedDefault = this.CopyFoundProfile(foundDefault);
			}

			if (hotkeysCopied)
			{
				// The switch read the copied keys in; a found profile that came in under another name takes its key along
				this.AdoptFoundProfileHotkeys(existedBefore, offered, target, importedDefault);
			}

			if (defaultUntouched && !replaceDefaultByFound)
			{
				this.DeleteProfile(DEFAULT_PROFILE_NAME);
			}

			LogFoundConfig($"found settings {Path.GetFileName(foundPath)} brought in: {target} is the active profile", "note");
			return target;
		}

		// The player's own EVE-O profile, whose name is taken here, comes in as the file it is under a free name. The import of
		// another program's file would change it (sizes clamped, empty groups and the game log folder dropped)
		private string CopyFoundProfile(string sourcePath)
		{
			string baseName = Path.GetFileNameWithoutExtension(sourcePath);
			string name = baseName;
			for (int suffix = 2; File.Exists(this.GetProfilePath(name)); suffix++)
			{
				name = baseName + " (" + suffix + ")";
			}

			try
			{
				AtomicFile.Copy(sourcePath, this.GetProfilePath(name), false);
			}
			// The found file is locked, or this folder can't be written: the caller says it did not work
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				LogFoundConfig($"found settings {Path.GetFileName(sourcePath)} not copied as {name}: {ex.GetType().Name}: {ex.Message}");
				return null;
			}

			this.ForgetProfileHotkey(name);
			return name;
		}

		// The switch to the found profile failed after the found Default replaced the untouched one: the untouched Default goes back, so
		// the next start still sees an untouched Default and offers again, instead of silently using the found settings
		private static void RestoreUntouchedDefault(string defaultPath, byte[] untouchedDefault)
		{
			try
			{
				AtomicFile.WriteAllBytes(defaultPath, untouchedDefault);
			}
			// A file locked meanwhile: the found Default stays and the log says so, the wizard still runs
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				LogFoundConfig("could not put the untouched Default back: " + ex.Message);
			}
		}

		private static void LogFoundConfig(string text, string kind = "error")
		{
			LogRow(kind, text);
		}

		// Why a found file can't be brought in, or null: its name is no profile name, it is gone, or it is in this start's own
		// profiles folder
		private static string FoundConfigRefusal(string foundPath, string offered, string sourceDir, string profilesDir)
		{
			if (!IsValidProfileName(offered))
			{
				return "its name is not a valid profile name";
			}

			if (!File.Exists(foundPath))
			{
				return "the file is not there";
			}

			if (string.Equals(sourceDir.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(profilesDir).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
			{
				return "it is in this start's own profiles folder";
			}

			return null;
		}

		// "Keep them, set up anew" on the offer: copies the found profile files from the source folder into this start's
		// profiles directory so they stay available in the profile list, leaving Default active (and untouched for the wizard).
		// The source folder is only read. Returns the kept profile's name; null when it did not work
		public string KeepFoundConfig(string foundPath)
		{
			string profilesDir = this.GetProfilesDirectory();
			string offered = Path.GetFileNameWithoutExtension(foundPath);
			string sourceDir = Path.GetDirectoryName(Path.GetFullPath(foundPath));
			string refusal = FoundConfigRefusal(foundPath, offered, sourceDir, profilesDir);
			if (refusal != null)
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not kept: {refusal}");
				return null;
			}

			if (!IsReadableProfileFile(foundPath))
			{
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not kept: the file is not a readable profile (locked, too large or not valid)");
				return null;
			}

			bool offeredNameTaken = File.Exists(this.GetProfilePath(offered));
			string foundDefault = Path.Combine(sourceDir, DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION);
			bool importFoundDefault = !string.Equals(offered, DEFAULT_PROFILE_NAME, StringComparison.OrdinalIgnoreCase)
				&& File.Exists(foundDefault)
				&& IsReadableProfileFile(foundDefault);

			// The found hotkeys file is copied only when this start has none; then its keys are read in, so the kept profiles' keys work
			// and a later SetProfileHotkey does not write over them
			HashSet<string> existedBefore = new HashSet<string>(this.GetProfileNames(), StringComparer.OrdinalIgnoreCase);
			bool hotkeysCopied = File.Exists(Path.Combine(sourceDir, PROFILE_HOTKEYS_NAME)) && !File.Exists(this.GetProfileHotkeysPath());
			if (!CopyProfileFiles(sourceDir, profilesDir))
			{
				// CopyProfileFiles has logged where it stopped; what came in stays, but nothing is reported as kept
				LogFoundConfig($"found settings {Path.GetFileName(foundPath)} not kept: copying the set stopped part-way");
				return null;
			}

			if (hotkeysCopied)
			{
				this._profileHotkeysUnreadable = !this._profileHotkeys.Load(this.GetProfileHotkeysPath());
			}

			// The offered name is kept only when its file is there: CopyProfileFiles stops at the first file it can't copy (a locked file,
			// a full disk) and says so in the log, and the wizard must then show its failure message instead of a kept profile that isn't
			string target = offeredNameTaken ? this.CopyFoundProfile(foundPath) : (File.Exists(this.GetProfilePath(offered)) ? offered : null);
			string importedDefault = importFoundDefault ? this.CopyFoundProfile(foundDefault) : null;
			if (hotkeysCopied)
			{
				this.AdoptFoundProfileHotkeys(existedBefore, offered, target, importedDefault);
			}

			// A target that is null: CopyFoundProfile has written its own row with the cause
			LogFoundConfig($"found settings {Path.GetFileName(foundPath)} " + ((target == null) ? "not kept: it could not be saved as a profile" : $"kept as the profile {target}"), (target == null) ? "error" : "note");
			return target;
		}

		// The keys just read in all come from the found hotkeys file. A found profile that came in under another name (Default as
		// "Default (2)", an offered profile whose name was taken) takes its key to that name; a key left on a name this start already
		// had would switch to that other profile, so it goes
		private void AdoptFoundProfileHotkeys(HashSet<string> existedBefore, string offered, string importedOffered, string importedDefault)
		{
			bool changed = false;
			foreach (KeyValuePair<string, string> renamed in new[]
			{
				new KeyValuePair<string, string>(offered, importedOffered),
				new KeyValuePair<string, string>(DEFAULT_PROFILE_NAME, importedDefault)
			})
			{
				string hotkey = this._profileHotkeys.Get(renamed.Key);
				if ((hotkey != null) && (renamed.Value != null) && !string.Equals(renamed.Key, renamed.Value, StringComparison.OrdinalIgnoreCase))
				{
					changed |= this._profileHotkeys.Set(renamed.Value, hotkey);
				}
			}

			foreach (string name in this._profileHotkeys.Hotkeys.Keys.Where(existedBefore.Contains).ToList())
			{
				changed |= this._profileHotkeys.Remove(name);
			}

			if (changed)
			{
				this.SaveProfileHotkeys();
			}
		}

		// "Delete them" on the offer: sends the found profile file(s) to the Recycle Bin (only the found profile files of
		// 9.x.x.x or newer in that folder, nothing else in the folder). Where the bin can not take a file the shell asks before it is
		// destroyed, and a declined question is a failure. Returns true on success
		public bool DeleteFoundConfig(string foundPath)
		{
			if (string.IsNullOrEmpty(foundPath) || !File.Exists(foundPath))
			{
				LogFoundConfig("found settings not deleted: the file is not there");
				return false;
			}

			string sourceDir = Path.GetDirectoryName(Path.GetFullPath(foundPath));
			string profilesDir = this.GetProfilesDirectory();
			if (string.Equals(sourceDir.TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(profilesDir).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
			{
				LogFoundConfig($"found settings not deleted: {Path.GetFileName(foundPath)} is in this start's own profiles folder");
				return false;
			}

			List<string> toRecycle = new List<string> { Path.GetFullPath(foundPath) };
			try
			{
				if (Directory.Exists(sourceDir))
				{
					foreach (string file in Directory.GetFiles(sourceDir, "*" + PROFILE_FILE_EXTENSION))
					{
						string full = Path.GetFullPath(file);
						if (!toRecycle.Contains(full, StringComparer.OrdinalIgnoreCase)
							&& !IsReparsePoint(full)
							&& TryReadProfileText(full, out string text)
							&& AppVersionStamp.IsFirstPublicOrNewer(AppVersionStamp.ReadFrom(text)))
						{
							toRecycle.Add(full);
						}
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// The found folder could not be listed (removed or locked meanwhile, no access): only the found file itself goes
				LogFoundConfig($"found folder could not be listed, only {Path.GetFileName(foundPath)} is deleted: {ex.Message}");
			}

			// One call for all the files, so the shell asks at most once if the bin can not take them
			if (!RecycleBin.SendToRecycleBin(toRecycle))
			{
				LogFoundConfig($"found settings not deleted: {toRecycle.Count} file(s) in {sourceDir}, not all of them could go to the Recycle Bin");
				return false;
			}

			LogFoundConfig("found settings sent to the Recycle Bin: " + string.Join(", ", toRecycle.Select(Path.GetFileName)), "note");
			return true;
		}

		// Cleans up the untouched default profile on first start if the wizard closed without a choice, allowing the offer again
		public void CleanUpUntouchedFirstStartDefault()
		{
			if (this.IsFirstStartDefaultUntouched())
			{
				string path = this.GetProfilePath(DEFAULT_PROFILE_NAME);
				try
				{
					if (File.Exists(path))
					{
						File.Delete(path);
					}

					// Set only once the file is gone (not in the catch): it keeps IsFirstStartDefaultUntouched true, so a preview placed
					// later in this run is not saved and does not write Default.json back, which would end the offer for good
					this._firstStartDefaultRemoved = true;
					string pointer = Path.Combine(this.GetProfilesDirectory(), ACTIVE_PROFILE_POINTER_NAME);
					if (File.Exists(pointer))
					{
						File.Delete(pointer);
					}

					LogFoundConfig($"the untouched {DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION} and the active-profile pointer were removed: the wizard closed without a choice", "note");
				}
				// A file locked by another process or a user without delete rights: the untouched default stays, and the wizard offers again later
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					LogFoundConfig($"the untouched {DEFAULT_PROFILE_NAME + PROFILE_FILE_EXTENSION} was not (all) removed: {ex.GetType().Name}: {ex.Message}");
				}
			}
		}

		private static bool IsReadableProfileFile(string path)
		{
			try
			{
				return TryReadProfileText(path, out string text) && IsValidConfig(text);
			}
			// A file that is locked or cannot be read is not brought in
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}

		// The Default this start made from the defaults is still as it was written, in the file and in memory. The thumbnail
		// manager asks too, before it saves a placed preview's spot (ThumbnailManager.KeepPlacedLocation)
		public bool IsFirstStartDefaultUntouched()
		{
			string path = this.GetProfilePath(DEFAULT_PROFILE_NAME);
			try
			{
				if (this._firstStartDefaultRemoved && !File.Exists(path))
				{
					// The clean-up removed the untouched Default (the wizard closed without a choice). It is still untouched while nothing
					// wrote it again; once a file is there again, the hash below decides
					return string.Equals(this._activeProfileName, DEFAULT_PROFILE_NAME, StringComparison.OrdinalIgnoreCase) && !this.IsDirty();
				}

				string text = null;
				return (this._firstStartDefaultHash != null)
					&& string.Equals(this._activeProfileName, DEFAULT_PROFILE_NAME, StringComparison.OrdinalIgnoreCase)
					&& File.Exists(path)
					&& TryReadProfileText(path, out text) // a file over the size limit counts as touched
					&& (ComputeHash(text) == this._firstStartDefaultHash)
					&& !this.IsDirty();
			}
			// An unreadable Default counts as touched: it is kept
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}
		}

		// The places looked in, and nowhere else on disk: the Profiles folder next to the exe and the Profiles folder in
		// %APPDATA%\EVE-BridgeView and %APPDATA%\EVE-O Preview, except the folder this start uses. Only EVE-O's own *.json profile files are read. The
		// newest file whose AppVersion stamp reads as 9 or newer is found; none when there is none
		internal static FoundConfig FindConfigOfNineOrNewer(string usedProfilesDir, string exeDirectory, string appDataDirectory)
		{
			string used = Path.GetFullPath(usedProfilesDir).TrimEnd(Path.DirectorySeparatorChar);
			IEnumerable<string> places = new[]
			{
				Path.Combine(exeDirectory, PROFILES_FOLDER_NAME),
				Path.Combine(appDataDirectory, CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME),
				Path.Combine(appDataDirectory, LEGACY_CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME)
			}.Where(place => !string.Equals(Path.GetFullPath(place).TrimEnd(Path.DirectorySeparatorChar), used, StringComparison.OrdinalIgnoreCase));

			FoundConfig newest = null;
			foreach (string place in places)
			{
				string[] files;
				try
				{
					files = Directory.Exists(place) ? Directory.GetFiles(place, "*" + PROFILE_FILE_EXTENSION) : Array.Empty<string>();
				}
				// A folder that cannot be listed has nothing to offer
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					continue;
				}

				foreach (string file in files)
				{
					try
					{
						// A symbolic link, or a file over the size limit, is not offered
						if (IsReparsePoint(file) || !TryReadProfileText(file, out string text))
						{
							continue;
						}

						string stamp = AppVersionStamp.ReadFrom(text);
						DateTime written = File.GetLastWriteTimeUtc(file);
						if (AppVersionStamp.IsFirstPublicOrNewer(stamp) && ((newest == null) || (written > newest.LastWritten)))
						{
							newest = new FoundConfig(file, stamp, written);
						}
					}
					// A file that is locked or cannot be read is not offered
					catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
					{
					}
				}
			}

			return newest;
		}
	}
}
