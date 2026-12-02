using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The base of the small windows the settings window opens on top of itself (the "Other…" window of a character, the Cores…
	// and Login screens… windows of the Characters page; settings GUI plan 10.11 P13, P14, P16). They are on DialogBase like the
	// wizard and the import dialog, made when their button is clicked and disposed when they close (plan 9.2 rule 1). This class
	// gives them the helpers they share (the dark caption of the settings window comes from DialogBase, like every dialog's).
	internal abstract partial class SettingsPopup : DialogBase
	{
		protected int U(int logical)
		{
			return this.LogicalToDeviceUnits(logical);
		}

		// The core mask picker as high as its cores need, up to maxVisibleRows whole rows (then it scrolls in whole rows): a picker
		// taller than its cores shows an empty scroll bar track, a dark stub in the dark look. It is wide enough for its four
		// columns and the scroll bar, which is reserved always so that a scroll bar never turns four columns into three. Run after
		// the font is set
		protected void FitCoreMaskPicker(CoreMaskPicker picker, int logicalWidth, int maxVisibleRows = 4)
		{
			CheckBox first = picker.CoreCheckBoxes[0];
			Size box = first.GetPreferredSize(Size.Empty);
			foreach (CheckBox core in picker.CoreCheckBoxes)
			{
				// The style pass of the window gave the boxes 1 px above and below: the rows below are counted with 3 on each side
				core.Margin = new Padding(this.U(3));
				box.Width = Math.Max(box.Width, core.GetPreferredSize(Size.Empty).Width);
			}

			// box is in device pixels already; 6 is the boxes' margin, 29 the picker's padding 4 on each side, the cores panel's padding 2 on each side and the scroll bar 17
			int width = Math.Max(this.U(logicalWidth), (CoreMaskPicker.Columns * (box.Width + this.U(6))) + this.U(29));
			int rows = Math.Min(maxVisibleRows, (picker.ProcessorCount + CoreMaskPicker.Columns - 1) / CoreMaskPicker.Columns);
			int allCores = picker.AllCoresCheckBox.GetPreferredSize(Size.Empty).Height;
			// The picker's padding, the all-cores row (docked: its margin takes no room, and nor does the cores panel's, which is docked
			// too), the cores panel's padding, and the whole rows: the cores area is exactly its rows high, so none is cut
			int height = this.U(8) + allCores + this.U(4) + rows * (box.Height + this.U(6));
			picker.Size = new Size(width, height);
		}

		// A card as large as its content and its inner padding and title need (a card's inner area depends on its own size, so it
		// is sized by this and not by AutoSize); again when the content changes size
		protected static void SizeCardAround(CardControl card, Control content)
		{
			Rectangle inner = card.DisplayRectangle;
			content.Location = inner.Location;
			Size need = content.GetPreferredSize(Size.Empty);
			int pad = inner.Left;
			card.Size = new Size(Math.Max(need.Width, card.TitleTextWidth) + (2 * pad), inner.Top + need.Height + pad);
		}
	}
}
