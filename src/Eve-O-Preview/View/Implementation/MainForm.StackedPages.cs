using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// the pages that stack their cards in one column (Hotkeys, Profiles, Other programs) fit them to the width the page is about to
	// get, and the Profiles cards are as wide as the profile list needs, not the whole page
	public partial class MainForm
	{
		// The Profiles list (and so its card) is as wide as the longest profile name needs, but never narrower than the hotkey row
		// below it (label 150 + box 200) or the first row of buttons, and never wider than this unless the first row of buttons needs more: 360 to 440 logical px of content
		private const int ProfilesCardMinContent = 360;
		private const int ProfilesCardMaxContent = 440;

		/// <summary>
		/// Fits the cards of a stacked page for the page width it is about to get; false for any other page
		/// </summary>
		private bool FitStackedPageCards(UserControl page, int pageWidth)
		{
			int maxWidth = pageWidth - page.Padding.Horizontal;
			if (page == this._hotkeysPage)
			{
				this.FitStackedCards(maxWidth, this.GlobalHotkeysGroupBox, this.CycleGroupsGroupBox);
			}
			else if (page == this._profilesPage)
			{
				this.FitProfilesCards(maxWidth);
			}
			else if (page == this._otherProgramsPage)
			{
				this.FitStackedCards(maxWidth, this.OtherProgramsGroupBox, this.OtherProgramEntriesGroupBox);
			}
			else
			{
				return false;
			}

			return true;
		}

		private void FitProfilesCards(int maxWidth)
		{
			GroupBox profiles = this.ProfilesGroupBox;
			GroupBox files = this.FilesAndLogsGroupBox;
			if (profiles == null || files == null || this._profilesList == null)
			{
				return;
			}

			profiles.MinimumSize = Size.Empty;
			profiles.MaximumSize = Size.Empty;
			files.MinimumSize = Size.Empty;
			files.MaximumSize = Size.Empty;

			int frame = Math.Max(0, profiles.Width - profiles.DisplayRectangle.Width);
			int names = this._profilesList.Items.Cast<object>()
				.Select(item => TextRenderer.MeasureText(item.ToString(), this._profilesList.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width)
				.DefaultIfEmpty(0).Max();
			int list = names + SystemInformation.VerticalScrollBarWidth + (2 * this.LogicalToDeviceUnits(Ui.CardInnerPadding));
			int content = Math.Min(this.LogicalToDeviceUnits(ProfilesCardMaxContent), Math.Max(this.LogicalToDeviceUnits(ProfilesCardMinContent), list));
			// What can't wrap or shrink is never cut, whatever the ceiling says: the hotkey row (fixed places), the active profile row, the
			// widest button, and in the files card the button row and the log line (the long folder paths just end in "...")
			this.PlaceProfileHotkeyBox();
			int hotkeyRow = this._profileHotkeyControl.Parent == null
				? 0
				: this._profileHotkeyControl.Parent.Controls.Cast<Control>().Max(child => child.Right) + this._profileHotkeyControl.Parent.Padding.Right;
			int fixedNeed = Math.Max(hotkeyRow, Math.Max(this.RowNeed(this._activeProfileLabel?.Parent), this.FirstButtonRowNeed(this._profileNewButton?.Parent as FlowLayoutPanel)));
			int filesNeed = Math.Max(this.RowNeed(this._openFolderButton?.Parent), this.RowNeed(this._logFilesListLabel?.Parent));
			content = Math.Max(content, Math.Max(fixedNeed, filesNeed + Math.Max(0, files.Width - files.DisplayRectangle.Width) - frame));

			int width = Math.Min(maxWidth, content + frame);
			foreach (GroupBox card in new[] { profiles, files })
			{
				card.MinimumSize = new Size(width, 0);
				card.MaximumSize = new Size(width, short.MaxValue);
			}
		}

		// The label sits as wide as its text and the box follows it with the usual gap (not at fixed places, which left a gap in the middle)
		private void PlaceProfileHotkeyBox()
		{
			Control row = this._profileHotkeyControl.Parent;
			Label label = row?.Controls.Find("ProfileHotkeyLabel", false).OfType<Label>().FirstOrDefault();
			if (label == null)
			{
				return;
			}

			label.AutoSize = false;
			label.Width = TextRenderer.MeasureText(label.Text, label.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + this.LogicalToDeviceUnits(6);
			this._profileHotkeyControl.Left = label.Right + this.LogicalToDeviceUnits(3);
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
