using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A side-menu item's press animation (shell-side-menu-press-animation.html, mockup-v14; it replaces the earlier "no animation" for the
	/// press only: the menu never moves, slides or folds). Every change runs 160 ms on cubic-bezier(0.2, 0, 0, 1) (SM 451-509): held down (a
	/// press on an item not selected) its back and text take the held colours and its icon moves 1 px right in 50 ms; moved off while held it
	/// goes back with no page change; chosen, its back, text and icon take the selected colours, its bar grows from a quarter of its height to
	/// whole about its middle and fades in, its text is bold at once and its icon nudges 1 px right and back (nav-ico-nudge, 35 %), while the
	/// item that was selected goes the other way; pressed again, the selected item pulses: its back dips to the pulse colour at 38 % and back,
	/// its bar to 0.67 of its height and back, its icon 1 px right and back (nav-repress-*). With Windows' animations off it changes at once (SM
	/// 2310). At rest the item draws its tokens' look; only while it animates it draws colours between them
	/// </summary>
	public partial class MenuItemElement
	{
		public const float PressDuration = 160f;
		public const float HeldShiftDuration = 50f;
		public const float HeldShift = 1f;
		public const float BarRestScale = 0.25f;
		public const float PulseBarScale = 0.67f;
		public const float PulsePeak = 0.38f;
		public const float NudgePeak = 0.35f;

		private PressLook _from;
		private PressLook _to;
		private long _start = long.MinValue;
		private float _duration;
		private float _shiftDuration;
		private long? _nudgeStart;
		private long? _pulseStart;
		private Ink _pulseFrom = Token.NavSelectedBack;
		private bool _down;
		private Timer _timer;

		/// <summary>The animation's clock in ms (a test seam: a test steps it).</summary>
		internal Func<long> PressClock { get; set; } = () => Environment.TickCount64;

		/// <summary>Whether Windows' animations are on (a test seam).</summary>
		internal Func<bool> PressEffects { get; set; } = () => SystemInformation.UIEffectsEnabled;

		/// <summary>Whether the item is held down now (a press on it not yet released, the pointer still on it).</summary>
		public bool HeldDown => this._down;

		/// <summary>What the item shows at a moment: its colours, the icon's shift, the bar's opacity and height, the text's weight.</summary>
		internal struct PressLook
		{
			public Color Back;
			public Color Text;
			public Color Icon;
			public float Shift;
			public float BarOpacity;
			public float BarScale;
			public bool Bold;
		}

		private Palette Colours => this.Canvas?.Palette ?? Palette.Current;

		// The look of a state: selected or not, held down or not (SM 371-393, 472-479, light 500-506); under the pointer the hover look (SM
		// 396, 402, 471, 477; 00 2611, 2617), held down too while selected (.it.sel:hover; the held look is .is-down:not(.sel), SM
		// 1135-1140): the transitions end there while the pointer stays on the item. hovered: as if the pointer were on it or not (the look
		// before a hover change), else as it is
		private PressLook Target(bool selected, bool down, bool? hovered = null)
		{
			Palette p = this.Colours;
			StateLook hover = (selected || !down) && (hovered ?? (this.State & ElementStates.Hovered) != 0) ? Palette.Look(ElementKind.MenuItem, selected ? "Selected" : "Plain", StateSlot.Hover) : null;
			if (selected)
			{
				return new PressLook { Back = p[hover?.Fill ?? Token.NavSelectedBack], Text = p[hover?.Text ?? Token.NavSelectedText], Icon = p[Token.Accent], Shift = down ? HeldShift : 0f, BarOpacity = 1f, BarScale = 1f, Bold = true };
			}

			return down
				? new PressLook { Back = p[Token.NavHeldBack], Text = p[Token.NavHeldText], Icon = p[Token.NavIcon], Shift = HeldShift, BarOpacity = 0f, BarScale = BarRestScale }
				: new PressLook { Back = p[hover?.Fill ?? Token.NavBack], Text = p[hover?.Text ?? Token.NavText], Icon = p[Token.NavIcon], Shift = 0f, BarOpacity = 0f, BarScale = BarRestScale };
		}

		/// <summary>cubic-bezier(0.2, 0, 0, 1) at a time fraction: the share of the change done (0.5 of the time: 0.878, SM 404).</summary>
		internal static float Ease(float x)
		{
			if (x <= 0f)
			{
				return 0f;
			}

			if (x >= 1f)
			{
				return 1f;
			}

			// x(s) = 0.6 (1 - s)^2 s + s^3 rises with s: bisection for the s of x, then y(s) = 3 (1 - s) s^2 + s^3
			float low = 0f;
			float high = 1f;
			float s = x;
			for (int i = 0; i < 30; i++)
			{
				s = (low + high) / 2f;
				float at = (0.6f * (1f - s) * (1f - s) * s) + (s * s * s);
				if (at < x)
				{
					low = s;
				}
				else
				{
					high = s;
				}
			}

			return (3f * (1f - s) * s * s) + (s * s * s);
		}

		// A keyframe run a -> b at peak -> c, each part on the curve (CSS applies the timing function to each keyframe interval)
		private static float Keyframes(float t, float peak, float a, float b, float c)
		{
			return t < peak ? a + ((b - a) * Ease(t / peak)) : b + ((c - b) * Ease((t - peak) / (1f - peak)));
		}

		private float Fraction(long now, long start, float duration)
		{
			return duration <= 0f ? 1f : Math.Max(0f, Math.Min(1f, (now - start) / duration));
		}

		/// <summary>The item's look at a moment (ms on PressClock).</summary>
		internal PressLook LookAt(long now)
		{
			// No change has run yet (the item selected as the window opened): its own look, which a pulse still runs on (found with E15)
			PressLook look = this._start == long.MinValue ? this.Target(this.Selected, this._down) : this.Between(now);
			float duration = this.PressEffects() ? PressDuration : 0f;
			if (this._nudgeStart.HasValue && now - this._nudgeStart.Value < duration)
			{
				look.Shift = Keyframes(this.Fraction(now, this._nudgeStart.Value, duration), NudgePeak, 0f, HeldShift, 0f);
			}

			if (this._pulseStart.HasValue && now - this._pulseStart.Value < duration)
			{
				float t = this.Fraction(now, this._pulseStart.Value, duration);
				Color selected = this.Colours[this._pulseFrom];
				look.Back = Palette.Mix(selected, this.Colours[Token.NavPulseBack], t < PulsePeak ? Ease(t / PulsePeak) : 1f - Ease((t - PulsePeak) / (1f - PulsePeak)));
				look.BarScale = Keyframes(t, PulsePeak, 1f, PulseBarScale, 1f);
				look.Shift = Keyframes(t, NudgePeak, 0f, HeldShift, 0f);
			}

			return look;
		}

		// What the item shows now: the running change's look, else its own look (a change that ended long ago may have been overtaken by a
		// hover or the selection: a change starts from the look on the screen, not from the last target)
		private PressLook Current()
		{
			long now = this.PressClock();
			return this.PressAnimating(now) ? this.LookAt(now) : this.Target(this.Selected, this._down);
		}

		// The running change's look at a moment: from where it started to its target on the curve
		private PressLook Between(long now)
		{
			float p = Ease(this.Fraction(now, this._start, this._duration));
			float ps = Ease(this.Fraction(now, this._start, this._shiftDuration));
			return new PressLook
			{
				Back = Palette.Mix(this._from.Back, this._to.Back, p),
				Text = Palette.Mix(this._from.Text, this._to.Text, p),
				Icon = Palette.Mix(this._from.Icon, this._to.Icon, p),
				Shift = this._from.Shift + ((this._to.Shift - this._from.Shift) * ps),
				BarOpacity = this._from.BarOpacity + ((this._to.BarOpacity - this._from.BarOpacity) * p),
				BarScale = this._from.BarScale + ((this._to.BarScale - this._from.BarScale) * p),
				Bold = this._to.Bold,
			};
		}

		/// <summary>Whether the item is between looks at a moment (or held down): it then draws its animated look.</summary>
		internal bool PressAnimating(long now)
		{
			return this._down || this.Changing(now);
		}

		/// <summary>
		/// Whether a change runs at a moment: the timer repaints only then. Held down after its change ended, the item keeps its held look
		/// without a frame a tick (performance review W3)
		/// </summary>
		internal bool Changing(long now)
		{
			float duration = this.PressEffects() ? PressDuration : 0f;
			return (this._start != long.MinValue && now - this._start < Math.Max(this._duration, this._shiftDuration))
				|| (this._nudgeStart.HasValue && now - this._nudgeStart.Value < duration)
				|| (this._pulseStart.HasValue && now - this._pulseStart.Value < duration);
		}

		// Every change starts from what the item shows now (a running change is taken over where it is, SM 2320-2341)
		private void Retarget(PressLook from, PressLook to, float duration, float shiftDuration)
		{
			bool effects = this.PressEffects();
			this._from = from;
			this._to = to;
			this._start = this.PressClock();
			this._duration = effects ? duration : 0f;
			this._shiftDuration = effects ? shiftDuration : 0f;
			this.Run();
		}

		/// <summary>The menu chose this item (selected) or another one after it (not): the 160 ms change, and the chosen icon's nudge.</summary>
		internal void PressTo(bool selected)
		{
			long now = this.PressClock();
			// With no change running, from the item's look before this one (the batch 1 review's N12)
			PressLook from = !this._down && !this.PressAnimating(now) ? this.Target(!selected, false) : this.LookAt(now);
			this._down = false;
			this._pulseStart = null;
			this._nudgeStart = selected ? now : (long?)null;
			this.Retarget(from, this.Target(selected, false), PressDuration, PressDuration);
		}

		/// <summary>
		/// The test seam of the press animation's stills (E15; shell-side-menu-press-animation.html, the layout tools' pictures): the item
		/// shows a drawn frame and the clock stops there. "down": held down (SM 397-398); "mid-in": half the time into being chosen, from held
		/// down, with its icon's nudge (SM 404-407); "mid-out": half the time out of being selected (SM 409-411); "sel-peak": the selected
		/// item's pulse at its peak (SM 414-416). Each frame starts from the look the drawing's sequence gives it, whatever the menu selects.
		/// Any other frame changes nothing and is false
		/// </summary>
		internal bool ShowFrame(string frame)
		{
			if (frame != "down" && frame != "mid-in" && frame != "mid-out" && frame != "sel-peak")
			{
				return false;
			}

			long clock = 0;
			this.PressClock = () => clock;
			this.PressEffects = () => true;
			this._down = false;
			this._pulseStart = null;
			this._nudgeStart = null;
			switch (frame)
			{
				case "down":
					this._down = true;
					this.Retarget(this.Target(this.Selected, false), this.Target(this.Selected, true), PressDuration, HeldShiftDuration);
					clock = (long)PressDuration;
					break;
				case "mid-in":
					this._nudgeStart = 0;
					this.Retarget(this.Target(false, true), this.Target(true, false), PressDuration, PressDuration);
					clock = (long)(PressDuration / 2f);
					break;
				case "mid-out":
					this.Retarget(this.Target(true, false), this.Target(false, false), PressDuration, PressDuration);
					clock = (long)(PressDuration / 2f);
					break;
				case "sel-peak":
					// The selected look under the pulse, whatever the menu selects and whatever change ran before (review F1)
					this.Retarget(this.Target(true, false), this.Target(true, false), PressDuration, PressDuration);
					this.Pulse(false);
					clock = (long)Math.Round(PressDuration * PulsePeak);
					break;
			}

			this.Invalidate();
			return true;
		}

		// The pointer came onto the item or left it: its hover look fades in or out over the 160 ms the drawing's production CSS gives the
		// background and the colours (shell-side-menu-press-animation.html 454-470), from what it shows now
		internal override void HoverChanged(bool hovered)
		{
			long now = this.PressClock();
			PressLook from = this.PressAnimating(now) ? this.LookAt(now) : this.Target(this.Selected, this._down, !hovered);
			this.Retarget(from, this.Target(this.Selected, this._down), PressDuration, PressDuration);
		}

		/// <summary>The selected item pressed again: its pulse (no page change).</summary>
		internal void Pulse(bool byKeyboard)
		{
			// A click (the pointer on the item) pulses from the hovered selected back (case 2a, SM 641-660); Enter or Space from the plain
			// selected back (case 2b, SM 661-680)
			bool pointer = !byKeyboard && (this.State & ElementStates.Hovered) != 0;
			this._pulseFrom = pointer ? Palette.Look(ElementKind.MenuItem, "Selected", StateSlot.Hover)?.Fill ?? Token.NavSelectedBack : Token.NavSelectedBack;
			this._nudgeStart = null;
			this._pulseStart = this.PressClock();
			this.Run();
		}

		public override void PointerDown(PointF point, MouseButtons button, bool shift)
		{
			if (button != MouseButtons.Left)
			{
				return;
			}

			PressLook from = this.Current();
			this._down = true;
			this._pressCancelled = false;
			this.Retarget(from, this.Target(this.Selected, true), PressDuration, HeldShiftDuration);
		}

		// A press that left the item is cancelled: its release back on the item chooses nothing, as the drawing's (SM 2354: pointerleave)
		public override void PointerDrag(PointF point, MouseButtons button)
		{
			if (this._down && !this.Bounds.Contains(point))
			{
				this._pressCancelled = true;
				this.Release();
			}
		}

		// The pointer's press under way left the item
		private bool _pressCancelled;

		/// <summary>Whether the click that ends a press chooses the item: not after the press left it (the flag is spent here).</summary>
		internal bool TakeClick()
		{
			bool cancelled = this._pressCancelled;
			this._pressCancelled = false;
			return !cancelled;
		}

		/// <summary>Space held down on the focused item (true) and let go: the held look, as a press of the pointer gives it.</summary>
		internal void HoldByKey(bool down)
		{
			if (down)
			{
				PressLook from = this.Current();
				this._down = true;
				this.Retarget(from, this.Target(this.Selected, true), PressDuration, HeldShiftDuration);
			}
			else if (this._down)
			{
				this.Release();
			}
		}

		public override void PointerReleased()
		{
			if (this._down)
			{
				this.Release();
			}
		}

		// Held down no more: back to its look (a click that follows takes it on from there)
		private void Release()
		{
			PressLook from = this.Current();
			this._down = false;
			this.Retarget(from, this.Target(this.Selected, false), PressDuration, PressDuration);
		}

		// The timer repaints the item while it animates (it never runs in a test: no message loop)
		private void Run()
		{
			if (this._timer == null)
			{
				this._timer = new Timer { Interval = 15 };
				this._timer.Tick += (sender, e) =>
				{
					if (!this.Changing(this.PressClock()))
					{
						this._timer.Stop();
					}

					this.Invalidate();
				};
			}

			this._timer.Start();
			this.Invalidate();
		}

		protected override void Detached()
		{
			this._timer?.Stop();
		}

		// The animated look while the item animates; false at rest (the tokens' look draws it)
		private bool PaintPress(PaintContext context)
		{
			long now = this.PressClock();
			if (!this.PressAnimating(now))
			{
				return false;
			}

			PressLook look = this.LookAt(now);
			RectangleF b = this.Bounds;
			Rectangle device = context.Device(b);
			context.FillRoundedDevice(device, context.Px(ItemRadius), look.Back);
			if (look.BarOpacity > 0f)
			{
				RectangleF bar = this.TryPlace("bar", out RectangleF placedBar) ? placedBar : new RectangleF(b.Left + BarLeft, b.Top + ((b.Height - BarHeight) / 2f), BarWidth, BarHeight);
				float height = bar.Height * look.BarScale;
				RectangleF scaled = new RectangleF(bar.Left, bar.Top + ((bar.Height - height) / 2f), bar.Width, height);
				context.FillRoundedDevice(context.Device(scaled), context.Px(BarRadius), Palette.WithOpacity(context.Palette[Token.Accent], look.BarOpacity));
			}

			RectangleF icon = this.TryPlace("ni", out RectangleF placedIcon) ? placedIcon : new RectangleF(b.Left + LeftPadding, b.Top + ((b.Height - IconSize) / 2f), IconSize, IconSize);
			System.Drawing.Drawing2D.GraphicsState state = context.Graphics.Save();
			context.Graphics.TranslateTransform(look.Shift * context.Scale, 0f);
			IconRegistry.Draw(context.Graphics, this.Icon, context.Device(icon), look.Icon);
			context.Graphics.Restore(state);
			FontRole role = look.Bold ? FontRole.BodyBold : FontRole.Body;
			if (this.LayoutLines != null)
			{
				LayoutText.Draw(context, this.LayoutLines, this.ShowsFocus ? context.Palette[Token.NavFocusText] : look.Text, role);
				return true;
			}

			context.Text(this.Text, role, this.ShowsFocus ? context.Palette[Token.NavFocusText] : look.Text, new RectangleF(icon.Right + IconGap, b.Top, Math.Max(0f, b.Right - icon.Right - IconGap), b.Height));
			return true;
		}
	}
}
