using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview
{
	// A really very primitive exception handler stuff here
	// No IoC, no fancy DI containers - just a plain exception stacktrace dump
	// If this code is called then something was gone really bad
	// so even the DI infrastructure might be dead already.
	// So this dumb and non elegant approach is used
	sealed class ExceptionHandler
	{
		internal const string EXCEPTION_DUMP_FILE_NAME = "EVE-O-Preview.log";

		public void SetupExceptionHandlers()
		{
			if (System.Diagnostics.Debugger.IsAttached)
			{
				return;
			}

			Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
			Application.ThreadException += delegate (Object sender, ThreadExceptionEventArgs e)
			{
				this.HandleException(e.Exception);
			};

			AppDomain.CurrentDomain.UnhandledException += delegate (Object sender, UnhandledExceptionEventArgs e)
			{
				this.HandleException(e.ExceptionObject as Exception);
			};
		}

		// dumpFolders: where the dump may go, the first that takes it (DumpFolders when null; a test passes its own)
		internal void HandleException(Exception exception, Action<int> exitAction = null, IReadOnlyList<DumpFolder> dumpFolders = null)
		{
			string dumpName = null;
			try
			{
				// One block per crash, appended: an earlier crash's block and the Linux build's wmctrl lines stay. The suite shows the
				// file's first line, so the header carries the exception's type and message too. The dump is always written and is
				// complete on its own: time, version, type, message and stack. The cycle log's crash row below is written only in
				// debug mode, so nothing here may depend on it
				String exceptionMessage = exception != null ? exception.ToString() : "Unknown exception";
				dumpName = ExceptionHandler.AppendToDump(ExceptionHandler.CrashHeader(exception, DateTime.Now) + Environment.NewLine + exceptionMessage + Environment.NewLine, dumpFolders);
			}
			catch
			{
				// We are in unstable state now so even this operation might fail
				// Still we actually don't care anymore - anyway the application has been cashed
			}

			try
			{
				string crashDetail = $"crash: {exception?.GetType().Name ?? "Exception"}: {exception?.Message ?? "unknown"}, log: {dumpName ?? "not written"}";
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",crash," + CycleLog.Quote(crashDetail));
			}
			catch
			{
				// The cycle log (debug mode only) is a file too, and the process is broken: a failure here must not keep the exit below
				// from running
			}

			if (exitAction != null)
			{
				exitAction(1);
			}
			else
			{
				Thread.Sleep(50);
				System.Environment.Exit(1);
			}
		}

		// A folder the dump may go in, and how the crash line names the file there (never a path with the user's name)
		internal readonly struct DumpFolder
		{
			public string Folder { get; }
			public string Name { get; }

			public DumpFolder(string folder, string name)
			{
				this.Folder = folder;
				this.Name = name;
			}
		}

		// The folders the dump goes in, the first that takes it: the exe's, where the suite and the README look; then, when that one
		// can't be written (Program Files, or the Desktop under Controlled Folder Access: the manifest's requestedExecutionLevel turns
		// UAC's file redirection off), the settings' folder in %APPDATA%. With the profiles in app data (Program.UseAppdata) the
		// settings' folder is first: one rule for the dump and debug mode's logs (ConfigurationStorage.DiagnosticsDirectory). Read
		// through ConfigurationStorage.GetAppDataDirectory, so a test copy's AppDataDirectoryOverride moves the dump too and a suite
		// build never writes in the player's own folder. It reads static members and Environment.GetFolderPath only: no instance of the
		// storage is built, so it is safe after a crash
		internal static IReadOnlyList<DumpFolder> DumpFolders()
		{
			List<DumpFolder> folders = new List<DumpFolder> { new DumpFolder(AppContext.BaseDirectory, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME) };
			string appData = null;
			try
			{
				appData = ConfigurationStorage.GetAppDataDirectory();
			}
			catch (Exception)
			{
				// The first static call runs ConfigurationStorage's type initializer: when that is what failed (TypeInitializationException),
				// the exe's folder still takes the dump
			}

			// An account with no such folder gets "": a relative path would write in the working folder
			if (!string.IsNullOrEmpty(appData))
			{
				DumpFolder settings = new DumpFolder(Path.Combine(appData, ConfigurationStorage.CONFIG_FOLDER_NAME),
					@"%APPDATA%\" + ConfigurationStorage.CONFIG_FOLDER_NAME + @"\" + ExceptionHandler.EXCEPTION_DUMP_FILE_NAME);
				folders.Insert(Program.UseAppdata ? 0 : 1, settings);
			}

			return folders;
		}

		// Appends the text to the dump in the first folder that takes it (DumpFolders when folders is null). Returns how the crash line
		// names that file, or null when no folder took it
		internal static string AppendToDump(string text, IReadOnlyList<DumpFolder> folders = null)
		{
			foreach (DumpFolder folder in folders ?? ExceptionHandler.DumpFolders())
			{
				try
				{
					// The %APPDATA% folder may not exist yet: a portable copy keeps its profiles next to the exe
					Directory.CreateDirectory(folder.Folder);
					File.AppendAllText(Path.Combine(folder.Folder, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME), text);
					return folder.Name;
				}
				catch (Exception)
				{
					// A folder that can't be written (UnauthorizedAccessException in a write-protected install folder, IOException for a
					// file another program holds or a path that is a file): the next folder is tried
				}
			}

			return null;
		}

		// The first line of a crash's block: "crash 2026-11-10 13:00:01 8.0.2.87-pre: InvalidOperationException: <first line of the message>"
		internal static string CrashHeader(Exception exception, DateTime now)
		{
			string version = "unknown version";
			try
			{
				version = RunningInstanceInfo.ThisCopy()?.Version ?? version;
			}
			catch (Exception)
			{
				// The assembly's version or the exe's folder can't be read in a process this broken: the block keeps its time and stack
			}

			string message = exception?.Message ?? "unknown";
			int lineEnd = message.IndexOfAny(new[] { '\r', '\n' });
			if (lineEnd >= 0)
			{
				message = message.Substring(0, lineEnd);
			}

			return "crash " + now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + version + ": "
				+ (exception?.GetType().Name ?? "Exception") + ": " + message;
		}
	}
}
