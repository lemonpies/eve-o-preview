using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// With more than one client ahead: at most one restore of the prewarm in flight. The next restore is posted only once
	// the last one has been seen carried out and its first-frame allowance (PrewarmTiming.FIRST_FRAME_MS) is over, so a
	// fill from rest doesn't restore several clients at once. A restore not seen carried out TIMEOUT_MS after it was posted
	// (a hung client), or of a client gone, holds nothing back any more. Also counts how long each client's restore was held
	// back, for the log (stagger_ms).
	sealed class PrewarmStagger
	{
		public const int TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;

		private IntPtr _handle;
		private DateTime _postedAt;
		private DateTime? _seenAt;
		private readonly Dictionary<IntPtr, DateTime> _heldSince = new Dictionary<IntPtr, DateTime>();

		public bool InFlight => this._handle != IntPtr.Zero;
		public IntPtr Handle => this._handle;

		public void Posted(IntPtr handle, DateTime now)
		{
			this._handle = handle;
			this._postedAt = now;
			this._seenAt = null;
		}

		// One look at the restore in flight (every stack timer tick while there is one)
		public void Observe(Func<IntPtr, bool> isGone, Func<IntPtr, bool> isMinimized, DateTime now)
		{
			if (this._handle == IntPtr.Zero)
			{
				return;
			}
			if (isGone(this._handle))
			{
				this._handle = IntPtr.Zero;
				return;
			}
			if (!this._seenAt.HasValue && !isMinimized(this._handle))
			{
				this._seenAt = now;
			}
			if ((this._seenAt.HasValue && ((now - this._seenAt.Value).TotalMilliseconds >= PrewarmTiming.FIRST_FRAME_MS))
				|| (!this._seenAt.HasValue && ((now - this._postedAt).TotalMilliseconds >= PrewarmStagger.TIMEOUT_MS)))
			{
				this._handle = IntPtr.Zero;
			}
		}

		// Another restore may not be posted now
		public bool Blocks => this._handle != IntPtr.Zero;

		// A restore of this client held back now (the first time counts)
		public void Held(IntPtr handle, DateTime now)
		{
			if (!this._heldSince.ContainsKey(handle))
			{
				this._heldSince[handle] = now;
			}
		}

		// The restore of this client is posted now: how long it was held back (0: not)
		public int TakeHeldMs(IntPtr handle, DateTime now)
		{
			if (!this._heldSince.TryGetValue(handle, out DateTime since))
			{
				return 0;
			}
			this._heldSince.Remove(handle);
			return (int)(now - since).TotalMilliseconds;
		}

		// A switch: what was held back before it counts no more (the switch's own wait comes first)
		public void Switched()
		{
			this._heldSince.Clear();
		}

		// The setting off, or back to one client ahead: nothing in flight is tracked any more
		public void Clear()
		{
			this._handle = IntPtr.Zero;
			this._heldSince.Clear();
		}
	}
}
