using System.Windows.Forms;

namespace EveOPreview.View
{
    sealed class ThumbnailDescription : IThumbnailDescription
    {
        public ThumbnailDescription(string title, bool isDisabled, Keys clientHotkey, string label = null)
        {
            this.Title = title;
            this.IsDisabled = isDisabled;
            this.ClientHotkey = clientHotkey;
            this.Label = string.IsNullOrEmpty(label) ? title : label;
        }

        public string Title { get; set; }
        public string Label { get; }
        public bool IsDisabled { get; set; }
        public Keys ClientHotkey { get; set; }
    }
}