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

	// What one look found for a preview and its overlay (EVE-O's own windows)
	internal readonly struct LayerReading
	{
		// DWM_CLOAKED_SHELL: the shell hides the windows of another virtual desktop; nothing EVE-O does changes that
		public const int CloakedByShell = 2;

		public LayerReading(bool previewTopMost, bool overlayTopMost, bool visible, int cloakedValue, bool eveInFront, bool frontKnown, bool covered, bool frontTopMost)
		{
			this.PreviewTopMost = previewTopMost;
			this.OverlayTopMost = overlayTopMost;
			this.Visible = visible;
			this.CloakedValue = cloakedValue;
			this.EveInFront = eveInFront;
			this.FrontKnown = frontKnown;
			this.Covered = covered;
			this.FrontTopMost = frontTopMost;
		}

		public bool PreviewTopMost { get; }
		public bool OverlayTopMost { get; }
		public bool Visible { get; }
		// The raw DWMWA_CLOAKED value
		public int CloakedValue { get; }
		// An EVE client or EVE-O is in front (the visible and cloaked states are judged only then)
		public bool EveInFront { get; }
		// An EVE client is in front and its place in the z-order was read
		public bool FrontKnown { get; }
		// With FrontKnown: the client in front is above the preview
		public bool Covered { get; }
		public bool FrontTopMost { get; }

		public bool HiddenByCloak => this.EveInFront && (this.CloakedValue != 0) && ((this.CloakedValue & CloakedByShell) == 0);
		public bool NotVisible => this.EveInFront && !this.Visible;
		public bool IsCovered => this.FrontKnown && this.Covered;
		public bool TopMostMissing => !this.PreviewTopMost || !this.OverlayTopMost;

		// What differs from what EVE-O expects, ';'-separated; empty: all is right
		public string Lost
		{
			get
			{
				var lost = new List<string>(5);
				if (!this.PreviewTopMost)
				{
					lost.Add("preview-topmost");
				}
				if (!this.OverlayTopMost)
				{
					lost.Add("overlay-topmost");
				}
				if (this.IsCovered)
				{
					lost.Add("covered");
				}
				if (this.NotVisible)
				{
					lost.Add("not-visible");
				}
				if (this.HiddenByCloak)
				{
					lost.Add("cloaked");
				}
				return string.Join(";", lost);
			}
		}
	}

	// The decision of the look at a preview's place in the stack (see ThumbnailManager.CheckPreviewLayers): which of the
	// preview's and overlay's states are wrong, and which repair step is next. Step one is HWND_TOPMOST again (also for a
	// preview the client in front covers); a window still not right at the next look gets the preview's Hide() and Show(), and
	// no more often than a growing wait allows, so a state that cannot be healed neither loops nor floods the log. A look that
	// may not hide and show (a switch, the pointer on the preview) repeats the topmost step at each look, but logs a row only
	// when the state differs from the preview's last logged row.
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

			public string Lost { get; }
			public LayerRepair Repair { get; }
			// A row for the log: the first look at a state, and every repair
			public bool Log { get; }
		}

		private sealed class Entry
		{
			public int BadLooks;
			public int HideShows;
			public bool PostponedLogged;
			public DateTime NextHideShow;
			// The lost states of the last verdict that asked for a row
			public string LastLoggedLost;
		}

		private static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(10);
		private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(60);

		private readonly Dictionary<IntPtr, Entry> _entries = new Dictionary<IntPtr, Entry>();

		// mayHideShow: false at a switch and while the pointer is on the preview. mayRepair: false while a preview is zoomed on
		// hover (another preview's repair would cover it): the state is logged once and the repair waits for the hover to end
		public Verdict Judge(IntPtr id, LayerReading reading, bool mayHideShow, bool mayRepair, DateTime now)
		{
			string lost = reading.Lost;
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

			if (!mayRepair)
			{
				bool first = !entry.PostponedLogged;
				entry.PostponedLogged = true;
				return PreviewLayerWatch.Decide(entry, lost, LayerRepair.None, first);
			}

			entry.BadLooks++;

			bool topMostStep = reading.TopMostMissing || reading.IsCovered;
			if (entry.BadLooks == 1)
			{
				return PreviewLayerWatch.Decide(entry, lost, topMostStep ? LayerRepair.Topmost : LayerRepair.None, true);
			}

			if (!mayHideShow)
			{
				// A switch (or the pointer on the preview): the topmost step again if it applies, never Hide and Show; a row only
				// for a state that differs from the last row, so a state that stays wrong is not logged at every switch
				return PreviewLayerWatch.Decide(entry, lost, topMostStep ? LayerRepair.Topmost : LayerRepair.None, lost != entry.LastLoggedLost);
			}

			if (now < entry.NextHideShow)
			{
				return new Verdict(lost, LayerRepair.None, false);
			}

			TimeSpan wait = TimeSpan.FromTicks(Math.Min(LongestWait.Ticks, FirstWait.Ticks << Math.Min(entry.HideShows, 3)));
			entry.HideShows++;
			entry.NextHideShow = now + wait;
			return PreviewLayerWatch.Decide(entry, lost, topMostStep ? (LayerRepair.Topmost | LayerRepair.HideShow) : LayerRepair.HideShow, true);
		}

		private static Verdict Decide(Entry entry, string lost, LayerRepair repair, bool log)
		{
			if (log)
			{
				entry.LastLoggedLost = lost;
			}
			return new Verdict(lost, repair, log);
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
