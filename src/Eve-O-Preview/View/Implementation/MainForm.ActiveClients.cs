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
				this.SetSwatchFromCode(this.ActiveClientHighlightColorButton, value);
			}
		}
		private Color _activeClientHighlightColor;

		public Color PreventPreviewColor
		{
			get => this._preventPreviewColor;
			set
			{
				this._preventPreviewColor = value;
				this.SetSwatchFromCode(this.PreventPreviewColorButton, value);
			}
		}
		private Color _preventPreviewColor;
	}
}
