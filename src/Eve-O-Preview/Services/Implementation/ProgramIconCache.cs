using System;
using System.Drawing;

namespace EveOPreview.Services.Implementation
{
	// Session-only cache of Other programs' window icons, keyed by executable name (case-insensitive). Each cached
	// bitmap is a copy EVE-O owns; native HICON handles belong to the other program and are never destroyed.
	public sealed class ProgramIconCache : IDisposable
	{
		public static ProgramIconCache Shared { get; } = new ProgramIconCache();

		public event Action<string> IconUpdated;

		public bool RecordWindow(string programName, IntPtr window, int processId, IPlatform platform, Func<int, bool> isKnownEveClient = null)
		{
			return false;
		}

		public Bitmap TryGetIcon(string programName)
		{
			return null;
		}

		public bool TryDraw(string programName, Graphics graphics, Rectangle bounds)
		{
			return false;
		}

		public void Clear()
		{
			IconUpdated?.Invoke(null);
		}

		public void Dispose()
		{
			this.Clear();
		}
	}
}
