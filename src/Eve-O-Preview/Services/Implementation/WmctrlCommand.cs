using System.Collections.Generic;
using System.Diagnostics;

namespace EveOPreview.Services
{
	// The command that brings a window to the front under Wine (WindowManager.WineActivateWindow, the Linux build only):
	// wmctrl -F -a <title>, and in the Flatpak flatpak-spawn --host wmctrl -F -a <title>, so that wmctrl runs outside the sandbox.
	// No shell: the program is started directly and the window title is one argument of its own, so $(...), backticks,
	// quotes or backslashes in a title are never run. .NET builds the Windows command line from ArgumentList, and Wine
	// turns it back into the Linux process's argv. Pure: no process is started here.
	static class WmctrlCommand
	{
		public const string WMCTRL = "wmctrl";
		public const string FLATPAK_SPAWN = "flatpak-spawn";

		// Where flatpak-spawn is looked for: the sandbox's own /usr/bin, never the host's /run/host/usr/bin
		public static readonly string[] FlatpakSpawnPaths = { "/usr/bin", "/bin" };

		// The value of the "container" environment variable inside a Flatpak
		public static bool IsFlatpak(string containerVariable)
		{
			return containerVariable == "flatpak";
		}

		// The program: <wmctrlLocation>/wmctrl, or <flatpakSpawnLocation>/flatpak-spawn in the Flatpak
		public static string FileName(bool inFlatpak, string wmctrlLocation, string flatpakSpawnLocation)
		{
			return inFlatpak ? $"{flatpakSpawnLocation}/{FLATPAK_SPAWN}" : $"{wmctrlLocation}/{WMCTRL}";
		}

		// The arguments, the window title last and unchanged
		public static IReadOnlyList<string> Arguments(bool inFlatpak, string windowName)
		{
			return inFlatpak
				? new[] { "--host", WMCTRL, "-F", "-a", windowName }
				: new[] { "-F", "-a", windowName };
		}

		public static ProcessStartInfo CreateStartInfo(bool inFlatpak, string wmctrlLocation, string flatpakSpawnLocation, string windowName)
		{
			var startInfo = new ProcessStartInfo
			{
				FileName = WmctrlCommand.FileName(inFlatpak, wmctrlLocation, flatpakSpawnLocation),
				UseShellExecute = false,
				CreateNoWindow = false
			};

			foreach (string argument in WmctrlCommand.Arguments(inFlatpak, windowName))
			{
				startInfo.ArgumentList.Add(argument);
			}

			return startInfo;
		}
	}
}
