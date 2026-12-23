using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.UI.Hotkeys
{
	// Which of the two held-modifier switches gives a hotkey the extra combinations; None never takes any
	enum SwitchKeyKind
	{
		None,
		CycleGroup,
		Character
	}

	// The extra registrations: with TakeHeldModifiers on for its kind, a switching hotkey is also registered under the combinations that hold
	// modifiers it doesn't name (HeldModifierRule), so it works while Ctrl, Shift or Alt is held. No input is sent. An extra
	// registration follows its owner's hold, and one another application holds is logged and retried, without a tray notice: the
	// player's own key works
	partial class HotkeyHandler
	{
		// Above the handlers' ids, which wrap at MAX_ID to the range below this; one id per combination, so two live registrations
		// never share one and a press queued under it always means the same keys
		private const int EXTRA_ID_BASE = 0x4000;
		private const Keys COMBINATION_MASK = Keys.KeyCode | Keys.Modifiers;

		private sealed class ExtraRegistration
		{
			public int Id;
			public HotkeyHandler Owner;
			public bool IsOn; // held by Windows (or, with RegistrationHook set, as if it were)
			public bool ClashLogged;
		}

		private static readonly Dictionary<Keys, ExtraRegistration> _extras = new Dictionary<Keys, ExtraRegistration>();
		private static HashSet<Keys> _reserved = new HashSet<Keys>();
		private static bool _cycleGroupsTakeHeldModifiers;
		private static bool _charactersTakeHeldModifiers;
		private static int _batchDepth;

		// A cycle group's key or a character's own hotkey: the only hotkeys that take extra combinations
		internal SwitchKeyKind SwitchKind { get; init; }

		// For MouseHotkeyHook: a mouse hotkey has no registrations, the hook applies the rule to each event
		internal bool TakesHeldModifiers => ((this.SwitchKind == SwitchKeyKind.CycleGroup) && HotkeyHandler._cycleGroupsTakeHeldModifiers)
			|| ((this.SwitchKind == SwitchKeyKind.Character) && HotkeyHandler._charactersTakeHeldModifiers);

		private static bool AnyKindTakesHeldModifiers => HotkeyHandler._cycleGroupsTakeHeldModifiers || HotkeyHandler._charactersTakeHeldModifiers;

		internal static IReadOnlySet<Keys> ReservedCombinations => HotkeyHandler._reserved;

		public static void TakeHeldModifiers(bool forCycleGroups, bool forCharacters)
		{
			HotkeyHandler._cycleGroupsTakeHeldModifiers = forCycleGroups;
			HotkeyHandler._charactersTakeHeldModifiers = forCharacters;
			HotkeyHandler.ReconcileExtras();
			MouseHotkeyHook.Refresh();
		}

		// Combinations no extra takes: the profile's character hotkeys, whether or not the character is logged in
		public static void SetReservedCombinations(IEnumerable<Keys> combinations)
		{
			HotkeyHandler._reserved = new HashSet<Keys>(combinations.Select(combination => combination & HotkeyHandler.COMBINATION_MASK));
			HotkeyHandler.ReconcileExtras();
			MouseHotkeyHook.Refresh();
		}

		// Many hotkeys registered and let go in a row: the extras are brought in line once, at the last EndBatch
		public static void BeginBatch()
		{
			HotkeyHandler._batchDepth++;
		}

		public static void EndBatch()
		{
			HotkeyHandler._batchDepth--;
			HotkeyHandler.ReconcileExtras();
		}

		// Brings the extra registrations in line with the registered hotkeys, the setting and the hold
		public static void ReconcileExtras()
		{
			if ((HotkeyHandler._batchDepth > 0) || (!HotkeyHandler.AnyKindTakesHeldModifiers && (HotkeyHandler._extras.Count == 0)))
			{
				return;
			}

			Dictionary<Keys, HotkeyHandler> wanted = HotkeyHandler.WantedExtras();

			foreach (Keys combination in HotkeyHandler._extras.Keys.Where(combination => !wanted.ContainsKey(combination)).ToList())
			{
				HotkeyHandler.RemoveExtra(combination);
			}

			foreach (KeyValuePair<Keys, HotkeyHandler> pair in wanted)
			{
				if (!HotkeyHandler._extras.TryGetValue(pair.Key, out ExtraRegistration extra))
				{
					extra = new ExtraRegistration { Id = HotkeyHandler.ExtraIdOf(pair.Key) };
					HotkeyHandler._extras.Add(pair.Key, extra);
				}

				// A new owner of a registered combination needs no Windows call
				extra.Owner = pair.Value;
				HotkeyHandler.ApplyExtraHold(pair.Key, extra);
			}
		}

		internal static HotkeyHandler ExtraOwnerOf(Keys combination)
		{
			return HotkeyHandler._extras.TryGetValue(combination & HotkeyHandler.COMBINATION_MASK, out ExtraRegistration extra) ? extra.Owner : null;
		}

		// Without Windows calls, for a test that has let its simulated desktop go
		internal static void ResetExtrasForTesting()
		{
			HotkeyHandler._extras.Clear();
			HotkeyHandler._reserved = new HashSet<Keys>();
			HotkeyHandler._cycleGroupsTakeHeldModifiers = false;
			HotkeyHandler._charactersTakeHeldModifiers = false;
			HotkeyHandler._batchDepth = 0;
		}

		private static Dictionary<Keys, HotkeyHandler> WantedExtras()
		{
			Dictionary<Keys, HotkeyHandler> wanted = new Dictionary<Keys, HotkeyHandler>();
			if (!HotkeyHandler.AnyKindTakesHeldModifiers)
			{
				return wanted;
			}

			List<HotkeyHandler> keyboard = HotkeyHandler._registered.Where(handler => !handler.IsMouse).ToList();
			foreach (Keys keyCode in keyboard.Where(handler => handler.TakesHeldModifiers).Select(handler => handler.KeyCode & Keys.KeyCode).Distinct())
			{
				for (int bits = 0; bits < 8; bits++)
				{
					Keys combination = keyCode | (((bits & 4) != 0) ? Keys.Control : Keys.None)
						| (((bits & 2) != 0) ? Keys.Shift : Keys.None)
						| (((bits & 1) != 0) ? Keys.Alt : Keys.None);
					HotkeyHandler owner = HotkeyHandler.OwnerAmong(keyboard, combination);
					if ((owner != null) && ((owner.KeyCode & HotkeyHandler.COMBINATION_MASK) != combination))
					{
						wanted[combination] = owner;
					}
				}
			}

			return wanted;
		}

		private static HotkeyHandler OwnerAmong(List<HotkeyHandler> handlers, Keys combination)
		{
			int owner = HeldModifierRule.OwnerOf(combination, handlers, static handler => (handler.KeyCode, handler.TakesHeldModifiers), HotkeyHandler._reserved);
			return (owner >= 0) ? handlers[owner] : null;
		}

		private static int ExtraIdOf(Keys combination)
		{
			int modifiers = (((combination & Keys.Control) != Keys.None) ? 4 : 0)
				| (((combination & Keys.Shift) != Keys.None) ? 2 : 0)
				| (((combination & Keys.Alt) != Keys.None) ? 1 : 0);

			return HotkeyHandler.EXTRA_ID_BASE | ((int)(combination & Keys.KeyCode) << 3) | modifiers;
		}

		private static void RemoveExtra(Keys combination)
		{
			if (HotkeyHandler._extras.Remove(combination & HotkeyHandler.COMBINATION_MASK, out ExtraRegistration extra) && extra.IsOn)
			{
				HotkeyHandler.UnregisterExtra(extra);
			}
		}

		private static void UnregisterExtra(ExtraRegistration extra)
		{
			if (HotkeyHandler.RegistrationHook == null)
			{
				HotkeyHandlerNativeMethods.UnregisterHotKey(HotkeyHandler.MessageWindowHandle, extra.Id);
			}

			extra.IsOn = false;
		}

		// Off Windows while its owner is held back, otherwise registered; one Windows refuses is tried again at the next call
		private static void ApplyExtraHold(Keys combination, ExtraRegistration extra)
		{
			bool wanted = !extra.Owner.IsHeldBack();
			if (wanted == extra.IsOn)
			{
				return;
			}

			if (!wanted)
			{
				HotkeyHandler.UnregisterExtra(extra);
				return;
			}

			if (HotkeyHandler.RegistrationHook != null)
			{
				extra.IsOn = true;
				return;
			}

			(uint key, uint modifiers) = HotkeyHandler.NativeKeyOf(combination, extra.Owner.NoRepeat);
			extra.IsOn = HotkeyHandlerNativeMethods.RegisterHotKey(HotkeyHandler.MessageWindowHandle, extra.Id, modifiers, key);
			if (extra.IsOn)
			{
				extra.ClashLogged = false;
			}
			else if (!extra.ClashLogged)
			{
				extra.ClashLogged = true;
				HotkeyHold.LogNotRegistered(HotkeyText.Format(combination), extra.Owner.Name ?? "a hotkey", "another application holds it");
			}
		}

		private static bool AnyExtraClashed()
		{
			return HotkeyHandler._extras.Values.Any(extra => !extra.IsOn && !extra.Owner.IsHeldBack());
		}

		private static void RetryClashedExtras()
		{
			foreach (KeyValuePair<Keys, ExtraRegistration> pair in HotkeyHandler._extras)
			{
				HotkeyHandler.ApplyExtraHold(pair.Key, pair.Value);
			}
		}

		// Handler owning the extra registration with this id, or null
		private static HotkeyHandler ExtraOwnerById(int id)
		{
			HotkeyHandler owner = HotkeyHandler._extras.Values.FirstOrDefault(extra => extra.Id == id)?.Owner;
			return ((owner != null) && owner.IsRegistered) ? owner : null;
		}

		private static bool IsIdInUse(int id)
		{
			return HotkeyHandler._registered.Exists(handler => handler._hotkeyId == id) || HotkeyHandler._extras.Values.Any(extra => extra.Id == id);
		}

		// A press queued under an id that is gone, of a combination no hotkey names now: the hotkey that takes it by the rule
		private static HotkeyHandler ExtraOwnerOfRetiredPress(Message message)
		{
			int id = message.WParam.ToInt32();
			if (!HotkeyHandler.AnyKindTakesHeldModifiers || (id < 0) || HotkeyHandler.IsIdInUse(id))
			{
				return null;
			}

			long lParam = message.LParam.ToInt64();
			uint pressed = (uint)(lParam & 0xFFFF);
			Keys combination = (Keys)((lParam >> 16) & 0xFFFF)
				| (((pressed & HotkeyHandlerNativeMethods.MOD_CONTROL) != 0) ? Keys.Control : Keys.None)
				| (((pressed & HotkeyHandlerNativeMethods.MOD_SHIFT) != 0) ? Keys.Shift : Keys.None)
				| (((pressed & HotkeyHandlerNativeMethods.MOD_ALT) != 0) ? Keys.Alt : Keys.None);

			HotkeyHandler owner = HotkeyHandler.OwnerAmong(HotkeyHandler._registered, combination);
			// A hotkey that names the combination had its turn already (HasKeyOfRetiredHotkey): held, it takes nothing
			return ((owner != null) && ((owner.KeyCode & HotkeyHandler.COMBINATION_MASK) != combination)) ? owner : null;
		}
	}
}
