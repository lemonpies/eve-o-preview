using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Characters page, Groups view: drag-and-drop of a character's row. A drop on another group's row or header moves the character
	// there (Ctrl: adds it to that group as well and keeps it in the one it came); a drop between two rows of a group puts it there; a drop
	// on "Not in a group" takes it out of the group it was dragged. The same requests as Move to group… and the Place cells send:
	// CharacterCycleGroupsSet for the groups, then CycleGroupMembershipRenumberRequested for the order, which gives the members the group's
	// positions in the new order (CycleGroupPositions.Reorder), so typed gaps stay. Only the mouse starts a drag; the keyboard has Alt+Up,
	// Alt+Down and the row menu. A drag stays inside the window and shows only a line between rows
	public partial class MainForm
	{
		// Where a drop would put the character. Order lists the members of To after the drop (null when To is "Not in a group")
		private sealed class CharacterDropPlan
		{
			public int To;
			public List<int> GroupsAfter;
			public List<string> Order;
		}

		// The row being dragged, and where the left button went down (null while no button is down on a character's row)
		private CharacterGridItem _characterDragItem;
		private Point _characterDragOrigin;
		// True for the length of a drag: the grid then has a "Not in a group" header even with no loose character (BuildCharacterGridItems)
		private bool _characterDragOffersOut;
		// The row that shows the drop line, -1 for none, and whether the line is under it
		private int _characterDropRow = -1;
		private bool _characterDropBelow;
		// The row that shows the drop line, or -1
		internal int CharacterDropMarkerRow => this._characterDropRow;
		internal bool CharacterDropMarkerBelow => this._characterDropBelow;

		private void WireCharactersDrag(DataGridView grid)
		{
			grid.AllowDrop = true;
			grid.MouseDown += this.CharactersGrid_DragMouseDown;
			grid.MouseMove += this.CharactersGrid_DragMouseMove;
			grid.MouseUp += (sender, e) => this._characterDragItem = null;
			grid.DragOver += this.CharactersGrid_DragOver;
			grid.DragLeave += (sender, e) => this.ShowCharacterDropMarker(-1, false);
			grid.DragDrop += this.CharactersGrid_DragDrop;
			grid.RowPostPaint += this.CharactersGrid_RowPostPaint;
		}

		private void CharactersGrid_DragMouseDown(object sender, MouseEventArgs e)
		{
			this._characterDragItem = null;
			if ((e.Button != MouseButtons.Left) || !this._characterGridGroupsLayout || this.CharactersTextEditIsOpen())
			{
				return;
			}

			DataGridView.HitTestInfo hit = this._charactersGrid.HitTest(e.X, e.Y);
			CharacterGridItem item = (hit.Type == DataGridViewHitTestType.Cell) ? this.GridItemAt(hit.RowIndex) : null;
			if ((item != null) && !item.IsHeader)
			{
				this._characterDragItem = item;
				this._characterDragOrigin = e.Location;
			}
		}

		// The drag starts once the pointer has gone a few pixels, so a click or a slip of the hand moves nothing
		private void CharactersGrid_DragMouseMove(object sender, MouseEventArgs e)
		{
			CharacterGridItem item = this._characterDragItem;
			if ((item == null) || ((e.Button & MouseButtons.Left) == 0))
			{
				return;
			}

			Size size = SystemInformation.DragSize;
			if ((Math.Abs(e.X - this._characterDragOrigin.X) < size.Width) && (Math.Abs(e.Y - this._characterDragOrigin.Y) < size.Height))
			{
				return;
			}

			this._characterDragItem = null;
			// "Not in a group" is a target for the length of the drag, even when every character is in a group: its header is added at the end
			this.OfferCharacterDropOut(true);
			try
			{
				this._charactersGrid.DoDragDrop(item, DragDropEffects.Move | DragDropEffects.Copy);
			}
			finally
			{
				this.ShowCharacterDropMarker(-1, false);
				this.OfferCharacterDropOut(false);
			}
		}

		// Shows or hides the empty "Not in a group" header that takes a drop when no character is loose. Internal so the tests can run the drag's start and end
		internal void OfferCharacterDropOut(bool offer)
		{
			if (this._characterDragOffersOut == offer)
			{
				return;
			}

			this._characterDragOffersOut = offer;
			this.RefreshShownCharacterRows();
		}

		private void CharactersGrid_DragOver(object sender, DragEventArgs e)
		{
			CharacterGridItem item = e.Data?.GetData(typeof(CharacterGridItem)) as CharacterGridItem;
			Point point = this._charactersGrid.PointToClient(new Point(e.X, e.Y));
			this.ScrollGridWhileDragging(point);
			(int row, bool below) = this.DropRowAt(point);
			bool copy = (e.KeyState & 8) != 0;
			CharacterDropPlan plan = this.PlanCharacterDrop(item, row, below, copy);
			e.Effect = (plan == null) ? DragDropEffects.None : (copy ? DragDropEffects.Copy : DragDropEffects.Move);
			this.ShowCharacterDropMarker((plan == null) ? -1 : row, below);
		}

		private void CharactersGrid_DragDrop(object sender, DragEventArgs e)
		{
			CharacterGridItem item = e.Data?.GetData(typeof(CharacterGridItem)) as CharacterGridItem;
			Point point = this._charactersGrid.PointToClient(new Point(e.X, e.Y));
			(int row, bool below) = this.DropRowAt(point);
			this.ShowCharacterDropMarker(-1, false);
			this.DropCharacter(item, row, below, (e.KeyState & 8) != 0);
		}

		// The drag near the top or bottom edge scrolls the grid a row at a time
		private void ScrollGridWhileDragging(Point point)
		{
			DataGridView grid = this._charactersGrid;
			int edge = this.LogicalToDeviceUnits(16);
			int first = grid.FirstDisplayedScrollingRowIndex;
			if ((point.Y < grid.ColumnHeadersHeight + edge) && (first > 0))
			{
				grid.FirstDisplayedScrollingRowIndex = first - 1;
			}
			else if ((point.Y > grid.ClientSize.Height - edge) && (first >= 0) && (first < grid.RowCount - 1))
			{
				grid.FirstDisplayedScrollingRowIndex = first + 1;
			}
		}

		// The row under a point of the grid, and whether the point is in its lower half; below the last row: the last row, below. -1: none
		private (int Row, bool Below) DropRowAt(Point point)
		{
			DataGridView grid = this._charactersGrid;
			int row = grid.HitTest(point.X, point.Y).RowIndex;
			if (row < 0)
			{
				return (point.Y > grid.ColumnHeadersHeight) ? (grid.RowCount - 1, true) : (-1, false);
			}

			Rectangle bounds = grid.GetRowDisplayRectangle(row, false);
			return (row, point.Y >= bounds.Top + bounds.Height / 2);
		}

		// Drops the dragged character on a row: before it, or after it when below. Ctrl (copy) adds the character to the row's group and
		// keeps its own. true: a request was sent. Internal so the tests can drop without a mouse
		internal bool DropCharacter(CharacterGridItem dragged, int targetRow, bool below, bool copy)
		{
			CharacterDropPlan plan = this.PlanCharacterDrop(dragged, targetRow, below, copy);
			if (plan == null)
			{
				return false;
			}

			CharacterRow row = dragged.Row;
			this.InCharactersGridEvent(() =>
			{
				this.ApplyCharacterGroups(row, plan.GroupsAfter);
				if (plan.Order != null)
				{
					this.CycleGroupMembershipRenumberRequested?.Invoke(plan.To, plan.Order);
				}
			});
			return true;
		}

		// What a drop would do; null when it would change nothing (a header dragged, no row, the character dropped where it is)
		private CharacterDropPlan PlanCharacterDrop(CharacterGridItem dragged, int targetRow, bool below, bool copy)
		{
			CharacterGridItem target = this.GridItemAt(targetRow);
			if ((dragged == null) || dragged.IsHeader || (target == null) || !this._characterGridGroupsLayout)
			{
				return null;
			}

			string title = dragged.Row.Title;
			int from = dragged.GroupIndex;
			int to = target.GroupIndex;
			List<int> current = this.GroupIndexesOf(dragged.Row).ToList();
			if (to < 0)
			{
				// Out of the group it was dragged from; a character in no group has nothing to leave
				return (from < 0) ? null : new CharacterDropPlan { To = -1, GroupsAfter = current.Where(group => group != from).ToList() };
			}

			List<int> after = current.Where(group => copy || (group != from) || (group == to)).ToList();
			if (!after.Contains(to))
			{
				after.Add(to);
			}

			after.Sort();
			List<string> others = this.CycleGroupMemberTitles(to).Where(member => member != title).ToList();
			int at = others.Count;
			if (target.IsHeader)
			{
				at = 0;
			}
			else if (string.Equals(target.Row.Title, title, StringComparison.Ordinal))
			{
				// The character's own row, in whichever group: nothing to change
				return null;
			}
			else
			{
				at = others.IndexOf(target.Row.Title) + (below ? 1 : 0);
			}

			List<string> order = new List<string>(others);
			order.Insert(Math.Min(Math.Max(at, 0), order.Count), title);
			if (current.SequenceEqual(after) && this.CycleGroupMemberTitles(to).SequenceEqual(order))
			{
				return null;
			}

			return new CharacterDropPlan { To = to, GroupsAfter = after, Order = order };
		}

		// Shows the drop line on a row (-1: none); internal so the screenshot tests can show it without a mouse
		internal void ShowCharacterDropMarker(int row, bool below)
		{
			if ((row == this._characterDropRow) && (below == this._characterDropBelow))
			{
				return;
			}

			int old = this._characterDropRow;
			this._characterDropRow = row;
			this._characterDropBelow = below;
			if (this._charactersGrid != null)
			{
				foreach (int index in new[] { old, row })
				{
					if ((index >= 0) && (index < this._charactersGrid.RowCount))
					{
						this._charactersGrid.InvalidateRow(index);
					}
				}
			}
		}

		// The drop line: along the lower edge of the row it falls under, or the upper edge. A header takes it below, as a drop on it goes first
		private void CharactersGrid_RowPostPaint(object sender, DataGridViewRowPostPaintEventArgs e)
		{
			this.PaintCharacterDropLine(e.Graphics, e.RowIndex, e.RowBounds);
		}

		// Paints the line on the row if it is the one that shows it. A header row is painted whole by CharactersGrid_RowPrePaint, which handles
		// the row, so it calls this itself
		private void PaintCharacterDropLine(Graphics graphics, int rowIndex, Rectangle rowBounds)
		{
			if (rowIndex != this._characterDropRow)
			{
				return;
			}

			CharacterGridItem item = this.GridItemAt(rowIndex);
			bool atBottom = this._characterDropBelow || ((item != null) && item.IsHeader);
			int thickness = Math.Max(2, this.LogicalToDeviceUnits(2));
			int y = atBottom ? rowBounds.Bottom - thickness : rowBounds.Top;
			using (SolidBrush brush = new SolidBrush(Ui.CurrentPalette.Accent))
			{
				graphics.FillRectangle(brush, new Rectangle(rowBounds.Left, y, rowBounds.Width, thickness));
			}
		}
	}
}
