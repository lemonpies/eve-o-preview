using System;
using System.IO;
using System.Threading;
using System.Windows.Threading;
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
            _watcher.EnableRaisingEvents = true;
        }

        // Editors fire several events per save; coalesce them and wait for quiet. A timer let go meanwhile (another
        // profile activated, or EVE-O closing) is left alone.
        private static void ArmDebounce(Timer timer)
        {
            try
            {
                timer.Change(DEBOUNCE_MS, Timeout.Infinite);
            }
            catch (ObjectDisposedException)
            {
            }
        }

        // On the timer's thread: reads the file the timer was made for. The check and the apply are left to the window
        // thread, where the profile switches, loads and saves run, so they happen one at a time.
        private void OnDebouncedChange(Timer timer, string filename)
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

                    rawData = File.ReadAllText(filename);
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
                // An editor that writes slowly leaves a half-written file for a moment: look once more after another
                // debounce, and tell only if it is the same file and still unreadable (a changed file has its own event)
                Thread.Sleep(DEBOUNCE_MS);
                lock (_ioSyncRoot)
                {
                    try
                    {
                        if (File.ReadAllText(filename) != rawData)
                        {
                            return;
                        }
                    }
                    // File locked or shared access denied while checking debounce edit: ignore this tick
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        return;
                    }
                }

                CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"reload rejected for {Path.GetFileName(filename)}: {error}"));

                // Until the file is fixed no save is made, so the user is told (on the window thread, like a reload)
                this._dispatcher.BeginInvoke(new Action(() => this.RejectReload(timer, filename, error)));
                return;
            }

            // Queued: the timer's thread never waits for the window thread.
            this._dispatcher.BeginInvoke(new Action(() => this.ApplyReload(timer, filename, rawData, lastWrittenHash)));
        }

        // On the window thread: applies what OnDebouncedChange read, if the file is still the active profile's and
        // hasn't been saved or loaded since.
        private void ApplyReload(Timer timer, string filename, string rawData, string lastWrittenHash)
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

                ApplyRawData(rawData);
                _lastWrittenHash = ComputeHash(rawData);
                this._activeProfileUnreadableAtStart = false;
            }
            catch (Exception)
            {
                // Protects against JsonException or mapping errors during ApplyRawData.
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
            try
            {
                ParseProfile(rawData);
                error = null;
                return true;
            }
            // Profile validation failed: capture error message and report invalid
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
        #endregion
    }
}
