using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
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

		internal void HandleException(Exception exception, Action<int> exitAction = null)
		{
			string dumpPath = Path.Combine(AppContext.BaseDirectory, ExceptionHandler.EXCEPTION_DUMP_FILE_NAME);
			try
			{
				String exceptionMessage = exception != null ? exception.ToString() : "Unknown exception";
				File.WriteAllText(dumpPath, exceptionMessage);

				string crashDetail = $"crash: {exception?.GetType().Name ?? "Exception"}: {exception?.Message ?? "unknown"}, log: {ExceptionHandler.EXCEPTION_DUMP_FILE_NAME}";
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",crash," + CycleLog.Quote(crashDetail));
			}
			catch
			{
				// We are in unstable state now so even this operation might fail
				// Still we actually don't care anymore - anyway the application has been cashed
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
	}
}