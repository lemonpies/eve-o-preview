using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Highlight style box (ActiveClientOutlineStyleCombo) on the Overlay page. Each choice is drawn on one line: where the box is too narrow for
	// it, the line is cut with an ellipsis and the box's tip names the whole choice. The box is as wide as its widest choice in the window's
	// language, between the minimum and the font buttons' maximum, so the components table asks no more room than before
	public partial class MainForm
	{
		// The narrowest the box is, in logical pixels: the font buttons' minimum
		private const int OutlineStyleMinimumWidth = 88;

		// The room the box keeps beside a choice's text, in logical pixels: the text's inset on each side (DrawItem's 2 px) and the box's border
		private const int OutlineStyleSpareWidth = 12;

		// The tip the box was given, before the whole name of its selected choice went in front of it
		private string _outlineStyleTipBase;

		// A choice's text on one line: NoWrap, so a choice wider than its room is cut with an ellipsis and never broken over two lines
		internal static StringFormat OutlineStyleItemFormat()
		{
			return new StringFormat
			{
				LineAlignment = StringAlignment.Center,
				Alignment = StringAlignment.Near,
				FormatFlags = StringFormatFlags.NoWrap,
				Trimming = StringTrimming.EllipsisCharacter
			};
		}

		// The rectangle a choice's text is drawn in, inside the face it is drawn on (DrawItem's bounds): an inset of 2 px on each side
		internal Rectangle OutlineStyleTextBounds(Rectangle face)
		{
			return new Rectangle(
				face.X + this.LogicalToDeviceUnits(2),
				face.Y,
				face.Width - this.LogicalToDeviceUnits(4),
				face.Height);
		}

		// The width a choice's text needs, measured with the draw's own font and format, at the window's resolution (the box has no handle of its own
		// to measure on, so none is created while the page is built)
		internal int OutlineStyleTextWidth(string text)
		{
			using (Bitmap sheet = new Bitmap(1, 1))
			{
				sheet.SetResolution(this.DeviceDpi, this.DeviceDpi);
				using (Graphics g = Graphics.FromImage(sheet))
				using (StringFormat format = MainForm.OutlineStyleItemFormat())
				{
					return (int)Math.Ceiling(g.MeasureString(text, this.ActiveClientOutlineStyleCombo.Font, new SizeF(10000F, 10000F), format).Width);
				}
			}
		}

		// The room the selected choice's text has in the box: the box less its drop-down arrow and the spare. A text that fits it is drawn whole
		internal int OutlineStyleTextRoom(ComboBox box)
		{
			return box.Width - SystemInformation.HorizontalScrollBarArrowWidth - this.LogicalToDeviceUnits(MainForm.OutlineStyleSpareWidth);
		}

		// The box as wide as its widest choice needs, with its drop-down arrow and the spare, between the minimum and the font buttons'
		// maximum; its tip is set again, since a wider or narrower box may cut the selected choice or stop cutting it
		internal void FitOutlineStyleBox()
		{
			ComboBox box = this.ActiveClientOutlineStyleCombo;
			if (box == null || box.Items.Count == 0)
			{
				return;
			}

			int widest = box.Items.Cast<object>().Max(item => this.OutlineStyleTextWidth(item.ToString()));
			int needed = widest + SystemInformation.HorizontalScrollBarArrowWidth + this.LogicalToDeviceUnits(MainForm.OutlineStyleSpareWidth);
			int width = Math.Min(
				this.LogicalToDeviceUnits(MainForm.FontButtonMaximumWidth),
				Math.Max(this.LogicalToDeviceUnits(MainForm.OutlineStyleMinimumWidth), needed));
			if (box.Width != width)
			{
				box.Width = width;
			}

			this.ShowOutlineStyleNameInTip();
		}

		// The box's tip: the whole name of the selected choice on a line of its own when the box cuts it, then the tip the box was given
		internal void ShowOutlineStyleNameInTip()
		{
			ComboBox box = this.ActiveClientOutlineStyleCombo;
			if (this._overlayToolTip == null || box == null || this._outlineStyleTipBase == null)
			{
				return;
			}

			string choice = box.SelectedItem?.ToString() ?? string.Empty;
			bool cut = choice.Length > 0 && this.OutlineStyleTextWidth(choice) > this.OutlineStyleTextRoom(box);
			this._overlayToolTip.SetToolTip(box, cut ? choice + Environment.NewLine + this._outlineStyleTipBase : this._outlineStyleTipBase);
		}

		// The box is fitted again on each change of its selection: the language change refills the box and selects again, so the width follows
		// the new words here, not in the layout pass (a fit inside the layout pass changed the lent page's table)
		private void ActiveClientOutlineStyleCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			this.FitOutlineStyleBox();
		}
	}
}
