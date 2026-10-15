using System;

namespace EveOPreview.Services.Implementation
{
	// The one-time backfill (stage B): the first time the launcher route is on, every EVE launcher log file is read once, oldest
	// first, off the UI thread and read only (ILauncherBackfillSource), for what it teaches the identity store: the characters of
	// each account ([esi] pairs), character launches (that id is on that account) and "no longer running" lists (id -> name).
	// Live reading goes on as before. What was read leaves the PC nowhere. Bounds: a file over 50 MB is skipped, and the read
	// stops after 2 minutes. When it stops early, what was read is kept and the backfill still counts as done (it is not run
	// again at the next start): the files are read oldest first and the live reads and the window titles go on teaching.
	public sealed class LauncherBackfillRunner
	{
		public const long MaxFileBytes = 50L * 1024 * 1024;
		public static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(2);

		private readonly ILauncherBackfillSource _source;
		private readonly LauncherIdentityStore _store;
		private readonly Action<Action> _runInBackground;
		private readonly Action<Action> _postToUi;
		private readonly Func<DateTime> _utcNow;
		private readonly Action<string, string> _log;
		private readonly Action _done;
		private bool _started;
		private bool _stopped;

		// done: called on the UI thread once the result was taken in (the caller sets the flag and saves)
		public LauncherBackfillRunner(ILauncherBackfillSource source, LauncherIdentityStore store, Action<Action> runInBackground,
			Action<Action> postToUi, Func<DateTime> utcNow, Action<string, string> log, Action done)
		{
			this._source = source;
			this._store = store;
			this._runInBackground = runInBackground;
			this._postToUi = postToUi;
			this._utcNow = utcNow;
			this._log = log ?? ((eventName, detail) => { });
			this._done = done;
		}

		public bool Started => this._started;

		// Starts the read, once. Called on the UI thread
		public void Start()
		{
			if (this._started)
			{
				return;
			}

			this._started = true;
			this._log("backfill", "reading the launcher's older log files once");
			this._runInBackground(() =>
			{
				LauncherBackfill backfill = null;
				string error = null;
				try
				{
					backfill = this._source.ReadAll(LauncherBackfillRunner.MaxFileBytes, LauncherBackfillRunner.TimeLimit, this._utcNow);
				}
				// File access, parse or timeout failure during backfill read: capture error name for UI delivery
				catch (Exception ex)
				{
					error = ex.GetType().Name;
				}

				this._postToUi(() => this.Deliver(backfill, error));
			});
		}

		// The route went off (or EVE-O ends) before the read came back: its result is dropped and the backfill is not done
		public void Stop()
		{
			this._stopped = true;
		}

		private void Deliver(LauncherBackfill backfill, string error)
		{
			if (this._stopped)
			{
				return;
			}

			if (error != null)
			{
				// Not done: tried again at the next start
				this._log("backfill", "failed: " + error);
				this._started = false;
				return;
			}

			DateTime today = this._utcNow().Date;
			int launches = 0;
			int gone = 0;
			int accounts = 0;
			foreach (LauncherLogResult result in backfill.Files)
			{
				this._store.LearnFromLog(result, today);
				launches += result.Launches.Count;
				gone += result.Gone.Count;
				accounts += result.Accounts.Count;
			}

			this._log("backfill", backfill.Files.Count + " of " + backfill.FilesFound + " files read: " + launches + " launches, " + gone + " gone clients, "
				+ accounts + " account lists" + (backfill.FilesTooBig > 0 ? "; " + backfill.FilesTooBig + " over 50 MB skipped" : "")
				+ (backfill.FilesUnreadable > 0 ? "; " + backfill.FilesUnreadable + " unreadable" : "")
				+ (backfill.StoppedEarly ? "; stopped after 2 minutes, the rest is not read" : ""));
			this._done?.Invoke();
		}
	}
}
