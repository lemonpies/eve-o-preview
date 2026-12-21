using System;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.Services.Implementation
{
	// The UI thread, taken by the class that is created on it: work posted here runs in that thread's message loop
	// (Application.Run, or a pump a test runs) through its WinForms marshaling window
	internal sealed class UiThread
	{
		private readonly SynchronizationContext _context = new WindowsFormsSynchronizationContext();
		private readonly int _threadId = Environment.CurrentManagedThreadId;

		// True on the UI thread
		public bool CheckAccess() => Environment.CurrentManagedThreadId == this._threadId;

		public void Post(Action action)
		{
			try
			{
				this._context.Post(static state => ((Action)state)(), action);
			}
			// The thread's marshaling window is gone (its message loop has ended and EVE-O is exiting): the work is dropped,
			// as the WPF dispatcher of a thread nothing pumps any more dropped it
			catch (InvalidOperationException)
			{
			}
		}
	}
}
