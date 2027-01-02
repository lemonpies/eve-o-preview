using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Keys = System.Windows.Forms.Keys;

namespace EveOPreview.Configuration.Import
{
	// The hotkeys and hotkey groups of an EVE-Maj Preview profile. A hotkey is one text or a list of up to three: a code as it saves them
	// ("0x0278": the low byte is the virtual key, the next four bits the modifiers) or a name a player may write in the file ("Ctrl+Alt+F9")
	public static partial class ProfileImportReader
	{
		private sealed partial class EveMajConversion
		{
			private const int AltBit = 0x1;
			private const int CtrlBit = 0x2;
			private const int ShiftBit = 0x4;
			private const int WinBit = 0x8;

			// The virtual keys it gives the wheel, which has none in Windows
			private const int WheelUpCode = 0x0A;
			private const int WheelDownCode = 0x0B;

			// Its key names that aren't the Keys names of EVE-O's own hotkey text; the punctuation as on a US keyboard
			private static readonly Dictionary<string, Keys> KeyNames = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
			{
				{ "Enter", Keys.Return }, { "Backspace", Keys.Back }, { "CapsLock", Keys.CapsLock }, { "ScrollLock", Keys.Scroll }, { "Menu", Keys.Apps },
				{ "NumpadMultiply", Keys.Multiply }, { "NumpadAdd", Keys.Add }, { "NumpadSubtract", Keys.Subtract }, { "NumpadDecimal", Keys.Decimal },
				{ "NumpadDivide", Keys.Divide }, { "MediaNext", Keys.MediaNextTrack }, { "MediaPrevious", Keys.MediaPreviousTrack },
				{ "WheelUp", HotkeyText.WheelUp }, { "WheelDown", HotkeyText.WheelDown },
				{ "Ctrl", Keys.ControlKey }, { "Control", Keys.ControlKey }, { "Alt", Keys.Menu }, { "Shift", Keys.ShiftKey },
				{ "Win", Keys.LWin }, { "LWin", Keys.LWin }, { "RWin", Keys.RWin },
				{ ";", Keys.Oem1 }, { ":", Keys.Oem1 }, { "=", Keys.Oemplus }, { ",", Keys.Oemcomma }, { "-", Keys.OemMinus }, { "_", Keys.OemMinus },
				{ ".", Keys.OemPeriod }, { ">", Keys.OemPeriod }, { "/", Keys.Oem2 }, { "?", Keys.Oem2 }, { "`", Keys.Oem3 }, { "~", Keys.Oem3 },
				{ "[", Keys.Oem4 }, { "{", Keys.Oem4 }, { "\\", Keys.Oem5 }, { "|", Keys.Oem5 }, { "]", Keys.Oem6 }, { "}", Keys.Oem6 },
				{ "'", Keys.Oem7 }, { "\"", Keys.Oem7 }, { "<", Keys.Oem102 }, { "!", Keys.Oem8 }
			};

			private void ConvertHotkeys()
			{
				const ProfileImportSection section = ProfileImportSection.CycleAndHotkeys;
				JObject hotkeys = EveMajConversion.Section(this._root, "hotkeys");
				this.TakeSwitch(hotkeys, "requireEveFocus", "hotkeys.requireEveFocus", section, "ContextualDisable");
				// Exact modifiers: a cycle key held with another modifier does nothing. EVE-O's setting says that it still works
				this.TakeSwitch(hotkeys, "exactHotkeyModifiers", "hotkeys.exactHotkeyModifiers", section, "SwitchKeysWithHeldModifiers", true);
				this.ConvertAppHotkey(hotkeys, "hotkeyMinimizeAll", "MinimizeAllClientsHotkeys");
				this.ConvertAppHotkey(hotkeys, "hotkeyToggleVisibility", "ToggleHideAllPreviewsHotkeys");
				this.ConvertAppHotkey(hotkeys, "hotkeySuspend", "ToggleHotkeysHotkeys");
			}

			private void ConvertAppHotkey(JObject hotkeys, string key, string target)
			{
				List<KeyValuePair<string, string>> read = this.TakeKeys(hotkeys, key, "hotkeys." + key);
				if (read.Count == 0)
				{
					return;
				}

				this._eveo[target] = JArray.FromObject(read.Select(pair => pair.Value));
				foreach (KeyValuePair<string, string> pair in read)
				{
					this.Converted(target, ProfileImportSection.CycleAndHotkeys, "hotkeys." + key, pair.Key, pair.Value);
				}
			}

			private void TakeCharacterHotkeys(JObject character, string title, string path)
			{
				KeyHolder holder = new KeyHolder(KnownCharacters.NameOfTitle(title) ?? title, path);
				holder.Titles.Add(title);
				holder.Forward.AddRange(this.TakeKeys(character, "hotkey", path));
				if (holder.Forward.Count > 0)
				{
					this._characterKeys.Add(holder);
				}
			}

			// A key several characters have becomes their cycle group (SharedKeys); of the keys a character has alone, EVE-O holds the first
			private void ConvertCharacterHotkeys()
			{
				const ProfileImportSection section = ProfileImportSection.CycleAndHotkeys;
				List<KeyChain> shared = EveMajConversion.ChainsOf(this._characterKeys).Where(chain => chain.Holders.Count > 1).ToList();
				this._cycleChains.AddRange(shared);
				HashSet<string> sharedKeys = new HashSet<string>(shared.SelectMany(chain => chain.Forward), StringComparer.Ordinal);
				foreach (KeyHolder character in this._characterKeys)
				{
					string title = character.Titles[0];
					List<KeyValuePair<string, string>> own = character.Forward.Where(pair => !sharedKeys.Contains(pair.Value)).ToList();
					if (own.Count == 0)
					{
						continue;
					}

					this._characterHotkeys[title] = own[0].Value;
					this.Converted($"ClientHotkey[{title}]", section, character.Path, own[0].Key, own[0].Value);
					foreach (KeyValuePair<string, string> extra in own.Skip(1))
					{
						this._dropped.Add(new ProfileImportEntry(section, $"{character.Path}[{extra.Value}]", ImportEntryKind.Dropped, extra.Key, null, "extra key",
							"extra key dropped: EVE-BridgeView supports one hotkey per client"));
					}
				}
			}

			private void ConvertHotkeyGroups()
			{
				const ProfileImportSection section = ProfileImportSection.CycleAndHotkeys;
				if (!(this._root["hotkeyGroups"] is JArray groups))
				{
					return;
				}

				this._root.Remove("hotkeyGroups");
				List<KeyHolder> holders = new List<KeyHolder>();
				int number = 0;
				foreach (JToken token in groups)
				{
					number++;
					if (!(token is JObject group))
					{
						this.Unparseable($"hotkeyGroups[{number}]", section, token, "not a hotkey group");
						continue;
					}

					// A group without a name is listed there by its number
					string name = EveMajConversion.StringOf(group["name"])?.Trim();
					name = string.IsNullOrEmpty(name) ? "Hotkey Group " + EveMajConversion.Text(number) : name;
					string path = $"hotkeyGroups[{name}]";
					group.Remove("name");

					KeyHolder holder = new KeyHolder(name, path);
					foreach (string member in EveMajConversion.StringsOf(group["characters"]))
					{
						string title = this.TitleOf(member, path + ".characters", section);
						if (title != null)
						{
							holder.Titles.Add(title);
						}
					}

					group.Remove("characters");
					holder.HasLoginScreens = this.TakeBool(group, "includeNotLoggedIn", path + ".includeNotLoggedIn", section, out bool loginScreens) && loginScreens;
					holder.Forward.AddRange(this.TakeKeys(group, "forwardKey", path + ".forwardKey"));
					holder.Backward.AddRange(this.TakeKeys(group, "backwardKey", path + ".backwardKey"));
					this.DropItemRest(group, path, section);
					if ((holder.Titles.Count == 0) && !holder.HasLoginScreens)
					{
						this._dropped.Add(new ProfileImportEntry(section, path, ImportEntryKind.Dropped, null, null, "empty cycle group dropped", "empty cycle group dropped"));
						continue;
					}

					holders.Add(holder);
				}

				// Before the characters' groups: of a key that a hotkey group and characters have, the hotkey group's cycle runs there too
				this._cycleChains.InsertRange(0, EveMajConversion.ChainsOf(holders));
			}

			// The hotkeys of a setting that EVE-O can hold, each as the file has it with EVE-O's text; the others are reported
			private List<KeyValuePair<string, string>> TakeKeys(JObject from, string key, string path)
			{
				const ProfileImportSection section = ProfileImportSection.CycleAndHotkeys;
				List<KeyValuePair<string, string>> read = new List<KeyValuePair<string, string>>();
				JToken token = this.TakeToken(from, key);
				if (token == null)
				{
					return read;
				}

				foreach (JToken item in (token as JArray) ?? (IEnumerable<JToken>)new[] { token })
				{
					string text = EveMajConversion.StringOf(item)?.Trim();
					// An empty one is a hotkey left unset
					if (text?.Length == 0)
					{
						continue;
					}

					if ((text == null) || !EveMajConversion.TryReadKey(text, out Keys keyCode, out int modifiers))
					{
						this._dropped.Add(new ProfileImportEntry(section, path, ImportEntryKind.Dropped, text ?? item.ToString(Formatting.None), null, "unparseable", "unparseable hotkey"));
						continue;
					}

					string formatted = null;
					string refusal = EveMajConversion.RefusalOf(keyCode, modifiers);
					if ((refusal == null) && ProfileImportHelpers.TryBuildHotkey((modifiers & CtrlBit) != 0, (modifiers & AltBit) != 0, (modifiers & ShiftBit) != 0,
						HotkeyText.Format(keyCode), candidate => $"unparseable hotkey candidate '{candidate}'", out _, out formatted, out refusal))
					{
						if (read.All(pair => pair.Value != formatted))
						{
							read.Add(new KeyValuePair<string, string>(text, formatted));
						}

						continue;
					}

					this._dropped.Add(new ProfileImportEntry(section, path, ImportEntryKind.Dropped, text, null, "refused", refusal));
				}

				return read;
			}

			// Why EVE-O can't hold the hotkey, or null: it has no Windows key, and no modifier as the key itself
			private static string RefusalOf(Keys keyCode, int modifiers)
			{
				bool windowsKey = (keyCode == Keys.LWin) || (keyCode == Keys.RWin);
				if (windowsKey || ((modifiers & WinBit) != 0))
				{
					return $"non-modifier combo '{(windowsKey ? "Win" : "Win+" + HotkeyText.Format(keyCode))}' is not supported";
				}

				return (keyCode == Keys.ControlKey) || (keyCode == Keys.ShiftKey) || (keyCode == Keys.Menu) || ((keyCode >= Keys.LShiftKey) && (keyCode <= Keys.RMenu))
					? "a modifier can't be a hotkey by itself"
					: null;
			}

			private static bool TryReadKey(string text, out Keys keyCode, out int modifiers)
			{
				modifiers = 0;
				if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
				{
					keyCode = Keys.None;
					if (!int.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code) || (code < 0) || (code > 0xFFF))
					{
						return false;
					}

					modifiers = code >> 8;
					return EveMajConversion.TryKeyOf(code & 0xFF, out keyCode);
				}

				string[] parts = text.Split('+');
				foreach (string part in parts.Take(parts.Length - 1))
				{
					int bit = EveMajConversion.ModifierOf(part.Trim());
					if (bit == 0)
					{
						keyCode = Keys.None;
						return false;
					}

					modifiers |= bit;
				}

				return EveMajConversion.TryKeyNamed(parts[parts.Length - 1].Trim(), out keyCode);
			}

			// The key of a virtual-key code, its wheel codes as EVE-O's own
			private static bool TryKeyOf(int code, out Keys keyCode)
			{
				keyCode = code == WheelUpCode ? HotkeyText.WheelUp : code == WheelDownCode ? HotkeyText.WheelDown : (Keys)code;
				return (keyCode != Keys.None) && (HotkeyText.IsWheel(keyCode) || Enum.IsDefined(typeof(Keys), keyCode));
			}

			private static bool TryKeyNamed(string name, out Keys keyCode)
			{
				if (EveMajConversion.KeyNames.TryGetValue(name, out keyCode))
				{
					return true;
				}

				if (name.StartsWith("VK", StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
				{
					return (code <= 0xFF) && EveMajConversion.TryKeyOf(code, out keyCode);
				}

				// F keys, letters, digits, Numpad0 to 9 and the rest have the names EVE-O's own hotkey text reads
				keyCode = HotkeyText.Parse(name);
				return keyCode != Keys.None;
			}

			private static int ModifierOf(string name)
			{
				switch (name.ToUpperInvariant())
				{
					case "ALT":
						return AltBit;
					case "CTRL":
					case "CONTROL":
						return CtrlBit;
					case "SHIFT":
						return ShiftBit;
					case "WIN":
					case "LWIN":
					case "RWIN":
						return WinBit;
					default:
						return 0;
				}
			}
		}
	}
}
