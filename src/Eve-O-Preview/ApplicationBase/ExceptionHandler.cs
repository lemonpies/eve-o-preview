using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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
		// ring: the lines the block carries (CrashRing.Instance when null; a test passes its own)
		internal void HandleException(Exception exception, Action<int> exitAction = null, IReadOnlyList<DumpFolder> dumpFolders = null, CrashRing ring = null)
		{
			string dumpName = null;
			try
			{
				// One block per crash, appended: an earlier crash's block and the Linux build's wmctrl lines stay. The suite shows the
				// file's first line, so the header carries the exception's type and message too. The dump is always written and is
				// complete on its own: time, version, type, message, stack and the last lines the logs were given. The cycle log's
				// crash row below is written only in debug mode, so nothing here may depend on it
				dumpName = ExceptionHandler.AppendToDump(ExceptionHandler.CrashBlock(exception, DateTime.Now, ring ?? CrashRing.Instance), dumpFolders);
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

		// The dump file's size: with it over, the oldest blocks go and the newest stays (AppendCapped). The same 10 MB as a CSV log
		internal const long DumpCapBytes = CsvLog.DefaultMaxLogBytes;

		// What a block says of the blocks dropped before it, on its second line (the first stays its crash header, which the suite shows)
		internal const string DroppedNotice = "(older crash blocks were dropped from this file when this one was written, to keep it within its size limit)";

		// A line is cut to this in the dump: a malformed or very long one can't make the dump any size
		private const int MaxEventChars = 1000;

		// One block per crash: the header, the exception's text, then the last lines the logs were given, under a heading of their own
		// (the oldest first). The first two parts need no ring; a ring that can't be read costs only its part, and says so
		internal static string CrashBlock(Exception exception, DateTime now, CrashRing ring)
		{
			String exceptionMessage = exception != null ? exception.ToString() : "Unknown exception";
			// A message or a stack line can name a file under the user's folder, and with it the Windows user (the ring's lines are hidden by CsvLog)
			string block = UserProfilePath.Hide(ExceptionHandler.CrashHeader(exception, now) + Environment.NewLine + exceptionMessage + Environment.NewLine);
			try
			{
				return block + ExceptionHandler.RecentEvents(ring);
			}
			catch (Exception ex)
			{
				// A crash in the first moments, or in the middle of anything: the stack above is the dump, and a ring that can't be
				// read must not take it away
				return block + "--- recent events: could not be read (" + ex.GetType().Name + ") ---" + Environment.NewLine;
			}
		}

		// The heading, with how many lines were kept and how many older ones were overwritten, a line saying what the lines hold, then
		// each line as "time log-name line". With debug mode off this is the only place these lines are ever written, and only when
		// EVE-O crashes
		private static string RecentEvents(CrashRing ring)
		{
			CrashRing.Entry[] lines = ring.Take(out long overwritten);
			StringBuilder text = new StringBuilder();
			text.Append("--- recent events: ").Append(lines.Length).Append(lines.Length == 1 ? " line kept, " : " lines kept, ")
				.Append(overwritten).Append(" older overwritten, oldest first ---").Append(Environment.NewLine);
			text.Append("These lines are what EVE-BridgeView's logs were given just before the crash, with debug mode on or off. They hold character names and window titles, "
				+ "and are written nowhere else when debug mode is off; look them over before you share this file.").Append(Environment.NewLine);
			foreach (CrashRing.Entry entry in lines)
			{
				text.Append(new DateTime(entry.UtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture))
					.Append(' ').Append(Path.GetFileName(entry.Name ?? string.Empty)).Append(' ')
					.Append(ExceptionHandler.OneLine(entry.Line)).Append(Environment.NewLine);
			}

			return text.ToString();
		}

		// A malformed line (none, a line break inside, a very long one) still takes one readable line
		private static string OneLine(string line)
		{
			string text = (line ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
			return (text.Length > ExceptionHandler.MaxEventChars) ? text.Substring(0, ExceptionHandler.MaxEventChars) + "..." : text;
		}

		// Appends the text to the dump in the first folder that takes it (DumpFolders when folders is null), within capBytes (see
		// AppendCapped). Returns how the crash line names that file, or null when no folder took it
		internal static string AppendToDump(string text, IReadOnlyList<DumpFolder> folders = null, long capBytes = DumpCapBytes)
		{
			foreach (DumpFolder folder in folders ?? ExceptionHandler.DumpFolders())
			{
				try
				{
					// The %APPDATA% folder may not exist yet: a portable copy keeps its profiles next to the exe
					Directory.CreateDirectory(folder.Folder);
					ExceptionHandler.AppendCapped(Path.Combine(folder.Folder, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME), text, capBytes);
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

		// A crash block starts with CrashHeader's line; anything before the first one (or between blocks: the Linux build's wmctrl
		// lines) belongs to the block before it
		private static readonly Regex BlockHeader = new Regex(@"\Gcrash \d{4}-\d\d-\d\d \d\d:\d\d:\d\d ", RegexOptions.CultureInvariant);

		// Appends the text to the file. When the file would pass capBytes, its oldest blocks go until it fits, and the text, the newest
		// block, stays whole whatever its size, with DroppedNotice on its second line. A crash loop can't grow the file past the cap
		// (a single block over it, which the lines' cut makes unlikely, is still written)
		private static void AppendCapped(string path, string text, long capBytes)
		{
			long length = File.Exists(path) ? new FileInfo(path).Length : 0;
			long textBytes = Encoding.UTF8.GetByteCount(text);
			if ((length == 0) || (length + textBytes <= capBytes))
			{
				File.AppendAllText(path, text);
				return;
			}

			string existing = ExceptionHandler.ReadTail(path, capBytes, out bool cutAtStart);
			List<string> blocks = ExceptionHandler.SplitBlocks(existing);
			long keptBytes = Encoding.UTF8.GetByteCount(existing);
			long room = capBytes - textBytes - Encoding.UTF8.GetByteCount(DroppedNotice) - 2 * Environment.NewLine.Length;
			int dropped = 0;
			while ((dropped < blocks.Count) && (keptBytes > room))
			{
				keptBytes -= Encoding.UTF8.GetByteCount(blocks[dropped]);
				dropped++;
			}

			StringBuilder content = new StringBuilder();
			for (int i = dropped; i < blocks.Count; i++)
			{
				content.Append(blocks[i]);
			}
			if ((content.Length > 0) && (content[content.Length - 1] != '\n'))
			{
				content.Append(Environment.NewLine);
			}

			content.Append(((dropped > 0) || cutAtStart) ? ExceptionHandler.WithDroppedNotice(text) : text);
			File.WriteAllText(path, content.ToString());
		}

		// The last capBytes of the file as text, so a file that grew far past the cap before there was one is never read whole. The
		// piece before the first block header (a cut block's end) is a block of its own, and goes first
		private static string ReadTail(string path, long capBytes, out bool cutAtStart)
		{
			using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			{
				long start = Math.Max(0, stream.Length - capBytes);
				cutAtStart = start > 0;
				stream.Seek(start, SeekOrigin.Begin);
				byte[] buffer = new byte[stream.Length - start];
				int read = 0;
				while (read < buffer.Length)
				{
					int count = stream.Read(buffer, read, buffer.Length - read);
					if (count <= 0)
					{
						break;
					}

					read += count;
				}

				return Encoding.UTF8.GetString(buffer, 0, read);
			}
		}

		private static List<string> SplitBlocks(string text)
		{
			List<string> blocks = new List<string>();
			int blockStart = 0;
			int lineStart = 0;
			while (lineStart < text.Length)
			{
				if ((lineStart > blockStart) && ExceptionHandler.BlockHeader.IsMatch(text, lineStart))
				{
					blocks.Add(text.Substring(blockStart, lineStart - blockStart));
					blockStart = lineStart;
				}

				int lineEnd = text.IndexOf('\n', lineStart);
				lineStart = (lineEnd < 0) ? text.Length : lineEnd + 1;
			}
			if (text.Length > blockStart)
			{
				blocks.Add(text.Substring(blockStart));
			}

			return blocks;
		}

		// DroppedNotice as the block's second line
		private static string WithDroppedNotice(string text)
		{
			int firstLineEnd = text.IndexOf('\n');
			string notice = ExceptionHandler.DroppedNotice + Environment.NewLine;
			return (firstLineEnd < 0) ? text + Environment.NewLine + notice : text.Insert(firstLineEnd + 1, notice);
		}

		// The first line of a crash's block: "crash 2026-11-10 13:00:01 8.0.2.87: InvalidOperationException: <first line of the message>"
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
