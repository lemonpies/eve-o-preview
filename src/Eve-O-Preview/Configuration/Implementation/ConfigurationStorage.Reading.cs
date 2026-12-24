using System;
using System.IO;
using System.Threading;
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
			return (ConfigurationStorage.ReadAttributes(path) & FileAttributes.ReparsePoint) != 0;
		}

		// Test seam: a test says a plain file is a link, so it needs no privilege to create one
		internal static Func<string, FileAttributes> ReadAttributes { get; set; } = File.GetAttributes;

		#region A profile file that can't be read now
		// Test seam: the wait before a save held by a lock asks again
		internal int SaveRetryMs { get; set; } = 500;

		private const int SAVE_RETRIES = 4;
		// The pending retry; null when there is none. Used on the window thread only: the timer's own thread just posts there
		private Timer _saveRetryTimer;
		private int _saveRetries;
		// Length and write time of the profile the start couldn't read (see RejectReload)
		private (long Length, DateTime Written) _unreadableAtStartStamp;

		// True when a save now would write over something: an edit that is not applied, or a file that can't be read to tell
		public bool HasUnappliedEdit()
		{
			return this.CheckProfileFile() != ProfileFileState.Same;
		}

		// Edited: the file was changed outside EVE-O and the change isn't applied (the reload still waits for quiet, or the file
		// can't be read as a profile). Unreadable: it can't be opened at this moment, so what it holds is not known
		public ProfileFileState CheckProfileFile()
		{
			return this.CheckProfileFile(out _);
		}

		// In place of the hash of a file over the size limit, which is not read
		private const string OVERSIZE_HASH = "over the size limit";

		// hash: of the text in the file; null when there is no file or it can't be opened
		private ProfileFileState CheckProfileFile(out string hash)
		{
			hash = null;
			string filename = this.GetProfilePath(this._activeProfileName);
			lock (_ioSyncRoot)
			{
				try
				{
					if (!File.Exists(filename))
					{
						return ProfileFileState.Same;
					}

					// A file over the size limit is an edit that is not applied (it is not read)
					hash = TryReadProfileText(filename, out string text) ? ComputeHash(text) : OVERSIZE_HASH;
					return (hash == _lastWrittenHash) ? ProfileFileState.Same : ProfileFileState.Edited;
				}
				// Held by another program (a scanner, a sync client, an editor writing it)
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					return ProfileFileState.Unreadable;
				}
			}
		}

		private void ScheduleSaveRetry()
		{
			// A save after Dispose starts no timer: nothing would stop it
			if (this._disposed || (this._saveRetryTimer != null))
			{
				return;
			}

			// Started only once the variable holds it, so the callback always names its own timer. When the window thread has ended,
			// UiThread.Post drops the work: nothing is thrown on the timer's thread
			Timer timer = null;
			timer = new Timer(_ => this._uiThread.Post(() => this.RetrySave(timer)), null, Timeout.Infinite, Timeout.Infinite);
			this._saveRetryTimer = timer;
			timer.Change(this.SaveRetryMs, Timeout.Infinite);
		}

		// Called wherever the held save is over: a save went through, a profile is loaded or switched to, or Dispose
		private void CancelSaveRetry()
		{
			this._saveRetryTimer?.Dispose();
			this._saveRetryTimer = null;
			this._saveRetries = 0;
		}

		// On the window thread. A lock that outlasts the tries is told as a failed save
		private void RetrySave(Timer timer)
		{
			// Cancelled after its timer fired and before this ran (CancelSaveRetry); a retry pending now is a later save's own
			if (timer != this._saveRetryTimer)
			{
				return;
			}

			this._saveRetryTimer.Dispose();
			this._saveRetryTimer = null;

			if (this.CheckProfileFile() != ProfileFileState.Unreadable)
			{
				this._saveRetries = 0;
				this.Save();
				return;
			}

			if (++this._saveRetries < SAVE_RETRIES)
			{
				this.ScheduleSaveRetry();
				return;
			}

			this._saveRetries = 0;
			string profile = this._activeProfileName;
			LogRow("error", $"profile {profile} not saved, and the changes since the last save are not on disk: the file stays locked");
			this.RaiseSaveFailed(profile);
		}

		// The notice names the active profile, so a failure of one already left is not raised: the switch told of it
		private void RaiseSaveFailed(string profile)
		{
			if (string.Equals(profile, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				this.ConfigurationSaveFailed?.Invoke();
			}
		}

		private static (long Length, DateTime Written) FileStamp(string path)
		{
			FileInfo info = new FileInfo(path);
			return info.Exists ? (info.Length, info.LastWriteTimeUtc) : default;
		}
		#endregion

		private const int POINTER_READ_TRIES = 5;

		// null: there is no pointer, or what it holds names no profile. unreadable: one is there and stayed unreadable
		private string ReadActiveProfilePointer(out bool unreadable)
		{
			unreadable = false;
			string path = this.GetActiveProfilePointerPath();
			for (int attempt = 1; ; attempt++)
			{
				try
				{
					// A profile name is short: a larger file is not a pointer
					if (!File.Exists(path) || !ProfileFileReader.TryReadText(path, MaxPointerFileBytes, null, out string text))
					{
						return null;
					}

					string name = text.Trim();
					return IsValidProfileName(name) ? name : null;
				}
				// Held by another program at this moment: read again, as the profile is
				catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
				{
					if (attempt >= POINTER_READ_TRIES)
					{
						LogRow("error", $"the active-profile pointer could not be read, so the first profile is used and the pointer is left as it is: {ex.GetType().Name}: {ex.Message}");
						unreadable = true;
						return null;
					}

					this.RetryReadPause();
				}
			}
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
