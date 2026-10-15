using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        public bool EnableActiveClientHighlight
        {
            get => this.EnableActiveClientHighlightCheckBox.Checked;
            set => this.EnableActiveClientHighlightCheckBox.Checked = value;
        }

        public Color ActiveClientHighlightColor
        {
            get => this._activeClientHighlightColor;
            set
            {
                this._activeClientHighlightColor = value;
                this.ActiveClientHighlightColorButton.BackColor = value;
            }
        }
        private Color _activeClientHighlightColor;

        public Color PreventPreviewColor
        {
            get => this._preventPreviewColor;
            set
            {
                this._preventPreviewColor = value;
                this.PreventPreviewColorButton.BackColor = value;
            }
        }
        private Color _preventPreviewColor;

        public Action<string> ThumbnailStateChanged { get; set; }

        private void EditColorOption(Color current, Action<Color> setter, object sender, EventArgs e)
        {
            using (ColorDialog dialog = new ColorDialog())
            {
                dialog.Color = current;

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                setter(dialog.Color);
            }

            this.OptionChanged_Handler(sender, e);
        }

        private void ActiveClientHighlightColorButton_Click(object sender, EventArgs e)
        {
            this.EditColorOption(this.ActiveClientHighlightColor, color => this.ActiveClientHighlightColor = color, sender, e);
        }

        private void ThumbnailsList_ItemCheck_Handler(object sender, ItemCheckEventArgs e)
        {
            if (!(this.ThumbnailsList.Items[e.Index] is ThumbnailDescription selectedItem))
            {
                return;
            }

            selectedItem.IsDisabled = (e.NewValue == CheckState.Checked);

            this.ThumbnailStateChanged?.Invoke(selectedItem.Title);
        }

        private void PreventPreviewColorButton_Click(object sender, EventArgs e)
        {
            this.EditColorOption(this.PreventPreviewColor, color => this.PreventPreviewColor = color, sender, e);
        }

	}
}
