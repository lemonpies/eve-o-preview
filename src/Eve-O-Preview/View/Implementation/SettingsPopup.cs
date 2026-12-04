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

		// Configures the core mask picker to size itself from its current contents (AutoSize = true): four columns plus the
		// reserved scroll bar (OPEN-G), and up to maxVisibleRows whole rows (rules R5 and R6). Run after the style pass so
		// the boxes' 3 logical px margin is restored from SetV6RowGap before any scaling runs
		protected void FitCoreMaskPicker(CoreMaskPicker picker, int logicalWidth, int maxVisibleRows = 4)
		{
			// The style pass of the window gave the boxes 1 px above and below: restore the 3 logical px margin around each box here,
			// so WinForms' own Margin scaling stays intact
			Padding margin = new Padding(this.U(3));
			foreach (CheckBox core in picker.CoreCheckBoxes)
			{
				core.Margin = margin;
			}

			picker.LogicalMinimumWidth = logicalWidth;
			picker.MaxVisibleRows = maxVisibleRows;
			picker.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			picker.AutoSize = true;
		}

		// One backstop after the window has finished showing (any OS/WinForms DPI scaling on show has settled): lay the dialog out
		// once so self-sizing controls and cards match the final font and DPI
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			if (!this.IsDisposed && !this.CloseRequestedBeforeShown)
			{
				this.PerformLayout();
			}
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
