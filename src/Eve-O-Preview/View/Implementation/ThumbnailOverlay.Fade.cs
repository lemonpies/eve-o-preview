using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Services;

namespace EveOPreview.View
{
	// What the marker fade timer drives: each ThumbnailOverlay with an ending or pulsing status event symbol
	internal interface IMarkerFaded
	{
		void OnMarkerFadeTick();
	}

	// The one shared WinForms timer for fading and pulsing status symbols across all previews, following BleedGlowPulse: it runs
	// only while at least one overlay has an ending icon slot or a pulsing active one, and stops as soon as the last overlay leaves.
	// Thread-static so the UI thread shares one timer across every preview, while parallel test threads each own theirs
	internal sealed class MarkerFadeTimer
	{
		// About 10 repaints a second over the 4 s fade and the 1.4 s pulse (the view's 500 ms refresh is too coarse)
		public const int TickMilliseconds = 100;

		[ThreadStatic]
		private static MarkerFadeTimer _shared;

		public static MarkerFadeTimer Shared => MarkerFadeTimer._shared ?? (MarkerFadeTimer._shared = new MarkerFadeTimer());

		private readonly List<IMarkerFaded> _members = new List<IMarkerFaded>();
		private Timer _timer;

		public bool IsRunning => (this._timer != null) && this._timer.Enabled;

		public int MemberCount => this._members.Count;

		public bool Has(IMarkerFaded member)
		{
			return this._members.Contains(member);
		}

		public void Join(IMarkerFaded member)
		{
			if (this._members.Contains(member))
			{
				return;
			}

			this._members.Add(member);
			if (this._timer == null)
			{
				this._timer = new Timer { Interval = MarkerFadeTimer.TickMilliseconds };
				this._timer.Tick += (s, e) => this.Tick();
			}

			this._timer.Enabled = true;
		}

		public void Leave(IMarkerFaded member)
		{
			if (!this._members.Remove(member))
			{
				return;
			}

			if (this._members.Count == 0)
			{
				this._timer.Enabled = false;
			}
		}

		// One step: copied first because a member leaves when its last ending slot finishes fading or when it closes
		internal void Tick()
		{
			foreach (IMarkerFaded member in this._members.ToArray())
			{
				member.OnMarkerFadeTick();
			}
		}
	}

	public partial class ThumbnailOverlay : IMarkerFaded
	{
		// how long an ended status symbol stays at full look, then fades away at its full size before leaving the row
		public static readonly TimeSpan MarkerLingerDuration = TimeSpan.FromSeconds(3);
		public static readonly TimeSpan MarkerFadeDuration = TimeSpan.FromSeconds(4);

		private MarkerFadeTimer _fadeTimer = MarkerFadeTimer.Shared;

		// Test seam: the shared fade timer this overlay joins while any icon slot is ending
		internal MarkerFadeTimer FadeTimer
		{
			get => this._fadeTimer;
			set
			{
				MarkerFadeTimer next = value ?? MarkerFadeTimer.Shared;
				if (ReferenceEquals(this._fadeTimer, next))
				{
					return;
				}

				this._fadeTimer.Leave(this);
				this._fadeTimer = next;
				this.UpdateMarkerFadeSubscription();
			}
		}

		// Test seam: how many times the fade timer asked this overlay to repaint a fading icon (or clear a finished one)
		internal int FadeRepaintCount { get; private set; }

		// Fade progress in [0, 1] for an ending slot: 0 during the 3 s linger (and if the clock stepped back), 0..1 over the 4 s fade, 1 when gone
		internal static double FadeOf(DateTime endedAt, DateTime now)
		{
			double elapsed = (now - endedAt).TotalSeconds;
			double lingerSeconds = ThumbnailOverlay.MarkerLingerDuration.TotalSeconds;
			if (elapsed <= lingerSeconds)
			{
				return 0.0;
			}

			double fadeSeconds = ThumbnailOverlay.MarkerFadeDuration.TotalSeconds;
			if (fadeSeconds <= 0.0)
			{
				return 1.0;
			}

			double progress = (elapsed - lingerSeconds) / fadeSeconds;
			return (progress >= 1.0) ? 1.0 : progress;
		}

		private bool HasEndingIconSlots
		{
			get
			{
				foreach (MarkerSlot slot in this._iconSlots)
				{
					if (slot.IsEnding)
					{
						return true;
					}
				}

				return false;
			}
		}

		// An active (not ending) symbol pulses while the style's symbols are Pulsing; the cycle group mark never does
		private bool HasPulsingIconSlots
		{
			get
			{
				if (!this._markerStyle.PulseSymbol)
				{
					return false;
				}

				foreach (MarkerSlot slot in this._iconSlots)
				{
					if (!slot.IsEnding && (slot.Kind != GameLogMarkerKind.CycleGroup))
					{
						return true;
					}
				}

				return false;
			}
		}

		// The fade an active symbol shows now: its pulse's while the style pulses, else none (all of its look); the cycle group mark has none
		private double PulseFadeOf(GameLogMarkerKind kind, DateTime now)
		{
			return this._markerStyle.PulseSymbol && (kind != GameLogMarkerKind.CycleGroup) ? OverlayLayout.SymbolPulseFade(now.Ticks / TimeSpan.TicksPerMillisecond) : 0.0;
		}

		private bool HasActivelyFadingIconSlots(DateTime now)
		{
			foreach (MarkerSlot slot in this._iconSlots)
			{
				if (slot.IsEnding && (ThumbnailOverlay.FadeOf(slot.EndedAt, now) > 0.0))
				{
					return true;
				}
			}

			return false;
		}

		private void UpdateMarkerFadeSubscription()
		{
			if (!this.IsDisposed && !this.Disposing && (this.HasEndingIconSlots || this.HasPulsingIconSlots))
			{
				this._fadeTimer.Join(this);
			}
			else
			{
				this._fadeTimer.Leave(this);
			}
		}

		void IMarkerFaded.OnMarkerFadeTick()
		{
			if (this.IsDisposed || this.Disposing)
			{
				this._fadeTimer.Leave(this);
				return;
			}

			int versionBefore = this.PaintVersion;
			this.DropEndedMarkers();
			bool dropped = this.PaintVersion != versionBefore;
			bool fading = this.HasPulsingIconSlots || (this.HasEndingIconSlots && this.HasActivelyFadingIconSlots(this.Clock()));
			if (dropped || fading)
			{
				this.FadeRepaintCount++;
				// A step of the fade changes the icon row alone, so only the row is painted again: the labels' outline is (2b+1)^2 text
				// passes each. A symbol that left the row can move the others, so then the whole overlay is
				Rectangle area = dropped ? Rectangle.Empty : this.FadeRowArea();
				this.FadeRepaintArea = area;
				if (this.IsHandleCreated && this.Visible && (this.OverlayAreaPictureBox != null) && !this.OverlayAreaPictureBox.IsDisposed)
				{
					if (area.IsEmpty)
					{
						this.OverlayAreaPictureBox.Invalidate();
					}
					else
					{
						this.OverlayAreaPictureBox.Invalidate(area);
					}
				}
			}
		}

		// Test seam: what the fade timer's last repaint asked for, in the overlay's coordinates; empty for the whole overlay
		internal Rectangle FadeRepaintArea { get; private set; }

		// The icon row's cells as they are painted now and a pixel round them; empty when the row has none
		private Rectangle FadeRowArea()
		{
			Rectangle row = OverlayLayout.IconRowBounds(this.GetMarkerRow());
			if (row.IsEmpty)
			{
				return Rectangle.Empty;
			}

			row.Inflate(1, 1);
			return row;
		}
	}
}
