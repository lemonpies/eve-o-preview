using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Newtonsoft.Json;

namespace EveOPreview.Configuration
{
    public sealed class ProfileHotkeys : IProfileHotkeys
    {
        private readonly Dictionary<string, Keys> _hotkeys;
        private static readonly KeysConverter _converter = new KeysConverter();

        public ProfileHotkeys()
        {
            this._hotkeys = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyDictionary<string, Keys> GetAll()
        {
            return new Dictionary<string, Keys>(this._hotkeys, StringComparer.OrdinalIgnoreCase);
        }

        public Keys GetHotkey(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return Keys.None;
            }

            return this._hotkeys.TryGetValue(profileName, out Keys key) ? key : Keys.None;
        }

        public string GetHotkeyString(string profileName)
        {
            Keys key = this.GetHotkey(profileName);
            return (key == Keys.None) ? string.Empty : KeyToString(key);
        }

        public void SetHotkey(string profileName, Keys hotkey)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return;
            }

            if (hotkey == Keys.None)
            {
                this._hotkeys.Remove(profileName);
            }
            else
            {
                this._hotkeys[profileName] = hotkey;
            }
        }

        public void SetHotkey(string profileName, string hotkeyString)
        {
            this.SetHotkey(profileName, StringToKey(hotkeyString));
        }

        public bool DeleteProfile(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return false;
            }

            return this._hotkeys.Remove(profileName);
        }

        public bool RenameProfile(string oldName, string newName)
        {
            if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName))
            {
                return false;
            }

            if (!this._hotkeys.TryGetValue(oldName, out Keys key))
            {
                return false;
            }

            this._hotkeys.Remove(oldName);
            if (key != Keys.None)
            {
                this._hotkeys[newName] = key;
            }

            return true;
        }

        public void Clear()
        {
            this._hotkeys.Clear();
        }

        public void Load(string filePath)
        {
            this.Clear();

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return;
            }

            try
            {
                string json = File.ReadAllText(filePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return;
                }

                Dictionary<string, string> raw = JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                if (raw == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, string> kvp in raw)
                {
                    if (string.IsNullOrWhiteSpace(kvp.Key))
                    {
                        continue;
                    }

                    Keys key = StringToKey(kvp.Value);
                    if (key != Keys.None)
                    {
                        this._hotkeys[kvp.Key] = key;
                    }
                }
            }
            catch (Exception)
            {
                // A corrupt or unreadable file is handled gracefully without crashing.
            }
        }

        public void Save(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                Dictionary<string, string> toSerialize = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, Keys> kvp in this._hotkeys)
                {
                    if (kvp.Value != Keys.None)
                    {
                        toSerialize[kvp.Key] = KeyToString(kvp.Value);
                    }
                }

                string json = JsonConvert.SerializeObject(toSerialize, Formatting.Indented);
                File.WriteAllText(filePath, json);
            }
            catch (IOException)
            {
            }
        }

        public static string KeyToString(Keys key)
        {
            return _converter.ConvertToInvariantString(key);
        }

        public static Keys StringToKey(string hotkey)
        {
            if (string.IsNullOrWhiteSpace(hotkey))
            {
                return Keys.None;
            }

            try
            {
                return (Keys)_converter.ConvertFromInvariantString(hotkey);
            }
            catch
            {
                // Fall back to token canonicalization (e.g. "ctrl+f1" -> "Control+F1")
                try
                {
                    string canonical = CanonicalizeHotkeyTokens(hotkey);
                    return (Keys)_converter.ConvertFromInvariantString(canonical);
                }
                catch
                {
                    return Keys.None;
                }
            }
        }

        private static string CanonicalizeHotkeyTokens(string hotkey)
        {
            string[] parts = hotkey.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (string.Equals(part, "ctrl", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "control", StringComparison.OrdinalIgnoreCase))
                {
                    parts[i] = "Control";
                }
                else if (string.Equals(part, "alt", StringComparison.OrdinalIgnoreCase))
                {
                    parts[i] = "Alt";
                }
                else if (string.Equals(part, "shift", StringComparison.OrdinalIgnoreCase))
                {
                    parts[i] = "Shift";
                }
                else
                {
                    // Match enum names (F1..F24, A..Z, etc.)
                    string matched = Enum.GetNames(typeof(Keys))
                        .FirstOrDefault(n => string.Equals(n, part, StringComparison.OrdinalIgnoreCase));
                    parts[i] = matched ?? part;
                }
            }
            return string.Join("+", parts);
        }
    }
}
