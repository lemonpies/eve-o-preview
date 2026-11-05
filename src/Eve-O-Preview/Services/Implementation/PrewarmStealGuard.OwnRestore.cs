using System;

namespace EveOPreview.Services
{
	sealed partial class PrewarmStealGuard
	{
		// Its restore from its own activation is still to come: not minimized while still minimized
		public bool AwaitsOwnRestore(IntPtr handle) => (handle != IntPtr.Zero) && ((this._restoring == handle) || this.AwaitsRestore(handle));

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
