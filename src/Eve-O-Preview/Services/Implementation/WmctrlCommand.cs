using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace EveOPreview.Services
{
	// The command that brings a window to the front under Wine (WindowManager.WineActivateWindow, the Linux build only):
	// wmctrl -i -a 0x<id> when the window's X11 id is known (WindowId), else wmctrl -F -a <title>, and in the Flatpak
	// either one behind flatpak-spawn --host, so that wmctrl runs outside the sandbox. No shell: the program is started
	// directly and the window title is one argument of its own, so $(...), backticks, quotes or backslashes in a title
	// are never run. .NET builds the Windows command line from ArgumentList, and Wine turns it back into the Linux
	// process's argv. Pure: no process is started here.
	static class WmctrlCommand
	{
		public const string WMCTRL = "wmctrl";
		public const string FLATPAK_SPAWN = "flatpak-spawn";
		public const string XDG_OPEN = "xdg-open";

		// The window property in which Wine's X11 driver keeps a window's X11 window id (under XWayland too). Wine's Wayland
		// driver and older Wine set none: those windows have no id, and the title form is used for them
		public const string WINE_X11_WINDOW_PROPERTY = "__wine_x11_whole_window";

		// Where flatpak-spawn is looked for: the sandbox's own /usr/bin, never the host's /run/host/usr/bin
		public static readonly string[] FlatpakSpawnPaths = { "/usr/bin", "/bin" };

		// The environment variable that names wmctrl when it is in none of the folders below: the program's path
		// (/nix/store/...-wmctrl-1.07/bin/wmctrl) or its folder. Set in the Wine prefix's environment (Lutris: Environment variables)
		public const string WMCTRL_VARIABLE = "EVEO_WMCTRL";

		// Where wmctrl is looked for after the override and PATH, in this order: the folders looked in earlier
		// (/run/host/usr/bin first, the host's own in a Flatpak; /usr/local/bin for a wmctrl built or installed by hand), then
		// the system profiles of NixOS, of Nix on another distribution, and of Guix System, whose folders are on the user's
		// PATH there. Wine gives a Windows program the Windows PATH, not the Unix one, so the PATH step alone may find nothing
		public static readonly string[] WmctrlFallbackPaths =
		{
			"/run/host/usr/bin", "/bin", "/usr/bin", "/usr/local/bin",
			"/run/current-system/sw/bin", "/nix/var/nix/profiles/default/bin", "/run/current-system/profile/bin"
		};

		// The folders wmctrl is looked for in, in order: the override (WMCTRL_VARIABLE), each Unix folder of PATH (an entry
		// that starts with "/": a Windows PATH such as C:\windows;C:\windows\system32 gives none), then WmctrlFallbackPaths.
		// Each folder once, without a trailing "/"
		public static IReadOnlyList<string> WmctrlFolders(string overrideValue, string pathValue)
		{
			var folders = new List<string>();
			if (!string.IsNullOrWhiteSpace(overrideValue))
			{
				string value = overrideValue.Trim();
				string suffix = "/" + WMCTRL;
				// The program's own path names its folder; anything else is taken as the folder
				WmctrlCommand.AddFolder(folders, value.EndsWith(suffix, StringComparison.Ordinal) ? value.Substring(0, value.Length - suffix.Length) : value);
			}

			foreach (string entry in (pathValue ?? string.Empty).Split(':'))
			{
				if (entry.StartsWith('/'))
				{
					WmctrlCommand.AddFolder(folders, entry);
				}
			}

			foreach (string fallback in WmctrlFallbackPaths)
			{
				WmctrlCommand.AddFolder(folders, fallback);
			}

			return folders;
		}

		private static void AddFolder(List<string> folders, string folder)
		{
			string trimmed = folder.TrimEnd('/');
			if (!folders.Contains(trimmed, StringComparer.Ordinal))
			{
				folders.Add(trimmed);
			}
		}

		// The first folder of folders that holds command (fileExists of <folder>/<command>), or null when none does.
		// fileExists is File.Exists in the Linux build (WindowManager.FindLinuxBinLocation), a fake in the unit tests
		public static string FindLocation(string command, IReadOnlyList<string> folders, Func<string, bool> fileExists)
		{
			foreach (string folder in folders)
			{
				if (fileExists($"{folder}/{command}"))
				{
					return folder;
				}
			}

			return null;
		}

		// The program that opens a link in the Linux build: xdg-open in the folders wmctrl is looked for in (without wmctrl's
		// override), so NixOS and Guix find it too; /usr/bin/xdg-open when none of them holds it
		public static string XdgOpenPath(string pathValue, Func<string, bool> fileExists)
		{
			string folder = WmctrlCommand.FindLocation(XDG_OPEN, WmctrlCommand.WmctrlFolders(null, pathValue), fileExists) ?? "/usr/bin";
			return $"{folder}/{XDG_OPEN}";
		}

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

		// The X11 window id of the window handle, as wmctrl -l prints it (0x and at least 8 lower-case hex digits), or null when
		// it has none. readProperty reads WINE_X11_WINDOW_PROPERTY of the window: GetProp in the Linux build
		// (User32NativeMethods.GetWineX11WindowId), a fake in the unit tests. Zero, or a read that fails, is no id
		public static string WindowId(IntPtr handle, Func<IntPtr, IntPtr> readProperty)
		{
			IntPtr value;
			try
			{
				value = readProperty(handle);
			}
			// The id only picks the window: a read that throws (a Wine whose user32 lacks the export) falls back to the title
			// form, which worked earlier, and never costs the switch
			catch (Exception)
			{
				return null;
			}

			if (value == IntPtr.Zero)
			{
				return null;
			}

			return "0x" + unchecked((ulong)value.ToInt64()).ToString("x8", CultureInfo.InvariantCulture);
		}

		// The arguments: with a window id (WindowId) -i -a <id>, which acts on that one window; without one -F -a <title>, the
		// window title last and unchanged, which acts on the first window of the host's list with that exact title
		public static IReadOnlyList<string> Arguments(bool inFlatpak, string windowId, string windowName)
		{
			if (windowId != null)
			{
				return inFlatpak
					? ["--host", WMCTRL, "-i", "-a", windowId]
					: ["-i", "-a", windowId];
			}

			return inFlatpak
				? ["--host", WMCTRL, "-F", "-a", windowName]
				: ["-F", "-a", windowName];
		}

		public static ProcessStartInfo CreateStartInfo(bool inFlatpak, string wmctrlLocation, string flatpakSpawnLocation, string windowId, string windowName)
		{
			var startInfo = new ProcessStartInfo
			{
				FileName = WmctrlCommand.FileName(inFlatpak, wmctrlLocation, flatpakSpawnLocation),
				UseShellExecute = false,
				CreateNoWindow = false
			};

			foreach (string argument in WmctrlCommand.Arguments(inFlatpak, windowId, windowName))
			{
				startInfo.ArgumentList.Add(argument);
			}

			return startInfo;
		}
	}
}
