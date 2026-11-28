using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// What the glow's pulse drives: each preview's glow window (BleedGlowWindow), which changes its constant alpha, and the pictures of
	// the Overlay page and the Dummy preview (PreviewPartsView), which draw their glow at the level
	internal interface IBleedPulsed
	{
		void Pulse(double level);
	}

	// The one timer of the glow's pulse for all previews: it runs only while a pulsing glow is shown, so with the pulse off, or no bleed
	// shown, nothing ticks. A member joins when it shows a pulsing glow and leaves when it stops; the last to leave stops the timer. The
	// level is the clock's, not the ticks' (OverlayLayout.GlowPulseLevel), so every member is at the same point of the pulse and a late tick
	// only misses a step
	internal sealed class BleedGlowPulse
	{
		// About 25 steps a second: smooth for a pulse of one second, and each step is one constant alpha per window
		public const int TickMilliseconds = 40;

		// EVE-O's own: a steady clock (Environment.TickCount64), the UI thread's timer
		public static readonly BleedGlowPulse Shared = new BleedGlowPulse(() => Environment.TickCount64);

		private readonly Func<long> _clock;
		private readonly List<IBleedPulsed> _members = new List<IBleedPulsed>();
		private Timer _timer;

		public BleedGlowPulse(Func<long> clock)
		{
			this._clock = clock;
		}

		public bool IsRunning => (this._timer != null) && this._timer.Enabled;

		public int MemberCount => this._members.Count;

		// The pulse's level now: the share of the glow's alpha that shows
		public double Level => OverlayLayout.GlowPulseLevel(this._clock());

		public bool Has(IBleedPulsed member)
		{
			return this._members.Contains(member);
		}

		public void Join(IBleedPulsed member)
		{
			if (this._members.Contains(member))
			{
				return;
			}

			this._members.Add(member);
			if (this._timer == null)
			{
				this._timer = new Timer { Interval = BleedGlowPulse.TickMilliseconds };
				this._timer.Tick += (s, e) => this.Tick();
			}

			this._timer.Enabled = true;
		}

		public void Leave(IBleedPulsed member)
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

		// One step: every member at the clock's level. A member may leave while it is told (its preview closed): the list is copied first
		internal void Tick()
		{
			double level = this.Level;
			foreach (IBleedPulsed member in this._members.ToArray())
			{
				member.Pulse(level);
			}
		}
	}
}
