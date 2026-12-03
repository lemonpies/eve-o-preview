using EveOPreview.Configuration;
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
	// What the preview needs of the settings to paint the markers: the row's anchor and size (GameLogIconAnchor, GameLogIconSizePercent), the
	// border's colour and width, and whether the top status effect also tints the preview (GameLogStatusBleed, on by default).
	// AggressionColour was Under fire's border colour; no border uses it by design, and it stays only while a test outside that task's paths
	// (OverlayBleedLookTests) builds the style with it. by design it also carries each status effect's own reach, strength and colour of the
	// bleed (BleedLooks); a style given none paints every effect in its default look. by design it carries the player's order of the bleeds
	// (GameLogStatusEffectOrder, BleedOrder); a style given none has the default order
	public readonly struct MarkerStyle : IEquatable<MarkerStyle>
	{
		private readonly BleedLooks _bleedLooks;
		private readonly IReadOnlyList<GameLogMarkerKind> _effectOrder;

		public MarkerStyle(ZoomAnchor anchor, int sizePercent, Color decloakColour, Color aggressionColour, int borderWidth, bool statusBleed = false, BleedLooks bleedLooks = null,
			IReadOnlyList<GameLogMarkerKind> effectOrder = null)
		{
			this.Anchor = anchor;
			this.SizePercent = sizePercent;
			this.DecloakColour = decloakColour;
			this.AggressionColour = aggressionColour;
			this.BorderWidth = borderWidth;
			this.StatusBleed = statusBleed;
			this._bleedLooks = bleedLooks;
			// Held to BleedOrder's rule, so the order always has the seven kinds once
			this._effectOrder = (effectOrder == null) ? null : BleedOrder.KindsOf(effectOrder.Select(kind => kind.ToString()));
		}

		public ZoomAnchor Anchor { get; }
		public int SizePercent { get; }
		public Color DecloakColour { get; }
		public Color AggressionColour { get; }
		public int BorderWidth { get; }
		public bool StatusBleed { get; }
		// Never null: the default looks for a style made without them, the struct's default one included
		public BleedLooks BleedLooks => this._bleedLooks ?? BleedLooks.Default;
		// The seven kinds with a bleed, first the one whose bleed shows over the others'; never null
		public IReadOnlyList<GameLogMarkerKind> EffectOrder => this._effectOrder ?? BleedOrder.DefaultKinds;

		public bool Equals(MarkerStyle other)
		{
			return (this.Anchor == other.Anchor) && (this.SizePercent == other.SizePercent) && (this.DecloakColour == other.DecloakColour)
				&& (this.AggressionColour == other.AggressionColour) && (this.BorderWidth == other.BorderWidth) && (this.StatusBleed == other.StatusBleed)
				&& this.BleedLooks.Equals(other.BleedLooks) && this.EffectOrder.SequenceEqual(other.EffectOrder);
		}

		public override bool Equals(object obj)
		{
			return (obj is MarkerStyle other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			// The order by its first kind: two equal styles have the same, as Equals compares the whole order
			return HashCode.Combine(this.Anchor, this.SizePercent, this.DecloakColour, this.AggressionColour, this.BorderWidth, this.StatusBleed, this.BleedLooks, this.EffectOrder[0]);
		}
	}

	// The game log markers on the overlay (game-log design, section 4): the icon row and the border of Decloak. Under fire and the Decloak
	// effect are in the slots for the bleed alone: they have no icon (GameLogMarker.IsBleedOnlyKind) and no border
	public partial class ThumbnailOverlay
	{
		// Whether a border is painted now: the game log markers' (UpdateMarkerBorder), or none
		public enum BorderOwner
		{
			None,
			Marker
		}

		private readonly struct MarkerSlot
		{
			public MarkerSlot(GameLogMarkerKind kind, TimeSpan life, DateTime end)
			{
				this.Kind = kind;
				this.Life = life;
				this.End = end;
				this.IsEnding = false;
				this.EndedAt = default(DateTime);
				this.FrozenRing = 0.0;
			}

			private MarkerSlot(GameLogMarkerKind kind, TimeSpan life, DateTime endedAt, double frozenRing)
			{
				this.Kind = kind;
				this.Life = life;
				// DateTime.MinValue so TopBleedSlot (slot.End <= now) never treats an ending icon as an active bleed,
				// even if the clock steps backward
				this.End = DateTime.MinValue;
				this.IsEnding = true;
				this.EndedAt = endedAt;
				this.FrozenRing = frozenRing;
			}

			public GameLogMarkerKind Kind { get; }
			public TimeSpan Life { get; }
			public DateTime End { get; }
			public bool IsEnding { get; }
			public DateTime EndedAt { get; }
			public double FrozenRing { get; }

			public DateTime RemoveAt => this.EndedAt + ThumbnailOverlay.MarkerLingerDuration + ThumbnailOverlay.MarkerFadeDuration;

			public MarkerSlot AsEnding(DateTime endedAt, double frozenRing)
			{
				return new MarkerSlot(this.Kind, this.Life, endedAt, frozenRing);
			}
		}

		// A restart of a marker's timer moves its end by more than this; less is the hub's list arriving again
		private static readonly TimeSpan MarkerEndTolerance = TimeSpan.FromSeconds(1);

		// The cycle group X as it is painted (ShowCycleGroupIndicator)
		private const int CycleGroupIndicatorSize = 40;

		// Every marker the hub handed, which the bleed chooses from, and those of them that have an icon on the row
		private MarkerSlot[] _markerSlots = new MarkerSlot[0];
		private MarkerSlot[] _iconSlots = new MarkerSlot[0];
		private MarkerStyle _markerStyle;
		// The palette the icons and the ISK counter's box were last known in (Ui.CurrentPalette): a different one repaints them
		private UiPalette _markerPalette = Ui.CurrentPalette;
		private bool _markerBorderOn;
		private Color _markerBorderColour = Color.White;
		private int _markerBorderWidth = 6;
		private DateTime _markerBorderStart;
		private DateTime _markerBorderEnd;
		private int _markerBorderRank = GameLogRanking.Unranked;

		// The one clock of the overlay: what its marks fade and end by, the markers' and their border's. DateTime.Now unless a test
		// sets its own. A marker's age is the hub's, which passes the time left: this only paces it from there
		public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

		public BorderOwner ActiveBorder => this._markerBorderOn ? BorderOwner.Marker : BorderOwner.None;

		public Color ActiveBorderColour => (this.ActiveBorder == BorderOwner.Marker) ? this._markerBorderColour : Color.Empty;

		// The kinds that have an icon on the row now, most urgent first
		public IReadOnlyList<GameLogMarkerKind> PaintedMarkers
		{
			get
			{
				List<GameLogMarkerKind> kinds = new List<GameLogMarkerKind>();
				if (!this._statusEvents)
				{
					return kinds;
				}

				int shown = this.GetMarkerRow().Icons.Count;
				for (int i = 0; i < shown; i++)
				{
					kinds.Add(this._iconSlots[i].Kind);
				}

				return kinds;
			}
		}

		private bool HasMarkerRing
		{
			get
			{
				foreach (MarkerSlot slot in this._iconSlots)
				{
					if (!slot.IsEnding && (slot.Kind == GameLogMarkerKind.Aggression))
					{
						return true;
					}
				}

				return false;
			}
		}

		// The hub's list, most urgent first. A marker with no time left is not shown; an icon-row symbol that leaves the list
		// enters the ending state (3 s linger, 2 s shrink and fade) at its current row position while bleed-only markers end at once.
		// The call paints again only when the list changed (a kind came, ended, went, a timer was restarted, or the style differs)
		public void SetMarkers(IReadOnlyList<GameLogMarker> markers, MarkerStyle style)
		{
			if (this.IsDisposed || this.Disposing)
			{
				this.ClearMarkers();
				return;
			}

			DateTime now = this.Clock();
			List<MarkerSlot> incomingBleedOnly = new List<MarkerSlot>();
			List<MarkerSlot> incomingIcons = new List<MarkerSlot>();
			HashSet<GameLogMarkerKind> incomingKinds = new HashSet<GameLogMarkerKind>();
			if (markers != null)
			{
				foreach (GameLogMarker marker in markers)
				{
					if (marker.Remaining > TimeSpan.Zero)
					{
						MarkerSlot slot = new MarkerSlot(marker.Kind, marker.Life, now + marker.Remaining);
						incomingKinds.Add(marker.Kind);
						if (GameLogMarker.IsBleedOnlyKind(marker.Kind))
						{
							incomingBleedOnly.Add(slot);
						}
						else
						{
							incomingIcons.Add(slot);
						}
					}
				}
			}

			// Keep missing icon slots as ending in their prior row places so other icons do not jump while they linger and fade
			List<(int Index, MarkerSlot Slot)> endingIcons = new List<(int, MarkerSlot)>();
			MarkerSlot[] previousIcons = this._iconSlots;
			for (int i = 0; i < previousIcons.Length; i++)
			{
				MarkerSlot previous = previousIcons[i];
				if (incomingKinds.Contains(previous.Kind))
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
					double frozenRing = (previous.Life > TimeSpan.Zero)
						? Math.Max(0.0, Math.Min(1.0, (previous.End - now).TotalSeconds / previous.Life.TotalSeconds))
						: 0.0;
					ending = previous.AsEnding(endedAt, frozenRing);
				}

				if (now < ending.RemoveAt)
				{
					endingIcons.Add((i, ending));
				}
			}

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
			this.TakeSlots(slots.ToArray());
			this._markerStyle = style;
			if (this.UpdateMarkerBorder(markers, style, now))
			{
				changed = true;
			}

			this.UpdateMarkerFadeSubscription();
			if (changed)
			{
				this.PaintVersion++;
			}
		}

		// Removes every marker and the marker border at once with no linger or fade (when the client closes)
		public void ClearMarkers()
		{
			bool hadAnything = (this._markerSlots.Length > 0) || this._markerBorderOn;
			this.TakeSlots(new MarkerSlot[0]);
			this._markerBorderOn = false;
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

			// No icon, no clock to read: this runs at every refresh of every preview
			MarkerSlot[] slots = this._markerSlots;
			if (slots.Length == 0)
			{
				this.UpdateMarkerFadeSubscription();
				return;
			}

			DateTime now = this.Clock();
			bool changed = false;
			if (this._markerBorderOn && (now >= this._markerBorderEnd))
			{
				this._markerBorderOn = false;
				changed = true;
			}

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
				if (!GameLogMarker.IsBleedOnlyKind(slot.Kind))
				{
					MarkerSlot ending = slot.AsEnding(slot.End, 0.0);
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
					this.TakeSlots(left.ToArray());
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
			this._iconSlots = Array.FindAll(slots, slot => !GameLogMarker.IsBleedOnlyKind(slot.Kind));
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

		// The most urgent marker that asks for the border sets it; true when what is painted changed
		private bool UpdateMarkerBorder(IReadOnlyList<GameLogMarker> markers, MarkerStyle style, DateTime now)
		{
			bool found = false;
			GameLogMarker best = default(GameLogMarker);
			if (markers != null)
			{
				foreach (GameLogMarker marker in markers)
				{
					if (marker.WantsBorder && (marker.Remaining > TimeSpan.Zero) && (!found || (GameLogRanking.OfMarker(marker.Kind) < GameLogRanking.OfMarker(best.Kind))))
					{
						found = true;
						best = marker;
					}
				}
			}

			if (!found)
			{
				bool was = this._markerBorderOn;
				this._markerBorderOn = false;
				return was;
			}

			Color colour = style.DecloakColour;
			DateTime end = now + best.Remaining;
			TimeSpan life = (best.Life > best.Remaining) ? best.Life : best.Remaining;
			int rank = GameLogRanking.OfMarker(best.Kind);
			bool different = !this._markerBorderOn || (this._markerBorderColour != colour) || (this._markerBorderWidth != style.BorderWidth)
				|| (this._markerBorderRank != rank) || ((end - this._markerBorderEnd).Duration() > MarkerEndTolerance);
			this._markerBorderOn = true;
			this._markerBorderColour = colour;
			this._markerBorderWidth = style.BorderWidth;
			this._markerBorderRank = rank;
			this._markerBorderEnd = end;
			this._markerBorderStart = end - life;
			return different;
		}

		// Where the row sits now and what it holds: the layout (OverlayLayout.IconRow) with the labels as they are painted, and the
		// cycle group X and the ISK counter's text, which a row in their corner would paint over
		public OverlayLayout.IconRowPlan GetMarkerRow()
		{
			PaintedParts parts = this.GetPaintedParts();
			List<Rectangle> labels = this.LabelRectangles(parts);
			Rectangle isk = this.GetIskTextBox();
			if (isk.Width > 0)
			{
				labels.Add(isk);
			}

			return OverlayLayout.IconRow(this._markerStyle.Anchor, this._iconSlots.Length, this.ClientSize.Width, this.ClientSize.Height,
				this._showBorderWidth, this._markerStyle.SizePercent, labels);
		}

		// What the labels and the cycle group X cover as they are painted: what the icon row and the ISK text keep off
		private List<Rectangle> LabelRectangles(PaintedParts parts)
		{
			List<Rectangle> labels = new List<Rectangle>();
			ThumbnailOverlay.AddLabelRectangle(labels, parts.HasFlag(PaintedParts.ClientLabel), this.ClientLabel);
			ThumbnailOverlay.AddLabelRectangle(labels, parts.HasFlag(PaintedParts.SystemName), this.SystemNameLabel);
			ThumbnailOverlay.AddLabelRectangle(labels, parts.HasFlag(PaintedParts.OverlayLabel), this.OverlayLabel);
			if (parts.HasFlag(PaintedParts.CycleGroup))
			{
				Point indicator = OverlayLayout.CycleGroupIndicator(this._showCycleGroupAnchor, this._showCycleGroupBorderWidth, this.ClientSize.Width, this.ClientSize.Height);
				labels.Add(new Rectangle(indicator.X, indicator.Y, ThumbnailOverlay.CycleGroupIndicatorSize, ThumbnailOverlay.CycleGroupIndicatorSize));
			}

			return labels;
		}

		// What a label covers, with the outline round its text
		private static void AddLabelRectangle(List<Rectangle> labels, bool painted, BorderLabel label)
		{
			if (!painted || (label.Text == string.Empty))
			{
				return;
			}

			Rectangle covered = new Rectangle(label.Left, label.Top, label.Width, label.Height);
			covered.Inflate(label.BorderSize, label.BorderSize);
			labels.Add(covered);
		}

		private void ShowMarkers(PaintEventArgs e)
		{
			this.DropEndedMarkers();
			OverlayLayout.IconRowPlan row = this.GetMarkerRow();
			DateTime now = this.Clock();
			UiPalette palette = Ui.CurrentPalette;
			Color fadeTarget = this.TransparencyKey;
			for (int i = 0; i < row.Icons.Count; i++)
			{
				MarkerSlot slot = this._iconSlots[i];
				double fade = slot.IsEnding ? ThumbnailOverlay.FadeOf(slot.EndedAt, now) : 0.0;
				if (row.AsDots)
				{
					MarkerIcon.DrawDot(e.Graphics, row.Icons[i], slot.Kind, palette, fade, fadeTarget);
				}
				else
				{
					double ring = slot.IsEnding
						? slot.FrozenRing
						: ((slot.Life > TimeSpan.Zero) ? (slot.End - now).TotalSeconds / slot.Life.TotalSeconds : 0.0);
					MarkerIcon.Draw(e.Graphics, slot.Kind, row.Icons[i], palette, ring, fade, fadeTarget);
				}
			}

			if (row.HasMore)
			{
				double moreFade = 1.0;
				for (int i = row.Icons.Count; i < this._iconSlots.Length; i++)
				{
					MarkerSlot slot = this._iconSlots[i];
					double slotFade = slot.IsEnding ? ThumbnailOverlay.FadeOf(slot.EndedAt, now) : 0.0;
					if (slotFade < moreFade)
					{
						moreFade = slotFade;
					}
				}

				MarkerIcon.DrawMore(e.Graphics, row.More, row.Hidden, palette, moreFade, fadeTarget);
			}
		}
	}
}
