using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Diagnostics
{
	// The state snapshot: one text file of what EVE-O believes now, written when the player asks (Write a snapshot, in the Setup page's EVE-O files and logs
	// window), with debug mode on or off, into the logs folder, made when it is missing. Taking it changes nothing: the manager copies what it holds
	// (ThumbnailManager.TakeSnapshot) and nothing else is read but Windows' display list
	static class StateSnapshotFile
	{
		// The running manager's snapshot: set by ThumbnailManager.Start and taken back by its Stop, so the EVE-O files and logs window, which has
		// no path to the manager, can ask it; null while no manager runs. Called on the UI thread, where the manager's state lives
		internal static Func<IEnumerable<SnapshotMonitor>, StateSnapshot> Source { get; set; }

		internal const string NamePrefix = "EVE-O-Preview-snapshot-";

		// Takes the snapshot and writes it into folder: the file's path, or null and why. profile names the snapshot when no manager
		// runs (it names its own profile otherwise)
		internal static string Write(string folder, IEnumerable<SnapshotMonitor> monitors, string profile, out string error)
		{
			Func<IEnumerable<SnapshotMonitor>, StateSnapshot> source = StateSnapshotFile.Source;
			StateSnapshot snapshot = source != null ? source(monitors) : StateSnapshotFile.Empty(profile, monitors);
			return StateSnapshotFile.Write(folder, snapshot, out error);
		}

		internal static string Write(string folder, StateSnapshot snapshot, out string error)
		{
			error = null;
			try
			{
				Directory.CreateDirectory(folder);
				string path = Path.Combine(folder, StateSnapshotFile.NamePrefix
					+ snapshot.TakenAt.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".txt");
				using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
				using (var writer = new StreamWriter(stream, new UTF8Encoding(true)))
				{
					writer.Write(StateSnapshotText.Format(snapshot));
				}

				return path;
			}
			// A folder that can't be made or written (IOException, UnauthorizedAccessException; a name Windows refuses: ArgumentException,
			// NotSupportedException, PathTooLongException): nothing is written, and the page says why
			catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException) || (ex is ArgumentException) || (ex is NotSupportedException))
			{
				error = ex.Message;
				return null;
			}
		}

		// No manager yet (EVE-O still loading): a readable file all the same, with the profile and the monitors
		internal static StateSnapshot Empty(string profile, IEnumerable<SnapshotMonitor> monitors)
		{
			var snapshot = new StateSnapshot { TakenAt = DateTime.Now, Profile = profile ?? "", DebugMode = CsvLog.IsDebugModeOn() };
			snapshot.Monitors.AddRange(monitors ?? Enumerable.Empty<SnapshotMonitor>());
			return snapshot;
		}

		// Windows' display list, as EVE-O's window already reads it for its own place (MainForm): no window is looked at
		internal static List<SnapshotMonitor> DisplayList()
		{
			return Screen.AllScreens.Select(screen => new SnapshotMonitor(screen.DeviceName, screen.Bounds, screen.WorkingArea, screen.Primary)).ToList();
		}
	}
}
