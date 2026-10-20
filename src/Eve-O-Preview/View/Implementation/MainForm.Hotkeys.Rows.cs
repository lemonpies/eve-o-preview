using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private Panel _globalHotkeyRowPanel;
		private (Label Label, HotkeyInputControl Box, ViewHotkeyList List)[] _globalHotkeyRows;
		// The label column as designed (164 at 100 %): it grows to the longest label of the language up to one and a half times that
		private int _globalLabelBaseWidth;

		// The four global hotkey rows (Minimize all, Refresh all, Hide all toggle, Toggle hotkeys) and the two check boxes under them. A
		// row is as high as its label's text needs at the label's width (one line in most languages, two where a translation is long), the
		// box and the Keys… button sit in the middle of it, and the panel is as high as all of it (the label was cut by its box). The label
		// column is as wide as the longest label needs, up to one and a half times its design width (the page has the room sideways, not in
		// height), so a long translation takes one line and the page needs no scroll bar
		private void LayoutGlobalHotkeyRows()
		{
			if (this._globalHotkeyRows == null)
			{
				return;
			}

			if (this._globalLabelBaseWidth == 0)
			{
				this._globalLabelBaseWidth = this._globalHotkeyRows[0].Label.Width;
			}

			int widest = 0;
			foreach ((Label label, HotkeyInputControl box, ViewHotkeyList list) in this._globalHotkeyRows)
			{
				widest = Math.Max(widest, TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + this.LogicalToDeviceUnits(6));
			}

			int labelWidth = Math.Max(this._globalLabelBaseWidth, Math.Min(widest, this._globalLabelBaseWidth * 3 / 2));
			int y = this.LogicalToDeviceUnits(2);
			foreach ((Label label, HotkeyInputControl box, ViewHotkeyList list) in this._globalHotkeyRows)
			{
				label.Width = labelWidth;
				box.Left = label.Right + this.LogicalToDeviceUnits(6);
				Size text = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
				int height = Math.Max(this.LogicalToDeviceUnits(27), text.Height + this.LogicalToDeviceUnits(4));
				label.SetBounds(label.Left, y, label.Width, height);
				box.Top = y + ((height - box.Height) / 2);
				if (this._hotkeyListButtons.TryGetValue(list, out Button keys))
				{
					// Centred on the box: the button is a little higher than the box, and the row as high as the button
					keys.Top = box.Top - ((keys.Height - box.Height) / 2);
					keys.Left = box.Right + this.LogicalToDeviceUnits(4);
				}

				y += height;
			}

			this._contextualDisableCheckBox.Top = y + this.LogicalToDeviceUnits(4);
			this._caretDisableCheckBox.Top = this._contextualDisableCheckBox.Bottom + this.LogicalToDeviceUnits(6);
			this._globalHotkeyRowPanel.Height = this._caretDisableCheckBox.Bottom + this.LogicalToDeviceUnits(6);
		}
	}
}
