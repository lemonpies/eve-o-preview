namespace EveOPreview.Services
{
	// When a live preview takes a (new) DWM thumbnail of its client. No Windows calls, so the rule can be checked on its own
	static class ThumbnailRegistration
	{
		// - it has none yet
		// - the refresh is forced (the old one is dropped after the new one is up)
		// - the one it has holds no DWM handle, because DWM refused it (the client was not ready as a source, DWM was not
		//   available for a moment): tried again at every refresh while DWM composition is on, since waiting for the next
		//   forced one would leave the preview blank for up to a FALLBACK_MS
		public static bool IsNeeded(bool hasThumbnail, bool holdsHandle, bool compositionEnabled, bool forceRefresh)
		{
			return !hasThumbnail || forceRefresh || (!holdsHandle && compositionEnabled);
		}
	}
}
