using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services.Diagnostics
{
	// What Collect diagnostics, in the Setup page's EVE-BridgeView files and logs window, works from: the files and settings of this run, the
	// folder its folder picker starts in, and Explorer showing the zip. No window of its own: the window asks (MainForm.FilesAndLogs.cs).
	// Nothing is sent anywhere: the zip is the only thing that leaves the program, into a folder the player picked
	static class DiagnosticsCollect
	{
		// The app settings file's name, as ConfigurationStorage names it (DiagnosticsZipTests keeps the two the same)
		internal const string AppSettingsFileName = "EVE-O-Preview.app-settings";

		// The zip's inputs now: the logs folder, the crash dumps, the active profile's file, the app settings, debug mode, and the client
		// titles whose names go when the player leaves them out
		internal static DiagnosticsZipInputs Inputs(string profilesDirectory, string profileName, string appSettingsDirectory, bool leaveNamesOut,
			IReadOnlyList<string> clientTitles)
		{
			return new DiagnosticsZipInputs
			{
				LogsFolder = CsvLog.Folder,
				CrashDumpPaths = ExceptionHandler.DumpFolders().Select(folder => Path.Combine(folder.Folder, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME)).ToList(),
				ProfilePath = Path.Combine(profilesDirectory ?? string.Empty, (profileName ?? string.Empty) + ConfigurationStorage.PROFILE_FILE_EXTENSION),
				AppSettingsPath = Path.Combine(appSettingsDirectory ?? string.Empty, DiagnosticsCollect.AppSettingsFileName),
				DebugModeOn = CsvLog.IsDebugModeOn(),
				LeaveNamesOut = leaveNamesOut,
				ClientTitles = clientTitles ?? Array.Empty<string>(),
				Facts = DiagnosticsAbout.Current()
			};
		}

		// The folder the folder picker starts in: the desktop
		internal static string OfferedFolder()
		{
			return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		}

		// Shows the zip in Explorer, selected
		internal static void RevealInExplorer(string path)
		{
			try
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
			}
			// Explorer disabled or missing (a locked-down PC, a Wine prefix without it): the zip is made, and the window's line names it
			catch (Exception)
			{
			}
		}
	}
}
