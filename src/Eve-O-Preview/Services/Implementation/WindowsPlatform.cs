using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace EveOPreview.Services.Implementation
{
	sealed class WindowsPlatform : IPlatform, IClock
	{
		private sealed class WindowsUiTimer : IUiTimer
		{
			private readonly DispatcherTimer _timer = new DispatcherTimer();

			public TimeSpan Interval
			{
				get => this._timer.Interval;
				set => this._timer.Interval = value;
			}

			public bool IsEnabled
			{
				get => this._timer.IsEnabled;
				set => this._timer.IsEnabled = value;
			}

			public void Start() => this._timer.Start();

			public void Stop() => this._timer.Stop();

			public event EventHandler Tick
			{
				add => this._timer.Tick += value;
				remove => this._timer.Tick -= value;
			}
		}

		private static readonly Stopwatch _stopwatch = Stopwatch.StartNew();
		private readonly Dispatcher _dispatcher;

		public WindowsPlatform()
		{
			this._dispatcher = Dispatcher.CurrentDispatcher;
		}

		public IClock Clock => this;

		public IUiTimer CreateTimer() => new WindowsUiTimer();

		public Task Run(Action work) => Task.Run(work);

		public void Post(Action action) => this._dispatcher.BeginInvoke(action);

		public DateTime UtcNow => DateTime.UtcNow;

		public DateTime Now => DateTime.Now;

		public long Milliseconds => _stopwatch.ElapsedMilliseconds;

		public Task Delay(int ms) => Task.Delay(ms);

		public void Sleep(int ms) => Thread.Sleep(ms);
	}
}
