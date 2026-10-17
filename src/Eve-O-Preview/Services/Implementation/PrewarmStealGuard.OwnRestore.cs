using System;

namespace EveOPreview.Services
{
	sealed partial class PrewarmStealGuard
	{
		// Its restore from its own activation is still to come: not minimized while still minimized
		public bool AwaitsOwnRestore(IntPtr handle) => (handle != IntPtr.Zero) && ((this._restoring == handle) || this.AwaitsRestore(handle));
	}
}
