using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Panel _globalHotkeyRowPanel;
		private (Label Label, HotkeyInputControl Box, ViewHotkeyList List)[] _globalHotkeyRows;

		// The four global hotkey rows (Minimize all, Refresh all, Hide all toggle, Toggle hotkeys) and the two check boxes under them. A
		// row is as high as its label's text needs at the label's width (one line in most languages, two where a translation is long), the
		// box and the Keys… button sit in the middle of it, and the panel is as high as all of it (the label was cut by its box)
		private void LayoutGlobalHotkeyRows()
		{
			if (this._globalHotkeyRows == null)
			{
				return;
			}

			int y = this.LogicalToDeviceUnits(2);
			foreach ((Label label, HotkeyInputControl box, ViewHotkeyList list) in this._globalHotkeyRows)
			{
				Size text = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
				int height = Math.Max(this.LogicalToDeviceUnits(28), text.Height + this.LogicalToDeviceUnits(4));
				label.SetBounds(label.Left, y, label.Width, height);
				box.Top = y + ((height - box.Height) / 2);
				if (this._hotkeyListButtons.TryGetValue(list, out Button keys))
				{
					keys.Top = box.Top;
				}

				y += height;
			}

			this._contextualDisableCheckBox.Top = y + this.LogicalToDeviceUnits(4);
			this._caretDisableCheckBox.Top = this._contextualDisableCheckBox.Bottom + this.LogicalToDeviceUnits(6);
			this._globalHotkeyRowPanel.Height = this._caretDisableCheckBox.Bottom + this.LogicalToDeviceUnits(6);
		}
	}
}
