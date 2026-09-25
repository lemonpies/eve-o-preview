using System;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// A mouse button bound as a hotkey (see MouseHotkeyHook): the button, the modifiers held with it, and the handler
	// it fires. A binding that is held back (see HotkeyHandler.Hold) stays listed but isn't active
	readonly struct MouseBinding
	{
		public MouseBinding(Keys button, Keys modifiers, object target, bool active)
		{
			this.Button = button;
			this.Modifiers = modifiers;
			this.Target = target;
			this.Active = active;
		}

		public Keys Button { get; }
		public Keys Modifiers { get; }
		public object Target { get; }
		public bool Active { get; }
	}

	// Decides for each middle and side button event whether EVE-O takes it. A down that fires a binding is swallowed,
	// and so is that button's next up; a down that went through has its up go through as well, whatever changed in
	// between (bindings, the hold, the GUI capturing). So no program ever sees a button go down and never come up.
	// Only the hook thread calls Down and Up; the bindings are an array the UI thread swaps as a whole. No Windows calls,
	// so the bookkeeping can be checked on its own
	sealed class MouseButtonGate
	{
		private enum State { Up, PassedDown, SwallowedDown }

		// Middle, X1, X2
		private readonly State[] _states = new State[3];

		// The button's down: the target of the binding it fires, or null to let it through. Modifiers must match the
		// binding exactly (Ctrl, Shift, Alt), as with RegisterHotKey; with a Win key down no binding matches, as Keys
		// can't hold Win. Capturing (the GUI records a button) lets every button through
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

			return null;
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
