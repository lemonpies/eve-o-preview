using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
			return (profileName != null) && this._hotkeys.Remove(profileName);
		}

		// Drops the keys of profiles that no longer exist (deleted outside EVE-O). True when any was dropped
		public bool RemoveMissing(Func<string, bool> profileExists)
		{
			List<string> missing = this._hotkeys.Keys.Where(name => !profileExists(name)).ToList();
			foreach (string name in missing)
			{
				this._hotkeys.Remove(name);
			}

			return missing.Count > 0;
		}

		// Reads the mapping. A missing or empty file gives an empty one. The result is false when the file can't be read:
		// one that isn't a mapping gives an empty one; one another program holds for a moment leaves what was read before
		public bool Load(string path)
		{
			string json;
			try
			{
				if (!File.Exists(path))
				{
					this._hotkeys.Clear();
					return true;
				}

				// A file over the size limit is treated like one that can't be read
				if (!ProfileFileReader.TryReadText(path, ProfileFileReader.MaxFileBytes, null, out json))
				{
					return false;
				}
			}
			// ProfileHotkeys.json locked, permission denied, or inaccessible during load
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				return false;
			}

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
