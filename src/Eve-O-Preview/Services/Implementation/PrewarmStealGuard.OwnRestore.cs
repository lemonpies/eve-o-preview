using System;

namespace EveOPreview.Services
{
	sealed partial class PrewarmStealGuard
	{
		// The client of the last activation that posted its restore behind another restore of it still to come, and when
		private IntPtr _restoreBehindRestore;
		private DateTime _restoreBehindRestoreAt;

		// Its restore from its own activation is still to come: not minimized while still minimized
		public bool AwaitsOwnRestore(IntPtr handle) => (handle != IntPtr.Zero) && ((this._restoring == handle) || this.AwaitsRestore(handle));

		// The client of the last activation EVE-O started, or of a refused switch that went on (RestorePosted), its restore not
		// seen carried out
		public bool IsRestoring(IntPtr handle) => (handle != IntPtr.Zero) && (this._restoring == handle);

		// A restore of this client still to come when an activation posts one more: the prewarm's, or an earlier activation's.
		// Not one of a client up at its switch (WasUp), which has none, nor after Minimize all, whose minimize is queued behind it
		private bool RestoreToCome(IntPtr handle)
		{
			return (this._restoring == handle)
				|| (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind != Kind.MinimizeAll) && !arming.WasUp && !arming.RestoredSeenAt.HasValue);
		}

		// May the restore of an activation still be queued behind an earlier restore of this client? The client carries out the
		// earlier one, and its first frame then blocks it, about 500 ms: it is up, and in front once it has taken its activation,
		// with the later restore still waiting (seed 0x3720eeba6). Neither the window state nor the foreground shows when that
		// one is carried out, so this holds as long as a pending activation can (ActivationPending.MAX_MS). The latest such
		// activation only
		public bool IsRestoreBehindRestore(IntPtr handle, DateTime now)
		{
			return (handle != IntPtr.Zero) && (handle == this._restoreBehindRestore)
				&& ((now - this._restoreBehindRestoreAt).TotalMilliseconds < ActivationPending.MAX_MS);
		}

		// Minimize all saw this client up and minimized it, with nothing of EVE-O's queued behind that: the restore from its
		// own activation has landed, and none is to come. No look need have seen it up: the UI thread waits inside Minimize
		// all (seed 0x3720f22b7). Not an arming for the activation of a client up at its switch (WasUp): being up shows
		// nothing of that activation, and a minimize waited for is carried out ahead of it
		public void RestoreOver(IntPtr handle)
		{
			if (this._restoring == handle)
			{
				this._restoring = IntPtr.Zero;
			}

			if (this._armed.TryGetValue(handle, out Arming arming) && (arming.Kind == Kind.Superseded) && !arming.WasUp)
			{
				this._armed.Remove(handle);
			}
		}
	}
}
