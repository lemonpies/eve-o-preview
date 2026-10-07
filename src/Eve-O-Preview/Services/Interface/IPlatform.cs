using System;
using System.Threading.Tasks;
using EveOPreview.NamedPipe;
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
		void SetProcessAffinity(int processId, IntPtr affinity);
		void SetCurrentProcessHighPriority();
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
		void StartPipe(EventHandler<PipeEnvelope> received);
	}
}
