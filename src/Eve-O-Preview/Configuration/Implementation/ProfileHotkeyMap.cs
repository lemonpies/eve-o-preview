using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// The profile hotkeys: which key switches to which profile, one mapping for all profiles. ConfigurationStorage keeps
	// it in its own file next to the active-profile pointer, outside the profile files, which a switch swaps. A key is
	// kept as the text the hotkey boxes write ("Control+F10"); the presenter parses it. Profile names compare as file
	// names do on Windows, ignoring case. No WinForms here, so its tests run on Linux (tests/unit/ProfileHotkeys.Tests).
	sealed class ProfileHotkeyMap
	{
		private readonly Dictionary<string, string> _hotkeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		public IReadOnlyDictionary<string, string> Hotkeys => this._hotkeys;

		// The profile's key, or null
		public string Get(string profileName)
		{
			return ((profileName != null) && this._hotkeys.TryGetValue(profileName, out string hotkey)) ? hotkey : null;
		}

		// Sets the profile's key, or clears it (null or blank). True when the mapping changed
		public bool Set(string profileName, string hotkey)
		{
			if (string.IsNullOrWhiteSpace(profileName) || !ProfileNames.IsValid(profileName))
			{
				return false;
			}

			this.NoteChange(profileName);
			if (string.IsNullOrWhiteSpace(hotkey))
			{
				return this._hotkeys.Remove(profileName);
			}

			if (this._hotkeys.TryGetValue(profileName, out string current) && string.Equals(current, hotkey, StringComparison.Ordinal))
			{
				return false;
			}

			this._hotkeys[profileName] = hotkey;
			return true;
		}

		// True when the profile had a key
		public bool Remove(string profileName)
		{
			if (profileName == null)
			{
				return false;
			}

			this.NoteChange(profileName);
			return this._hotkeys.Remove(profileName);
		}

		// While the file was not read (NotReadAtLoad): the profile's key is the one set here, whatever the file holds
		private void NoteChange(string profileName)
		{
			if (this.NotReadAtLoad)
			{
				this._changedSinceNotRead.Add(profileName);
			}
		}

		// Drops the keys of profiles known to be gone (deleted outside EVE-O): the answer is false. null means "can't tell"
		// (the folder can't be listed) and keeps the key. True when any was dropped
		public bool RemoveMissing(Func<string, bool?> profileExists)
		{
			List<string> missing = this._hotkeys.Keys.Where(name => profileExists(name) == false).ToList();
			foreach (string name in missing)
			{
				this._hotkeys.Remove(name);
			}

			return missing.Count > 0;
		}

		// A read of the file another program holds for a moment (a scanner, a sync client) is tried again this many times, after a short
		// wait that grows with each try, before the file counts as not read
		private const int ReadRetries = 3;
		private const int ReadRetryWaitMs = 50;

		// The last Load could not open the file (locked, no access): what it holds is not known, so a save takes it in first
		// (TakeInTheFile) and never writes the few keys set since over the keys it holds
		public bool NotReadAtLoad { get; private set; }

		// The profiles whose key was set or cleared since a Load that could not open the file: the file's own key does not come back
		// for them when it is taken in
		private readonly HashSet<string> _changedSinceNotRead = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		// Reads the mapping. A missing or empty file gives an empty one. The result is false when the file can't be read:
		// one that isn't a mapping gives an empty one; one another program holds for longer than the retries leaves what was read
		// before, and NotReadAtLoad says so
		public bool Load(string path)
		{
			this._changedSinceNotRead.Clear();
			this.NotReadAtLoad = false;
			string json;
			try
			{
				if (!File.Exists(path))
				{
					this._hotkeys.Clear();
					return true;
				}

				// A file over the size limit is treated like one that can't be read
				if (!ProfileHotkeyMap.TryRead(path, out json))
				{
					return false;
				}
			}
			// ProfileHotkeys.json locked, permission denied, or inaccessible during load
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				this.NotReadAtLoad = true;
				return false;
			}

			return this.Read(json);
		}

		// After a Load that could not open the file, before a save writes it: reads the file and takes its keys in under the ones set
		// since. true when it was read as a mapping (or is gone), false when it opens but is no mapping (the caller keeps a copy of it
		// before writing). A file that still can't be opened throws, as Load's read does, and nothing is written over it
		public bool TakeInTheFile(string path)
		{
			if (!this.NotReadAtLoad)
			{
				return true;
			}

			Dictionary<string, string> since = new Dictionary<string, string>(this._hotkeys, StringComparer.OrdinalIgnoreCase);
			HashSet<string> changed = new HashSet<string>(this._changedSinceNotRead, StringComparer.OrdinalIgnoreCase);
			if (!File.Exists(path))
			{
				this.NotReadAtLoad = false;
				this._changedSinceNotRead.Clear();
				return true;
			}

			// Still held: this throws, and the keys and what was changed since stay as they are for the next try
			bool readable = ProfileHotkeyMap.TryRead(path, out string json);
			this.NotReadAtLoad = false;
			this._changedSinceNotRead.Clear();
			bool mapping = readable && this.Read(json);

			// What was set or cleared since stays; every other key is the file's, or the one held before when the file has none
			foreach (KeyValuePair<string, string> entry in since.Where(entry => !this._hotkeys.ContainsKey(entry.Key)))
			{
				this._hotkeys[entry.Key] = entry.Value;
			}

			foreach (string name in changed)
			{
				if (since.TryGetValue(name, out string hotkey))
				{
					this._hotkeys[name] = hotkey;
				}
				else
				{
					this._hotkeys.Remove(name);
				}
			}

			return mapping;
		}

		// The file's text, with a few short retries while another program holds it. false: over the size limit. IO errors after the
		// last try throw as File.ReadAllText's do
		private static bool TryRead(string path, out string json)
		{
			for (int attempt = 0; ; attempt++)
			{
				try
				{
					return ProfileFileReader.TryReadText(path, ProfileFileReader.MaxFileBytes, null, out json);
				}
				// Held for a moment by another program (Windows answers a sharing violation with an IOException): read again after a short wait
				catch (IOException) when (attempt < ProfileHotkeyMap.ReadRetries)
				{
					Thread.Sleep(ProfileHotkeyMap.ReadRetryWaitMs * (attempt + 1));
				}
			}
		}

		// The mapping's text as the keys. false, with no keys, when it is no mapping
		private bool Read(string json)
		{
			this._hotkeys.Clear();
			try
			{
				Dictionary<string, string> read = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
				foreach (KeyValuePair<string, string> entry in read ?? new Dictionary<string, string>())
				{
					if (ProfileNames.IsValid(entry.Key))
					{
						this.Set(entry.Key, entry.Value);
					}
				}

				return true;
			}
			// Corrupted or malformed JSON in ProfileHotkeys.json: clear map and report failure
			catch (Exception)
			{
				this._hotkeys.Clear();
				return false;
			}
		}

		// Writes the mapping, sorted by profile name, to a temporary file first, so a write cut short leaves the old file
		// whole. Throws as File.WriteAllText and File.Move do
		public void Save(string path)
		{
			SortedDictionary<string, string> sorted = new SortedDictionary<string, string>(this._hotkeys, StringComparer.OrdinalIgnoreCase);
			AtomicFile.WriteAllText(path, JsonConvert.SerializeObject(sorted, Formatting.Indented), new UTF8Encoding(false));
		}
	}
}
