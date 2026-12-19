using System;
using System.Collections.Generic;
using System.IO;

namespace EveOPreview.UI.Hotkeys
{
	// The diagnostic CSV logs debug mode writes, one name per file. Every CsvLog of EVE-O names its file from here and the EVE-O files and logs
	// window lists All, so the window's list is the list of logs: L1's DebugModeTests fails when a `new CsvLog(` names a file some other way. Two
	// CsvLogs write the identity log (the character import's and the launcher route's), so there are more CsvLogs than files
	static class DiagnosticLogs
	{
		// The folder in the folder that takes the crash dump (ConfigurationStorage.LogsDirectory)
		public const string FolderName = "logs";

		public const string Cycle = "EVE-O-Preview-cycle.csv";
		public const string CycleGroups = "EVE-O-Preview-cycle-groups.csv";
		public const string Identity = "EVE-O-Preview-identity.csv";
		public const string Hotkeys = "EVE-O-Preview-hotkeys.csv";
		public const string MouseHotkeys = "EVE-O-Preview-mouse-hotkeys.csv";
		public const string Animation = "EVE-O-Preview-animation.csv";
		public const string Priority = "EVE-O-Preview-priority.csv";
		public const string Exclusions = "EVE-O-Preview-exclusions.csv";
		public const string Previews = "EVE-O-Preview-previews.csv";
		public const string Windows = "EVE-O-Preview-windows.csv";
		public const string Prewarm = "EVE-O-Preview-prewarm.csv";
		public const string Import = "EVE-O-Preview-import.csv";
		public const string PageTiming = "EVE-O-Preview-page-timing.csv";

		public static readonly IReadOnlyList<string> All = new[]
		{
			Cycle, CycleGroups, Hotkeys, MouseHotkeys, Animation, Priority, Prewarm, Previews, Windows, Exclusions, Identity, Import, PageTiming
		};

		// What the folder holds now, in bytes: 0 when it is not there (debug mode never wrote) or can't be read
		public static long FolderBytes(string folder)
		{
			long total = 0;
			try
			{
				if (!Directory.Exists(folder))
				{
					return 0;
				}

				foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles())
				{
					total += file.Length;
				}
			}
			// A folder or file that went away or can't be read while the sizes are added up (IOException, UnauthorizedAccessException):
			// the card shows what was counted, and the next look counts again
			catch (Exception)
			{
			}

			return total;
		}

		// How many log files the folder holds now (its CSV files, the ones Delete the logs takes): 0 when it is not there or can't be listed
		public static int LogCount(string folder)
		{
			try
			{
				return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.csv").Length : 0;
			}
			// A folder that went away or can't be listed meanwhile (IOException, UnauthorizedAccessException): none counted, and the next look
			// counts again
			catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException))
			{
				return 0;
			}
		}

		// Empties the folder of its CSV files (the logs and the copies CsvLog moved aside: .old.csv, .before-*.csv). The crash dump, the
		// priority ledger and the animation marker are never in it. Returns how many files could not be deleted
		public static int DeleteLogs(string folder)
		{
			int left = 0;
			string[] files;
			try
			{
				if (!Directory.Exists(folder))
				{
					return 0;
				}

				files = Directory.GetFiles(folder, "*.csv");
			}
			// A folder that can't be listed (access denied, or gone meanwhile): nothing is deleted
			catch (Exception)
			{
				return 1;
			}

			foreach (string file in files)
			{
				try
				{
					File.Delete(file);
				}
				// A file another program holds open (a player reading it in a spreadsheet): it stays, and is counted
				catch (Exception)
				{
					left++;
				}
			}

			return left;
		}
	}
}
