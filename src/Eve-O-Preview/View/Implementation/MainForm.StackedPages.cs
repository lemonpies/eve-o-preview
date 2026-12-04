using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the page that stacks its cards in one column (Profiles, whose one card it is by design; the Hotkeys and Other programs pages that did
	// too are gone) fits them to the width the page is about to get, as wide as the profile list needs, not the whole page
	public partial class MainForm
	{
		// The Profiles card's widest content earlier gave the card its own limits (Ui.ProfilesCardMinWidth to Ui.ProfilesCardMaxWidth): the
		// Files and logs card is never narrower than it (MainForm.FilesAndLogs.cs)
		private const int ProfilesCardMaxContent = 440;

		/// <summary>
		/// Fits the cards of a stacked page for the page width it is about to get; false for any other page
		/// </summary>
		private bool FitStackedPageCards(UserControl page, int pageWidth)
		{
			int maxWidth = pageWidth - page.Padding.Horizontal;
			if (page != this._profilesPage)
			{
				return false;
			}

			this.FitProfilesCards(maxWidth);
			return true;
		}

		// (R2x, rules R1 and R7): the card, frame included, is as wide as the longest profile name needs, from Ui.ProfilesCardMinWidth
		// to Ui.ProfilesCardMaxWidth, and at most Ui.ProfilesCardMaxHeight high: the list scrolls inside it. A maximized window
		// stretched the list to the page's height
		private void FitProfilesCards(int maxWidth)
		{
			GroupBox profiles = this.ProfilesGroupBox;
			if (profiles == null || this._profilesList == null)
			{
				return;
			}

			profiles.MinimumSize = Size.Empty;
			profiles.MaximumSize = Size.Empty;

			int frame = Math.Max(0, profiles.Width - profiles.DisplayRectangle.Width);
			int names = this._profilesList.Items.Cast<object>()
				.Select(item => TextRenderer.MeasureText(item.ToString(), this._profilesList.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width)
				.DefaultIfEmpty(0).Max();
			int list = names + SystemInformation.VerticalScrollBarWidth + (2 * Ui.Px(this, Ui.CardInnerPadding));
			int card = Math.Min(Ui.Px(this, Ui.ProfilesCardMaxWidth), Math.Max(Ui.Px(this, Ui.ProfilesCardMinWidth), list + frame));
			// What can't wrap or shrink is never cut, whatever the ceiling says: the hotkey row, the active profile row and the first row of
			// buttons. The Files and logs card that was under it has its own window (MainForm.FilesAndLogs.cs)
			this.PlaceProfileHotkeyBox();
			int hotkeyRow = this._profileHotkeyControl.Parent == null
				? 0
				: this._profileHotkeyControl.Parent.Controls.Cast<Control>().Max(child => child.Right) + this._profileHotkeyControl.Parent.Padding.Right;
			int fixedNeed = Math.Max(hotkeyRow, Math.Max(this.RowNeed(this._activeProfileLabel?.Parent), this.FirstButtonRowNeed(this._profileNewButton?.Parent as FlowLayoutPanel)));
			card = Math.Max(card, fixedNeed + frame);

			int width = Math.Min(maxWidth, card);
			profiles.MinimumSize = new Size(width, 0);
			profiles.MaximumSize = new Size(width, Ui.Px(this, Ui.ProfilesCardMaxHeight));
			this.FitProfileButtonsHint(width - frame);
		}

		// (R1x, rule R2): the hint under the buttons wraps at the card's inner width, so its last line ends inside the card (a fixed 420
		// px let a German line end past the card's edge)
		private void FitProfileButtonsHint(int inner)
		{
			if (this._profileButtonsHint?.Parent is Control buttons)
			{
				Size max = new Size(Math.Max(1, inner - buttons.Padding.Horizontal - this._profileButtonsHint.Margin.Horizontal), 0);
				if (this._profileButtonsHint.MaximumSize != max)
				{
					this._profileButtonsHint.MaximumSize = max;
				}
			}
		}

		// The label sits as wide as its text and the box follows it with the usual gap (not at fixed places, which left a gap in the middle).
		// (D5, rules R4 and R6): the row is as high as the box and the row's padding, and the label as high as the box and in line with it,
		// so its text (centred in it) stands centred on the box at any scale; the label stood at 7 and the box at 5 in a 32 px row
		private void PlaceProfileHotkeyBox()
		{
			Control row = this._profileHotkeyControl.Parent;
			Label label = row?.Controls.Find("ProfileHotkeyLabel", false).OfType<Label>().FirstOrDefault();
			if (label == null)
			{
				return;
			}

			label.AutoSize = false;
			int width = TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + Ui.Px(this, 6);
			int top = row.Padding.Top;
			label.SetBounds(label.Left, top, width, this._profileHotkeyControl.Height);
			this._profileHotkeyControl.Location = new Point(label.Right + Ui.Px(this, 3), top);
			int rowHeight = this._profileHotkeyControl.Height + row.Padding.Vertical;
			if (row.Height != rowHeight)
			{
				row.Height = rowHeight;
			}
		}

		// The first row of buttons (up to the flow break) always fits on one line, so no single button ends up alone on a row below it
		private int FirstButtonRowNeed(FlowLayoutPanel buttons)
		{
			if (buttons == null)
			{
				return 0;
			}

			int need = 0;
			foreach (Control child in buttons.Controls)
			{
				need += child.Width + child.Margin.Horizontal;
				if (buttons.GetFlowBreak(child))
				{
					break;
				}
			}

			return need + buttons.Padding.Horizontal + buttons.Margin.Horizontal;
		}

		// The width a row of controls needs on one line (a wrapping row: its widest control)
		private int RowNeed(Control row)
		{
			if (row == null)
			{
				return 0;
			}

			// An empty proposed size means "no limit", which would measure a wrapping row as one long line
			if (row is FlowLayoutPanel flow && flow.WrapContents)
			{
				return flow.Controls.Cast<Control>().Select(child => child.Width + child.Margin.Horizontal).DefaultIfEmpty(0).Max() + flow.Padding.Horizontal + flow.Margin.Horizontal;
			}

			return row.GetPreferredSize(Size.Empty).Width + row.Margin.Horizontal;
		}
	}
}
