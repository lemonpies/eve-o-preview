using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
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
		// The combat and EWAR statuses fade as soon as their life is over, with no linger (HasCombatEnding): the warp scrambler and disruptor,
		// the ECM jam, the neutralizer and the nosferatu in the first time, Taking damage and Failed warp each in its own
		public static readonly TimeSpan EwarFadeDuration = TimeSpan.FromSeconds(1);
		public static readonly TimeSpan UnderFireFadeDuration = TimeSpan.FromSeconds(1.5);
		public static readonly TimeSpan DidntWarpFadeDuration = TimeSpan.FromSeconds(2);
		// How long a status renewed while it fades takes back to its full look, from the look it had then
		public static readonly TimeSpan FadeReturnDuration = TimeSpan.FromSeconds(0.25);
		// A status with no linger is watched this long before its end, by the fade timer in place of the refresh, which can come up to
		// that much later: its fade would start with a jump
		private static readonly TimeSpan EndWatch = TimeSpan.FromMilliseconds(ThumbnailLimits.RefreshPeriodMax);

		// The way back of a symbol or a bleed renewed while it faded: the share of its look it had lost then, less and less of it. The default
		// one is none
		private readonly struct FadeReturn
		{
			private readonly DateTime _since;
			private readonly double _from;

			public FadeReturn(DateTime since, double from)
			{
				this._since = since;
				this._from = from;
			}

			public double FadeAt(DateTime now)
			{
				if (this._from <= 0.0)
				{
					return 0.0;
				}

				double left = 1.0 - ((now - this._since) / ThumbnailOverlay.FadeReturnDuration);
				return this._from * Math.Clamp(left, 0.0, 1.0);
			}
		}

		// Set when a symbol or a bleed starts its way back, until the fade timer has painted its last step, the full look
		private bool _fadeReturning;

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

		// The until-focus kinds end shortly, whatever ended them: Disconnected, Autopilot arrived, the two invites, Decloak, the Decloak
		// effect and Aggression. Out of ammo, until-focus too, keeps the usual times
		private static bool HasFocusEnding(GameLogMarkerKind kind)
		{
			return (kind != GameLogMarkerKind.OutOfAmmo) && GameLogHub.IsUntilFocus(kind);
		}

		// The combat and EWAR statuses: symbol and bleed fade together, from the very end of their life
		private static bool HasCombatEnding(GameLogMarkerKind kind)
		{
			switch (kind)
			{
				case GameLogMarkerKind.WarpScramble:
				case GameLogMarkerKind.WarpDisruption:
				case GameLogMarkerKind.EcmJammed:
				case GameLogMarkerKind.NeutralizerOnYou:
				case GameLogMarkerKind.NosferatuOnYou:
				case GameLogMarkerKind.UnderFire:
				case GameLogMarkerKind.DidntWarp:
					return true;
				default:
					return false;
			}
		}

		private static TimeSpan LingerOf(GameLogMarkerKind kind)
		{
			if (ThumbnailOverlay.HasCombatEnding(kind))
			{
				return TimeSpan.Zero;
			}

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

			if (ThumbnailOverlay.HasCombatEnding(kind))
			{
				return kind switch
				{
					GameLogMarkerKind.UnderFire => ThumbnailOverlay.UnderFireFadeDuration,
					GameLogMarkerKind.DidntWarp => ThumbnailOverlay.DidntWarpFadeDuration,
					_ => ThumbnailOverlay.EwarFadeDuration
				};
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
		// so nothing jumps where its life ends or where its fade starts: it pulses on and sinks to nothing. One renewed while it faded comes
		// back the same way (FadeReturn)
		private double SymbolFadeOf(MarkerSlot slot, DateTime now)
		{
			return 1.0 - ((1.0 - this.PulseFadeOf(slot.Kind, now)) * (1.0 - slot.FadeAt(now)));
		}

		// The way back of a kind the hub hands again: from the look its fading symbol has now, or the way back it is on already. A symbol
		// that has faded away, or has not begun to, has none
		private FadeReturn SymbolReturnOf(GameLogMarkerKind kind, DateTime now)
		{
			foreach (MarkerSlot slot in this._iconSlots)
			{
				if (slot.Kind == kind)
				{
					return slot.IsEnding ? this.StartReturn(slot.FadeAt(now), now) : slot.Return;
				}
			}

			return default(FadeReturn);
		}

		private FadeReturn StartReturn(double fade, DateTime now)
		{
			if ((fade <= 0.0) || (fade >= 1.0))
			{
				return default(FadeReturn);
			}

			this._fadeReturning = true;
			return new FadeReturn(now, fade);
		}

		private bool HasFadeReturn(DateTime now)
		{
			if (this._bleedReturn.FadeAt(now) > 0.0)
			{
				return true;
			}

			foreach (MarkerSlot slot in this._iconSlots)
			{
				if (slot.Return.FadeAt(now) > 0.0)
				{
					return true;
				}
			}

			return false;
		}

		// A status with no linger that may end before the next refresh: the fade timer starts its fade on time
		private bool HasSlotNearItsEnd
		{
			get
			{
				DateTime? now = null;
				foreach (MarkerSlot slot in this._markerSlots)
				{
					if (!slot.IsEnding && ThumbnailOverlay.HasCombatEnding(slot.Kind) && ((slot.End - (now ??= this.Clock())) <= ThumbnailOverlay.EndWatch))
					{
						return true;
					}
				}

				return false;
			}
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
			if (!this.IsDisposed && !this.Disposing && (this.HasEndingIconSlots || this.HasPulsingIconSlots || this._endingBleed.HasValue || this.HasMovingComets
				|| this._fadeReturning || this.HasSlotNearItsEnd))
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
			// The step that finds every way back over still paints: the look it was at the step before is not the full one
			bool returning = this._fadeReturning;
			this._fadeReturning = returning && this.HasFadeReturn(this.Clock());
			this.DropEndedMarkers();
			if (bleedEnding || returning)
			{
				this.BleedFaded?.Invoke();
			}

			bool dropped = this.PaintVersion != versionBefore;
			bool fading = returning || this.HasPulsingIconSlots || (this.HasEndingIconSlots && this.HasActivelyFadingIconSlots(this.Clock()));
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
