using System.Windows.Forms;

namespace EveOPreview.View
{
    public interface IThumbnailDescription
    {
        string Title { get; set; }
        // How the settings window shows it: the title, or "Wanderer (chrome)" for another program's entry
        string Label { get; }
        bool IsDisabled { get; set; }

        // Current per-client switch hotkey, surfaced so the Hotkeys tab can show it (issue #13).
        Keys ClientHotkey { get; set; }
    }
}