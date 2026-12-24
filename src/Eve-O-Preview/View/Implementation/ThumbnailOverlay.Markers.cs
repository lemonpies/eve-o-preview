using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.View.Implementation;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// What the preview needs of the settings to paint the markers: the row's place and size (GameLogIconPlace or GameLogIconAnchor,
	// GameLogIconSizePercent), how many symbols it shows at once (GameLogMaxSimultaneousSymbols while GameLogLimitSimultaneousSymbols is
	// ticked, else all of them: ThumbnailLimits.SymbolCapOf), and the Status markers tab's looks
	// (StatusLooks: each marker's symbol and its colour, its bleed, the one priority order); a style given none has a fresh profile's
	public readonly struct MarkerStyle : IEquatable<MarkerStyle>
	{
		private readonly StatusLooks _looks;
		private readonly int _maxSymbols;
		// The markers whose symbol the character refuses, one bit per kind (SymbolBit)
		private readonly ulong _refusedSymbols;

		public MarkerStyle(PartPlace place, int sizePercent, StatusLooks looks = null, int maxSymbols = ThumbnailLimits.GameLogMaxSymbolsMax, bool pulseSymbol = false, ulong refusedSymbols = 0)
		{
			this._refusedSymbols = refusedSymbols;
			this.Place = place;
			this.PulseSymbol = pulseSymbol;
			this.SizePercent = sizePercent;
			this._looks = looks;
			this._maxSymbols = maxSymbols;
		}

		// The row at one of the nine anchors
		public MarkerStyle(ZoomAnchor anchor, int sizePercent, StatusLooks looks = null, int maxSymbols = ThumbnailLimits.GameLogMaxSymbolsMax, bool pulseSymbol = false)
			: this(PartPlace.FromAnchor(anchor), sizePercent, looks, maxSymbols, pulseSymbol)
		{
		}

		public PartPlace Place { get; }
		public int SizePercent { get; }
		// Whether a status symbol pulses (GameLogStatusSymbolPulse): it dims and returns at its full size until it has faded away
		public bool PulseSymbol { get; }
		// The most symbols the row shows, the most urgent first: held to the setting's range, the struct's default one as many as there are statuses
		public int MaxSymbols => (this._maxSymbols < ThumbnailLimits.GameLogMaxSymbolsMin) ? ThumbnailLimits.GameLogMaxSymbolsMax
			: Math.Min(this._maxSymbols, ThumbnailLimits.GameLogMaxSymbolsMax);
		// Never null: a fresh profile's for a style made without them, the struct's default one included
		public StatusLooks Looks => this._looks ?? StatusLooks.Default;

		public static ulong SymbolBit(GameLogMarkerKind kind) => 1UL << (int)kind;

		public bool IsSymbolRefused(GameLogMarkerKind kind) => (this._refusedSymbols & MarkerStyle.SymbolBit(kind)) != 0;

		// Whether a marker's symbol is drawn: the looks' Symbol box, unless the character refuses it
		public bool ShowsSymbol(GameLogMarkerKind kind) => this.Looks.ShowsSymbol(kind) && !this.IsSymbolRefused(kind);

		public bool Equals(MarkerStyle other)
		{
			return (this.Place == other.Place) && (this.SizePercent == other.SizePercent) && (this.MaxSymbols == other.MaxSymbols) && (this.PulseSymbol == other.PulseSymbol)
				&& (this._refusedSymbols == other._refusedSymbols) && this.Looks.Equals(other.Looks);
		}

		public override bool Equals(object obj)
		{
			return (obj is MarkerStyle other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(this.Place, this.SizePercent, this.MaxSymbols, this.PulseSymbol, this._refusedSymbols, this.Looks);
		}
	}

	// The game log markers on the overlay (game-log design, section 4): the icon row. A marker whose status's
	// Symbol box is unticked is in the slots for its bleed alone (StatusLooks.ShowsSymbol); the icons stand in the one priority order
	public partial class ThumbnailOverlay
	{
		private readonly struct MarkerSlot
		{
			public MarkerSlot(GameLogMarkerKind kind, TimeSpan life, DateTime end)
			{
				this.Kind = kind;
				this.Life = life;
				this.End = end;
				this.IsEnding = false;
				this.EndedAt = default(DateTime);
			}

			private MarkerSlot(GameLogMarkerKind kind, TimeSpan life, DateTime endedAt, bool ending)
			{
				this.Kind = kind;
				this.Life = life;
				// DateTime.MinValue so LiveBleedSlot (slot.End <= now) never treats an ending icon as an active bleed,
				// even if the clock steps backward
				this.End = DateTime.MinValue;
				this.IsEnding = ending;
				this.EndedAt = endedAt;
			}

			public GameLogMarkerKind Kind { get; }
			public TimeSpan Life { get; }
			public DateTime End { get; }
			public bool IsEnding { get; }
			public DateTime EndedAt { get; }

			public DateTime RemoveAt => this.EndedAt + ThumbnailOverlay.LingerOf(this.Kind) + ThumbnailOverlay.FadeTimeOf(this.Kind);

			public MarkerSlot AsEnding(DateTime endedAt)
			{
				return new MarkerSlot(this.Kind, this.Life, endedAt, true);
			}
		}

		// A restart of a marker's timer moves its end by more than this; less is the hub's list arriving again
		private static readonly TimeSpan MarkerEndTolerance = TimeSpan.FromSeconds(1);

		// How long the cycle group mark's marker lasts: it has no end of its own, it stays while its preview is left out of its cycle group
		private static readonly TimeSpan CycleGroupLife = TimeSpan.FromDays(3650);

		// Every marker the hub handed, which the bleed chooses from, and those of them that have an icon on the row
		private MarkerSlot[] _markerSlots = new MarkerSlot[0];
		private MarkerSlot[] _iconSlots = new MarkerSlot[0];
		private MarkerStyle _markerStyle;
		// The list the game log last handed, and when: the cycle group mark joins or leaves the row without the game log handing it again
		private IReadOnlyList<GameLogMarker> _handedMarkers = new GameLogMarker[0];
		private DateTime _handedAt;
		// The palette the icons and the ISK counter's box were last known in (Ui.CurrentPalette): a different one repaints them
		private UiPalette _markerPalette = Ui.CurrentPalette;

		// The one clock of the overlay: what its marks fade and end by, the markers'. SteadyClock.Now (one that only moves forward) unless a
		// test sets its own. A marker's age is the hub's, which passes the time left: this only paces it from there
		public Func<DateTime> Clock { get; set; } = () => SteadyClock.Now;

		// The kinds that have an icon on the row now, most urgent first
		public IReadOnlyList<GameLogMarkerKind> PaintedMarkers
		{
			get
			{
				List<GameLogMarkerKind> kinds = new List<GameLogMarkerKind>();
				int shown = this.GetMarkerRow().Icons.Count;
				MarkerSlot[] slots = this.RowSlots();
				for (int i = 0; i < shown; i++)
				{
					kinds.Add(slots[i].Kind);
				}

				return kinds;
			}
		}

		// The hub's list, most urgent first. A marker with no time left is not shown; an icon-row symbol that leaves the list
		// enters the ending state (its kind's linger, then its fade) at its current row position while a bleed ends by its kind (EndBleed).
		// The call paints again only when the list changed (a kind came, ended, went, a timer was restarted, or the style differs)
		public void SetMarkers(IReadOnlyList<GameLogMarker> markers, MarkerStyle style)
		{
			if (this.IsDisposed || this.Disposing)
			{
				this.ClearMarkers();
				return;
			}

			DateTime now = this.Clock();
			this._handedMarkers = markers ?? new GameLogMarker[0];
			this._handedAt = now;
			List<MarkerSlot> incomingBleedOnly = new List<MarkerSlot>();
			List<MarkerSlot> incomingIcons = new List<MarkerSlot>();
			HashSet<GameLogMarkerKind> incomingKinds = new HashSet<GameLogMarkerKind>();
			// With Status markers off the game log's markers are not the overlay's: the row holds the cycle group mark alone
			IEnumerable<GameLogMarker> given = this._statusEvents ? this._handedMarkers : new GameLogMarker[0];
			if (this._showCycleGroupIndicator)
			{
				given = given.Concat(new[] { new GameLogMarker(GameLogMarkerKind.CycleGroup, ThumbnailOverlay.CycleGroupLife, ThumbnailOverlay.CycleGroupLife) });
			}

			foreach (GameLogMarker marker in given)
			{
				if (marker.Remaining > TimeSpan.Zero)
				{
					MarkerSlot slot = new MarkerSlot(marker.Kind, marker.Life, now + marker.Remaining);
					incomingKinds.Add(marker.Kind);
					if (!style.ShowsSymbol(marker.Kind))
					{
						incomingBleedOnly.Add(slot);
					}
					else
					{
						incomingIcons.Add(slot);
					}
				}
			}

			// Keep missing icon slots as ending in their prior row places so other icons do not jump while they linger and fade
			List<(int Index, MarkerSlot Slot)> endingIcons = new List<(int, MarkerSlot)>();
			MarkerSlot[] previousIcons = this._iconSlots;
			for (int i = 0; i < previousIcons.Length; i++)
			{
				MarkerSlot previous = previousIcons[i];
				// A symbol refused while it shows lingers and fades like one that ended; its marker stays for the bleed
				if (incomingKinds.Contains(previous.Kind) && !style.IsSymbolRefused(previous.Kind))
				{
					continue;
				}

				// The cycle group mark goes at once: no linger and no fade once the preview is back in the cycle
				if (previous.Kind == GameLogMarkerKind.CycleGroup)
				{
					continue;
				}

				// A fleet warp a bubble held never took off: beside Failed warp its marker goes at once
				if (ThumbnailOverlay.IsFleetMove(previous.Kind) && incomingKinds.Contains(GameLogMarkerKind.DidntWarp))
				{
					continue;
				}

				MarkerSlot ending;
				if (previous.IsEnding)
				{
					ending = previous;
				}
				else
				{
					DateTime endedAt = (previous.End <= now) ? previous.End : now;
					ending = previous.AsEnding(endedAt);
				}

				if (now < ending.RemoveAt)
				{
					endingIcons.Add((i, ending));
				}
			}

			// the player's one priority order, the most urgent first, for the icons as for the bleed
			incomingIcons.Sort((x, y) => style.Looks.RankOf(x.Kind).CompareTo(style.Looks.RankOf(y.Kind)));
			List<MarkerSlot> mergedIcons = new List<MarkerSlot>(incomingIcons);
			foreach ((int index, MarkerSlot slot) in endingIcons)
			{
				int place = (index < mergedIcons.Count) ? index : mergedIcons.Count;
				mergedIcons.Insert(place, slot);
			}

			List<MarkerSlot> slots = new List<MarkerSlot>(incomingBleedOnly.Count + mergedIcons.Count);
			slots.AddRange(incomingBleedOnly);
			slots.AddRange(mergedIcons);

			bool changed = !ThumbnailOverlay.SameMarkers(this._markerSlots, slots) || ((slots.Count > 0) && !style.Equals(this._markerStyle));
			MarkerSlot? bleed = this.LiveBleedSlot(DateTime.MinValue);
			this._markerStyle = style;
			this.TakeSlots(slots.ToArray());
			this.EndBleed(bleed, now);

			this.UpdateMarkerFadeSubscription();
			if (changed)
			{
				this.PaintVersion++;
			}
		}

		// The game log's last list again, each clocked marker with the time that went since it was handed taken off, so that giving it again
		// moves no end; the until-focus markers' times are the preview's own and go as handed
		private void SetMarkersAgain(MarkerStyle style)
		{
			TimeSpan gone = this.Clock() - this._handedAt;
			List<GameLogMarker> aged = new List<GameLogMarker>(this._handedMarkers.Count);
			foreach (GameLogMarker marker in this._handedMarkers)
			{
				aged.Add(((gone <= TimeSpan.Zero) || marker.UntilFocus) ? marker : new GameLogMarker(marker.Kind, marker.Life, marker.Remaining - gone, false, marker.Serial));
			}

			this.SetMarkers(aged, style);
		}

		// Removes every marker at once with no linger or fade (when the client closes)
		public void ClearMarkers()
		{
			this._handedMarkers = new GameLogMarker[0];
			bool hadAnything = this._markerSlots.Length > 0;
			this._endingBleed = null;
			this.TakeSlots(new MarkerSlot[0]);
			this.UpdateMarkerFadeSubscription();
			if (hadAnything)
			{
				this.PaintVersion++;
			}
		}

		// An icon past its end enters its linger and fade by itself, and leaves once the fade finishes, without waiting for the hub's
		// next list: the view asks at every refresh, a paint and the fade timer do too. The same ask notices a change of the settings
		// window's theme: the boxes are painted again in the new palette
		public void DropEndedMarkers()
		{
			UiPalette palette = Ui.CurrentPalette;
			if (!ReferenceEquals(palette, this._markerPalette))
			{
				this._markerPalette = palette;
				if ((this._markerSlots.Length > 0) || (this._iskText.Length > 0))
				{
					this.PaintVersion++;
				}
			}

			// No icon and no ending bleed, no clock to read: this runs at every refresh of every preview
			MarkerSlot[] slots = this._markerSlots;
			if ((slots.Length == 0) && !this._endingBleed.HasValue)
			{
				this.UpdateMarkerFadeSubscription();
				return;
			}

			DateTime now = this.Clock();
			this.DropEndedBleed(now);
			bool changed = false;

			List<MarkerSlot> left = null;
			for (int i = 0; i < slots.Length; i++)
			{
				MarkerSlot slot = slots[i];
				if (slot.IsEnding)
				{
					if (now >= slot.RemoveAt)
					{
						if (left == null)
						{
							left = ThumbnailOverlay.CopyPrefix(slots, i);
						}

						changed = true;
						continue;
					}

					left?.Add(slot);
					continue;
				}

				if (slot.End > now)
				{
					left?.Add(slot);
					continue;
				}

				if (left == null)
				{
					left = ThumbnailOverlay.CopyPrefix(slots, i);
				}

				changed = true;
				if (this._markerStyle.ShowsSymbol(slot.Kind))
				{
					MarkerSlot ending = slot.AsEnding(slot.End);
					if (now < ending.RemoveAt)
					{
						left.Add(ending);
					}
				}
			}

			if (changed)
			{
				if (left != null)
				{
					MarkerSlot? bleed = this.LiveBleedSlot(DateTime.MinValue);
					this.TakeSlots(left.ToArray());
					this.EndBleed(bleed, now);
				}

				this.PaintVersion++;
			}

			this.UpdateMarkerFadeSubscription();
		}

		private static List<MarkerSlot> CopyPrefix(MarkerSlot[] slots, int count)
		{
			List<MarkerSlot> prefix = new List<MarkerSlot>(slots.Length);
			for (int i = 0; i < count; i++)
			{
				prefix.Add(slots[i]);
			}

			return prefix;
		}

		private void TakeSlots(MarkerSlot[] slots)
		{
			this._markerSlots = slots;
			MarkerSlot[] icons = Array.FindAll(slots, slot => this._markerStyle.ShowsSymbol(slot.Kind) || (slot.IsEnding && this._markerStyle.IsSymbolRefused(slot.Kind)));

			// Over the cap the live symbols take the places first and the lingering and fading ones the rest (they keep their row places otherwise),
			// so a live status is never hidden behind one that is going
			if (icons.Length > this._markerStyle.MaxSymbols)
			{
				icons = icons.Where(slot => !slot.IsEnding).Concat(icons.Where(slot => slot.IsEnding)).ToArray();
			}

			this._iconSlots = icons;
		}

		private static bool SameMarkers(MarkerSlot[] old, List<MarkerSlot> slots)
		{
			if (old.Length != slots.Count)
			{
				return false;
			}

			for (int i = 0; i < old.Length; i++)
			{
				if ((old[i].Kind != slots[i].Kind) || (old[i].IsEnding != slots[i].IsEnding))
				{
					return false;
				}

				// The cycle group mark's end only stands for "while the preview is left out": a new one is no change
				if ((old[i].Kind == GameLogMarkerKind.CycleGroup) && !old[i].IsEnding)
				{
					continue;
				}

				if (old[i].IsEnding)
				{
					if (old[i].EndedAt != slots[i].EndedAt)
					{
						return false;
					}

					continue;
				}

				TimeSpan moved = (slots[i].End - old[i].End).Duration();
				if ((old[i].Life != slots[i].Life) || (moved > MarkerEndTolerance))
				{
					return false;
				}
			}

			return true;
		}

		// The symbols the row is given: the most urgent ones up to the style's most (GameLogMaxSimultaneousSymbols); the others are left out
		// of the row altogether, with no "+N" cell for them
		private int RowSymbolCount => Math.Min(this._iconSlots.Length, this._markerStyle.MaxSymbols);

		// How many of those are not ending
		private int LiveRowSymbolCount
		{
			get
			{
				// No LINQ: every paint and fade tick asks
				int live = 0;
				int count = this.RowSymbolCount;
				for (int i = 0; i < count; i++)
				{
					if (!this._iconSlots[i].IsEnding)
					{
						live++;
					}
				}

				return live;
			}
		}

		// The row's symbols in the order of the plan's cells: as they stand, or the live ones first where the row has no room for all
		private MarkerSlot[] RowSlots()
		{
			if (!this.MarkerLayout().LiveFirst)
			{
				return this._iconSlots;
			}

			MarkerSlot[] row = this._iconSlots.Take(this.RowSymbolCount).ToArray();
			return row.Where(slot => !slot.IsEnding).Concat(row.Where(slot => slot.IsEnding)).ToArray();
		}

		// The row stands where the player put it, off the nine anchors
		private bool MarkerRowIsFree => !this._markerStyle.Place.Clamp().TryAsAnchor(out ZoomAnchor _);

		private void ShowMarkers(PaintEventArgs e)
		{
			this.DropEndedMarkers();
			OverlayLayout.IconRowPlan row = this.GetMarkerRow();
			DateTime now = this.Clock();
			UiPalette palette = Ui.CurrentPalette;
			Color fadeTarget = this.TransparencyKey;
			MarkerSlot[] slots = this.RowSlots();
			for (int i = 0; i < row.Icons.Count; i++)
			{
				// A repaint's area the symbol doesn't meet leaves it out, as every other part (OverlayAreaPictureBox_Paint)
				if (!Rectangle.Inflate(row.Icons[i], 1, 1).IntersectsWith(e.ClipRectangle))
				{
					continue;
				}

				MarkerSlot slot = slots[i];
				double fade = this.SymbolFadeOf(slot, now);
				if (row.AsDots)
				{
					MarkerIcon.DrawDot(e.Graphics, row.Icons[i], this._markerStyle.Looks.SymbolColour(slot.Kind), fade, fadeTarget);
				}
				else
				{
					MarkerIcon.Draw(e.Graphics, slot.Kind, row.Icons[i], this._markerStyle.Looks.SymbolColour(slot.Kind), fade, fadeTarget);
				}
			}

			// "+N" stands for live symbols only (OverlayLayout.IconRowLiveFirst), so it never fades
			if (row.HasMore)
			{
				MarkerIcon.DrawMore(e.Graphics, row.More, row.Hidden, palette);
			}
		}
	}
}
