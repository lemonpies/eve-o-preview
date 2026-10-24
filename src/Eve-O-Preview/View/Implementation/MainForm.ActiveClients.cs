using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		public bool EnableActiveClientHighlight
		{
			get => this.EnableActiveClientHighlightCheckBox.Checked;
			set
			{
				this.EnableActiveClientHighlightCheckBox.Checked = value;
				this.UpdateActiveClientHighlightEnabledState();
			}
		}

		private void UpdateActiveClientHighlightEnabledState()
		{
			bool enabled = this.EnableActiveClientHighlightCheckBox.Checked;
			if (this.HighlightColorLabel != null) this.HighlightColorLabel.Enabled = enabled;
			if (this.ActiveClientHighlightColorButton != null) this.ActiveClientHighlightColorButton.Enabled = enabled;
			if (this.ActiveClientOutlineStyleLabel != null) this.ActiveClientOutlineStyleLabel.Enabled = enabled;
			if (this.ActiveClientOutlineStyleCombo != null) this.ActiveClientOutlineStyleCombo.Enabled = enabled;
			if (this.HighlightThicknessLabel != null) this.HighlightThicknessLabel.Enabled = enabled;
			if (this.ActiveClientHighlightThicknessNumericEdit != null) this.ActiveClientHighlightThicknessNumericEdit.Enabled = enabled;
			if (this.HighlightThicknessRow != null) this.HighlightThicknessRow.Enabled = enabled;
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

		private void EditColorOption(Color current, Action<Color> setter, object sender, EventArgs e)
		{
			using (ColorDialog dialog = new ColorDialog())
			{
				dialog.Color = current;

				if (this.ShowCommonDialog(dialog) != DialogResult.OK)
				{
					return;
				}

				setter(dialog.Color);
			}

			this.OptionChanged_Handler(sender, e);
		}

		private void ActiveClientHighlightColorButton_Click(object sender, EventArgs e)
		{
			if (!this.ActiveClientHighlightColorButton.Enabled)
			{
				return;
			}
			this.RunAfterClick(() => this.EditColorOption(this.ActiveClientHighlightColor, color => this.ActiveClientHighlightColor = color, sender, e));
		}

		private void PreventPreviewColorButton_Click(object sender, EventArgs e)
		{
			if (!this.PreventPreviewColorButton.Enabled)
			{
				return;
			}
			this.RunAfterClick(() => this.EditColorOption(this.PreventPreviewColor, color => this.PreventPreviewColor = color, sender, e));
		}

	}
}
