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
			public LauncherIdentityData LauncherIdentity { get; set; }
		}

		// Tell login screens apart by the EVE launcher's log (the launch-line route). Off by default
		public bool TellLoginScreensApart { get; set; }

		// What the route learned. Never null
		public LauncherIdentityStore LauncherIdentity { get; private set; }

		// The file could not be read as settings, or was not read at all (locked, no access): a copy of it is kept before it is
		// written over, and nothing is written when the copy can't be made (see Save)
		private bool _unreadable;

		public AppSettings(Action<string> log = null)
		{
			this.LauncherIdentity = new LauncherIdentityStore(log);
		}

		public string ToJson()
		{
			return JsonConvert.SerializeObject(new FileData { TellLoginScreensApart = this.TellLoginScreensApart, LauncherIdentity = this.LauncherIdentity.ToData() }, Formatting.Indented);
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

				settings.TellLoginScreensApart = data.TellLoginScreensApart;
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
				return new AppSettings(log) { _unreadable = true };
			}
		}

		// Writes the file through a temporary one first, flushed to disk, then moved over the target, so a write cut short (a full
		// disk, EVE-O ending, a crash) leaves the old file whole (as ConfigurationStorage writes a profile). false: not written
		// (the caller tries again later)
		public bool Save(string path)
		{
			string temporary = path + ".tmp";
			try
			{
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
				return true;
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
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
