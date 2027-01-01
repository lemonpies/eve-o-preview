using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Diagnostics
{
	// The diagnostics zip: one zip of files EVE-O already wrote, for a player to attach to a report. In it, and nothing else: about.txt,
	// the profile, the app settings, the crash dump if there is one (not with the names left out), and the logs (the *.csv files of the
	// debug folder). All of it is a file on this PC or a value EVE-O holds: nothing is read off the screen or from EVE, and nothing is
	// sent anywhere. The player sees the list (Plan) before the zip is written (Write), and the zip holds exactly that list: each file is
	// read up to the length the list gave, so a log that grows meanwhile does not make the zip differ from what was shown
	static class DiagnosticsZip
	{
		internal const string AboutName = "about.txt";
		internal const string ProfileName = "profile.json";
		internal const string CrashFolder = "crash/";
		internal const string LogsFolder = "logs/";

		// A failure while a file is read for the zip, with the message that names it: the writer takes it back, with no zip left
		private sealed class ZipFailure : Exception
		{
			public ZipFailure(string message) : base(message)
			{
			}
		}

		// The zip's file name: the version and the date, no path of the player's
		internal static string FileName(string version, DateTime now)
		{
			string safe = string.Concat((version ?? "unknown").Select(c => (Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0) ? '_' : c));
			return "EVE-BridgeView-diagnostics-" + safe + "-" + now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".zip";
		}

		// What the zip will hold: null and why in error when the profile is missing or a file can't be read. The profile is read now (and
		// held in memory) so the list is exact; the logs and the dump are measured now and read when the zip is written. With the names left out
		// the logs are read and held as the profile is, each once: what goes in is what the names were taken out of. Full logs take seconds,
		// so the window has this run off the UI thread (MainForm.CollectDiagnostics): nothing here touches a window or a setting EVE-O holds
		internal static DiagnosticsZipPlan Plan(DiagnosticsZipInputs inputs, out string error)
		{
			error = null;
			var entries = new List<DiagnosticsZipEntry>();
			var settingsNotes = new List<string>();

			string profileFile = Path.GetFileName(inputs.ProfilePath ?? string.Empty);
			string profileWhat = "the profile " + profileFile;
			if (!File.Exists(inputs.ProfilePath ?? string.Empty))
			{
				error = DiagnosticsZip.Capital(profileWhat) + " was not found.";
				return null;
			}

			if (!DiagnosticsZip.ReadAll(inputs.ProfilePath, profileWhat, out byte[] profile, out error))
			{
				return null;
			}

			string settingsFile = Path.GetFileName(inputs.AppSettingsPath ?? string.Empty);
			string settingsWhat = "the app settings " + settingsFile;
			byte[] settings = null;
			if (File.Exists(inputs.AppSettingsPath ?? string.Empty) && !DiagnosticsZip.ReadAll(inputs.AppSettingsPath, settingsWhat, out settings, out error))
			{
				return null;
			}

			List<string> logs = DiagnosticsZip.ListLogs(inputs.LogsFolder, out error);
			if (logs == null)
			{
				return null;
			}

			DiagnosticsNames names = null;
			// The logs' bytes, in the order of logs; each is let go once it is scrubbed
			byte[][] logTexts = null;
			if (inputs.LeaveNamesOut)
			{
				var characterNames = new List<string>();
				if (settings != null)
				{
					settings = DiagnosticsScrub.AppSettings(settings, characterNames, out string settingsError);
					if (settings == null)
					{
						error = "Could not leave the character lists out of " + settingsWhat + ": " + settingsError;
						return null;
					}
				}

				names = DiagnosticsScrub.NamesOf(profile, inputs.ClientTitles, characterNames, out string profileError);
				if (names == null)
				{
					error = "Could not leave the character names out of " + profileWhat + ": " + profileError;
					return null;
				}

				// Every log is read for the names it holds before one is replaced in any file: a name only one log knows goes from all of them.
				// Learned with the user's folder hidden, as DiagnosticsScrub.Log swaps: a title may hold a path in it
				logTexts = new byte[logs.Count][];
				for (int at = 0; at < logs.Count; at++)
				{
					if (!DiagnosticsZip.ReadAll(logs[at], DiagnosticsZip.LogWhat(logs[at]), out logTexts[at], out error))
					{
						return null;
					}

					names.LearnFrom(UserProfilePath.Hide(Encoding.UTF8.GetString(logTexts[at])));
				}

				profile = DiagnosticsScrub.Profile(profile, names);
				settingsNotes.Add("Profile and logs: the character names and the window titles of other programs are left out (Character 1, 2, ..., Window 1, 2, ...).");
			}
			else
			{
				settingsNotes.Add("Profile: as EVE-BridgeView saved it, with the character names in it.");
			}

			profile = DiagnosticsScrub.HideUserFolder(profile);
			entries.Add(new DiagnosticsZipEntry(DiagnosticsZip.ProfileName, profileWhat, profile.Length, null, profile));

			if (settings != null)
			{
				if (inputs.LeaveNamesOut)
				{
					settingsNotes.Add("App settings: the lists of characters are left out.");
				}

				settings = DiagnosticsScrub.HideUserFolder(settings);
				entries.Add(new DiagnosticsZipEntry(settingsFile, settingsWhat, settings.Length, null, settings));
			}
			else
			{
				settingsNotes.Add("App settings: EVE-BridgeView has not saved a file of them yet.");
			}

			string dump = DiagnosticsZip.NewestExisting(inputs.CrashDumpPaths);
			string crashNote = "Crash dump: none.";
			if ((dump != null) && inputs.LeaveNamesOut)
			{
				// The dump carries the last lines the logs were given, which hold character names and window titles
				// (ExceptionHandler.CrashBlock): with the names left out it stays out of the zip, never sent with them
				crashNote = "Crash dump: left out, because it holds character names.";
			}
			else if (dump != null)
			{
				string dumpName = Path.GetFileName(dump);
				if (!DiagnosticsZip.Measure(dump, "the crash dump " + dumpName, out long dumpLength, out error))
				{
					return null;
				}

				entries.Add(new DiagnosticsZipEntry(DiagnosticsZip.CrashFolder + dumpName, "the crash dump " + dumpName, dumpLength, dump, null));
				crashNote = "Crash dump: included.";
			}

			for (int at = 0; at < logs.Count; at++)
			{
				string log = logs[at];
				string logWhat = DiagnosticsZip.LogWhat(log);
				string entryName = DiagnosticsZip.LogsFolder + Path.GetFileName(log);
				if (names != null)
				{
					byte[] text = DiagnosticsScrub.Log(logTexts[at], names);
					logTexts[at] = null;
					entries.Add(new DiagnosticsZipEntry(entryName, logWhat, text.Length, null, text));
					continue;
				}

				if (!DiagnosticsZip.Measure(log, logWhat, out long logLength, out error))
				{
					return null;
				}

				entries.Add(new DiagnosticsZipEntry(entryName, logWhat, logLength, log, null));
			}

			DiagnosticsFacts facts = inputs.Facts ?? DiagnosticsAbout.Current();
			byte[] about = new UTF8Encoding(false).GetBytes(
				DiagnosticsAbout.Build(facts, inputs.DebugModeOn, logs.Count, crashNote, string.Join(Environment.NewLine, settingsNotes)));
			entries.Insert(0, new DiagnosticsZipEntry(DiagnosticsZip.AboutName, "about.txt", about.Length, null, about));
			return new DiagnosticsZipPlan(entries, facts);
		}

		private static string LogWhat(string log)
		{
			return "the log " + Path.GetFileName(log);
		}

		// Writes the planned zip into folder (made when it is missing): its path, or null and what failed in error. The zip is written
		// under a name of its own and moved to its final name only when whole, so a failure at any point leaves no zip, whole or partial
		internal static string Write(DiagnosticsZipPlan plan, string folder, string version, DateTime now, out string error)
		{
			error = null;
			string temp = null;
			try
			{
				Directory.CreateDirectory(folder);
				string target = DiagnosticsZip.FreeName(folder, DiagnosticsZip.FileName(version, now));
				temp = Path.Combine(folder, "EVE-BridgeView-diagnostics-" + Guid.NewGuid().ToString("N") + ".tmp");
				using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
				{
					foreach (DiagnosticsZipEntry entry in plan.Entries)
					{
						DiagnosticsZip.AddEntry(archive, entry);
					}
				}

				File.Move(temp, target);
				temp = null;
				return target;
			}
			// A file of the list that can't be read for the zip (CopyFile): its message names it, and the finally below takes the zip away
			catch (ZipFailure ex)
			{
				error = ex.Message;
				return null;
			}
			// A folder that can't be made or written, a disk that fills (IOException, UnauthorizedAccessException; a name Windows refuses:
			// ArgumentException, NotSupportedException, PathTooLongException, SecurityException): the message names the folder
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
				error = "The zip could not be written in " + folder + ": " + ex.Message;
				return null;
			}
			finally
			{
				DiagnosticsZip.DeleteQuietly(temp);
			}
		}

		private static void AddEntry(ZipArchive archive, DiagnosticsZipEntry entry)
		{
			ZipArchiveEntry zipEntry = archive.CreateEntry(entry.Name, CompressionLevel.Optimal);
			using (Stream target = zipEntry.Open())
			{
				if (entry.Content != null)
				{
					target.Write(entry.Content, 0, entry.Content.Length);
					return;
				}

				DiagnosticsZip.CopyFile(entry, target);
			}
		}

		// The file's first entry.Length bytes: a file that is shorter now (a log that was moved aside and started again) is a failure that
		// names it, not a zip that differs from the list the player saw
		private static void CopyFile(DiagnosticsZipEntry entry, Stream target)
		{
			FileStream source;
			try
			{
				source = DiagnosticsZip.OpenShared(entry.SourcePath);
			}
			// A file another program holds open without sharing, or that has gone: the zip is not written
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
				throw new ZipFailure("Could not read " + entry.What + ": " + ex.Message);
			}

			using (source)
			{
				byte[] buffer = new byte[81920];
				long left = entry.Length;
				while (left > 0)
				{
					int read;
					try
					{
						read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
					}
					// A read that fails halfway (the file was locked or deleted meanwhile): the zip is not written
					catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
					{
						throw new ZipFailure("Could not read " + entry.What + ": " + ex.Message);
					}

					if (read == 0)
					{
						throw new ZipFailure(DiagnosticsZip.Capital(entry.What) + " changed while the zip was written. Collect the diagnostics again.");
					}

					target.Write(buffer, 0, read);
					left -= read;
				}
			}
		}

		// A file EVE-O's own writers may still hold open for appending is read with every share allowed
		private static FileStream OpenShared(string path)
		{
			return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		}

		private static bool ReadAll(string path, string what, out byte[] bytes, out string error)
		{
			error = null;
			bytes = null;
			try
			{
				using (FileStream source = DiagnosticsZip.OpenShared(path))
				{
					bytes = new byte[source.Length];
					int total = 0;
					while (total < bytes.Length)
					{
						int read = source.Read(bytes, total, bytes.Length - total);
						if (read == 0)
						{
							Array.Resize(ref bytes, total);
							break;
						}

						total += read;
					}
				}

				return true;
			}
			// A file another program holds open without sharing, or that went meanwhile: the zip is not made
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
				error = "Could not read " + what + ": " + ex.Message;
				return false;
			}
		}

		private static bool Measure(string path, string what, out long length, out string error)
		{
			error = null;
			length = 0;
			try
			{
				using (FileStream source = DiagnosticsZip.OpenShared(path))
				{
					length = source.Length;
				}

				return true;
			}
			// As ReadAll: a file that can't be opened is named, and the zip is not made
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
				error = "Could not read " + what + ": " + ex.Message;
				return false;
			}
		}

		// The *.csv files of the logs folder by name; an empty list for a folder debug mode never made; null and why in error when the
		// folder can't be listed. The listing filters the extension again: Windows' pattern "*.csv" also matches ".csvx"
		private static List<string> ListLogs(string folder, out string error)
		{
			error = null;
			if (string.IsNullOrEmpty(folder))
			{
				return new List<string>();
			}

			try
			{
				if (!Directory.Exists(folder))
				{
					return new List<string>();
				}

				return Directory.GetFiles(folder, "*.csv")
					.Where(file => file.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
					.OrderBy(file => Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)
					.ToList();
			}
			// A folder that can't be listed (access denied, or gone meanwhile): the zip is not made
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
				error = "Could not list the log folder " + folder + ": " + ex.Message;
				return null;
			}
		}

		// The crash dump the newest crash went to: the dump goes in the first folder that takes it, so an older one may be in another
		private static string NewestExisting(IReadOnlyList<string> paths)
		{
			string newest = null;
			DateTime newestTime = DateTime.MinValue;
			foreach (string path in paths ?? Array.Empty<string>())
			{
				try
				{
					if (File.Exists(path) && (newest == null || File.GetLastWriteTimeUtc(path) > newestTime))
					{
						newest = path;
						newestTime = File.GetLastWriteTimeUtc(path);
					}
				}
				// A path Windows refuses or a folder that can't be looked at: no dump there
				catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
				{
				}
			}

			return newest;
		}

		// A name in folder that is free: the file name, or with -2, -3, ... before the extension when the player collects twice in a day
		private static string FreeName(string folder, string fileName)
		{
			string path = Path.Combine(folder, fileName);
			for (int i = 2; File.Exists(path); i++)
			{
				path = Path.Combine(folder, Path.GetFileNameWithoutExtension(fileName) + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+ Path.GetExtension(fileName));
			}

			return path;
		}

		private static void DeleteQuietly(string path)
		{
			if (path == null)
			{
				return;
			}

			try
			{
				File.Delete(path);
			}
			// A file the zip's own stream still holds, or a folder gone: the file is ours, named EVE-BridgeView-diagnostics-<id>.tmp, and
			// the failure that got us here is the one the player is told
			catch (Exception ex) when (DiagnosticsZip.IsFileFailure(ex))
			{
			}
		}

		private static bool IsFileFailure(Exception ex)
		{
			return (ex is IOException) || (ex is UnauthorizedAccessException) || (ex is ArgumentException) || (ex is NotSupportedException)
				|| (ex is SecurityException);
		}

		private static string Capital(string text)
		{
			return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
		}
	}
}
