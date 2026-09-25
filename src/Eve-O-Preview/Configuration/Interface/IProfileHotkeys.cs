using System.Collections.Generic;
using System.Windows.Forms;

namespace EveOPreview.Configuration
{
    public interface IProfileHotkeys
    {
        IReadOnlyDictionary<string, Keys> GetAll();
        Keys GetHotkey(string profileName);
        string GetHotkeyString(string profileName);
        void SetHotkey(string profileName, Keys hotkey);
        void SetHotkey(string profileName, string hotkeyString);
        bool DeleteProfile(string profileName);
        bool RenameProfile(string oldName, string newName);
        void Clear();
        void Load(string filePath);
        void Save(string filePath);
    }
}
