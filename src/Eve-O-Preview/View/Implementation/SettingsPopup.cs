using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// The base of the small windows the settings window opens on top of itself (the "Other…" window of a character, the Cores…
	// and Login screens… windows of the Characters page; settings GUI plan 10.11 P13, P14, P16). They are on DialogBase like the
	// wizard and the import dialog, made when their button is clicked and disposed when they close (plan 9.2 rule 1). This class
	// gives them the dark caption of the settings window and the helpers they share.
	internal abstract class SettingsPopup : DialogBase
	{
		private const int DwmUseImmersiveDarkMode = 20;

		protected int U(int logical)
		{
			return this.LogicalToDeviceUnits(logical);
		}

		// The core mask picker as high as its cores need, up to four rows (then it scrolls): a picker taller than its cores shows an
		// empty scroll bar track, a dark stub in the dark look. Run after the font is set
		protected void FitCoreMaskPicker(CoreMaskPicker picker, int logicalWidth)
		{
			CheckBox first = picker.CoreCheckBoxes[0];
			Size box = first.GetPreferredSize(Size.Empty);
			foreach (CheckBox core in picker.CoreCheckBoxes)
			{
				box.Width = Math.Max(box.Width, core.GetPreferredSize(Size.Empty).Width);
			}

			int cell = box.Width + this.U(6);
			int width = this.U(logicalWidth);
			int perRow = Math.Max(1, (width - this.U(8) - this.U(4)) / cell);
			int rows = Math.Min(4, (picker.ProcessorCount + perRow - 1) / perRow);
			int allCores = picker.AllCoresCheckBox.GetPreferredSize(Size.Empty).Height + this.U(6);
			// The picker's padding, the all-cores row, the cores panel's top margin and padding, and the rows
			int height = this.U(8) + allCores + this.U(4) + this.U(4) + rows * (box.Height + this.U(6)) + this.U(2);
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

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			// The caption in the window's look: the main window's own DWM call, on this window's own handle only (Windows 10 before
			// 20H1, Wine and the unit tests' simulated DWM ignore or refuse it)
			try
			{
				int dark = ReferenceEquals(Ui.CurrentPalette, Ui.DarkPalette) ? 1 : 0;
				EveOPreview.Services.Interop.DwmNativeMethods.DwmSetWindowAttribute(this.Handle, SettingsPopup.DwmUseImmersiveDarkMode, ref dark, sizeof(int));
			}
			catch
			{
				// DwmNativeMethods.Sim throws when no simulated desktop is active in unit tests, and dwmapi.dll is missing off Windows
			}
		}
	}
}
