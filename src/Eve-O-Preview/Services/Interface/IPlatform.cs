using System;
using System.Drawing;
using System.Threading.Tasks;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Services
{
	public interface IClock
	{
		DateTime UtcNow { get; }
		DateTime Now { get; }
		long Milliseconds { get; }
		Task Delay(int ms);
		void Sleep(int ms);
	}

	public interface IUiTimer
	{
		TimeSpan Interval { get; set; }
		bool IsEnabled { get; set; }
		void Start();
		void Stop();
		event EventHandler Tick;
	}

	public interface IProcessControl
	{
		void SetProcessAffinity(int processId, IntPtr affinity, long expectedStartTime = 0);
		// EVE-O's own process only: AboveNormal while raised, Normal otherwise (C4)
		void SetCurrentProcessPriority(bool raised);
		string GetProcessName(int processId);
	}

	public interface IPlatform
	{
		IClock Clock { get; }
		IUiTimer CreateTimer();
		Task Run(Action work);
		void Post(Action action);
		MouseReleaseGate MouseReleaseGate { get; }
		IPriorityBooster PriorityBooster { get; }
		IProcessControl ProcessControl { get; }
		// The launch-line route's two sources (client-identity design 2.5, 2.7): the EVE launcher's log files, and a process's
		// start time. Nothing is opened or asked until the route is on
		ILauncherLogSource LauncherLog { get; }
		IProcessStartTimeSource ProcessStartTimes { get; }
		// The ESI name lookup (stage B, off by default): the only thing that goes over the internet, character ids only. Nothing is
		// sent until the player turns the lookup on
		ICharacterNameLookup CharacterNameLookup { get; }
		// Session-only cache of Other programs' window icons
		ProgramIconCache ProgramIcons { get; }
		// Read-only icon lookup on another program's window (never EVE); returns an owned Bitmap copy or null
		Bitmap TryReadWindowIcon(IntPtr window, int processId, string programName, Func<int, bool> isKnownEveClient = null);
	}
}
