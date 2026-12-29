using System;
using System.Collections.Generic;
using System.Diagnostics;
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
	static partial class Program
	{
		private const string MUTEX_NAME = "EVE-O-Preview Single Instance Mutex";

		// Name of the Windows message used to ask an already running instance
		// to restore its main window from the tray
		public const string RESTORE_INSTANCE_MESSAGE_NAME = "EVE-O-Preview Restore Instance";

		public static bool UseAppdata = false;

		// Test seam: the folder a test copy of EVE-O takes as its app data, so its app settings, its app-data profiles and its crash
		// dump stay out of the player's own folders. The test suite sets it for each EVE-O copy it starts. An environment variable, not
		// a command-line switch: it is for tests, not a feature for players. Unset or empty: the folders are Windows' own
		internal const string TEST_APPDATA_VARIABLE = "EVEO_TEST_APPDATA";

		private static Mutex _singleInstanceMutex;

		/// <summary>The main entry point for the application.</summary>
		[STAThread]
		static void Main(string[] args)
		{
			// The very usual Mutex-based single-instance screening
			// 'token' variable is used to store reference to the instance Mutex
			// during the app lifetime
			Program._singleInstanceMutex = Program.GetInstanceToken();

			// If it was not possible to acquire the app token then another app instance is already running Tell the
			// player which copy runs and let them bring it to the front; with --show bring it to the front without
			// a word. Then quit (SecondStart)
			if (Program._singleInstanceMutex == null)
			{
				SecondStart.Run(args);

				return;
			}

			// First of all in the copy that runs, so a crash anywhere in the start-up below (the app-data folder, the storage decision, the
			// logs' folder) is caught and written to the dump as every later one is. The dump's folders are worked out at the crash
			// (ExceptionHandler.DumpFolders), so one before DecideUseAppdata goes to the exe's folder first and %APPDATA% second
			ExceptionHandler handler = new ExceptionHandler();
			handler.SetupExceptionHandlers();

			// Tell a second start which version runs here and in which folder (RunningInstanceBlock)
			RunningInstanceBlock.PublishThisCopy();

			// Before DecideUseAppdata and CsvLog.Folder: they, the crash dump's folders and the app settings all read the app-data folder
			Program.UseTestAppDataFolder();

			bool userAppdataRequested = args.Any(a =>
				string.Equals(a, "--userappdata", StringComparison.OrdinalIgnoreCase));
			UseAppdata = ConfigurationStorage.DecideUseAppdata(userAppdataRequested);
			// Debug mode's logs go in logs\ in the folder of the crash dump, by the same rule
			UI.Hotkeys.CsvLog.Folder = ConfigurationStorage.LogsDirectory();

			// Windows' minimize animation, if an earlier run ended while it had it off, goes back before anything minimizes. After
			// DecideUseAppdata, which says which folder the marker is in. Here only, after the single-instance check: a second start
			// never touches the running copy's marker
			Services.Implementation.WindowManager.AnimationMarkerPath = Services.Implementation.WindowManager.DefaultAnimationMarkerPath;
			Services.Implementation.WindowManager.PutBackAnimationLeftOff();

			Program.InitializeWinForms();

			AppSettings appSettings = AppSettings.Load(ConfigurationStorage.GetAppSettingsPath());
			Program.ApplyColorMode(appSettings.Theme);

			// The character import's real folder walk and CCP's ESI name lookup are set here only: a test process never runs Main,
			// so a test without fakes of its own gets an error, never the real EVE folder or the network
			Services.Implementation.CharacterImport.CharacterImporter.RealListing =
				() => new Services.Implementation.CharacterImport.CharacterImportDirectoryListing();
			Services.Implementation.CharacterImport.CharacterImportService.RealLookup =
				() => new Services.Implementation.EsiCharacterNameLookup();
			// Its log lines (counts and event names, never an id) go to the identity log, set here so a test writes no log file
			MainFormPresenter.RealCharacterImportLog = text => UI.Hotkeys.IdentityCsvLog.Write("import", text);

			// The main monitor's shape is a first start's preview shape; set here only, as above
			ConfigurationStorage.MainMonitorSize = () => Screen.PrimaryScreen?.Bounds.Size;

			IApplicationController controller = Program.InitializeApplicationController(appSettings);

			controller.Run<MainFormPresenter>();
		}

		// The test seam's folder, when the variable names one: Roaming\ in it stands in for %APPDATA% and Local\ for %LOCALAPPDATA%,
		// as in Windows' own AppData folder. One row in the cycle log names it, so the logs of a test copy (and a diagnostics zip of
		// them) say so. Written at the first idle moment with debug mode's gate open: Main wires the gate later, from the app settings
		// (WireDebugGate), so a row written here would find it unwired and go to the crash ring only. With debug mode off all run there
		// is no log, and no row
		private static void UseTestAppDataFolder()
		{
			string folder = Environment.GetEnvironmentVariable(Program.TEST_APPDATA_VARIABLE);
			if (string.IsNullOrEmpty(folder))
			{
				return;
			}

			ConfigurationStorage.AppDataDirectoryOverride = System.IO.Path.Combine(folder, "Roaming");
			ConfigurationStorage.LocalAppDataDirectoryOverride = System.IO.Path.Combine(folder, "Local");

			string row = "test app-data folder: " + folder + " (" + Program.TEST_APPDATA_VARIABLE + "): the app settings, the app-data profiles"
				+ " and the crash dump's second folder are in it";
			void WriteRow(object sender, EventArgs e)
			{
				if (!UI.Hotkeys.CsvLog.IsDebugModeOn())
				{
					return;
				}

				Application.Idle -= WriteRow;
				UI.Hotkeys.CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",note," + UI.Hotkeys.CycleLog.Quote(row));
			}

			Application.Idle += WriteRow;
		}

		public static void ApplyColorMode(AppTheme theme)
		{
			SystemColorMode mode;
			if (SystemInformation.HighContrast)
			{
				mode = SystemColorMode.Classic;
			}
			else
			{
				switch (theme)
				{
					case AppTheme.Light:
						mode = SystemColorMode.Classic;
						break;
					case AppTheme.FollowWindows:
						mode = SystemColorMode.System;
						break;
					case AppTheme.Dark:
					default:
						mode = SystemColorMode.Dark;
						break;
				}
			}

#pragma warning disable WFO5001 // Application.SetColorMode is experimental in .NET 10; uses native dark mode (plan 10.6)
			Application.SetColorMode(mode);
#pragma warning restore WFO5001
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
				// If that didn't fail then another instance is already running. The handle is closed at once: a second start whose
				// dialog stays open would otherwise keep the mutex alive after the running copy quits, and refuse every later start
				using (Mutex.OpenExisting(Program.MUTEX_NAME))
				{
				}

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
				try
				{
					Mutex token = new Mutex(true, Program.MUTEX_NAME, out var result);
					if (result)
					{
						return token;
					}

					// Another start created it first: this one holds no claim, and its handle would keep the mutex alive as above
					token.Dispose();
					return null;
				}
				// Another session or an elevated start created it in between, as above: treat as running (no crash handler exists yet)
				catch (UnauthorizedAccessException)
				{
					return null;
				}
			}
		}

		private static void InitializeWinForms()
		{
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
		}

		private static IApplicationController InitializeApplicationController(AppSettings appSettings)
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

			IThumbnailConfiguration configuration = (IThumbnailConfiguration)container.Resolve(typeof(IThumbnailConfiguration));
			Program.WireDebugGate(configuration, appSettings);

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