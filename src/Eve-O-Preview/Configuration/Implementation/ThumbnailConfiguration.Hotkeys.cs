using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ThumbnailConfiguration
	{
        // Single shared converter used by all hotkey (de)serialization below.
        private static readonly KeysConverter _hotkeyConverter = new KeysConverter();

        public Keys GetClientHotkey(string currentClient)
        {
            return this.ClientHotkey.TryGetValue(currentClient, out string hotkey)
                ? ParseHotkey(hotkey)
                : Keys.None;
        }

        public void SetClientHotkey(string currentClient, Keys hotkey)
        {
            this.ClientHotkey[currentClient] = HotkeyText.Format(hotkey);
        }

        // Every client with a hotkey of its own, and that key
        public IReadOnlyList<KeyValuePair<string, Keys>> GetClientHotkeys()
        {
            return (this.ClientHotkey ?? new Dictionary<string, string>())
                .Select(entry => new KeyValuePair<string, Keys>(entry.Key, ParseHotkey(entry.Value)))
                .Where(entry => entry.Value != Keys.None)
                .ToList();
        }

        public Keys StringToKey(string hotkey)
        {
            return ParseHotkey(hotkey);
        }

        public string KeyToString(Keys hotkey)
        {
            return HotkeyText.Format(hotkey);
        }

        // Exception-safe + case-tolerant hotkey parsing (issue #15).
        // KeysConverter.ConvertFromInvariantString THROWS on an unknown token (e.g. lowercase
        // "f1" or "a") rather than returning null, so the old "!= null" guard was dead code and
        // the exception bubbled up during startup hotkey registration, crashing the app.
        // This never throws: an unparseable entry is recovered if possible, otherwise ignored.
        // Mouse buttons are hotkey strings like any other ("MButton", "XButton1", "Ctrl+XButton2"),
        // and so is the wheel ("Ctrl+WheelUp", "WheelLeft", see HotkeyText). What can't be a hotkey
        // ("LButton", "RButton") is refused and logged.
        private static Keys ParseHotkey(string hotkey)
        {
            if (!HotkeyText.TryParseWheel(hotkey, ParseHotkeyText, out Keys keys))
            {
                keys = ParseHotkeyText(hotkey);
            }

            string refusal = HotkeyText.RefusalReason(keys);
            if (refusal != null)
            {
                RefuseHotkey(hotkey, refusal);
                return Keys.None;
            }

            return keys;
        }

        private static Keys ParseHotkeyText(string hotkey)
        {
            if (string.IsNullOrWhiteSpace(hotkey))
            {
                return Keys.None;
            }

            // 1) Honor the exact string first (preserves every existing valid config verbatim).
            if (TryConvert(hotkey, out Keys keys))
            {
                return keys;
            }

            // 2) Recover bad casing by canonicalizing each token against the Keys enum ("f1" -> "F1").
            string normalized = NormalizeHotkey(hotkey);
            if ((normalized != null) && TryConvert(normalized, out keys))
            {
                return keys;
            }

            // 3) Give up gracefully instead of throwing.
            return Keys.None;
        }

        // The same entry is parsed again at every hotkey refresh; it is logged once.
        private static readonly HashSet<string> _refusedHotkeys = new HashSet<string>();

        private static void RefuseHotkey(string hotkey, string reason)
        {
            lock (_refusedHotkeys)
            {
                if (!_refusedHotkeys.Add(hotkey))
                {
                    return;
                }
            }

            MouseHotkeyHook.Note("refused", "profile hotkey '" + hotkey + "' ignored: " + reason);
        }

        private static bool TryConvert(string hotkey, out Keys keys)
        {
            try
            {
                object raw = _hotkeyConverter.ConvertFromInvariantString(hotkey);
                keys = raw != null ? (Keys)raw : Keys.None;
                return raw != null;
            }
            // Invalid, unparseable, or unrecognized hotkey string
            catch (Exception)
            {
                keys = Keys.None;
                return false;
            }
        }

        private static string NormalizeHotkey(string hotkey)
        {
            string[] parts = hotkey.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0)
                {
                    return null;
                }

                // Canonicalize via the enum where possible; leave modifier words (Ctrl/Alt/Shift)
                // untouched for KeysConverter to interpret.
                parts[i] = Enum.TryParse(token, ignoreCase: true, out Keys k) && Enum.IsDefined(typeof(Keys), k)
                    ? k.ToString()
                    : token;
            }

            return string.Join("+", parts);
        }
	}
}
