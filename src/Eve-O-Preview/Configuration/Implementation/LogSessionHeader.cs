using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace EveOPreview.Configuration.Implementation
{
	// The rows that open a run in every debug log, so a CSV a player sends says which EVE-O, which Windows, how many monitors and
	// which of the settings that change behaviour most were on, without a conversation. Every row starts with "# ": a reader of the
	// log skips them, as it skips the column header's line, and a log's first row that does not start with "#" is its column header.
	// One block per run and file: CsvLog writes it above the column header of a new file, and appends it before the first line of a
	// run to a file an earlier run left. It holds only what EVE-O already has in hand: its version, the OS version, the logical CPU
	// count, the monitors' sizes and positions (the same screens the main window already reads), and the settings of the profile
	// that was loaded. Nothing that names the player: no user name, no path, no machine name, no profile name. Scaling and refresh
	// rate are not held by EVE-O and are not looked up for this (no extra system query is made)
	static class LogSessionHeader
	{
		// The first characters of every row; CsvLog.IsComment tests for the same one
		internal const string RowStart = "# ";

		// Test seam: the monitors (bounds in virtual-screen pixels, and whether it is the primary one); null reads the screens
		internal static Func<IReadOnlyList<(Rectangle Bounds, bool Primary)>> Monitors { get; set; }

		// The block for the running EVE-O, from the profile loaded into the configuration now. Never throws: the block is
		// diagnostics, and a part that can't be read says so instead of costing the log
		internal static string Build(IThumbnailConfiguration configuration, bool settingsLoaded = true)
		{
			IReadOnlyList<(Rectangle Bounds, bool Primary)> monitors = null;
			try
			{
				Func<IReadOnlyList<(Rectangle Bounds, bool Primary)>> read = LogSessionHeader.Monitors;
				monitors = (read != null) ? read() : LogSessionHeader.ReadScreens();
			}
			// Screen.AllScreens asks Windows for the displays; when that fails the block still carries the rest
			catch (Exception)
			{
			}

			return LogSessionHeader.Build(configuration, DateTime.Now, AppVersionStamp.Current, Environment.OSVersion.Version.ToString(),
				Environment.ProcessorCount, monitors, settingsLoaded);
		}

		// The block's text, rows joined by a line break, none at the end. monitors null: not read. now is when this log's own writing
		// began, not the run's start: each log builds its block when its writer opens, so two logs of one run say two times.
		// settingsLoaded false: the first profile load has not finished (the log is open for the rows of the profile lookup), so the
		// configuration still holds defaults and the block says the profile settings are not loaded yet instead of listing them
		internal static string Build(IThumbnailConfiguration configuration, DateTime now, string version, string osVersion, int logicalCpus,
			IReadOnlyList<(Rectangle Bounds, bool Primary)> monitors, bool settingsLoaded = true)
		{
			List<string> rows = new List<string>
			{
				"EVE-BridgeView log, writing began " + now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
				"version: " + LogSessionHeader.Clean(version),
				"os: Windows " + LogSessionHeader.Clean(osVersion),
				"logical cpus: " + logicalCpus.ToString(CultureInfo.InvariantCulture)
			};

			if (monitors == null)
			{
				rows.Add("monitors: not read");
			}
			else
			{
				rows.Add("monitors: " + monitors.Count.ToString(CultureInfo.InvariantCulture));
				for (int i = 0; i < monitors.Count; i++)
				{
					Rectangle bounds = monitors[i].Bounds;
					rows.Add("monitor " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": " + bounds.Width.ToString(CultureInfo.InvariantCulture) + "x"
						+ bounds.Height.ToString(CultureInfo.InvariantCulture) + " at " + bounds.X.ToString(CultureInfo.InvariantCulture) + ","
						+ bounds.Y.ToString(CultureInfo.InvariantCulture) + (monitors[i].Primary ? " (primary)" : string.Empty));
				}
			}

			if (!settingsLoaded)
			{
				rows.Add("profile settings: not loaded yet");
			}
			else
			{
				foreach ((string name, bool on) in LogSessionHeader.Settings(configuration))
				{
					rows.Add(name + ": " + (on ? "on" : "off"));
				}
			}

			return string.Join(Environment.NewLine, rows.Select(row => LogSessionHeader.RowStart + row));
		}

		// The settings that change behaviour most, by the names the profile file and the settings window use. Prewarm is
		// UnminimizeNextInCycle. EVE-O holds no frame limiter's state, so none is listed
		internal static IReadOnlyList<(string Name, bool On)> Settings(IThumbnailConfiguration configuration)
		{
			return new List<(string, bool)>
			{
				(nameof(IThumbnailConfiguration.MinimizeInactiveClients), configuration.MinimizeInactiveClients),
				(nameof(IThumbnailConfiguration.UseLazyMinimize), configuration.UseLazyMinimize),
				(nameof(IThumbnailConfiguration.UnminimizeNextInCycle), configuration.UnminimizeNextInCycle),
				(nameof(IThumbnailConfiguration.PriorityBoostEnabled), configuration.PriorityBoostEnabled),
				(nameof(IThumbnailConfiguration.PriorityBoostNextInCycle), configuration.PriorityBoostNextInCycle),
				(nameof(IThumbnailConfiguration.CycleKeepStackOrder), configuration.CycleKeepStackOrder)
			};
		}

		private static IReadOnlyList<(Rectangle Bounds, bool Primary)> ReadScreens()
		{
			return Screen.AllScreens.Select(screen => (screen.Bounds, screen.Primary)).ToList();
		}

		// One row, one line: a line break in a value would end the "# " row and leave text a reader takes for a data row
		private static string Clean(string text)
		{
			StringBuilder clean = new StringBuilder();
			foreach (char c in text ?? string.Empty)
			{
				clean.Append(char.IsControl(c) ? ' ' : c);
			}

			return clean.ToString();
		}
	}
}
