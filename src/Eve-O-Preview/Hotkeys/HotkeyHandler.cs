using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	partial class HotkeyHandler : IDisposable
	{
		private static int _currentId;
		private const int MAX_ID = 0xBFFF;

		// Every registered handler, also the ones held back (see Hold)
		private static readonly List<HotkeyHandler> _registered = new List<HotkeyHandler>();
		private static HotkeyDisableMode _held;

		private static readonly HotkeyMessageWindow _messageWindow = new HotkeyMessageWindow();

		// Test seam: replaces Windows RegisterHotKey and MouseHotkeyHook registration with a fake. A static
		// field, never a settable property on a container-built type (rule).
		internal static Func<HotkeyHandler, bool> RegistrationHook;
		internal static Action<HotkeyHandler> UnregistrationHook;

		public static long LastQueuedMs { get; internal set; }

		#region Private fields
		private readonly int _hotkeyId;
		private bool _isHeld; // registered, but not with Windows (see Hold)
		private bool _clashLogged; // its key was found taken by another application while it is held back; logged once
		#endregion

		public HotkeyHandler(Keys hotkey)
		{
			this._hotkeyId = HotkeyHandler.TakeId();

			// Assign properties
			this.IsRegistered = false;

			this.KeyCode = hotkey;
		}

		// The next id in turn, passing over those of registered hotkeys: the ids come round again, and a press under a shared id
		// would run the older hotkey's action
		private static int TakeId()
		{
			int id = HotkeyHandler._currentId;
			while (HotkeyHandler._registered.Exists(handler => handler._hotkeyId == id))
			{
				id = (id + 1) & HotkeyHandler.MAX_ID;
			}

			HotkeyHandler._currentId = (id + 1) & HotkeyHandler.MAX_ID;
			return id;
		}

		public static void EnsureMessageWindow()
		{
			Debug.Assert(Thread.CurrentThread.GetApartmentState() == ApartmentState.STA || SynchronizationContext.Current != null, "Hotkey message window must be created on the UI thread.");
			HotkeyHandler._messageWindow.EnsureHandle();
		}

		public static IntPtr MessageWindowHandle => HotkeyHandler._messageWindow.EnsureHandle();

		internal int Id => this._hotkeyId;

		public void Dispose()
		{
			this.Unregister();
			GC.SuppressFinalize(this);
		}

		public bool IsRegistered { get; private set; }

		public Keys KeyCode { get; private set; }

		// What the hotkey is for, as the hotkeys log names it when its key is taken by another application, or when a profile key
		// is refused because this hotkey has it (optional)
		public string Name { get; set; }

		// The mode this hotkey turns on and off; that mode doesn't hold it back (see Hold)
		public HotkeyDisableMode Toggles { get; set; }

		// One action per press: a key held down doesn't repeat it (MOD_NOREPEAT), for a hotkey that flips something on and off or acts on
		// every client at once, which the keyboard's repeats would flip back and forth. Given before Register: Windows takes it with the key
		public bool NoRepeat { get; init; }

		// A middle or side mouse button or the wheel, alone or with modifiers: registered with MouseHotkeyHook instead of
		// RegisterHotKey
		private bool IsMouse
		{
			get { return HotkeyText.IsMouseHotkey(this.KeyCode & Keys.KeyCode); }
		}

		// For MouseHotkeyHook: registered and not held back
		public bool IsActiveMouseBinding
		{
			get { return this.IsRegistered && !this._isHeld; }
		}

		public event HandledEventHandler Pressed;

		// Replaces every subscriber; only for handlers with one owner
		public void Rebind(HandledEventHandler handler)
		{
			this.Pressed = handler;
		}

		// Called when a hotkey is pressed, before its action: brings the hold up to date (see HotkeyHold)
		public static Action BeforePressed { get; set; }

		// A key another application holds (once per handler, as it is logged), and a key that registered with Windows, each
		// with the key as the configuration writes it: the tray notice tells the player of the first and forgets the key at
		// the second (MainFormPresenter.OnHotkeyClashed). Both can come on the key-press path (ApplyHold runs from
		// BeforePressed), so whoever listens shows nothing right there
		public static Action<string> Clashed { get; set; }
		public static Action<string> RegisteredWithWindows { get; set; }

		// Holds the registered hotkeys back while any of these modes is in force, except each mode's own toggle hotkey,
		// or lets them go again. A hotkey held back is unregistered with Windows, so its key reaches the window in front
		// untouched; a hotkey registered meanwhile waits too. A mouse hotkey stays with MouseHotkeyHook, which lets its
		// button through while it is held back
		public static void Hold(HotkeyDisableMode held)
		{
			HotkeyHandler._held = held;

			foreach (HotkeyHandler handler in HotkeyHandler._registered)
			{
				handler.ApplyHold();
			}

			HotkeyHandler.ReconcileExtras();
			MouseHotkeyHook.Refresh();
		}

		private bool IsHeldBack()
		{
			return (HotkeyHandler._held & ~this.Toggles) != HotkeyDisableMode.None;
		}

		private void ApplyHold()
		{
			if (this.IsHeldBack() == this._isHeld)
			{
				return;
			}

			if (HotkeyHandler.RegistrationHook != null)
			{
				this._isHeld = !this._isHeld;
				return;
			}

			if (this.IsMouse)
			{
				// Stays with the hook, which lets its button through while it is held back (see Hold, which passes it on)
				this._isHeld = !this._isHeld;
			}
			else if (this._isHeld)
			{
				// Taken by another application meanwhile: stays held back and is tried again at the next change
				this._isHeld = !this.RegisterWithWindows();
				if (this._isHeld)
				{
					this.LogClash();
				}
				else
				{
					this.ClashEnded();
				}
			}
			else
			{
				HotkeyHandlerNativeMethods.UnregisterHotKey(HotkeyHandler.MessageWindowHandle, this._hotkeyId);
				this._isHeld = true;
			}
		}

		// Once, until the key works again; the text is a key as the configuration writes it
		private void LogClash()
		{
			if (!this._clashLogged)
			{
				this._clashLogged = true;
				string key = this.KeyText();
				HotkeyHold.LogNotRegistered(key, this.Name ?? "a hotkey", "another application holds it");
				HotkeyHandler.Clashed?.Invoke(key);
			}
		}

		// The key works again after a clash: it is logged and told again when it is taken again
		private void ClashEnded()
		{
			if (this._clashLogged)
			{
				this._clashLogged = false;
				HotkeyHandler.RegisteredWithWindows?.Invoke(this.KeyText());
			}
		}

		private string KeyText()
		{
			return new KeysConverter().ConvertToInvariantString(this.KeyCode);
		}

		// Whether a hotkey waits for RetryClashed: another application held its key, and the hold doesn't keep it back. HotkeyHold's check,
		// which retries them, runs while one waits
		public static bool AnyClashed
		{
			get
			{
				if (HotkeyHandler.RegistrationHook != null)
				{
					return false;
				}

				foreach (HotkeyHandler handler in HotkeyHandler._registered)
				{
					if (!handler.IsMouse && handler._isHeld && !handler.IsHeldBack())
					{
						return true;
					}
				}

				return HotkeyHandler.AnyExtraClashed();
			}
		}

		// Retries hotkeys that failed Windows registration due to a clash with another application
		public static void RetryClashed()
		{
			if (HotkeyHandler.RegistrationHook != null)
			{
				return;
			}

			foreach (HotkeyHandler handler in HotkeyHandler._registered.ToArray())
			{
				if (!handler.IsMouse && handler._isHeld && !handler.IsHeldBack())
				{
					if (handler.RegisterWithWindows())
					{
						handler._isHeld = false;
						handler.ClashEnded();
					}
				}
			}

			HotkeyHandler.RetryClashedExtras();
		}

		public bool Register()
		{
			// Check that we have not registered
			if (this.IsRegistered)
			{
				return false;
			}

			if (this.KeyCode == Keys.None)
			{
				return false;
			}

			// Left and right can't be hotkeys; they are refused when the profile is read already (see
			// ThumbnailConfiguration)
			if (HotkeyText.RefusalReason(this.KeyCode) != null)
			{
				return false;
			}

			if (HotkeyHandler.HolderOf(this.KeyCode) != null)
			{
				return false;
			}

			// A binding takes its combination from an extra registration, also inside a batch
			HotkeyHandler.RemoveExtra(this.KeyCode);

			if (HotkeyHandler.RegistrationHook != null)
			{
				bool registered = HotkeyHandler.RegistrationHook(this);
				if (registered)
				{
					this._isHeld = this.IsHeldBack();
					HotkeyHandler._registered.Add(this);
					this.IsRegistered = true;
				}

				HotkeyHandler.ReconcileExtras();
				return registered;
			}

			if (this.IsMouse)
			{
				// Like RegisterHotKey, a button with these modifiers can be registered once
				if (MouseHotkeyHook.IsTaken(this.KeyCode))
				{
					return false;
				}

				this._isHeld = this.IsHeldBack();
				HotkeyHandler._registered.Add(this);
				this.IsRegistered = true;
				MouseHotkeyHook.Add(this);
				return true;
			}

			// While hotkeys are held back, it's registered with Windows once they are let go. Its key is tried now: one that
			// another application holds fails here as it does when nothing is held back. It is logged and stays registered,
			// held, because the other application may let go (ApplyHold tries again at every hold change, and a slow timer
			// retries it); callers that don't check the result need nothing more. A key that registers is free: one told of
			// under an earlier handler (a reload, a profile switch) is told again when it is taken again
			this._isHeld = this.IsHeldBack();
			if (!this.RegisterWithWindows())
			{
				this._isHeld = true;
				this.LogClash();
			}
			else
			{
				HotkeyHandler.RegisteredWithWindows?.Invoke(this.KeyText());
				if (this._isHeld)
				{
					HotkeyHandlerNativeMethods.UnregisterHotKey(HotkeyHandler.MessageWindowHandle, this._hotkeyId);
				}
			}

			HotkeyHandler._registered.Add(this);

			this.IsRegistered = true;
			HotkeyHandler.ReconcileExtras();

			// We successfully registered
			return true;
		}

		// The registered handler of EVE-O's that has this key with the same modifiers, or null: Register refuses a key it has
		internal static HotkeyHandler HolderOf(Keys hotkey)
		{
			const Keys mask = Keys.KeyCode | Keys.Alt | Keys.Control | Keys.Shift;
			foreach (HotkeyHandler handler in HotkeyHandler._registered)
			{
				if ((handler.KeyCode & mask) == (hotkey & mask))
				{
					return handler;
				}
			}

			return null;
		}

		private bool RegisterWithWindows()
		{
			(uint key, uint modifiers) = this.NativeKey();

			// Register the hotkey
			return HotkeyHandlerNativeMethods.RegisterHotKey(HotkeyHandler.MessageWindowHandle, this._hotkeyId, modifiers, key);
		}

		// The key and its modifiers as RegisterHotKey takes them, and WM_HOTKEY gives them back
		private (uint Key, uint Modifiers) NativeKey()
		{
			return HotkeyHandler.NativeKeyOf(this.KeyCode, this.NoRepeat);
		}

		// A hotkey's key and modifiers as RegisterHotKey takes them: MOD_NOREPEAT with them for a hotkey that acts once per press (NoRepeat)
		internal static (uint Key, uint Modifiers) NativeKeyOf(Keys hotkey, bool noRepeat)
		{
			// Remove all modifiers from the 'main' hotkey
			uint key = (uint)hotkey & (~(uint)Keys.Alt) & (~(uint)Keys.Control) & (~(uint)Keys.Shift);

			// Get unmanaged version of the modifiers code
			uint modifiers = (hotkey.HasFlag(Keys.Alt) ? HotkeyHandlerNativeMethods.MOD_ALT : 0)
							 | (hotkey.HasFlag(Keys.Control) ? HotkeyHandlerNativeMethods.MOD_CONTROL : 0)
							 | (hotkey.HasFlag(Keys.Shift) ? HotkeyHandlerNativeMethods.MOD_SHIFT : 0)
							 | (noRepeat ? HotkeyHandlerNativeMethods.MOD_NOREPEAT : 0);

			return (key, modifiers);
		}

		public void Unregister()
		{
			// Check that we have registered
			if (!this.IsRegistered)
			{
				return;
			}

			this.IsRegistered = false;

			HotkeyHandler._registered.Remove(this);

			if (HotkeyHandler.RegistrationHook != null)
			{
				HotkeyHandler.UnregistrationHook?.Invoke(this);
				HotkeyHandler.ReconcileExtras();
				return;
			}

			if (this.IsMouse)
			{
				MouseHotkeyHook.Remove(this);
				return;
			}

			// Clean up after ourselves
			if (!this._isHeld)
			{
				HotkeyHandlerNativeMethods.UnregisterHotKey(HotkeyHandler.MessageWindowHandle, this._hotkeyId);
			}

			// After the key is free: its combination may go back to a switching hotkey
			HotkeyHandler.ReconcileExtras();
		}

		internal static bool DispatchMessage(ref Message message)
		{
			return HotkeyHandler.ProcessHotkey(ref message);
		}

		internal static void DeliverToWindow(ref Message message)
		{
			HotkeyHandler._messageWindow.ProcessMessage(ref message);
		}

		internal static bool ProcessHotkey(ref Message message)
		{
			if (message.Msg != (int)HotkeyHandlerNativeMethods.WM_HOTKEY)
			{
				return false;
			}

			int id = message.WParam.ToInt32();
			HotkeyHandler target = null;
			foreach (var handler in HotkeyHandler._registered)
			{
				if (handler.IsRegistered && handler._hotkeyId == id)
				{
					target = handler;
					break;
				}
			}

			bool asExtra = false;
			if (target == null)
			{
				target = HotkeyHandler.ExtraOwnerById(id);
				asExtra = target != null;
			}

			// If not found, check if it's a retired hotkey whose press Windows had already queued
			if (target == null && id >= 0)
			{
				foreach (var handler in HotkeyHandler._registered)
				{
					if (handler.IsRegistered && handler.HasKeyOfRetiredHotkey(message))
					{
						target = handler;
						break;
					}
				}

				if (target == null)
				{
					target = HotkeyHandler.ExtraOwnerOfRetiredPress(message);
					asExtra = target != null;
				}
			}

			if (target != null)
			{
				int msgTime = HotkeyHandlerNativeMethods.GetMessageTime();
				HotkeyHandler.LastQueuedMs = Math.Max(0, unchecked(Environment.TickCount - msgTime));
				try
				{
					target.Press(asExtra);
					return true;
				}
				finally
				{
					HotkeyHandler.LastQueuedMs = 0;
				}
			}

			return false;
		}

		// A press Windows queued for a hotkey that has been let go since: a profile switch, a reload or an edit in the
		// Hotkeys tab registers every hotkey anew, each under a new id, while the press still waits in the queue under
		// the old one. It goes to the hotkey that has its key now, as if pressed after the change, rather than to none:
		// a profile hotkey pressed while a reload ran was lost so (the lab, r027), and so could a key pressed just after
		// a profile hotkey, while the switch ran
		private bool HasKeyOfRetiredHotkey(Message message)
		{
			int id = message.WParam.ToInt32();
			if ((id < 0) || this._isHeld || HotkeyHandler.IsIdInUse(id))
			{
				return false;
			}

			long lParam = message.LParam.ToInt64();
			(uint key, uint modifiers) = this.NativeKey();
			return ((uint)((lParam >> 16) & 0xFFFF) == key) && HotkeyHandler.SameModifiers((uint)(lParam & 0xFFFF), modifiers);
		}

		// The modifiers of a WM_HOTKEY and of a registration name the same key: MOD_NOREPEAT is a flag of the registration, not part of the
		// key, so it counts on neither side (a press queued for a hotkey that repeated is the same key as one for a hotkey that does not)
		internal static bool SameModifiers(uint pressed, uint registered)
		{
			return (pressed & ~HotkeyHandlerNativeMethods.MOD_NOREPEAT) == (registered & ~HotkeyHandlerNativeMethods.MOD_NOREPEAT);
		}

		// MouseHotkeyHook swallowed this handler's button; posted to the UI thread. The hook decided with the handlers as they
		// were, and the press waits for the UI thread meanwhile: a profile switch, a reload or an edit in the Hotkeys tab
		// may have registered every hotkey anew since, so this handler is let go. As for a key (see HasKeyOfRetiredHotkey),
		// the press goes to the hotkey that has the button and modifiers now, as if pressed after the change, and to none
		// if there is none. pressed: the button with the modifiers that were down, which can be more than the handler names
		public void OnMouseButtonPressed(long postedAt = 0, Keys pressed = Keys.None)
		{
			HotkeyHandler target = this.IsRegistered
				? this
				: HotkeyHandler.OwnerAmong(HotkeyHandler._registered, (pressed != Keys.None) ? pressed : this.KeyCode);
			HotkeyHandler.PressedByMouse = true;
			HotkeyHandler.LastQueuedMs = postedAt != 0 ? Math.Max(0, unchecked(Environment.TickCount - (int)postedAt)) : 0;
			try
			{
				if (target == null)
				{
					HotkeyHandler.NoteMousePress(this, "no hotkey now");
				}
				target?.OnPressed();
			}
			finally
			{
				HotkeyHandler.PressedByMouse = false;
				HotkeyHandler.LastQueuedMs = 0;
			}
		}

		// True on the UI thread while the press of a mouse hotkey is acted on (OnMouseButtonPressed), so what the press starts
		// (a switch) can tell it from a key's: a button the hook swallowed gives EVE-O no foreground right, a key's press does
		public static bool PressedByMouse { get; private set; }

		private bool OnPressed()
		{
			return this.Press(asExtra: false);
		}

		private bool Press(bool asExtra)
		{
			// The hold may be due by now: a text box just got the focus, or another window just came to the front
			HotkeyHandler.BeforePressed?.Invoke();
			// An extra combination stands for itself: the handler's own key being refused plays no part
			if (asExtra ? this.IsHeldBack() : this._isHeld)
			{
				// Its key was taken before the hold caught up: no action
				HotkeyHandler.NoteMousePress(this, "held back, no action");
				return true;
			}

			HotkeyHandler.NoteMousePress(this, "acted on");

			// Before the action switches: the key's release would reach the client switched to
			if (asExtra)
			{
				KeyboardReleaseHook.Arm(this.KeyCode, Environment.TickCount64);
			}

			// Fire the event if we can
			HandledEventArgs handledEventArgs = new HandledEventArgs(false);
			this.Pressed?.Invoke(this, handledEventArgs);

			// Return whether we handled the event or not
			return handledEventArgs.Handled;
		}

		// One row in the mouse hotkeys log per press the hook swallowed, on the UI thread before its action: the hotkey it went
		// to, or none when a reload let the hook's hotkey go and no hotkey has the button now. Without it the log couldn't say
		// whether a swallowed button reached EVE-O (review matrix p05). A key's press writes nothing here
		private static void NoteMousePress(HotkeyHandler handler, string outcome)
		{
			if (!HotkeyHandler.PressedByMouse)
			{
				return;
			}

			MouseHotkeyHook.Note("press", HotkeyText.Format(handler.KeyCode) + " " + (handler.Name ?? "a hotkey") + ": " + outcome
				+ " queued_ms=" + HotkeyHandler.LastQueuedMs);
		}

		internal static void ResetStaticsForTesting()
		{
			HotkeyHandler._registered.Clear();
			HotkeyHandler._currentId = 0;
			HotkeyHandler._held = (HotkeyDisableMode)0;
			HotkeyHandler.BeforePressed = null;
			HotkeyHandler.Clashed = null;
			HotkeyHandler.RegisteredWithWindows = null;
			HotkeyHandler.LastQueuedMs = 0;
			HotkeyHandler.PressedByMouse = false;
			HotkeyHandler.RegistrationHook = null;
			HotkeyHandler.UnregistrationHook = null;
			HotkeyHandler.ResetExtrasForTesting();
		}
	}
}