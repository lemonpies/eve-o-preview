using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.Services.Diagnostics
{
	// One file of the diagnostics zip: its name inside the zip, what it holds (a file EVE-O wrote, read when the zip is written up
	// to Length bytes, or text held in memory) and how long it is. The names are fixed ones: no path of the player's, no profile
	// name, so nothing inside the zip names the user
	sealed class DiagnosticsZipEntry
	{
		public DiagnosticsZipEntry(string name, string what, long length, string sourcePath, byte[] content)
		{
			this.Name = name;
			this.What = what;
			this.Length = length;
			this.SourcePath = sourcePath;
			this.Content = content;
		}

		// The path inside the zip, with "/" for a folder
		public string Name { get; }
		// What it is, for a message: "the profile", "the log EVE-O-Preview-cycle.csv"
		public string What { get; }
		public long Length { get; }
		// The file read when the zip is written: null for an entry held in memory
		public string SourcePath { get; }
		public byte[] Content { get; }
	}

	// The facts about EVE-O's PC that about.txt holds: only what EVE-O already has in hand, as the logs' session block does
	// (LogSessionHeader). Never a user name, a path or the machine's name
	sealed class DiagnosticsFacts
	{
		public string Version { get; set; }
		public string OsBuild { get; set; }
		public int LogicalCpus { get; set; }
		public string DotNetVersion { get; set; }
		// null: the monitors could not be read
		public IReadOnlyList<(Rectangle Bounds, bool Primary)> Monitors { get; set; }
	}

	// What the player gets to see before the zip is written, and what is then written: the same entries
	sealed class DiagnosticsZipPlan
	{
		public DiagnosticsZipPlan(IReadOnlyList<DiagnosticsZipEntry> entries, DiagnosticsFacts facts)
		{
			this.Entries = entries;
			this.Facts = facts;
		}

		public IReadOnlyList<DiagnosticsZipEntry> Entries { get; }
		public DiagnosticsFacts Facts { get; }

		// What the files hold added up, as the zip holds it (before it is compressed)
		public long TotalBytes => this.Entries.Sum(entry => entry.Length);
	}

	// What the player gave to collect: the files, and what the zip is to leave out
	sealed class DiagnosticsZipInputs
	{
		// debug mode's folder: the *.csv files in it are the logs
		public string LogsFolder { get; set; }
		// Where a crash dump may be; the newest that exists goes in
		public IReadOnlyList<string> CrashDumpPaths { get; set; } = Array.Empty<string>();
		public string ProfilePath { get; set; }
		public string AppSettingsPath { get; set; }
		public bool DebugModeOn { get; set; }
		// The tick box: the character names and the window titles of other programs become Character 1, 2, ... and Window 1, 2, ... in the profile and
		// the logs, the app settings lose the lists of characters, and the crash dump stays out
		public bool LeaveNamesOut { get; set; }
		// The clients the profile has settings for ("EVE - Name", or a window entry's name) and the windows open now, whose names the zip leaves
		// out when LeaveNamesOut is set
		public IReadOnlyList<string> ClientTitles { get; set; } = Array.Empty<string>();
		public DiagnosticsFacts Facts { get; set; }
	}
}
