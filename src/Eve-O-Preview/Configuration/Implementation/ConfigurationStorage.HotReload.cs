using System;
using System.IO;
using System.Threading;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ConfigurationStorage
	{
		#region Hot reload (issue #94)
		// On the window thread, from Load and SwitchProfile
		private void StartWatching(string filename)
		{
			string dir = Path.GetDirectoryName(filename);
			string name = Path.GetFileName(filename);
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
			{
				return;
			}

			// Another file gets a timer of its own, and the old one is let go with any debounce it has pending: an edit
			// of the profile switched away from is never read from the new profile's file, nor applied to it. A load of
			// the same file keeps the timer, and so an edit that is waiting for quiet.
			bool sameFile = _debounceTimer != null && string.Equals(filename, _watchedPath, StringComparison.OrdinalIgnoreCase);
			if (!sameFile)
			{
				_debounceTimer?.Dispose();
				Timer timer = null;
				timer = new Timer(_ => OnDebouncedChange(timer, filename), null, Timeout.Infinite, Timeout.Infinite);
				_debounceTimer = timer;
				_watchedPath = filename;
				this._rejectedHash = null;
			}

			// The same file watched already: the watcher is kept too, so no change is lost between two watchers
			if (sameFile && _watcher != null)
			{
				return;
			}

			// Re-point the watcher (the active profile file can change when switching profiles).
			Timer debounceTimer = _debounceTimer;
			_watcher?.Dispose();
			_watcher = new FileSystemWatcher(dir, name)
			{
				// FileName matters: many editors save atomically via temp-file + rename.
				NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName
			};
			_watcher.Changed += (sender, e) => ArmDebounce(debounceTimer);
			_watcher.Created += (sender, e) => ArmDebounce(debounceTimer);
			_watcher.Renamed += (sender, e) => ArmDebounce(debounceTimer);
			// The watcher stopped (its folder went away) or lost events (a full buffer): read the file again, and replace the watcher after a delay
			_watcher.Error += (sender, e) =>
			{
				LogRow("note", $"the watch of {name} broke ({e.GetException().GetType().Name}): a new one is scheduled");
				ArmDebounce(debounceTimer);
				this._uiThread.Post(() => this.ScheduleReplaceWatcher((FileSystemWatcher)sender, debounceTimer));
			};
			_watcher.EnableRaisingEvents = true;
		}

		// Test seam: the wait before a broken watcher is replaced or a folder that can't be watched is tried again
		internal int WatcherRetryMs { get; set; } = 2000;

		private Timer _watcherRetryTimer;

		// On the window thread: dispose the broken watcher now and schedule replacement on the retry timer so a share that
		// refuses change notifications never loops tightly on the UI thread
		private void ScheduleReplaceWatcher(FileSystemWatcher old, Timer timer)
		{
			if (timer != _debounceTimer || old != _watcher)
			{
				return;
			}

			this._watcherRetryTimer?.Dispose();
			this._watcherRetryTimer = null;
			_watcher?.Dispose();
			_watcher = null;
			this._watcherRetryTimer = new Timer(_ => this._uiThread.Post(() => this.ReplaceWatcher(null, timer)), null, this.WatcherRetryMs, Timeout.Infinite);
		}

		// On the window thread: a new watcher in place of one that broke, or that may follow a folder renamed away (a held save
		// found an edit it did not report). While the folder is missing or can't be opened, it is tried again
		private void ReplaceWatcher(FileSystemWatcher old, Timer timer)
		{
			// Another profile was activated, EVE-O is closing, or this watcher has been replaced already
			if (timer != _debounceTimer || old != _watcher)
			{
				return;
			}

			this._watcherRetryTimer?.Dispose();
			this._watcherRetryTimer = null;
			_watcher?.Dispose();
			_watcher = null;

			try
			{
				this.StartWatching(_watchedPath);
			}
			// The folder went away after StartWatching's check, or can't be listed: the FileSystemWatcher constructor throws
			// ArgumentException for it, and starting the watcher FileNotFoundException
			catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
			{
				_watcher?.Dispose();
				_watcher = null;
			}

			if (_watcher == null)
			{
				this._watcherRetryTimer = new Timer(_ => this._uiThread.Post(() => this.ReplaceWatcher(null, timer)), null, this.WatcherRetryMs, Timeout.Infinite);
				return;
			}

			this.RereadUnappliedEdit(timer);
		}

		// The hash of the text last found unreadable as a profile: a held save does not ask for it again
		private volatile string _rejectedHash;

		// An edit that is neither applied nor rejected yet: the file is read again, whether or not the watcher told of it
		private bool RereadUnappliedEdit(Timer timer)
		{
			ProfileFileState state = this.CheckProfileFile(out string hash);
			if (timer == null || state == ProfileFileState.Same || (hash != null && hash == this._rejectedHash))
			{
				return false;
			}

			ArmDebounce(timer);
			return true;
		}

		// Editors fire several events per save; coalesce them and wait for quiet. A timer let go meanwhile (another
		// profile activated, or EVE-O closing) is left alone.
		private static void ArmDebounce(Timer timer)
		{
			try
			{
				timer.Change(DEBOUNCE_MS, Timeout.Infinite);
			}
			// The timer was disposed meanwhile (another profile activated, or EVE-O closing): nothing left to arm
			catch (ObjectDisposedException)
			{
			}
		}

		// On the timer's thread: reads the file the timer was made for. The check and the apply are left to the window
		// thread, where the profile switches, loads and saves run, so they happen one at a time.
		internal void OnDebouncedChange(Timer timer, string filename)
		{
			string rawData;
			string lastWrittenHash;

			lock (_ioSyncRoot)
			{
				try
				{
					if (!File.Exists(filename))
					{
						return;
					}

					// An edit that leaves the file over the size limit is not applied, and is told like one that can't be read
					if (!TryReadProfileText(filename, out rawData))
					{
						string tooBig = "the file is larger than " + (MaxProfileFileBytes / (1024 * 1024)) + " MB";
						CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"reload rejected for {Path.GetFileName(filename)}: {tooBig}"));
						this._rejectedHash = OVERSIZE_HASH;
						this._uiThread.Post(() => this.RejectReload(timer, filename, tooBig));
						return;
					}
				}
				catch (IOException)
				{
					// Still locked by the editor — retry shortly.
					ArmDebounce(timer);
					return;
				}
				catch (UnauthorizedAccessException)
				{
					// The same: a file an editor is replacing can't be opened for a moment.
					ArmDebounce(timer);
					return;
				}

				// This content is the result of our own Save() — not an external edit.
				lastWrittenHash = _lastWrittenHash;
				if (ComputeHash(rawData) == lastWrittenHash)
				{
					return;
				}
			}

			// Validate BEFORE mutating the live config (same philosophy as issue #15).
			if (!TryParseProfile(rawData, out string error))
			{
				// Set before the wait, so a save held meanwhile does not have the same text told twice
				this._rejectedHash = ComputeHash(rawData);
				// An editor that writes slowly leaves a half-written file for a moment: look once more after another
				// debounce, and tell only if it is the same file and still unreadable (a changed file has its own event)
				Thread.Sleep(DEBOUNCE_MS);
				lock (_ioSyncRoot)
				{
					try
					{
						// Over the size limit now: the file was changed again, and that change has its own event
						if (!TryReadProfileText(filename, out string again) || (again != rawData))
						{
							return;
						}
					}
					// Held by the editor, a sync tool or a scanner at this moment: read again after another debounce. Without it no
					// verdict is ever made, HasUnappliedEdit stays true and every save is skipped until the file changes again
					catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
					{
						ArmDebounce(timer);
						return;
					}
				}

				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"reload rejected for {Path.GetFileName(filename)}: {error}"));

				// Until the file is fixed no save is made, so the user is told (on the window thread, like a reload)
				this._uiThread.Post(() => this.RejectReload(timer, filename, error));
				return;
			}

			// Queued: the timer's thread never waits for the window thread.
			this._uiThread.Post(() => this.ApplyReload(timer, filename, rawData, lastWrittenHash));
		}

		// On the window thread: applies what OnDebouncedChange read, if the file is still the active profile's and
		// hasn't been saved or loaded since.
		internal void ApplyReload(Timer timer, string filename, string rawData, string lastWrittenHash)
		{
			try
			{
				// Another profile was activated since the read: the edit stays in its own file, loaded with its profile.
				// The new profile's HasUnappliedEdit compares its own file with what was loaded from it.
				if (timer != _debounceTimer
					|| !string.Equals(filename, this.GetProfilePath(this._activeProfileName), StringComparison.OrdinalIgnoreCase))
				{
					return;
				}

				// Saved, loaded or reset since the read, which may have written over it: read the file again.
				if (_lastWrittenHash != lastWrittenHash)
				{
					ArmDebounce(timer);
					return;
				}

				var sizeBefore = this.PreviewSizeSettings();
				ApplyRawData(rawData);
				if (this.PreviewSizeSettings() != sizeBefore)
				{
					this.PreviewSizeChosen();
				}

				_lastWrittenHash = ComputeHash(rawData);
				this._rejectedHash = null;
				this._activeProfileUnreadableAtStart = false;
			}
			catch (Exception ex)
			{
				this._rejectedHash = ComputeHash(rawData);
				// Protects against JsonException or mapping errors during ApplyRawData.
				LogRow("error", $"reload of {Path.GetFileName(filename)} not applied, the settings stay as they were: {ex.GetType().Name}: {ex.Message}");
				return; // keep the previous good config
			}

			this.ConfigurationReloaded?.Invoke();
		}

		// On the window thread: tells of an edit that can't be read, if the file is still the active profile's
		private void RejectReload(Timer timer, string filename, string error)
		{
			if (timer != _debounceTimer
				|| !string.Equals(filename, this.GetProfilePath(this._activeProfileName), StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			// The start has told that this file couldn't be read: until it changes, nobody has edited it
			if (this._activeProfileUnreadableAtStart && (ConfigurationStorage.FileStamp(filename) == this._unreadableAtStartStamp))
			{
				return;
			}

			this.ConfigurationReloadRejected?.Invoke(error);
		}

		// Whether the JSON is a profile a load applies: it is read as the load reads it, so an empty, blank or "null" file
		// (which Json.NET deserializes to null, without an error) isn't one
		private static bool IsValidConfig(string rawData)
		{
			return TryParseProfile(rawData, out _);
		}

		// As IsValidConfig, with Json.NET's message when it isn't (it names the line and position)
		private static bool TryParseProfile(string rawData, out string error)
		{
			return TryParseProfile(rawData, out _, out error);
		}

		// As above, with the profile it read (null when it is not one), so the start-up load applies what it checked without reading it twice
		private static bool TryParseProfile(string rawData, out ThumbnailConfiguration parsed, out string error)
		{
			try
			{
				parsed = ParseProfile(rawData);
				error = null;
				return true;
			}
			// Profile validation failed: capture error message and report invalid
			catch (Exception ex)
			{
				parsed = null;
				error = ex.Message;
				return false;
			}
		}
		#endregion
	}
}
