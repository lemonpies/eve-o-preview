using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// The Characters page, the grid's width budget (UX CH2). Each fixed column wants its natural width (its first width, or the
	// longest word of its header in the window's language plus room around it); when those, the cycle group columns and the
	// vertical scroll bar are wider than the grid, the columns give width back, in proportion to their slack, never below what
	// their header's longest word needs (a column built wider than that). A language whose headers do not fit even so needs shorter
	// header texts in the locale. So the gear column stays whole and no horizontal scroll bar shows. The name column wants the
	// width of the longest name shown, up to a cap, and gives its width back last: the other columns narrow to their floors first
	public partial class MainForm
	{
		// Logical hard floors: below these a column stops being usable (the frozen Character column keeps 72, a check box column
		// 40, the login dot 28, the Place column 40). Columns not listed (the cycle group columns, the gear column) are not shrunk
		private static readonly Dictionary<string, int> CharacterColumnFloors = new Dictionary<string, int>
		{
			[MainForm.CharacterNameColumn] = 72,
			[MainForm.CharacterShowNameColumn] = 40,
			[MainForm.CharacterLabelColumn] = 48,
			[MainForm.CharacterHotkeyColumn] = 56,
			[MainForm.CharacterHidePreviewColumn] = 40,
			[MainForm.CharacterNeverAutoMinimizeColumn] = 40,
			[MainForm.CharacterLoginMarkColumn] = 28,
			[MainForm.CharacterPlaceColumn] = 40
		};

		// The width a column was built with: the least its natural width is
		private readonly Dictionary<string, int> _characterColumnBaseWidths = new Dictionary<string, int>();

		// The width a column wants in the current language, before the grid's budget takes from it
		private readonly Dictionary<string, int> _characterColumnNaturalWidths = new Dictionary<string, int>();

		// The widest the name column grows for the names shown, in logical pixels
		private const int MaxCharacterNameColumnWidth = 260;

		// The work area of the screen the window is on, which the fit's widening stays within (CharactersFitWorkAreaWidth). A test gives
		// the smallest screen EVE-O is made for (1280 x 720 at 100 % less the taskbar, the walker's work-area rule), which the PC the tests
		// run on has not: on a wider screen the window takes the room its columns need
		internal Func<Rectangle> WorkAreaSeam = null;

		// The width the longest name shown needs (capped), 0 before any row is shown
		private int _characterNameWantedWidth;

		// The width its header's longest word needs in the current language
		private readonly Dictionary<string, int> _characterColumnWordWidths = new Dictionary<string, int>();

		// Records a column's natural width (its built width or the header's target, whichever is wider) and its header's need
		private void NoteCharacterColumnNaturalWidth(DataGridViewColumn column, int headerTarget)
		{
			if (!this._characterColumnBaseWidths.TryGetValue(column.Name, out int baseWidth))
			{
				baseWidth = (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill) ? column.MinimumWidth : column.Width;
				this._characterColumnBaseWidths[column.Name] = baseWidth;
			}

			this._characterColumnNaturalWidths[column.Name] = Math.Max(Math.Max(baseWidth, headerTarget), (column.Name == MainForm.CharacterNameColumn) ? this._characterNameWantedWidth : 0);
			this._characterColumnWordWidths[column.Name] = headerTarget;
		}

		// The name column is as wide as the longest name shown (name, status words and the "also in" marker, in the cell's font, with the
		// room around it and an application row's icon), up to MaxCharacterNameColumnWidth. Called when the rows are shown
		private void FitCharacterNameColumn()
		{
			if (this._charactersGrid == null)
			{
				return;
			}

			this.MeasureCharacterNameWidth();
			if (this._characterColumnBaseWidths.TryGetValue(MainForm.CharacterNameColumn, out int baseWidth)
				&& this._characterColumnWordWidths.TryGetValue(MainForm.CharacterNameColumn, out int wordWidth))
			{
				this._characterColumnNaturalWidths[MainForm.CharacterNameColumn] = Math.Max(Math.Max(baseWidth, wordWidth), this._characterNameWantedWidth);
				this.FitCharacterColumnsToGrid();
			}
		}

		// The width the names shown need in the window's language now (the status words and the marker are words of it)
		private void MeasureCharacterNameWidth()
		{
			DataGridView grid = this._charactersGrid;
			Font font = grid.DefaultCellStyle.Font ?? grid.Font;
			int longest = 0;
			foreach (CharacterGridItem item in this._characterGridItems.Where(item => !item.IsHeader))
			{
				int width = TextRenderer.MeasureText(this.CharacterNameCellText(item), font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
				// The program icon of an application row, and the room around the text
				width += (item.Row.Kind == KnownCharacterKind.OtherProgram) ? this.LogicalToDeviceUnits(24) : 0;
				longest = Math.Max(longest, width);
			}

			this._characterNameWantedWidth = Math.Min(this.LogicalToDeviceUnits(MainForm.MaxCharacterNameColumnWidth), (longest == 0) ? 0 : longest + Math.Max(12, this.LogicalToDeviceUnits(8)));
		}

		// The settings window widens itself once so the Characters page fits without dragging the edge
		private bool _charactersFitWidened;
		private int _lastFittedGroupCount = -1;
		// A catch-up posted, one at a time, for when the page's layout handlers are back (EnsureCharactersGridFit): the page takes the
		// window's width, then the grid is measured in it
		private bool _charactersFitDeferred;

		public bool CharactersFitWidened => this._charactersFitWidened;

		private void DeferCharactersGridFit()
		{
			if (this._charactersFitDeferred)
			{
				return;
			}

			this._charactersFitDeferred = true;
			this.BeginInvoke(new Action(() =>
			{
				this._charactersFitDeferred = false;
				this.UpdatePageHostLayout();
				this.FitCharacterColumnsToGrid();
			}));
		}

		private void EnsureCharactersGridFit(int deficit)
		{
			if (deficit <= 0 || this._userResizedWindow || this.WindowState != FormWindowState.Normal)
			{
				return;
			}

			DataGridView grid = this._charactersGrid;
			if (grid == null || !this.IsHandleCreated || !grid.IsHandleCreated || (this.ClientSize.Width < this.LogicalToDeviceUnits(Ui.CompactWindowWidth)))
			{
				return;
			}

			// Only the page in front sizes the window: a Characters page built and left behind another page gets its rows and its texts
			// on a profile switch too, and a window widened then jumps to General (OnResize counts as the window's showing, which shows
			// the start page once). The page widens the window when it is shown next (ActivatePage lays it out, the grid's Resize runs
			// the fit)
			if (this.CurrentPage != this._charactersPage)
			{
				return;
			}

			// The grid has not been laid out in its column yet (the middle column of three, not the page's width): a deficit measured
			// against a stale width would widen the window for nothing
			if ((this._charactersMiddleColumn == null) || (grid.ClientSize.Width < this._charactersMiddleColumn.ClientSize.Width - this.LogicalToDeviceUnits(40)))
			{
				return;
			}

			// The window is never sized from inside a page's layout pass or another change of its own size. In a pass (WithoutPageLayout:
			// the page is built, styled or sized) the page does not follow the window (UpdatePageHostLayout returns while the handlers are
			// off), so every fit the pass raises would widen again for the same deficit (a page opened without rows went from 780 to 2895
			// px); and a size set from inside the window's own size change (ApplyAutomaticWindowSize's) is written over in the cached client
			// size by the outer change, which leaves the window wider than the page knows. The fit is posted instead, for when the pass is
			// done: the page takes the window's width, and the grid is measured once in it
			if (this.BatchingPageLayout || this._updatingAutomaticWindowSize)
			{
				this.DeferCharactersGridFit();
				return;
			}

			// The one widening is spent on rows only: a grid without rows widens for its frame and its headers, and keeps the widening for
			// the rows that come (their names, the Place column of their groups)
			this._charactersFitWidened = this._shownCharacterRows.Count > 0;
			// The window, its frame counted, stays within the work area of its screen; what the columns still lack, the grid scrolls for
			int frame = this.Width - this.ClientSize.Width;
			int targetWidth = Math.Min(this.ClientSize.Width + deficit, this.CharactersFitWorkAreaWidth() - frame);

			if (targetWidth > this.ClientSize.Width)
			{
				bool previousUpdating = this._updatingAutomaticWindowSize;
				this._updatingAutomaticWindowSize = true;
				try
				{
					this.ClientSize = new Size(targetWidth, this.ClientSize.Height);
				}
				finally
				{
					this._updatingAutomaticWindowSize = previousUpdating;
				}
			}
		}

		// The width of the work area the window may grow to: the seam's, else the screen's the window is on
		private int CharactersFitWorkAreaWidth()
		{
			if (this.WorkAreaSeam != null)
			{
				return this.WorkAreaSeam().Width;
			}

			Screen screen = Screen.FromControl(this);
			return (screen != null) ? screen.WorkingArea.Width : int.MaxValue;
		}

		private void FitCharacterColumnsToGrid()
		{
			DataGridView grid = this._charactersGrid;
			if ((grid == null) || (grid.ClientSize.Width <= 0))
			{
				return;
			}

			// The vertical scroll bar is counted always (the Label column takes the room while it is not shown), and 4 px stay free: the
			// grid showed a horizontal scroll bar for a total only 2 px under its width (Polish, 100 %)
			int available = grid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;
			List<DataGridViewColumn> flexible = grid.Columns.Cast<DataGridViewColumn>()
				.Where(column => column.Visible && this._characterColumnNaturalWidths.ContainsKey(column.Name) && MainForm.CharacterColumnFloors.ContainsKey(column.Name)).ToList();
			int fixedWidth = grid.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).Except(flexible).Sum(column => column.Width);
			int[] natural = flexible.Select(column => this._characterColumnNaturalWidths[column.Name]).ToArray();
			int[] hardFloor = flexible.Select((column, i) => Math.Min(natural[i], this.LogicalToDeviceUnits(MainForm.CharacterColumnFloors[column.Name]))).ToArray();
			int[] wordFloor = flexible.Select((column, i) => Math.Max(hardFloor[i], Math.Min(natural[i], this._characterColumnWordWidths[column.Name]))).ToArray();

			int deficit = fixedWidth + natural.Sum() - available;
			// The window widens for the columns at their natural widths, not for what their floors can't absorb (in the middle column of
			// three the grid is always short of room, and columns squeezed to their floors before the widening would cut every name), and
			// for the frame around the grid: the toolbar on one row, the hint under the grid whole
			int wanted = Math.Max(deficit, this.CharactersFrameWantedWidth() - grid.ClientSize.Width);
			int groupCount = this._cycleGroupNames.Count;
			bool groupCountChanged = (this._lastFittedGroupCount >= 0) && (groupCount != this._lastFittedGroupCount);
			bool allowWidening = !this._userResizedWindow && (!this._charactersFitWidened || groupCountChanged) && (this.WindowState == FormWindowState.Normal);

			if (wanted > 0 && allowWidening)
			{
				this.EnsureCharactersGridFit(wanted);
				available = grid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;
				deficit = fixedWidth + natural.Sum() - available;
			}
			else if (groupCountChanged && (groupCount < this._lastFittedGroupCount) && !this._userResizedWindow && this._charactersFitWidened && (this.WindowState == FormWindowState.Normal))
			{
				int compactWidth = this.LogicalToDeviceUnits(Ui.CompactWindowWidth) + this.NavPinExtra;
				if ((this.ClientSize.Width > compactWidth) && (deficit < 0))
				{
					// The room the columns leave, as far as the frame leaves it too
					int excess = Math.Min(-deficit, grid.ClientSize.Width - this.CharactersFrameWantedWidth());
					int newWidth = Math.Max(compactWidth, this.ClientSize.Width - excess);
					if ((excess > 0) && (newWidth < this.ClientSize.Width))
					{
						bool previousUpdating = this._updatingAutomaticWindowSize;
						this._updatingAutomaticWindowSize = true;
						try
						{
							this.ClientSize = new Size(newWidth, this.ClientSize.Height);
							available = grid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;
							deficit = fixedWidth + natural.Sum() - available;
						}
						finally
						{
							this._updatingAutomaticWindowSize = previousUpdating;
						}
					}
				}
			}

			this._lastFittedGroupCount = groupCount;

			// What the grid still lacks comes from the columns, down to their floors; beyond that the grid scrolls sideways
			int[] widths = (int[])natural.Clone();
			MainForm.TakeCharacterColumnWidths(flexible, widths, wordFloor, deficit);

			// The columns that get narrower first: the grid is laid out after each column, and with the wider ones set first the widths in
			// between can pass the grid's width, which shows its horizontal scroll bar for a moment (and leaves it placed there)
			for (int pass = 0; pass < 2; pass++)
			{
				for (int i = 0; i < flexible.Count; i++)
				{
					bool fill = flexible[i].AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill;
					bool narrower = widths[i] < (fill ? flexible[i].MinimumWidth : flexible[i].Width);
					if (narrower != (pass == 0))
					{
						continue;
					}

					if (fill)
					{
						flexible[i].MinimumWidth = widths[i];
					}
					else
					{
						flexible[i].Width = widths[i];
					}
				}
			}

			// The fill column and the scroll bars follow the new widths now, not at the next paint
			grid.PerformLayout();
		}

		// The width the frame around the grid needs in the window's language: the toolbar's controls on one row, or the hint under the grid
		// whole, whichever is wider. Measured against the grid's client width, which the toolbar and the hint share but for the grid's border
		private int CharactersFrameWantedWidth()
		{
			return Math.Max(this.CharactersToolbarWantedWidth(), this.CharactersHintWantedWidth());
		}

		// The width the toolbar's controls take on one row: each at its width (an AutoSize control at what its text needs, should its
		// layout still be pending), with its margins, and a little room so a rounding of the flow doesn't wrap the last one
		private int CharactersToolbarWantedWidth()
		{
			FlowLayoutPanel toolbar = this._charactersToolbar;
			if (toolbar == null)
			{
				return 0;
			}

			int width = toolbar.Padding.Horizontal + this.LogicalToDeviceUnits(4);
			foreach (Control control in toolbar.Controls)
			{
				int own = control.AutoSize ? Math.Max(control.Width, control.GetPreferredSize(Size.Empty).Width) : control.Width;
				width += own + control.Margin.Horizontal;
			}

			return width;
		}

		// The width the hint under the grid needs for its text in the window's language, 0 without one
		private int CharactersHintWantedWidth()
		{
			Label hint = this._charactersGroupColumnsHint;
			if ((hint == null) || string.IsNullOrEmpty(hint.Text))
			{
				return 0;
			}

			return TextRenderer.MeasureText(hint.Text, hint.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + hint.Padding.Horizontal + this.LogicalToDeviceUnits(4);
		}

		// Takes the deficit from the columns other than the name column first, down to their floors; what is left comes from the name
		// column, down to its floor. Returns what could not be taken
		private static int TakeCharacterColumnWidths(List<DataGridViewColumn> columns, int[] widths, int[] floors, int deficit)
		{
			int nameIndex = columns.FindIndex(column => column.Name == MainForm.CharacterNameColumn);
			int[] firstFloors = (int[])floors.Clone();
			if (nameIndex >= 0)
			{
				firstFloors[nameIndex] = widths[nameIndex];
			}

			int remaining = MainForm.TakeCharacterColumnWidth(widths, firstFloors, deficit);
			return ((remaining > 0) && (nameIndex >= 0)) ? MainForm.TakeCharacterColumnWidth(widths, floors, remaining) : remaining;
		}

		// Takes the deficit from the widths above their floors, in proportion to the slack; returns what could not be taken
		private static int TakeCharacterColumnWidth(int[] widths, int[] floors, int deficit)
		{
			if (deficit <= 0)
			{
				return 0;
			}

			int slackTotal = widths.Select((width, i) => width - floors[i]).Sum();
			if (slackTotal <= 0)
			{
				return deficit;
			}

			int taken = 0;
			for (int i = 0; i < widths.Length; i++)
			{
				int slack = widths[i] - floors[i];
				int take = Math.Min(slack, (int)Math.Ceiling((double)deficit * slack / slackTotal));
				widths[i] -= take;
				taken += take;
			}

			return Math.Max(0, deficit - taken);
		}
	}
}
