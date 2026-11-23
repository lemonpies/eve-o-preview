using System;
using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services.Implementation
{
	// What each preview's system name label shows (game-log design 5), on the UI thread. The game log is its one source: what a read
	// found paints only what differs, so a label nothing changes is not touched, and with the reader stopped the labels are empty.
	public sealed class GameLogSystemLabels
	{
		// Puts a name on a window's label; false when the window has no preview any more
		private readonly Func<IntPtr, string, bool> _show;
		// What is on the labels; a window not in here has an empty one
		private readonly Dictionary<IntPtr, string> _onLabel = new Dictionary<IntPtr, string>();

		public GameLogSystemLabels(Func<IntPtr, string, bool> show)
		{
			this._show = show;
		}

		// What a read found, null for a client with no name
		public void Show(IReadOnlyDictionary<IntPtr, string> systems)
		{
			foreach (KeyValuePair<IntPtr, string> system in systems)
			{
				this.Paint(system.Key, system.Value ?? string.Empty);
			}

			// A window the read no longer tells of (its start can't be read just now) keeps no name of the log
			foreach (IntPtr window in this._onLabel.Keys.Where(window => !systems.ContainsKey(window)).ToList())
			{
				this.Paint(window, string.Empty);
			}
		}

		// The reader stopped: what the log put on a label goes
		public void Clear()
		{
			foreach (IntPtr window in this._onLabel.Keys.ToList())
			{
				this.Paint(window, string.Empty);
			}
		}

		// The window's preview is gone, and the label with it. A new preview of that window starts empty, so the name is painted again
		public void Forget(IntPtr window)
		{
			this._onLabel.Remove(window);
		}

		private void Paint(IntPtr window, string name)
		{
			this._onLabel.TryGetValue(window, out string shown);
			if (((shown ?? string.Empty) != name) && this._show(window, name))
			{
				// Only a name a preview took is on a label: a window that went meanwhile is painted again when it comes back
				this._onLabel[window] = name;
			}
		}
	}
}
