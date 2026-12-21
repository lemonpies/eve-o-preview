using System;
using System.Collections.Generic;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// Values read once by key and shared by every reader (LayoutData.Load: a page's record, which its page, its tables, its dialogs and the
	/// wizard's steps all read). A value is held while it is in use; Release lets go of every value the cache alone holds, and a value still
	/// in use elsewhere is given out again, never read a second time beside it. Safe on any number of threads: two threads that read one key
	/// at once keep the first value read
	/// </summary>
	internal sealed class SharedRecords<TValue> where TValue : class
	{
		private readonly Func<string, TValue> _read;
		private readonly object _lock = new object();
		private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

		// A key's value: held by the cache until Release, and known weakly for as long as anything else holds it
		private sealed class Entry
		{
			public TValue Held;
			public WeakReference<TValue> Known;
		}

		/// <summary>A cache whose values <paramref name="read"/> reads by key.</summary>
		internal SharedRecords(Func<string, TValue> read)
		{
			this._read = read ?? throw new ArgumentNullException(nameof(read));
		}

		/// <summary>The key's value: the one held or still in use, else the one read now.</summary>
		internal TValue Get(string key)
		{
			TValue value = this.Find(key);
			if (value != null)
			{
				return value;
			}

			// Read outside the lock: another key's reader doesn't wait for this one
			TValue read = this._read(key);
			lock (this._lock)
			{
				if (this._entries.TryGetValue(key, out Entry entry) && entry.Known.TryGetTarget(out TValue first))
				{
					entry.Held = first;
					return first;
				}

				this._entries[key] = new Entry { Held = read, Known = new WeakReference<TValue>(read) };
				return read;
			}
		}

		/// <summary>
		/// Lets go of every value: one nothing else holds goes with the next collection, one still in use is given out again by Get (the
		/// settings window hidden to the tray)
		/// </summary>
		internal void Release()
		{
			lock (this._lock)
			{
				List<string> gone = new List<string>();
				foreach (KeyValuePair<string, Entry> pair in this._entries)
				{
					pair.Value.Held = null;
					if (!pair.Value.Known.TryGetTarget(out _))
					{
						gone.Add(pair.Key);
					}
				}

				foreach (string key in gone)
				{
					this._entries.Remove(key);
				}
			}
		}

		/// <summary>How many values the cache holds itself (not those only known while in use elsewhere).</summary>
		internal int HeldCount
		{
			get
			{
				lock (this._lock)
				{
					int held = 0;
					foreach (Entry entry in this._entries.Values)
					{
						held += (entry.Held != null) ? 1 : 0;
					}

					return held;
				}
			}
		}

		// The key's value held, or still in use and held again
		private TValue Find(string key)
		{
			lock (this._lock)
			{
				if (!this._entries.TryGetValue(key, out Entry entry))
				{
					return null;
				}

				if ((entry.Held == null) && entry.Known.TryGetTarget(out TValue known))
				{
					entry.Held = known;
				}

				return entry.Held;
			}
		}
	}
}
