using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace EveOPreview.Services
{
	// The kinds of call the client worker makes on a client's window. A client's calls run in this order
	enum ClientWindowCall
	{
		// The caption bar setting: the style write and the frame refresh after it (WindowManager.SetCaptionBits)
		CaptionBar
	}

	// The calls on an EVE client's window that wait for the client's thread and have no posted form (SetWindowLong), off the
	// UI thread: one serial queue per client, so a hung client holds up only its own calls, never the UI and never another
	// client. A queue keeps only the newest call wanted of each kind (a long hang doesn't pile calls up), and runs on a pool
	// thread only while it has calls. Nothing here waits for the UI, and the UI waits for it only at the exit (WaitIdle,
	// bounded)
	sealed class ClientWindowWorker
	{
		// How long the exit waits at most for the calls still queued (the caption bars put back, ThumbnailManager.Stop)
		public const int EXIT_WAIT_MS = 1000;
		private const int EXIT_POLL_MS = 10;

		private sealed class ClientQueue
		{
			// The newest call wanted of each kind, run in the order of the kinds
			public readonly SortedDictionary<ClientWindowCall, Action> Wanted = new SortedDictionary<ClientWindowCall, Action>();
			// A pool thread runs this queue's calls now
			public bool Running;
		}

		private readonly Func<Action, Task> _run;
		private readonly object _sync = new object();
		private readonly Dictionary<IntPtr, ClientQueue> _queues = new Dictionary<IntPtr, ClientQueue>();
		// Queues dropped while a call of theirs still ran (a client that went while hung): the exit waits for them too
		private readonly List<ClientQueue> _dropped = new List<ClientQueue>();

		// run: starts work off the UI thread (IPlatform.Run)
		public ClientWindowWorker(Func<Action, Task> run)
		{
			this._run = run;
		}

		// The call replaces a call of the same kind still waiting in this client's queue; one running already goes on
		public void Want(IntPtr client, ClientWindowCall kind, Action call)
		{
			ClientQueue queue;
			lock (this._sync)
			{
				if (!this._queues.TryGetValue(client, out queue))
				{
					queue = new ClientQueue();
					this._queues[client] = queue;
				}

				queue.Wanted[kind] = call;
				if (queue.Running)
				{
					return;
				}

				queue.Running = true;
			}

			_ = this._run(() => this.Drain(queue));
		}

		// The client went: the calls still waiting for it are dropped. A call running already ends on its own (a call on a
		// window that is gone returns at once)
		public void Drop(IntPtr client)
		{
			lock (this._sync)
			{
				if (!this._queues.Remove(client, out ClientQueue queue))
				{
					return;
				}

				queue.Wanted.Clear();
				if (queue.Running)
				{
					this._dropped.Add(queue);
				}
			}
		}

		// A call waits or runs for this client: a call asked of its window may not have landed yet
		public bool HasCalls(IntPtr client)
		{
			lock (this._sync)
			{
				return this._queues.TryGetValue(client, out ClientQueue queue) && (queue.Running || (queue.Wanted.Count > 0));
			}
		}

		// No call waits or runs for any client
		public bool IsIdle
		{
			get
			{
				lock (this._sync)
				{
					this._dropped.RemoveAll(queue => !queue.Running);
					return (this._dropped.Count == 0) && this._queues.Values.All(queue => !queue.Running);
				}
			}
		}

		// Waits until every queue is idle, at most maxMs: true when they are. Only for the exit, where the caption bars are put
		// back before EVE-O ends; a client still hung then keeps its caption bar as EVE-O set it
		public bool WaitIdle(IClock clock, int maxMs)
		{
			long end = clock.Milliseconds + maxMs;
			while (!this.IsIdle)
			{
				if (clock.Milliseconds >= end)
				{
					return false;
				}

				clock.Sleep(ClientWindowWorker.EXIT_POLL_MS);
			}

			return true;
		}

		// On a pool thread: the queue's calls one after the other until none is left
		private void Drain(ClientQueue queue)
		{
			bool emptied = false;
			try
			{
				while (this.TakeNext(queue, out Action call))
				{
					call();
				}

				emptied = true;
			}
			finally
			{
				// A call that threw ends this run: the calls left wait for the next Want to start the queue again
				if (!emptied)
				{
					lock (this._sync)
					{
						queue.Running = false;
					}
				}
			}
		}

		private bool TakeNext(ClientQueue queue, out Action call)
		{
			lock (this._sync)
			{
				if (queue.Wanted.Count == 0)
				{
					queue.Running = false;
					call = null;
					return false;
				}

				KeyValuePair<ClientWindowCall, Action> first = queue.Wanted.First();
				queue.Wanted.Remove(first.Key);
				call = first.Value;
				return true;
			}
		}
	}
}
