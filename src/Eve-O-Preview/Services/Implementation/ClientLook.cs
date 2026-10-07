namespace EveOPreview.Services
{
	// What the thumbnail refresh remembers of a previewed window between two refreshes: whether it was minimized and how big
	// it was. A window that comes up from minimized or changes its size shows a new picture, and its preview takes a new
	// DWM thumbnail at once (ForcedRefreshSchedule.Request) instead of waiting for the next regular forced refresh. No
	// Windows calls, so the rule can be checked on its own
	readonly struct ClientLook
	{
		public ClientLook(bool minimized, int width, int height)
		{
			this.Minimized = minimized;
			this.Width = width;
			this.Height = height;
		}

		public bool Minimized { get; }
		public int Width { get; }
		public int Height { get; }

		// previous: the look at the last refresh, or null for a window not seen before (its preview takes its thumbnail at
		// its first refresh anyway). A minimized window's size isn't compared: Windows reports the minimized frame
		public bool ChangedSince(ClientLook? previous)
		{
			if (!previous.HasValue || this.Minimized)
			{
				return false;
			}

			return previous.Value.Minimized || (previous.Value.Width != this.Width) || (previous.Value.Height != this.Height);
		}
	}
}
