using System;
using System.Collections.Generic;
using System.Threading;
using EveOPreview.Configuration;

namespace EveOPreview.Services.Implementation
{
	// Writes the restart record (ClientRecord) off the UI thread. The save flushes the file to disk (AtomicFile), which on a slow
	// disk or under a virus scanner takes long enough to stall the previews, the hotkeys and the message loop when a burst of
	// logins changes the characters. So the caller hands over the record as it is now (a list of its own, taken on its thread)
	// and goes on; a worker writes it. Latest wins: a record handed over while one is being written replaces any that waits,
	// so a burst writes at most the one on its way and the last. Writes never overlap (one at a time, under _writeLock), and the
	// one written last is always the one handed over last.
	//
	// A write that failed (a locked or read-only folder) is told to the caller by TakeFailed when it asked for a retry and no
	// newer record waits: the caller then hands over the record again at its next refresh, as it did when the write was its own.
	// Flush, when EVE-O stops, writes on the caller's thread what still waits.
	//
	// The worker is a parameter: the thumbnail manager passes the platform's (a pool thread); null writes on the caller's thread
	// (the tests of the simulated desktop, whose pool work would take its timing from the scenario's random draws).
	public sealed class ClientRecordWriter
	{
		private readonly Func<IReadOnlyList<ClientRecordEntry>, bool> _save;
		private readonly Action<Action> _runOnWorker;
		// Guards what waits and whether the worker runs; never held while a file is written
		private readonly Lock _pendingLock = new Lock();
		// Held while a file is written: one write at a time, the worker's or Flush's
		private readonly Lock _writeLock = new Lock();
		private IReadOnlyList<ClientRecordEntry> _pending;
		private bool _pendingRetry;
		private bool _workerRunning;
		private bool _failed;
		private int _writes;

		public ClientRecordWriter(Func<IReadOnlyList<ClientRecordEntry>, bool> save, Action<Action> runOnWorker)
		{
			this._save = save;
			this._runOnWorker = runOnWorker;
		}

		// Records written so far, whether or not the write succeeded (for the tests)
		public int Writes => Volatile.Read(ref this._writes);

		// The record as it is now goes to the worker. retry: a failed write is told by TakeFailed (false for the writes that are
		// not tried again: the record emptied at the start, the one written when the player refused the game log features). A newer
		// record ends what an earlier failure said: the newer one is what the file is to hold
		public void Save(IReadOnlyList<ClientRecordEntry> record, bool retry)
		{
			bool start;
			lock (this._pendingLock)
			{
				this._pending = record ?? new List<ClientRecordEntry>();
				this._pendingRetry = retry;
				this._failed = false;
				start = !this._workerRunning;
				this._workerRunning = true;
			}

			if (!start)
			{
				return;
			}

			if (this._runOnWorker == null)
			{
				this.WriteAll();
			}
			else
			{
				this._runOnWorker(this.WriteAll);
			}
		}

		// True once after a write that was to be retried failed with no newer record waiting
		public bool TakeFailed()
		{
			lock (this._pendingLock)
			{
				bool failed = this._failed;
				this._failed = false;
				return failed;
			}
		}

		// EVE-O stops: what still waits is written now, on the caller's thread, after the write on its way (if any)
		public void Flush()
		{
			lock (this._writeLock)
			{
				IReadOnlyList<ClientRecordEntry> record;
				bool retry;
				lock (this._pendingLock)
				{
					record = this._pending;
					retry = this._pendingRetry;
					this._pending = null;
				}

				if (record != null)
				{
					this.Write(record, retry);
				}
			}
		}

		private void WriteAll()
		{
			try
			{
				while (true)
				{
					lock (this._writeLock)
					{
						IReadOnlyList<ClientRecordEntry> record;
						bool retry;
						lock (this._pendingLock)
						{
							record = this._pending;
							retry = this._pendingRetry;
							this._pending = null;
							if (record == null)
							{
								this._workerRunning = false;
								return;
							}
						}

						this.Write(record, retry);
					}
				}
			}
			finally
			{
				lock (this._pendingLock)
				{
					this._workerRunning = false;
				}
			}
		}

		private void Write(IReadOnlyList<ClientRecordEntry> record, bool retry)
		{
			bool saved = this._save(record);
			Interlocked.Increment(ref this._writes);
			lock (this._pendingLock)
			{
				// Only the newest record's outcome counts: one that waits will be written next and say its own
				this._failed = !saved && retry && (this._pending == null);
			}
		}
	}
}
