using System;
using System.Collections.Generic;

namespace EveOPreview.Services
{
	[Flags]
	internal enum LayerRepair
	{
		None = 0,
		// HWND_TOPMOST again, without activation
		Topmost = 1,
		// The preview's own Hide and Show: what the hide-all hotkey pressed twice did, which brought the previews back
		HideShow = 2
	}

	// The decision of the look at a preview's place in the stack (see ThumbnailManager.CheckPreviewLayers): which of the
	// preview's and overlay's bits are missing, and which repair step is next. Step one is HWND_TOPMOST again; a window still
	// not right at the next look gets the preview's Hide() and Show(), and no more often than a growing wait allows, so a
	// state that cannot be healed (the preview is on another virtual desktop) neither loops nor floods the log.
	internal sealed class PreviewLayerWatch
	{
		internal readonly struct Verdict
		{
			public Verdict(string lost, LayerRepair repair, bool log)
			{
				this.Lost = lost;
				this.Repair = repair;
				this.Log = log;
			}

			// What differs from what EVE-O expects, ';'-separated; empty: all is right
			public string Lost { get; }
			public LayerRepair Repair { get; }
			// A row for the log: the first look at a state, and every repair
			public bool Log { get; }
		}

		private sealed class Entry
		{
			public int BadLooks;
			public int HideShows;
			public DateTime NextHideShow;
		}

		private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(10);
		private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(60);

		private readonly Dictionary<IntPtr, Entry> _entries = new Dictionary<IntPtr, Entry>();

		public static string LostOf(bool previewTopMost, bool overlayTopMost, bool shown, bool cloaked)
		{
			var lost = new List<string>(4);
			if (!previewTopMost)
			{
				lost.Add("preview-topmost");
			}
			if (!overlayTopMost)
			{
				lost.Add("overlay-topmost");
			}
			if (!shown)
			{
				lost.Add("not-visible");
			}
			if (cloaked)
			{
				lost.Add("cloaked");
			}
			return string.Join(";", lost);
		}

		public Verdict Judge(IntPtr id, bool previewTopMost, bool overlayTopMost, bool shown, bool cloaked, bool mayHideShow, DateTime now)
		{
			string lost = PreviewLayerWatch.LostOf(previewTopMost, overlayTopMost, shown, cloaked);
			if (lost.Length == 0)
			{
				this._entries.Remove(id);
				return new Verdict("", LayerRepair.None, false);
			}

			if (!this._entries.TryGetValue(id, out Entry entry))
			{
				entry = new Entry();
				this._entries[id] = entry;
			}
			entry.BadLooks++;

			bool topMostMissing = !previewTopMost || !overlayTopMost;
			if (entry.BadLooks == 1)
			{
				return new Verdict(lost, topMostMissing ? LayerRepair.Topmost : LayerRepair.None, true);
			}

			if (!mayHideShow || (now < entry.NextHideShow))
			{
				return new Verdict(lost, LayerRepair.None, false);
			}

			TimeSpan wait = TimeSpan.FromTicks(Math.Min(LongestWait.Ticks, FirstWait.Ticks << Math.Min(entry.HideShows, 3)));
			entry.HideShows++;
			entry.NextHideShow = now + wait;
			return new Verdict(lost, topMostMissing ? (LayerRepair.Topmost | LayerRepair.HideShow) : LayerRepair.HideShow, true);
		}

		public void Forget(IntPtr id)
		{
			this._entries.Remove(id);
		}

		// Entries of previews that are gone
		public void Prune(ICollection<IntPtr> keep)
		{
			if (this._entries.Count == 0)
			{
				return;
			}

			foreach (IntPtr id in new List<IntPtr>(this._entries.Keys))
			{
				if (!keep.Contains(id))
				{
					this._entries.Remove(id);
				}
			}
		}
	}
}
