using System;
using System.IO;
using System.Text;
using EveOPreview.Services.Implementation;
using Newtonsoft.Json;

namespace EveOPreview.Configuration
{
	// The settings that are for the whole of EVE-O, not for a profile (client-identity design 2.8, 3.9, 3.10): whether to tell
	// login screens apart by the EVE launcher's log (off by default), and what that route learned (LauncherIdentityStore: which
	// character ids are which names, which characters belong to which account). One small JSON file in EVE-O's settings folder
	// next to the restart record, with a name that doesn't end in .json (so it isn't listed as a profile; see
	// ConfigurationStorage). It is not part of a profile because accounts don't change with the profile and a profile is
	// exported and handed around. It stays on the PC.
	//
	// Nothing is written until the player turns the route on (or off again) or the route learns something: a PC that never
	// uses the route has no such file. No WinForms, so unit tests can cover it (tests/unit/LauncherIdentity.Tests).
	public sealed class AppSettings
	{
		// What the file holds
		private sealed class FileData
		{
			public bool TellLoginScreensApart { get; set; }
			public bool LauncherBackfillDone { get; set; }
			public bool LookUpCharacterNames { get; set; }
			public LauncherIdentityData LauncherIdentity { get; set; }
		}

		private bool _tellLoginScreensApart;
		// The player (or the code) set the checkbox since the settings were created: it is not taken from the file later
		private bool _checkboxSet;

		// Tell login screens apart by the EVE launcher's log (the launch-line route). Off by default
		public bool TellLoginScreensApart
		{
			get => this._tellLoginScreensApart;
			set
			{
				this._tellLoginScreensApart = value;
				this._checkboxSet = true;
			}
		}

		// The launcher's older log files were read once for what they teach (accounts' characters, ids, names; see
		// LauncherBackfillRunner), the first time the route was on. Never read again after that
		public bool LauncherBackfillDone { get; set; }

		private bool _lookUpCharacterNames;
		private bool _lookUpSet;

		// Look up the names of character ids learned from the launcher's log at CCP's public ESI (only the ids are sent, see
		// CharacterNameLookup). Needs the launcher-log setting. Off by default
		public bool LookUpCharacterNames
		{
			get => this._lookUpCharacterNames;
			set
			{
				this._lookUpCharacterNames = value;
				this._lookUpSet = true;
			}
		}

		// A save failed: it is to be tried again (until one succeeds), whether or not the route is on
		public bool SavePending { get; set; }

		// What the route learned. Never null
		public LauncherIdentityStore LauncherIdentity { get; private set; }

		// The file could not be read as settings, or was not read at all (locked, no access): a copy of it is kept before it is
		// written over, and nothing is written when the copy can't be made (see Save)
		private bool _unreadable;
		// The file was there but could not be opened at load (locked, no access): what it holds is not known yet, and the first
		// save reads it once more and takes it in (see Save)
		private bool _lockedAtLoad;

		public AppSettings(Action<string> log = null)
		{
			this.LauncherIdentity = new LauncherIdentityStore(log);
		}

		public string ToJson()
		{
			return JsonConvert.SerializeObject(new FileData { TellLoginScreensApart = this.TellLoginScreensApart, LauncherBackfillDone = this.LauncherBackfillDone, LookUpCharacterNames = this.LookUpCharacterNames, LauncherIdentity = this.LauncherIdentity.ToData() }, Formatting.Indented);
		}

		// Text that doesn't read gives the defaults (setting off, nothing learned); unreadable says so
		public static AppSettings FromJson(string json, Action<string> log = null)
		{
			AppSettings settings = new AppSettings(log);
			if (string.IsNullOrWhiteSpace(json))
			{
				return settings;
			}

			try
			{
				FileData data = JsonConvert.DeserializeObject<FileData>(json);
				if (data == null)
				{
					settings._unreadable = true;
					return settings;
				}

				settings._tellLoginScreensApart = data.TellLoginScreensApart;
				settings.LauncherBackfillDone = data.LauncherBackfillDone;
				settings._lookUpCharacterNames = data.LookUpCharacterNames;
				settings.LauncherIdentity = LauncherIdentityStore.FromData(data.LauncherIdentity, log);
			}
			catch (JsonException)
			{
				settings._unreadable = true;
			}

			return settings;
		}

		// Reads the file. A missing file, or one that can't be read, gives the defaults. Reading never creates or changes a file
		public static AppSettings Load(string path, Action<string> log = null)
		{
			try
			{
				return File.Exists(path) ? AppSettings.FromJson(File.ReadAllText(path, Encoding.UTF8), log) : new AppSettings(log);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				// The file is there but could not be read just now (locked by another program, no access): these are defaults,
				// not what the file says. Save keeps what the file holds and does not write over it blind.
				return new AppSettings(log) { _lockedAtLoad = true };
			}
		}

		// The file could not be opened at load. Once the lock has cleared it is read again, and what it holds is taken in under what
		// was set and learned since: the checkbox (unless it was set since) and the learned table, so the defaults are not
		// written over it. A file that opens but does not parse is kept as a copy by Save, as for any unreadable file. false: it
		// can't be opened still
		private bool TakeInTheFile(string path)
		{
			string text;
			try
			{
				if (!File.Exists(path))
				{
					this._lockedAtLoad = false;
					return true;
				}

				text = File.ReadAllText(path, Encoding.UTF8);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				return false;
			}

			this._lockedAtLoad = false;
			AppSettings older = AppSettings.FromJson(text);
			if (older._unreadable)
			{
				this._unreadable = true;
				return true;
			}

			if (!this._checkboxSet)
			{
				this._tellLoginScreensApart = older._tellLoginScreensApart;
			}

			this.LauncherBackfillDone |= older.LauncherBackfillDone;
			if (!this._lookUpSet)
			{
				this._lookUpCharacterNames = older._lookUpCharacterNames;
			}

			this.LauncherIdentity.MergeUnder(older.LauncherIdentity.ToData());
			return true;
		}

		// Writes the file through a temporary one first, flushed to disk, then moved over the target, so a write cut short (a full
		// disk, EVE-O ending, a crash) leaves the old file whole (as ConfigurationStorage writes a profile). false: not written
		// (the caller tries again later)
		public bool Save(string path)
		{
			string temporary = path + ".tmp";
			try
			{
				if (this._lockedAtLoad && !this.TakeInTheFile(path))
				{
					// Still locked: nothing is written over what the file holds; tried again later
					this.SavePending = true;
					return false;
				}

				if (this._unreadable && File.Exists(path))
				{
					// What could not be read is kept once, not lost to the first save. A file that is still locked can't be copied
					// either: then nothing is written (false, tried again later) rather than writing over what it holds
					File.Copy(path, path + ".unreadable", true);
				}

				this._unreadable = false;
				using (FileStream stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
				{
					byte[] bytes = new UTF8Encoding(false).GetBytes(this.ToJson());
					stream.Write(bytes, 0, bytes.Length);
					stream.Flush(true);
				}

				File.Move(temporary, path, true);
				this.SavePending = false;
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				this.SavePending = true;
				try
				{
					File.Delete(temporary);
				}
				catch (Exception)
				{
				}

				return false;
			}
		}
	}
}
