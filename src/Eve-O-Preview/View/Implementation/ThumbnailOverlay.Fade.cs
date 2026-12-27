using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;

namespace EveOPreview.View
{
	// What the marker fade timer drives: each ThumbnailOverlay with an ending or pulsing status event symbol or an ending bleed
	// (ThumbnailOverlay.Bleed.cs), and the one with the Dual comet border (ThumbnailOverlay.Comet.cs)
	internal interface IMarkerFaded
	{
		void OnMarkerFadeTick();
	}

	// The one shared WinForms timer for fading and pulsing status symbols and the comet border across all previews, following
	// BleedGlowPulse: it runs only while at least one overlay has an ending icon slot, a pulsing one, an ending bleed or running
	// comets, and stops as soon as the last overlay leaves.
	// Thread-static so the UI thread shares one timer across every preview, while parallel test threads each own theirs
	internal sealed class MarkerFadeTimer
	{
		// About 33 repaints a second, so that the 1.4 s pulse and the fades look smooth (the view's 500 ms refresh is far too coarse)
		public const int TickMilliseconds = 30;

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
		// how long an ended status symbol stays as it was, then fades away at its full size before leaving the row; a pulsing one
		// pulses through both
		public static readonly TimeSpan MarkerLingerDuration = TimeSpan.FromSeconds(3);
		public static readonly TimeSpan MarkerFadeDuration = TimeSpan.FromSeconds(4);
		// The two fleet moves' own, shorter ones: with their 4 s life the symbol is gone 7 s after its line
		public static readonly TimeSpan FleetMoveLingerDuration = TimeSpan.FromSeconds(1);
		public static readonly TimeSpan FleetMoveFadeDuration = TimeSpan.FromSeconds(2);
		// And those of the news that waits until its client is looked at (HasFocusEnding): gone 2 s after its client came to the front
		public static readonly TimeSpan FocusLingerDuration = TimeSpan.FromSeconds(0.5);
		public static readonly TimeSpan FocusFadeDuration = TimeSpan.FromSeconds(1.5);

		private MarkerFadeTimer _fadeTimer = MarkerFadeTimer.Shared;

		// Test seam: the shared fade timer this overlay joins while any icon slot is ending or its border's comets run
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

		private static bool IsFleetMove(GameLogMarkerKind kind)
		{
			return (kind == GameLogMarkerKind.FleetWarp) || (kind == GameLogMarkerKind.FleetRegroup);
		}

		// The until-focus kinds end shortly, whatever ended them: Disconnected, Autopilot arrived, the two invites, Decloak and the Decloak
		// effect. Out of ammo, until-focus too, keeps the usual times
		private static bool HasFocusEnding(GameLogMarkerKind kind)
		{
			return (kind != GameLogMarkerKind.OutOfAmmo) && GameLogHub.IsUntilFocus(kind);
		}

		private static TimeSpan LingerOf(GameLogMarkerKind kind)
		{
			if (ThumbnailOverlay.HasFocusEnding(kind))
			{
				return ThumbnailOverlay.FocusLingerDuration;
			}

			return ThumbnailOverlay.IsFleetMove(kind) ? ThumbnailOverlay.FleetMoveLingerDuration : ThumbnailOverlay.MarkerLingerDuration;
		}

		private static TimeSpan FadeTimeOf(GameLogMarkerKind kind)
		{
			if (ThumbnailOverlay.HasFocusEnding(kind))
			{
				return ThumbnailOverlay.FocusFadeDuration;
			}

			return ThumbnailOverlay.IsFleetMove(kind) ? ThumbnailOverlay.FleetMoveFadeDuration : ThumbnailOverlay.MarkerFadeDuration;
		}

		// Fade progress in [0, 1] for an ending slot: 0 during its kind's linger (and if the clock stepped back), 0..1 over its fade, 1 when gone
		internal static double FadeOf(GameLogMarkerKind kind, DateTime endedAt, DateTime now)
		{
			double elapsed = (now - endedAt).TotalSeconds;
			double lingerSeconds = ThumbnailOverlay.LingerOf(kind).TotalSeconds;
			if (elapsed <= lingerSeconds)
			{
				return 0.0;
			}

			double fadeSeconds = ThumbnailOverlay.FadeTimeOf(kind).TotalSeconds;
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

		// A symbol pulses while the style's symbols are Pulsing, an ending one too until it is gone; the cycle group mark never does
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
					if (slot.Kind != GameLogMarkerKind.CycleGroup)
					{
						return true;
					}
				}

				return false;
			}
		}

		// The pulse's part of a symbol's fade now: none (all of its look) while the style doesn't pulse; the cycle group mark has none
		private double PulseFadeOf(GameLogMarkerKind kind, DateTime now)
		{
			return this._markerStyle.PulseSymbol && (kind != GameLogMarkerKind.CycleGroup) ? OverlayLayout.SymbolPulseFade(now.Ticks / TimeSpan.TicksPerMillisecond) : 0.0;
		}

		// The fade a symbol is painted with now. An ending one shows its pulse's share of its look times the share its linger and fade leave,
		// so nothing jumps where its life ends or where its fade starts: it pulses on and sinks to nothing
		private double SymbolFadeOf(MarkerSlot slot, DateTime now)
		{
			double pulse = this.PulseFadeOf(slot.Kind, now);
			return slot.IsEnding ? 1.0 - ((1.0 - pulse) * (1.0 - ThumbnailOverlay.FadeOf(slot.Kind, slot.EndedAt, now))) : pulse;
		}

		private bool HasActivelyFadingIconSlots(DateTime now)
		{
			foreach (MarkerSlot slot in this._iconSlots)
			{
				if (slot.IsEnding && (ThumbnailOverlay.FadeOf(slot.Kind, slot.EndedAt, now) > 0.0))
				{
					return true;
				}
			}

			return false;
		}

		private void UpdateMarkerFadeSubscription()
		{
			if (!this.IsDisposed && !this.Disposing && (this.HasEndingIconSlots || this.HasPulsingIconSlots || this._endingBleed.HasValue || this.HasMovingComets))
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

			if (this.HasMovingComets)
			{
				this.StepComets();
			}

			int versionBefore = this.PaintVersion;
			bool bleedEnding = this._endingBleed.HasValue;
			this.DropEndedMarkers();
			if (bleedEnding)
			{
				this.BleedFaded?.Invoke();
			}

			bool dropped = this.PaintVersion != versionBefore;
			bool fading = this.HasPulsingIconSlots || (this.HasEndingIconSlots && this.HasActivelyFadingIconSlots(this.Clock()));
			if (dropped || fading)
			{
				this.FadeRepaintCount++;
				// A step of the fade changes the icon row alone, so only the row is painted again: the labels' outline is (2b+1)^2 text
				// passes each. A symbol that left the row can move the others, so then the whole overlay is
				Rectangle area = dropped ? Rectangle.Empty : this.FadeRowArea();
				this.FadeRepaintArea = area;
				bool symbolsElsewhere = this.SymbolsInOwnWindow;
				this.SymbolsStepped?.Invoke();
				if (symbolsElsewhere && !dropped)
				{
					// The symbol window has drawn the step: nothing the overlay itself paints changed
					return;
				}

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
