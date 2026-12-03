using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Implementation
{
	// Session-only cache of Other programs' window icons, keyed by executable name (case-insensitive). Each cached
	// Bitmap is an independent copy EVE-O owns; native HICON handles belong to the other program and are never
	// destroyed by EVE-O. Read once when a program's window is first found by ThumbnailManager.OtherPrograms, again
	// only when its window handle changes, never at paint time and never in a loop. Not saved in the profile.
	public sealed class ProgramIconCache : IDisposable
	{
		private sealed class Entry
		{
			public IntPtr LastWindowHandle;
			public Bitmap Icon;
		}

		private readonly object _sync = new object();
		private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
		private bool _disposed;

		public static ProgramIconCache Shared { get; } = new ProgramIconCache();

		public event Action<string> IconUpdated;

		// Reads the window's icon if this program has not been read for this window handle yet.
		// Returns true when the cached icon changed (a new non-null bitmap was stored).
		public bool RecordWindow(string programName, IntPtr window, int processId, IPlatform platform, Func<int, bool> isKnownEveClient = null)
		{
			if (string.IsNullOrWhiteSpace(programName) || (window == IntPtr.Zero) || (processId <= 0) || (platform == null))
			{
				return false;
			}

			string key = programName.Trim();
			if (ProcessMonitor.IsEveProcessName(key))
			{
				return false;
			}

			lock (this._sync)
			{
				if (this._disposed)
				{
					return false;
				}

				if (this._entries.TryGetValue(key, out Entry existing) && (existing.LastWindowHandle == window))
				{
					return false;
				}
			}

			Bitmap copy = platform.TryReadWindowIcon(window, processId, key, isKnownEveClient);

			bool updated = false;
			lock (this._sync)
			{
				if (this._disposed)
				{
					copy?.Dispose();
					return false;
				}

				if (!this._entries.TryGetValue(key, out Entry entry))
				{
					entry = new Entry();
					this._entries[key] = entry;
				}

				entry.LastWindowHandle = window;
				if (copy != null)
				{
					Bitmap previous = entry.Icon;
					entry.Icon = copy;
					previous?.Dispose();
					updated = true;
				}
			}

			if (updated)
			{
				this.IconUpdated?.Invoke(key);
			}

			return updated;
		}

		public Bitmap TryGetIcon(string programName)
		{
			if (string.IsNullOrWhiteSpace(programName))
			{
				return null;
			}

			lock (this._sync)
			{
				return (!this._disposed && this._entries.TryGetValue(programName.Trim(), out Entry entry)) ? entry.Icon : null;
			}
		}

		// Draws the cached icon scaled to bounds without reading any window; returns false when none is cached.
		public bool TryDraw(string programName, Graphics graphics, Rectangle bounds)
		{
			if (string.IsNullOrWhiteSpace(programName) || (graphics == null) || (bounds.Width <= 0) || (bounds.Height <= 0))
			{
				return false;
			}

			lock (this._sync)
			{
				if (this._disposed || !this._entries.TryGetValue(programName.Trim(), out Entry entry) || (entry.Icon == null))
				{
					return false;
				}

				try
				{
					InterpolationMode previousInterpolation = graphics.InterpolationMode;
					PixelOffsetMode previousOffset = graphics.PixelOffsetMode;
					try
					{
						graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
						graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
						graphics.DrawImage(entry.Icon, bounds);
					}
					finally
					{
						graphics.InterpolationMode = previousInterpolation;
						graphics.PixelOffsetMode = previousOffset;
					}

					return true;
				}
				catch (ExternalException)
				{
					// GDI+ throws ExternalException when the target Graphics surface cannot accept DrawImage;
					// fall back to DrawApplicationIcon's SystemIcons.Application / outline fallback
					return false;
				}
				catch (ArgumentException)
				{
					// GDI+ throws ArgumentException when Graphics state or bounds are rejected;
					// fall back to the generic icon rather than breaking grid paint
					return false;
				}
			}
		}

		public void Clear()
		{
			lock (this._sync)
			{
				foreach (Entry entry in this._entries.Values)
				{
					entry.Icon?.Dispose();
				}

				this._entries.Clear();
			}
		}

		public void Dispose()
		{
			lock (this._sync)
			{
				if (this._disposed)
				{
					return;
				}

				this._disposed = true;
				foreach (Entry entry in this._entries.Values)
				{
					entry.Icon?.Dispose();
				}

				this._entries.Clear();
			}
		}
	}
}
