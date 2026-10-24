using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private GroupBox _globalHotkeyRowPanel;
		private (Label Label, HotkeyInputControl Box, ViewHotkeyList List)[] _globalHotkeyRows;
		// The label column as designed (164 px) beside boxes as designed (262 px wide): it grows to the longest label of the language up
		// to one and a half times its designed width. That width is the boxes' width at the window's scale, so it follows the scale
		private const int DesignLabelColumnWidth = 164;
		private const int DesignHotkeyBoxWidth = 262;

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

			int boxWidth = this._globalHotkeyRows[0].Box.Width;
			int scale(int logical) => Math.Max(1, (int)Math.Round((double)logical * boxWidth / DesignHotkeyBoxWidth));

			int baseWidth = DesignLabelColumnWidth * boxWidth / DesignHotkeyBoxWidth;
			int widest = 0;
			foreach ((Label label, HotkeyInputControl box, ViewHotkeyList list) in this._globalHotkeyRows)
			{
				widest = Math.Max(widest, TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width + scale(6));
			}

			int labelWidth = Math.Max(baseWidth, Math.Min(widest, baseWidth * 3 / 2));
			int y = scale(18);
			foreach ((Label label, HotkeyInputControl box, ViewHotkeyList list) in this._globalHotkeyRows)
			{
				label.Width = labelWidth;
				box.Left = label.Right + scale(6);
				Size text = TextRenderer.MeasureText(label.Text, label.Font, new Size(label.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
				int height = Math.Max(scale(27), text.Height + scale(4));
				int labelHeight = text.Height + scale(4);
				label.SetBounds(label.Left, y + ((height - labelHeight) / 2), label.Width, labelHeight);
				box.Top = y + ((height - box.Height) / 2);
				if (this._hotkeyListButtons.TryGetValue(list, out Button keys))
				{
					keys.Top = box.Top;
					keys.Left = box.Right + scale(4);
				}

				y += height;
			}

			this._contextualDisableCheckBox.Top = y + scale(3);
			this._caretDisableCheckBox.Top = this._contextualDisableCheckBox.Bottom + scale(4);
			this._globalHotkeyRowPanel.Height = this._caretDisableCheckBox.Bottom + scale(6);

			this.AlignCycleKeysButtons();
		}

		private void AlignCycleKeysButtons()
		{
			if ((this._cycleForwardControl != null) && (this._cycleForwardKeysButton != null))
			{
				this._cycleForwardKeysButton.Top = this._cycleForwardControl.Top;
				this._cycleForwardKeysButton.Left = this._cycleForwardControl.Right + 4;
			}

			if ((this._cycleBackwardControl != null) && (this._cycleBackwardKeysButton != null))
			{
				this._cycleBackwardKeysButton.Top = this._cycleBackwardControl.Top;
				this._cycleBackwardKeysButton.Left = this._cycleBackwardControl.Right + 4;
			}
		}
	}
}
