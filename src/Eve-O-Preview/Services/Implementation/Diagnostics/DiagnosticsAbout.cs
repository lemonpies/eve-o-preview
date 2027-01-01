using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Diagnostics
{
	// about.txt of the diagnostics zip: EVE-O's version, the OS build, the monitor layout, the logical CPU count and the .NET version,
	// whether debug mode is on, and what became of the logs. English, plain text. It holds no user name, no path and no machine name:
	// only values EVE-O already holds, as the session block of its logs does (LogSessionHeader)
	static class DiagnosticsAbout
	{
		// The setting as the window names it, in the line that says why the logs are empty
		internal const string DebugModeSetting = "Debug mode: write diagnostic logs";

		// The running EVE-O's facts. A part that can't be read says so in the file instead of costing the zip
		internal static DiagnosticsFacts Current()
		{
			IReadOnlyList<(Rectangle Bounds, bool Primary)> monitors = null;
			try
			{
				monitors = Screen.AllScreens.Select(screen => (screen.Bounds, screen.Primary)).ToList();
			}
			// Screen.AllScreens asks Windows for the displays; when that fails the file says the monitors were not read
			catch (Exception)
			{
			}

			return new DiagnosticsFacts
			{
				Version = AppVersionStamp.Current,
				OsBuild = Environment.OSVersion.Version.ToString(),
				LogicalCpus = Environment.ProcessorCount,
				DotNetVersion = RuntimeInformation.FrameworkDescription,
				Monitors = monitors
			};
		}

		// The file's text. logCount: how many logs the zip holds
		internal static string Build(DiagnosticsFacts facts, bool debugModeOn, int logCount, string crashDumpNote, string settingsNote)
		{
			var text = new StringBuilder();
			text.AppendLine("EVE-BridgeView diagnostics");
			text.AppendLine("Version: " + DiagnosticsAbout.Clean(facts.Version));
			text.AppendLine("OS build: Windows " + DiagnosticsAbout.Clean(facts.OsBuild));
			text.AppendLine("Logical CPUs: " + facts.LogicalCpus.ToString(CultureInfo.InvariantCulture));
			text.AppendLine(".NET: " + DiagnosticsAbout.Clean(facts.DotNetVersion));
			if (facts.Monitors == null)
			{
				text.AppendLine("Monitors: not read");
			}
			else
			{
				text.AppendLine("Monitors: " + facts.Monitors.Count.ToString(CultureInfo.InvariantCulture));
				for (int i = 0; i < facts.Monitors.Count; i++)
				{
					Rectangle bounds = facts.Monitors[i].Bounds;
					text.AppendLine("Monitor " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": "
						+ bounds.Width.ToString(CultureInfo.InvariantCulture) + "x" + bounds.Height.ToString(CultureInfo.InvariantCulture)
						+ " at " + bounds.X.ToString(CultureInfo.InvariantCulture) + "," + bounds.Y.ToString(CultureInfo.InvariantCulture)
						+ (facts.Monitors[i].Primary ? " (primary)" : string.Empty));
				}
			}

			text.AppendLine("Debug mode: " + (debugModeOn ? "on" : "off"));
			text.AppendLine(DiagnosticsAbout.LogsLine(debugModeOn, logCount));
			text.AppendLine(crashDumpNote);
			text.AppendLine(settingsNote);
			return text.ToString();
		}

		// What the zip holds of the logs, and when there are none, why
		internal static string LogsLine(bool debugModeOn, int logCount)
		{
			if (logCount > 0)
			{
				return "Logs: " + logCount.ToString(CultureInfo.InvariantCulture) + " in the logs folder"
					+ (debugModeOn ? "." : ", from earlier runs: debug mode is off now.");
			}

			return debugModeOn
				? "Logs: none yet: debug mode is on, but no log has been written."
				: "Logs: none, the logs are empty because debug mode is off. The setting is \"" + DiagnosticsAbout.DebugModeSetting + "\" in the EVE-BridgeView files and logs window of the Setup page.";
		}

		// One line, one value: a line break in a value would make a line of its own
		private static string Clean(string text)
		{
			var clean = new StringBuilder();
			foreach (char c in text ?? string.Empty)
			{
				clean.Append(char.IsControl(c) ? ' ' : c);
			}

			return clean.ToString();
		}
	}
}
