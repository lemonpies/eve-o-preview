using System;
using System.IO;
using EveOPreview.Configuration.Import;

namespace EveOPreview.Configuration.Implementation
{
	// Reading profile files with a size limit (security pass 4, SS1): a huge file planted in a Profiles folder is treated like an
	// unreadable one, not read whole
	sealed partial class ConfigurationStorage
	{
		// The same limit as the import of a file
		internal const long MaxProfileFileBytes = ProfileImportReader.MaxFileSizeBytes;

		// The most the active-profile pointer file can hold: a profile name
		internal const long MaxPointerFileBytes = 4096;

		// False when the file is larger than MaxProfileFileBytes (it is not read). IO errors throw as File.ReadAllText's do
		internal static bool TryReadProfileText(string path, out string text)
		{
			return ProfileFileReader.TryReadText(path, MaxProfileFileBytes, null, out text);
		}

		// A reparse point (a symbolic link) is not followed by the scans of the other Profiles folders
		internal static bool IsReparsePoint(string path)
		{
			return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
		}

		// The exit left edits unsaved (the file stayed locked through the last tries): the next start says so. Not a .json name,
		// like the pointer it sits beside
		private const string UNSAVED_EXIT_NAME = "EVE-O-Preview.unsaved-exit";

		private string GetUnsavedExitPath()
		{
			return Path.Combine(this.GetProfilesDirectory(), UNSAVED_EXIT_NAME);
		}

		public void NoteUnsavedExit()
		{
			try
			{
				AtomicFile.WriteAllText(this.GetUnsavedExitPath(), this._activeProfileName);
			}
			// The folder that held the profile is the one that can't be written: the note is lost, the exit goes on
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				LogRow("note", "the note of an exit with unsaved changes could not be written");
			}
		}

		public string TakeUnsavedExitNote()
		{
			string path = this.GetUnsavedExitPath();
			try
			{
				if (!File.Exists(path))
				{
					return null;
				}

				string name = ProfileFileReader.TryReadText(path, MaxPointerFileBytes, null, out string text) ? text.Trim() : "";
				File.Delete(path);
				return name.Length > 0 ? name : this._activeProfileName;
			}
			// A locked or unreadable note: no message this start, and it is tried again at the next
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
