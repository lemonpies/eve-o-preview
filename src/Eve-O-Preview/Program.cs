using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Presenters;
using EveOPreview.Services;
using EveOPreview.View;
using MediatR;

namespace EveOPreview
{
	static class Program
	{
		private const string MUTEX_NAME = "EVE-O-Preview Single Instance Mutex";

		// Name of the Windows message used to ask an already running instance
		// to restore its main window from the tray
		public const string RESTORE_INSTANCE_MESSAGE_NAME = "EVE-O-Preview Restore Instance";

		public static bool UseAppdata = false;

		private static Mutex _singleInstanceMutex;

		/// <summary>The main entry point for the application.</summary>
		[STAThread]
		static void Main(string[] args)
		{
			// The very usual Mutex-based single-instance screening
			// 'token' variable is used to store reference to the instance Mutex
			// during the app lifetime
			Program._singleInstanceMutex = Program.GetInstanceToken();

			// If it was not possible to acquire the app token then another app instance is already running
			// Ask that instance to show itself and quit
			if (Program._singleInstanceMutex == null)
			{
				uint message = Services.Interop.User32NativeMethods.RegisterWindowMessage(Program.RESTORE_INSTANCE_MESSAGE_NAME);
				if (message != 0)
				{
					Program.NotifyRunningInstance(message);
				}

				return;
			}

			bool userAppdataRequested = args.Any(a =>
				string.Equals(a, "--userappdata", StringComparison.OrdinalIgnoreCase));
			UseAppdata = ConfigurationStorage.DecideUseAppdata(userAppdataRequested);


			ExceptionHandler handler = new ExceptionHandler();
			handler.SetupExceptionHandlers();

			IApplicationController controller = Program.InitializeApplicationController();

			Program.InitializeWinForms();

			controller.Run<MainFormPresenter>();
		}

		// Posts the message to the top-level windows of the other EVE-O process(es), and to no other program's windows. The
		// running instance's main window is hidden when minimized to tray, so the windows are listed, not taken from
		// Process.MainWindowHandle
		private static void NotifyRunningInstance(uint message)
		{
			HashSet<uint> processIds = new HashSet<uint>();
			using (Process current = Process.GetCurrentProcess())
			{
				foreach (Process other in Process.GetProcessesByName(current.ProcessName))
				{
					using (other)
					{
						if (other.Id != current.Id)
						{
							processIds.Add((uint)other.Id);
						}
					}
				}
			}

			if (processIds.Count == 0)
			{
				// No other process of this name: the running instance is a copy with another exe name (the mutex is shared). Only
				// then the message goes to all windows, as it used to
				Services.Interop.User32NativeMethods.PostMessage(Services.Interop.User32NativeMethods.HWND_BROADCAST, message, IntPtr.Zero, IntPtr.Zero);
				return;
			}

			Services.Interop.User32NativeMethods.EnumWindows((window, parameter) =>
			{
				Services.Interop.User32NativeMethods.GetWindowThreadProcessId(window, out uint processId);
				if (processIds.Contains(processId))
				{
					Services.Interop.User32NativeMethods.PostMessage(window, message, IntPtr.Zero, IntPtr.Zero);
				}

				return true;
			}, IntPtr.Zero);
		}

		private static Mutex GetInstanceToken()
		{
			// The code might look overcomplicated here for a single Mutex operation
			// Yet we had already experienced a Windows-level issue
			// where .NET finalizer thread was literally paralyzed by
			// a failed Mutex operation. That did lead to weird OutOfMemory
			// exceptions later
			try
			{
				Mutex.OpenExisting(Program.MUTEX_NAME);
				// if that didn't fail then another instance is already running
				return null;
			}
			catch (UnauthorizedAccessException)
			{
				// Mutex exists but was created by another user session or elevated process; treat as running.
				return null;
			}
			catch (Exception)
			{
				// No other instance is running (WaitHandleCannotBeOpenedException): create and acquire the mutex.
				Mutex token = new Mutex(true, Program.MUTEX_NAME, out var result);
				return result ? token : null;
			}
		}

		private static void InitializeWinForms()
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
		}

		private static IApplicationController InitializeApplicationController()
		{
			IIocContainer container = new LightInjectContainer();

			// Singleton registration is used for services
			// Low-level services
			container.Register<IWindowManager>();
			container.Register<IProcessMonitor>();
			container.Register<IPlatform>();

			// MediatR
			container.Register<IMediator, MediatR.Mediator>();
			container.RegisterInstance<ServiceFactory>(t => container.Resolve(t));
			container.Register(typeof(INotificationHandler<>), typeof(Program).Assembly);
			container.Register(typeof(IRequestHandler<>), typeof(Program).Assembly);
			container.Register(typeof(IRequestHandler<,>), typeof(Program).Assembly);

			// Configuration services
			container.Register<IConfigurationStorage>();
			container.Register<IThumbnailConfiguration>();

			// Application services
			container.Register<IThumbnailManager>();
			container.Register<IThumbnailViewFactory>();

			IApplicationController controller = new ApplicationController(container);

			// UI classes
			controller.RegisterView<StaticThumbnailView, StaticThumbnailView>();
			controller.RegisterView<LiveThumbnailView, LiveThumbnailView>();

			controller.RegisterView<IMainFormView, MainForm>();
			controller.RegisterInstance(new ApplicationContext());

			return controller;
		}
	}
}