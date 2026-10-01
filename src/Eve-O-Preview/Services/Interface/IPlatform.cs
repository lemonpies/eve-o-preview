using System;
using System.Threading.Tasks;
using EveOPreview.NamedPipe;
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
		void StartPipe(EventHandler<PipeEnvelope> received);
	}
}
