using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;

namespace EveOPreview.Configuration.Implementation
{
	// What TryEnablePortable did (the wizard's opt-out names the reason to the user)
	public enum PortableResult
	{
		Done,
		// The exe folder's Profiles already holds EVE-O files (profiles, the active-profile pointer, profile hotkeys, client record): nothing was changed
		ExeFolderHasProfiles,
		// The exe folder cannot be used or written to: nothing was changed
		ExeFolderNotWritable,
		// A file could not be copied from the AppData Profiles folder (locked, or an I/O error): the marker and the files this
		// call copied were removed again, nothing was changed
		CopyFailed
	}

	sealed partial class ConfigurationStorage
	{
		// The opt-out of the AppData default ("portable"): this file next to the exe. It cannot live in the profiles it moves,
		// and not in the app settings either, which sit in %APPDATA% and so would not travel with a copied EVE-O folder; a
		// file beside the exe does. Its content is not read, only that it exists
		internal const string PORTABLE_MARKER_NAME = "EVE-O-Preview.portable";
		// The opt-out of the Linux portable default to AppData profiles: this file next to the exe
		internal const string APPDATA_MARKER_NAME = "EVE-O-Preview.appdata";

#if LINUX
		internal static bool IsLinuxPlatform = true;
#else
		internal static bool IsLinuxPlatform = false;
#endif

		// The folder of the crash dump, of debug mode's logs, of the priority ledger (PriorityLedger.DefaultPath) and of the animation
		// marker (WindowManager.DefaultAnimationMarkerPath), one rule for all (the design rule of 2026-11-14): the exe's folder
		// for a portable copy, the settings' folder in app data when the profiles are kept there (--userappdata, or DecideUseAppdata
		// chose it). The app-data override of a test copy moves it too. Nothing is created here
		internal static string DiagnosticsDirectory()
		{
			return Program.UseAppdata ? Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME) : GetExeDirectory();
		}

		// Debug mode's folder: logs\ in DiagnosticsDirectory, made by the first line a log writes
		internal static string LogsDirectory()
		{
			return Path.Combine(ConfigurationStorage.DiagnosticsDirectory(), EveOPreview.UI.Hotkeys.DiagnosticLogs.FolderName);
		}

		// On Linux, the appdata marker opts out of the portable default to AppData profiles
		internal static bool IsAppDataRequestedOnLinux(string exeDirectory)
		{
			try
			{
				return File.Exists(Path.Combine(exeDirectory, APPDATA_MARKER_NAME))
					&& !File.Exists(Path.Combine(exeDirectory, PORTABLE_MARKER_NAME));
			}
			// An exe folder that cannot be looked at (as IsPortable below): no opt-out, the portable default stays
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				return false;
			}
		}

		/// <summary>
		/// Decides at start-up where configuration lives, and records it in StorageSource.
		/// 1. --userappdata: AppData.
		///    A copy the Microsoft Store installed: AppData as the automatic fallback, as its folder can't be written.
		/// 2. Portable (the marker file next to the exe, or profiles already in Profiles next to the exe, which an
		///    earlier EVE-O made): next to the exe, as before. If that folder cannot be created or written to, AppData is used
		///    instead; when the AppData Profiles folder does not exist yet, the *.json profiles next to the exe are copied
		///    to it once, without moving or deleting anything in the exe folder.
		/// 3. Otherwise (a new install): AppData, the default. Nothing is created next to the exe. If the AppData folder
		///    cannot be written but the exe folder can, the exe folder is used so settings are not lost.
		/// Before AppData is used, the folder of the name EVE-O had up to 9.0.0 is copied to the new one (BringInLegacyFolder).
		/// Profiles in both places: next to the exe wins (what an EVE-O without this default did).
		/// </summary>
		public static bool DecideUseAppdata(bool userAppdataRequested, string exeDirectory = null, string appDataProfilesDirectory = null)
		{
			string appDataProfilesDir = appDataProfilesDirectory ?? Path.Combine(GetAppDataDirectory(), CONFIG_FOLDER_NAME, PROFILES_FOLDER_NAME);
			bool useAppdata = DecideUseAppdataCore(userAppdataRequested, exeDirectory, appDataProfilesDir);
			BringInLegacyAppSettings(Path.GetDirectoryName(Path.GetFullPath(appDataProfilesDir)), true);

			// The folders that failed their check, and a copy that stopped, have their own rows above this one
			LogRow("note", $"storage location: {StorageSource} ({(useAppdata ? "the profiles are in AppData" : "the profiles are in the Profiles folder next to the exe")})");
			return useAppdata;
		}

		private static bool DecideUseAppdataCore(bool userAppdataRequested, string exeDirectory, string appDataProfilesDir)
		{
			if (userAppdataRequested)
			{
				BringInLegacyFolder(appDataProfilesDir);
				StorageSource = StorageLocationSource.UserAppdata;
				return true;
			}

			string baseDir = exeDirectory ?? GetExeDirectory();
			string exeProfilesDir = Path.Combine(baseDir, PROFILES_FOLDER_NAME);

			// Nothing is tried or looked for in a package's folder: Windows lets no program write there, so it holds no profiles, and the
			// wizard's Step 7 shows its portable box greyed as for any other exe folder that can't be written
			if (IsPackageFolder(baseDir))
			{
				BringInLegacyFolder(appDataProfilesDir);
				StorageSource = StorageLocationSource.AutomaticAppDataFallback;
				return true;
			}

			if (IsLinuxPlatform)
			{
				// On Linux, portable is the default (Profiles\ next to the exe, not the Wine prefix's AppData).
				// EVE-O-Preview.appdata next to the exe opts into AppData profiles instead.
				if (IsAppDataRequestedOnLinux(baseDir))
				{
					BringInLegacyFolder(appDataProfilesDir);
					if (IsFolderUsable(appDataProfilesDir))
					{
						StorageSource = StorageLocationSource.DefaultAppData;
						return true;
					}
					// AppData unusable: try exe folder below
				}
				else
				{
					if (IsFolderUsable(exeProfilesDir))
					{
						StorageSource = StorageLocationSource.ApplicationDirectory;
						return false;
					}

					FillAppDataFallback(exeProfilesDir, appDataProfilesDir);
					StorageSource = StorageLocationSource.AutomaticAppDataFallback;
					return true;
				}
			}
			else
			{
				if (!IsPortable(baseDir))
				{
					BringInLegacyFolder(appDataProfilesDir);
					if (IsFolderUsable(appDataProfilesDir))
					{
						StorageSource = StorageLocationSource.DefaultAppData;
						return true;
					}
					// AppData unusable (rare): the exe folder below is the only place left to try
				}
			}

			if (IsFolderUsable(exeProfilesDir))
			{
				StorageSource = StorageLocationSource.ApplicationDirectory;
				return false;
			}

			FillAppDataFallback(exeProfilesDir, appDataProfilesDir);
			StorageSource = StorageLocationSource.AutomaticAppDataFallback;
			return true;
		}

		// An earlier EVE-O (or the user) put profiles next to the exe, or a config of upstream EVE-O or of this EVE-O before profiles
		// (EVE-O-Preview.json / "EVE-O Preview.json") sits there, or the user opted out with the marker file. Such an install
		// kept its config next to the exe and stays there; the legacy file itself is not taken over (it starts with the defaults
		// and the wizard, and DiscoverImportableFiles still lists the file)
		internal static bool IsPortable(string exeDirectory)
		{
			try
			{
				if (File.Exists(Path.Combine(exeDirectory, PORTABLE_MARKER_NAME)))
				{
					return true;
				}

				if (File.Exists(Path.Combine(exeDirectory, LEGACY_CONFIG_FILE_NAME)) || File.Exists(Path.Combine(exeDirectory, LEGACY_SPACE_CONFIG_FILE_NAME)))
				{
					return true;
				}

				string exeProfilesDir = Path.Combine(exeDirectory, PROFILES_FOLDER_NAME);
				return Directory.Exists(exeProfilesDir)
					&& (Directory.EnumerateFiles(exeProfilesDir, "*" + PROFILE_FILE_EXTENSION).Any()
						|| File.Exists(Path.Combine(exeProfilesDir, ACTIVE_PROFILE_POINTER_NAME)));
			}
			// Unreadable exe folder: it counts as not portable, and the writable check that follows decides where the files go
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				return false;
			}
		}

		// Opts out of the AppData default: writes the marker file next to the exe and copies the profiles now in AppData to
		// the Profiles folder there (never over a file already there, nothing moved or deleted). It takes effect at the next
		// start. Refused, with nothing changed, when the exe folder already holds profiles (the next start would load those
		// and leave the AppData ones behind: the caller asks the user) or cannot be written
		internal static PortableResult TryEnablePortable(string exeDirectory, string appDataProfilesDirectory, bool replace = false)
		{
			if (IsPackageFolder(exeDirectory))
			{
				return PortableResult.ExeFolderNotWritable;
			}

			string exeProfilesDir = Path.Combine(exeDirectory, PROFILES_FOLDER_NAME);
			bool profilesFolderExisted = Directory.Exists(exeProfilesDir);
			if (!IsFolderUsable(exeProfilesDir))
			{
				return PortableResult.ExeFolderNotWritable;
			}

			// Any EVE-O file counts, not only *.json: a stale pointer, profile-hotkeys or client record there would win over the
			// copy from AppData at the next start (CopyProfileFiles never overwrites). The player's yes to the wizard's question
			// (replace) moves them into a folder of their own first, deleted once the copy is made: whatever fails before puts them back
			List<string> present = ExeProfileFiles(exeProfilesDir);
			string backupDir = null;
			if (present.Count > 0)
			{
				if (!replace)
				{
					return PortableResult.ExeFolderHasProfiles;
				}

				backupDir = Path.Combine(exeProfilesDir, REPLACED_FOLDER_PREFIX + Guid.NewGuid().ToString("N"));
				if (!TryMoveToBackup(present, backupDir))
				{
					RestoreBackup(backupDir, exeProfilesDir);
					return PortableResult.CopyFailed;
				}
			}

			string markerPath = Path.Combine(exeDirectory, PORTABLE_MARKER_NAME);
			bool markerExisted = File.Exists(markerPath);
			try
			{
				File.WriteAllText(markerPath, "EVE-BridgeView keeps its profiles in the Profiles folder next to this file.");
			}
			// The exe folder refused the marker: the opt-out is not made, and the caller says so
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				RestoreBackup(backupDir, exeProfilesDir);
				return PortableResult.ExeFolderNotWritable;
			}

			// A copy that stops half-way would leave the running EVE-O without the profiles it did not reach (it switches to the
			// exe folder at once): it is undone as a whole instead, and the caller says so
			List<string> copied = new List<string>();
			if (TryCopyProfileFilesForOptOut(appDataProfilesDirectory, exeProfilesDir, copied))
			{
				DeleteBackup(backupDir);
				return PortableResult.Done;
			}

			foreach (string path in markerExisted ? copied : copied.Append(markerPath))
			{
				TryDeleteFile(path);
			}

			RestoreBackup(backupDir, exeProfilesDir);

			if (!profilesFolderExisted)
			{
				TryDeleteEmptyFolder(exeProfilesDir);
			}

			return PortableResult.CopyFailed;
		}

		// The folder in Profiles that holds the replaced files until the copy is made. No scan of a Profiles folder looks inside its folders
		internal const string REPLACED_FOLDER_PREFIX = "replaced-";

		private static bool TryMoveToBackup(List<string> files, string backupDir)
		{
			try
			{
				Directory.CreateDirectory(backupDir);
				foreach (string path in files)
				{
					File.Move(path, Path.Combine(backupDir, Path.GetFileName(path)));
				}

				return true;
			}
			// A file held open or refused: the caller puts back those moved before it, and says the copy failed
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				return false;
			}
		}

		// backupDir: null when nothing was replaced. The folder goes only once it is empty: a file that can't be put back stays in it
		private static void RestoreBackup(string backupDir, string exeProfilesDir)
		{
			if ((backupDir == null) || !Directory.Exists(backupDir))
			{
				return;
			}

			foreach (string path in Directory.GetFiles(backupDir))
			{
				try
				{
					File.Move(path, Path.Combine(exeProfilesDir, Path.GetFileName(path)));
				}
				// Held by a scanner, or a file of its name appeared meanwhile: the player's file stays in the backup folder, which the row names
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
				{
					LogRow("error", $"{path} could not be put back in {exeProfilesDir}: {ex.GetType().Name}: {ex.Message}");
				}
			}

			TryDeleteEmptyFolder(backupDir);
		}

		private static void DeleteBackup(string backupDir)
		{
			if (backupDir == null)
			{
				return;
			}

			foreach (string path in Directory.GetFiles(backupDir))
			{
				TryDeleteFile(path);
			}

			TryDeleteEmptyFolder(backupDir);
		}

		private static void TryDeleteEmptyFolder(string folder)
		{
			try
			{
				Directory.Delete(folder, false);
			}
			// Not empty or not removable: the folder stays, with what could not be moved or deleted
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
			}
		}

		// As CopyProfileFiles, but a failure is reported, and the files this call created are listed in copied (a file already
		// there is never touched, so never listed)
		internal static bool TryCopyProfileFilesForOptOut(string sourceDir, string targetDir, List<string> copied)
		{
			if (!Directory.Exists(sourceDir))
			{
				return true;
			}

			try
			{
				Directory.CreateDirectory(targetDir);
				IEnumerable<string> files = ExeProfileFiles(sourceDir);
				foreach (string sourceFile in files)
				{
					string destFile = Path.Combine(targetDir, Path.GetFileName(sourceFile));
					if (File.Exists(destFile))
					{
						continue;
					}

					try
					{
						AtomicFile.Copy(sourceFile, destFile, false);
					}
					// A file that appeared since the check above is somebody else's: skipped, never listed, so the undo can't delete it
					catch (IOException) when (File.Exists(destFile))
					{
						continue;
					}

					// Listed once it is there (it is ours): the undo removes it with the rest
					copied.Add(destFile);
				}

				return true;
			}
			// The failure the caller undoes and reports: a locked source file, a full disk, an unreadable folder
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				return false;
			}
		}

		// The EVE-O files in a Profiles folder: its profiles, the active-profile pointer, the profile hotkeys and the client record
		private static List<string> ExeProfileFiles(string profilesDirectory)
		{
			if (!Directory.Exists(profilesDirectory))
			{
				return new List<string>();
			}

			return Directory.EnumerateFiles(profilesDirectory, "*" + PROFILE_FILE_EXTENSION)
				.Concat(new[] { ACTIVE_PROFILE_POINTER_NAME, PROFILE_HOTKEYS_NAME, CLIENT_RECORD_NAME }.Select(name => Path.Combine(profilesDirectory, name)).Where(File.Exists))
				.ToList();
		}

		// The profiles already in the Profiles folder next to the exe, by name (the wizard's question names them before they are replaced)
		public IReadOnlyList<string> PortableProfileNames()
		{
			string folder = Path.Combine(GetExeDirectory(), PROFILES_FOLDER_NAME);
			return ExeProfileFiles(folder).Where(path => path.EndsWith(PROFILE_FILE_EXTENSION, StringComparison.OrdinalIgnoreCase))
				.Select(Path.GetFileNameWithoutExtension).OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static void TryDeleteFile(string path)
		{
			try
			{
				File.Delete(path);
			}
			// The file stays when it can't be removed (the undo is best effort; the exe folder was writable a moment ago)
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
			}
		}
		// The wizard's opt-out: the profiles in use (AppData) are copied next to the exe and the marker written, see TryEnablePortable.
		// On success the running EVE-O switches to the exe folder at once, so nothing it writes afterwards goes to AppData (a copy
		// that only took effect at the next start would lose every later write). The AppData copy is left as it was and the
		// app-settings file stays in AppData. Every path is built per call from Program.UseAppdata, so the profile files, the
		// active-profile pointer, the profile hotkeys and the client record all follow. On the window thread
		public PortableResult EnablePortable(bool replace = false)
		{
			PortableResult result = TryEnablePortable(GetExeDirectory(), this.GetProfilesDirectory(), replace);
			if (result == PortableResult.Done)
			{
				Program.UseAppdata = false;
				StorageSource = StorageLocationSource.ApplicationDirectory;
				FollowDiagnosticsDirectory();
				// The live state goes to the exe copy (it can differ from the AppData file just copied), then the watcher follows
				this.Save(true);
				this.WriteActiveProfilePointer(this._activeProfileName);
				this.StartWatching(this.GetProfilePath(this._activeProfileName));

				// An outside edit pending at the switch was copied with the file, and the old timer went with the old watcher: the new
				// watcher fires only on a change, so without this it is never applied or rejected and every later Save is skipped
				if (this.HasUnappliedEdit())
				{
					ArmDebounce(_debounceTimer);
				}
			}

			return result;
		}

		// The crash dump and the animation marker ask DiagnosticsDirectory each time they are written. The logs and the priority ledger were
		// given their place at the start: they go to the new folder now, where the next start looks for them
		private static void FollowDiagnosticsDirectory()
		{
			EveOPreview.UI.Hotkeys.CsvLog.Folder = LogsDirectory();
			EveOPreview.Services.Implementation.PriorityLedger.FollowDefaultPath();
		}

		// The folder exists or can be made, and a file can be written in it and removed again. Creating it is how the
		// start-up decision has always probed (a file named Profiles where the folder should be cannot be used)
		private static bool IsFolderUsable(string folder)
		{
			try
			{
				if (File.Exists(folder))
				{
					LogRow("error", $"profiles folder {folder} not usable: a file has that name");
					return false;
				}

				if (!Directory.Exists(folder))
				{
					Directory.CreateDirectory(folder);
				}

				// Probe write/delete twice with fresh names before concluding unwritable (cheap, no sleep)
				bool usable = Directory.Exists(folder) && (TryProbeFolderWritable(folder) || TryProbeFolderWritable(folder));
				if (!usable)
				{
					LogRow("error", $"profiles folder {folder} not usable: it is not there, or a file could not be written in it and removed again (two tries)");
				}

				return usable;
			}
			// The folder cannot be created or probed (e.g. read-only, access denied): it is not usable, the caller tries the alternate location
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"profiles folder {folder} not usable: {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		}

		// Written in the AppData Profiles folder once the fallback copy of the exe's profiles finished, or is not to be made
		// (FillAppDataFallback). Not a *.json name, so it
		// never counts as a profile, and CopyProfileFiles never copies it
		internal const string FALLBACK_COPY_DONE_NAME = "EVE-O-Preview.fallback-copy-done";

		// The exe folder can't be used, so AppData is: first the profiles of the folder's old name, then those next to the exe. Old
		// profiles that are there and could not be copied (one is locked) are newer than the ones next to the exe, which an EVE-O that
		// can't write there has not changed since: those are then not copied, at this start or a later one, and the first start offers the old ones
		private static void FillAppDataFallback(string exeProfilesDir, string appDataProfilesDir)
		{
			if (BringInLegacyFolder(appDataProfilesDir))
			{
				CopyExeProfilesToAppData(exeProfilesDir, appDataProfilesDir);
				return;
			}

			try
			{
				Directory.CreateDirectory(appDataProfilesDir);
				File.WriteAllText(Path.Combine(appDataProfilesDir, FALLBACK_COPY_DONE_NAME), string.Empty);
			}
			// AppData can't be written either: there is nothing a later start could copy to
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				LogRow("error", $"the AppData profiles folder {appDataProfilesDir} could not be made: {ex.GetType().Name}: {ex.Message}");
			}
		}

		// Fallback to AppData: copy the profiles next to the exe until a copy finished. A copy cut short (a file locked by a
		// scanner) is completed at a later start: CopyProfileFiles never overwrites, so the files already there stay as they are
		internal static void CopyExeProfilesToAppData(string exeProfilesDir, string appDataProfilesDir)
		{
			try
			{
				string doneFlag = Path.Combine(appDataProfilesDir, FALLBACK_COPY_DONE_NAME);
				if (Directory.Exists(exeProfilesDir) && !File.Exists(doneFlag))
				{
					Directory.CreateDirectory(appDataProfilesDir);
					if (CopyProfileFiles(exeProfilesDir, appDataProfilesDir))
					{
						File.WriteAllText(doneFlag, string.Empty);
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				// Non-fatal: if copying fails, still proceed with AppData
				LogRow("error", $"the AppData profiles folder {appDataProfilesDir} could not be made: {ex.GetType().Name}: {ex.Message}");
			}
		}

		// The *.json profiles and the active-profile pointer, the profile-hotkeys file and the client record, never overwriting.
		// false: the copy stopped part-way (logged); true: every file is there, or there was nothing to copy
		private static bool CopyProfileFiles(string sourceDir, string targetDir)
		{
			if (!Directory.Exists(sourceDir))
			{
				return true;
			}

			int copied = 0;
			try
			{
				Directory.CreateDirectory(targetDir);
				IEnumerable<string> files = ExeProfileFiles(sourceDir);
				foreach (string sourceFile in files)
				{
					string destFile = Path.Combine(targetDir, Path.GetFileName(sourceFile));
					if (!File.Exists(destFile))
					{
						AtomicFile.Copy(sourceFile, destFile, false);
						copied++;
					}
				}

				if (copied > 0)
				{
					LogRow("note", $"{copied} profile file(s) copied from {sourceDir} to {targetDir}");
				}

				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
			{
				// Non-fatal: whatever was copied stays; the rest is missing and the user starts from the defaults for it
				LogRow("error", $"copying the profile files from {sourceDir} to {targetDir} stopped after {copied} file(s): {ex.GetType().Name}: {ex.Message}");
				return false;
			}
		}
	}
}
