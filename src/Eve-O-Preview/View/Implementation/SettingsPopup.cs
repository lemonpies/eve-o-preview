using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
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

		// The core mask pickers FitCoreMaskPicker fitted, each with its logical width and its visible rows: fitted again when the
		// window's font, DPI or scale changes (RefitCoreMaskPickers)
		private readonly List<(CoreMaskPicker Picker, int LogicalWidth, int MaxVisibleRows)> _fittedPickers = new List<(CoreMaskPicker, int, int)>();
		// Set by OnFontChanged, ScaleControl and OnDpiChanged; cleared and applied in OnLayout once scaling has finished
		private bool _refitPickersPending;
		private bool _refittingPickers;

		// The core mask picker as high as its cores need, up to maxVisibleRows whole rows (then it scrolls in whole rows): a picker
		// taller than its cores shows an empty scroll bar track, a dark stub in the dark look. It is wide enough for its four
		// columns and the scroll bar, which is reserved always so that a scroll bar never turns four columns into three. Run after
		// the font is set; the window fits it again at its final font and DPI
		protected void FitCoreMaskPicker(CoreMaskPicker picker, int logicalWidth, int maxVisibleRows = 4)
		{
			if (!this._fittedPickers.Any(fitted => ReferenceEquals(fitted.Picker, picker)))
			{
				this._fittedPickers.Add((picker, logicalWidth, maxVisibleRows));
			}

			// The style pass of the window gave the boxes 1 px above and below: restore the 3 logical px margin around each box here,
			// never inside a refit after scaling, so WinForms' own Margin scaling stays intact
			Padding margin = new Padding(this.U(3));
			foreach (CheckBox core in picker.CoreCheckBoxes)
			{
				core.Margin = margin;
			}

			this.SizeCoreMaskPicker(picker, logicalWidth, maxVisibleRows);
		}

		// The picker's size at the window's current font, DPI and scaled margins/paddings: a box and a row are measured, never kept from
		// build time (rules R5 and R6; G6 and REG-2)
		private void SizeCoreMaskPicker(CoreMaskPicker picker, int logicalWidth, int maxVisibleRows)
		{
			CheckBox first = picker.CoreCheckBoxes[0];
			Size box = first.GetPreferredSize(Size.Empty);
			foreach (CheckBox core in picker.CoreCheckBoxes)
			{
				Size preferred = core.GetPreferredSize(Size.Empty);
				box.Width = Math.Max(box.Width, preferred.Width);
				box.Height = Math.Max(box.Height, preferred.Height);
			}

			// box is in device pixels already; margins and paddings are read as WinForms' scaling left them (6, 8 and 4 at 100 %, plus
			// 17 for the reserved scroll bar = 29, keeping OPEN-G: 4 x (widest box + 6) + 29 = 329 at 100 %)
			int chromeWidth = picker.Padding.Horizontal + first.Parent.Padding.Horizontal + this.U(17);
			int width = Math.Max(this.U(logicalWidth), (CoreMaskPicker.Columns * (box.Width + first.Margin.Horizontal)) + chromeWidth);
			int rows = Math.Min(maxVisibleRows, (picker.ProcessorCount + CoreMaskPicker.Columns - 1) / CoreMaskPicker.Columns);
			int allCores = picker.AllCoresCheckBox.GetPreferredSize(Size.Empty).Height;
			// AllCoresCheckBox is Dock.Top + AutoSize: Form.Scale multiplies its Height after a font change and DefaultLayout does not
			// shrink a docked control back down, stealing height from the cores panel and cutting the last visible row
			picker.AllCoresCheckBox.Height = allCores;
			// A row is a box and its margin above and below, as the cores panel lays it out
			int pitch = box.Height + first.Margin.Vertical;
			// The picker's padding, the all-cores row (docked: its margin takes no room, and nor does the cores panel's, which is docked
			// too), the cores panel's padding, and the whole rows: the cores area is exactly its rows high, so none is cut. The paddings
			// are read as they are now: a window's DPI scaling scales them with the window
			int height = picker.Padding.Vertical + allCores + first.Parent.Padding.Vertical + (rows * pitch);
			picker.Size = new Size(width, height);
			first.Parent.PerformLayout();
			picker.PerformLayout();
		}

		// The window's font changed after it was built (its DPI changed, or a test scaled it 150 % with the font): schedule a refit on
		// the layout pass rather than leaving an intermediate size that a following Scale pass would multiply again (rule R6)
		protected override void OnFontChanged(EventArgs e)
		{
			base.OnFontChanged(e);
			if (this._fittedPickers.Count > 0)
			{
				this._refitPickersPending = true;
				this.PerformLayout();
			}
		}

		// Control.Scale runs ScaleControl before ScaleChildren (which scales the picker, its paddings and its boxes' margins): mark a
		// refit pending so OnLayout fits the pickers once after ScaleChildren has finished, whichever order font and bounds arrived in
		protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
		{
			base.ScaleControl(factor, specified);
			if (this._fittedPickers.Count > 0 && (factor.Width != 1f || factor.Height != 1f))
			{
				this._refitPickersPending = true;
			}
		}

		// The window moved to a monitor of another scale: the base scales the window and its controls, the picker's fixed height with
		// them, while its boxes re-measure at the new font, so a row comes out shorter than the scaled pitch and part of a further row
		// shows (G6, REG-2). After the base the scaling is done, so the pickers are fitted again at the final DPI
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			base.OnDpiChanged(e);
			if (this._fittedPickers.Count > 0)
			{
				this._refitPickersPending = true;
				this.PerformLayout();
			}
		}

		// Apply any pending picker refit before the form lays itself out, once scaling has finished
		protected override void OnLayout(LayoutEventArgs levent)
		{
			if (this._refitPickersPending && !this._refittingPickers)
			{
				this._refitPickersPending = false;
				this.RefitCoreMaskPickers();
			}

			base.OnLayout(levent);
		}

		// The one path of a refit, for a font change, a scale pass and a DPI change alike: each fitted picker at its logical width and
		// visible rows, then its parent and the sizes that follow it
		private void RefitCoreMaskPickers()
		{
			if (this._fittedPickers.Count == 0 || this._refittingPickers)
			{
				return;
			}

			this._refittingPickers = true;
			try
			{
				foreach ((CoreMaskPicker picker, int logicalWidth, int maxVisibleRows) in this._fittedPickers)
				{
					this.SizeCoreMaskPicker(picker, logicalWidth, maxVisibleRows);
					picker.Parent?.PerformLayout();
				}

				this.OnCoreMaskPickersRefitted();
			}
			finally
			{
				this._refittingPickers = false;
			}
		}

		// The sizes that follow a core mask picker's (its card, a label as wide as it), after the pickers were fitted again
		protected virtual void OnCoreMaskPickersRefitted()
		{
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
