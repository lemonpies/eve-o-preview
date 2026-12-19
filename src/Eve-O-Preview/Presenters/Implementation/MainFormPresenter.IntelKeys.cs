using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// the 05 Intel page's three key boxes as the drawn page shows their refusals. A key refused at its capture is said by the approved
	// rows (D44: c220764313 and its family) in the line under its box; a key another application holds takes the refused look on its box
	// and one reason line on its card (D45), until it registers
	public partial class MainFormPresenter
	{
		// The keys another application holds now, as HotkeyHandler writes them (its Clashed and RegisteredWithWindows callbacks)
		private readonly HashSet<string> _clashedKeys = new HashSet<string>(StringComparer.Ordinal);

		// Why a 05 key box refuses a key, as the approved rows say it, or null: a profile's switch key first (d8f2b70aac), then the profile's
		// own hotkeys in HotkeySlotsOf's order (DrawnHotkeyUsesOf), as RefusalOfKey finds them: a character's or an app's key (734a499935,
		// dda8b2f1ba), a cycle group's (3cfc45fa57, 8af90a4179), and every other by its drawn name (c220764313)
		private HotkeyRefusal DrawnRefusalOfKey(Keys key, List<string> ownList = null, string ownClient = null)
		{
			if (key == Keys.None)
			{
				return null;
			}

			string keyText = this._configuration.KeyToString(key);
			foreach (KeyValuePair<string, string> entry in this._configurationStorage.GetProfileHotkeys())
			{
				if (this._configuration.StringToKey(entry.Value) == key)
				{
					return new HotkeyRefusal("d8f2b70aac", keyText, entry.Key);
				}
			}

			// The same keys in the same order as HotkeySlotsOf lists them, which knows the list each is in: the keys of the list being
			// edited (ownList) don't refuse their own list
			List<(Keys Key, string Use, List<string> Owner, string ClientTitle)> slots = MainFormPresenter.HotkeySlotsOf(this._configuration).ToList();
			int at = -1;
			foreach ((Keys slotKey, string row, string arg) in MainFormPresenter.DrawnHotkeyUsesOf(this._configuration))
			{
				at++;
				if (slotKey != key || (ownList != null && ReferenceEquals(slots[at].Owner, ownList))
					|| (ownClient != null && string.Equals(slots[at].ClientTitle, ownClient, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}

				switch (row)
				{
					case "0325ca450d":
						return new HotkeyRefusal("734a499935", keyText, arg);
					case "04700c975a":
						return new HotkeyRefusal("dda8b2f1ba", keyText, arg);
					case "15bcc7687a":
						return new HotkeyRefusal("3cfc45fa57", keyText, arg);
					case "411402ce54":
						return new HotkeyRefusal("8af90a4179", keyText, arg);
					default:
						return new HotkeyRefusal("c220764313", keyText, null, row);
				}
			}

			return null;
		}

		// A key another application took (Clashed) or that registered with Windows (RegisteredWithWindows): the boxes are told after the
		// turn, as either can come on the key-press path (HotkeyHandler.ApplyHold)
		private void NoteKeyClash(string key, bool clashed)
		{
			if ((key != null) && (clashed ? this._clashedKeys.Add(key) : this._clashedKeys.Remove(key)))
			{
				this._dispatcher.BeginInvoke(new Action(this.PushIntelHotkeysHeld));
			}
		}

		// The 05 boxes whose registered key another application holds (D45)
		private void PushIntelHotkeysHeld()
		{
			List<IntelHotkeyBox> held = new List<IntelHotkeyBox>();
			if ((this._intelHotkeyHandler != null) && this.IsClashed(this._intelHotkeyHandler))
			{
				held.Add(IntelHotkeyBox.Paste);
			}

			foreach ((DotlanAction action, IntelHotkeyBox box) in new[] { (DotlanAction.FrontSystem, IntelHotkeyBox.CurrentSystem), (DotlanAction.Clipboard, IntelHotkeyBox.CopiedName) })
			{
				if (this._dotlanHotkeyHandlers.TryGetValue(action, out HotkeyHandler handler) && this.IsClashed(handler))
				{
					held.Add(box);
				}
			}

			this.View.SetIntelHotkeysHeld(held);
			this.PushGeneralHotkeysHeld();
			this.PushClientHotkeysHeld();
			this.PushCycleGroupHotkeysHeld();
			this.PushHotkeyListHeld();
		}

		// A handler's key as HotkeyHandler names it in its callbacks (KeysConverter's invariant text)
		private bool IsClashed(HotkeyHandler handler)
		{
			return this._clashedKeys.Contains(new KeysConverter().ConvertToInvariantString(handler.KeyCode));
		}
	}
}
