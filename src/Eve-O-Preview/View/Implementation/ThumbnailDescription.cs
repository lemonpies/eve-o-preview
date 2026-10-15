using System.Windows.Forms;

namespace EveOPreview.View
{
    public sealed class ThumbnailDescription
    {
        public ThumbnailDescription(string title, bool isDisabled, Keys clientHotkey, string label = null)
        {
            this.Title = title;
            this.IsDisabled = isDisabled;
            this.ClientHotkey = clientHotkey;
            this.Label = string.IsNullOrEmpty(label) ? title : label;
        }

        public string Title { get; set; }
        // How the settings window shows it: the title, or "Wanderer (chrome)" for another program's entry
        public string Label { get; }
        public bool IsDisabled { get; set; }

        // Current per-client switch hotkey, surfaced so the Hotkeys tab can show it (issue #13).
        public Keys ClientHotkey { get; set; }
    }
}