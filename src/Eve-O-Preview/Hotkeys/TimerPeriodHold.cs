using System;
using EveOPreview.Services.Interop;

namespace EveOPreview.UI.Hotkeys
{
	// The 1 ms system timer period (timeBeginPeriod / timeEndPeriod) that MouseReleaseGate asks for while it is busy.
	// Every begin is paired with one end: the period is begun at most once until it is ended, whoever asks, and ending it
	// when it isn't held does nothing. The two calls are given in, so the pairing can be checked without Windows
	sealed class TimerPeriodHold
	{
		private readonly Action _begin;
		private readonly Action _end;
		private readonly object _sync = new object();
		private bool _held;

		public TimerPeriodHold(Action begin, Action end)
		{
			this._begin = begin;
			this._end = end;
		}

		// The 1 ms period of the system
		public static TimerPeriodHold ForSystem()
		{
			return new TimerPeriodHold(() => WinmmNativeMethods.timeBeginPeriod(1), () => WinmmNativeMethods.timeEndPeriod(1));
		}

		public bool IsHeld
		{
			get
			{
				lock (this._sync)
				{
					return this._held;
				}
			}
		}

		public void Acquire()
		{
			lock (this._sync)
			{
				if (this._held)
				{
					return;
				}

				this._begin?.Invoke();
				this._held = true;
			}
		}

		public void Release()
		{
			lock (this._sync)
			{
				if (!this._held)
				{
					return;
				}

				this._held = false;
				this._end?.Invoke();
			}
		}
	}
}
