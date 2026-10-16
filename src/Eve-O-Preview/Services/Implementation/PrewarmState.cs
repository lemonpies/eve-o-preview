namespace EveOPreview.Services
{
	// The bookkeeping of Unminimize next in cycle (see ThumbnailManager.UpdatePrewarm), apart from any window call

	// The clients up because of the prewarm: at most 1 client in its grace period, and at most 2 clients in all
	// (one prewarmed and one in its grace period).
	static class PrewarmCaps
	{
		public const int GRACE = 1;
		public const int TOTAL = 2;
	}
}
