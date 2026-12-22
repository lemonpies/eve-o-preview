using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// A mouse button bound as a hotkey (see MouseHotkeyHook): the button, the modifiers held with it, and the handler
	// it fires. A binding that is held back (see HotkeyHandler.Hold) stays listed but isn't active. TakesHeldModifiers: a
	// switching hotkey that also fires with modifiers it doesn't name (HeldModifierRule)
	readonly struct MouseBinding
	{
		public MouseBinding(Keys button, Keys modifiers, object target, bool active, bool takesHeldModifiers = false)
		{
			this.Button = button;
			this.Modifiers = modifiers;
			this.Target = target;
			this.Active = active;
			this.TakesHeldModifiers = takesHeldModifiers;
		}

		public Keys Button { get; }
		public Keys Modifiers { get; }
		public object Target { get; }
		public bool Active { get; }
		public bool TakesHeldModifiers { get; }
	}

	// Decides for each middle and side button event, and each turn or tilt of the wheel, whether EVE-O takes it. A down
	// that fires a binding is swallowed, and so is that button's next up; a down that went through has its up go through
	// as well, whatever changed in between (bindings, the hold, the GUI capturing). So no program ever sees a button go
	// down and never come up. Only the hook thread calls Down, Up and Wheel; the bindings are an array the UI thread swaps
	// as a whole. No Windows calls, so the bookkeeping can be checked on its own
	sealed class MouseButtonGate
	{
		private enum State { Up, PassedDown, SwallowedDown }

		// One notch of the wheel (WHEEL_DELTA); fine-grained wheels send parts of it
		public const int NOTCH = 120;
		// A part of a notch older than this is forgotten
		public const long NOTCH_GAP_MS = 1000;

		// Middle, X1, X2
		private readonly State[] _states = new State[3];

		// The wheel bound as a hotkey: how much of a notch has come in that direction with these modifiers
		private Keys _wheel;
		private Keys _wheelModifiers;
		private int _wheelTurned;
		private long _wheelAtMs;

		// The button's down: the target of the binding it fires, or null to let it through. Modifiers must match the
		// binding exactly (Ctrl, Shift, Alt), as with RegisterHotKey, unless the binding takes held modifiers
		// (HeldModifierRule); with a Win key down no binding matches, as Keys can't hold Win. Capturing (the GUI records
		// a button) lets every button through
		public object Down(Keys button, Keys modifiers, bool winDown, MouseBinding[] bindings, bool capturing)
		{
			int index = MouseButtonGate.IndexOf(button);
			if (index < 0)
			{
				return null;
			}

			// Its last down went through and its up hasn't come yet (an up Windows didn't show us): this one goes
			// through too, so the up that comes goes through to the program that saw the first down
			if (this._states[index] == State.PassedDown)
			{
				return null;
			}

			object target = capturing ? null : MouseButtonGate.Match(button, modifiers, winDown, bindings);
			this._states[index] = (target != null) ? State.SwallowedDown : State.PassedDown;
			return target;
		}

		// The button's up: true to swallow it (its down was swallowed). An up whose down came before the hook did goes
		// through
		public bool Up(Keys button)
		{
			int index = MouseButtonGate.IndexOf(button);
			if (index < 0)
			{
				return false;
			}

			bool swallow = this._states[index] == State.SwallowedDown;
			this._states[index] = State.Up;
			return swallow;
		}

		// A turn of the wheel (WheelUp or WheelDown) or a tilt (WheelLeft or WheelRight), delta its size (positive; a notch
		// is NOTCH): the target of the binding it fires, or null. Every event of a bound wheel direction is swallowed
		// (swallow), also the parts of a notch; a hotkey fires once per notch, at most once per event. A tilt held down
		// repeats, as a key held down repeats its hotkey. There is no up to pair, so nothing can be left stuck. An event
		// that fires nothing (another direction or modifiers bound to nothing, tilt jitter while turning) leaves the parts
		// counted so far alone: they are forgotten only when a bound direction or its modifiers change, or they grow old
		public object Wheel(Keys wheel, int delta, Keys modifiers, bool winDown, MouseBinding[] bindings, bool capturing, long nowMs, out bool swallow)
		{
			object target = capturing ? null : MouseButtonGate.Match(wheel, modifiers, winDown, bindings);
			swallow = target != null;
			if (target == null)
			{
				return null;
			}

			if ((wheel != this._wheel) || (modifiers != this._wheelModifiers) || (nowMs - this._wheelAtMs > MouseButtonGate.NOTCH_GAP_MS))
			{
				this._wheel = wheel;
				this._wheelModifiers = modifiers;
				this._wheelTurned = 0;
			}

			this._wheelAtMs = nowMs;
			this._wheelTurned += Math.Max(delta, 0);
			if (this._wheelTurned < MouseButtonGate.NOTCH)
			{
				return null;
			}

			this._wheelTurned %= MouseButtonGate.NOTCH;
			return target;
		}

		// A button's down was swallowed and its up hasn't come yet: removing the hook now would let that up through alone
		public bool AnySwallowed
		{
			get { return Array.IndexOf(this._states, State.SwallowedDown) >= 0; }
		}

		public static object Match(Keys button, Keys modifiers, bool winDown, MouseBinding[] bindings)
		{
			if (winDown || (bindings == null))
			{
				return null;
			}

			foreach (MouseBinding binding in bindings)
			{
				if (binding.Active && (binding.Button == button) && (binding.Modifiers == modifiers))
				{
					return binding.Target;
				}
			}

			// Among all of them, held back or not: as with a key, a held-back owner lets the event through and no other takes it
			int owner = HeldModifierRule.OwnerOf(button | modifiers, bindings,
				static binding => (binding.Button | binding.Modifiers, binding.TakesHeldModifiers));

			return ((owner >= 0) && bindings[owner].Active) ? bindings[owner].Target : null;
		}

		private static int IndexOf(Keys button)
		{
			switch (button)
			{
				case Keys.MButton:
					return 0;
				case Keys.XButton1:
					return 1;
				case Keys.XButton2:
					return 2;
				default:
					return -1;
			}
		}
	}
}
