using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The Cycle groups screen: drag-and-drop of a character, as on the Characters page. A drop on a group's name puts the character first in
	// that group; between two characters of a group, there; on Left out, out of every group. A character moves to the group it is dropped;
	// with Ctrl it stays in the group it came from as well. The line between two rows shows where the drop falls. The buttons stay for the
	// keyboard
	public sealed partial class WizardForm
	{
		// The row dragged, and where the left button went down (null while no button is down on a character)
		private WizardGroupRow _dragRow;
		private Point _dragOrigin;
		// The line that shows the drop, a child of the list so it lies over its rows
		private Panel _dropLine;
		// Where the line stands now: the row it is at and whether it is under that row; -1 for hidden
		private int _dropLineRow = -1;
		private bool _dropLineBelow;
		// True for the length of a drag: the list then has a Left out heading even with no character left out (GroupRowsOf)
		private bool _dragOffersLeftOut;

		// The row the drop line is at, or -1
		internal int DropLineRow => this._dropLineRow;
		internal bool DropLineBelow => this._dropLineBelow;

		private void WireGroupsDrag()
		{
			this._dropLine = new Panel { Name = "GroupsDropLine", Height = 2, Visible = false, Enabled = false };
			this.GroupsList.Controls.Add(this._dropLine);
			this.GroupsList.AllowDrop = true;
			this.GroupsList.MouseDown += this.GroupsList_DragMouseDown;
			this.GroupsList.MouseMove += this.GroupsList_DragMouseMove;
			this.GroupsList.MouseUp += (sender, e) => this._dragRow = null;
			this.GroupsList.DragOver += this.GroupsList_DragOver;
			this.GroupsList.DragLeave += (sender, e) => this.ShowDropLine(-1, false);
			this.GroupsList.DragDrop += this.GroupsList_DragDrop;
		}

		private void GroupsList_DragMouseDown(object sender, MouseEventArgs e)
		{
			this._dragRow = null;
			if (e.Button != MouseButtons.Left)
			{
				return;
			}

			int index = this.GroupsList.IndexFromPoint(e.Location);
			WizardGroupRow row = (index >= 0) ? this.GroupsList.Items[index] as WizardGroupRow : null;
			if ((row != null) && ((row.Kind == WizardGroupRowKind.Member) || (row.Kind == WizardGroupRowKind.LeftOut)))
			{
				this._dragRow = row;
				this._dragOrigin = e.Location;
			}
		}

		// The drag starts once the pointer has gone a few pixels, so a click or a slip of the hand moves nothing
		private void GroupsList_DragMouseMove(object sender, MouseEventArgs e)
		{
			WizardGroupRow row = this._dragRow;
			if ((row == null) || ((e.Button & MouseButtons.Left) == 0))
			{
				return;
			}

			Size size = SystemInformation.DragSize;
			if ((Math.Abs(e.X - this._dragOrigin.X) < size.Width) && (Math.Abs(e.Y - this._dragOrigin.Y) < size.Height))
			{
				return;
			}

			this._dragRow = null;
			// Left out is a target for the length of the drag, even when no character is left out: its heading is added at the end
			this.OfferLeftOutDrop(true);
			try
			{
				this.GroupsList.DoDragDrop(row, DragDropEffects.Move | DragDropEffects.Copy);
			}
			finally
			{
				this.ShowDropLine(-1, false);
				this.OfferLeftOutDrop(false);
			}
		}

		// Shows or hides the empty Left out heading that takes a drop when no character is left out. Internal so the tests can run the drag's start and end
		internal void OfferLeftOutDrop(bool offer)
		{
			if (this._dragOffersLeftOut == offer)
			{
				return;
			}

			this._dragOffersLeftOut = offer;
			if (this._groupsModel != null)
			{
				this.ShowGroups(this._groupsModel);
			}
		}

		// The drag near the top or bottom edge of the list scrolls it a line at a time
		internal void ScrollGroupsWhileDragging(Point point)
		{
			int edge = this.LogicalToDeviceUnits(16);
			int top = this.GroupsList.TopIndex;
			if ((point.Y < edge) && (top > 0))
			{
				this.GroupsList.TopIndex = top - 1;
			}
			else if ((point.Y > this.GroupsList.ClientSize.Height - edge) && (top < this.GroupsList.Items.Count - 1))
			{
				this.GroupsList.TopIndex = top + 1;
			}
			else
			{
				return;
			}

			// The line stands where the last pass put it: after a scroll it is hidden, and the pass that follows puts it again
			this._dropLineRow = -1;
			this._dropLine.Visible = false;
		}

		private void GroupsList_DragOver(object sender, DragEventArgs e)
		{
			WizardGroupRow row = e.Data?.GetData(typeof(WizardGroupRow)) as WizardGroupRow;
			Point point = this.GroupsList.PointToClient(new Point(e.X, e.Y));
			this.ScrollGroupsWhileDragging(point);
			(int target, bool below) = this.DropTargetAt(point);
			bool copy = (e.KeyState & 8) != 0;
			WizardGroupEdit? edit = this.DropEditOf(row, target, below, copy);
			e.Effect = (edit == null) ? DragDropEffects.None : (edit.Value.Keep ? DragDropEffects.Copy : DragDropEffects.Move);
			this.ShowDropLine((edit == null) ? -1 : target, below);
		}

		private void GroupsList_DragDrop(object sender, DragEventArgs e)
		{
			WizardGroupRow row = e.Data?.GetData(typeof(WizardGroupRow)) as WizardGroupRow;
			(int target, bool below) = this.DropTargetAt(this.GroupsList.PointToClient(new Point(e.X, e.Y)));
			this.ShowDropLine(-1, false);
			this.DropGroupRow(row, target, below, (e.KeyState & 8) != 0);
		}

		// The list line under a point and whether the point is in its lower half; below the last line: the last line, below. -1: none
		private (int Row, bool Below) DropTargetAt(Point point)
		{
			int index = this.GroupsList.IndexFromPoint(point);
			if (index < 0)
			{
				return (this.GroupsList.Items.Count - 1, true);
			}

			Rectangle bounds = this.GroupsList.GetItemRectangle(index);
			return (index, point.Y >= bounds.Top + bounds.Height / 2);
		}

		// Drops the character of a line on the list line at targetRow (under it when below). Ctrl (copy) keeps it in the group it came from.
		// true: an edit was reported. Internal so the tests can drop without a mouse
		internal bool DropGroupRow(WizardGroupRow dragged, int targetRow, bool below, bool copy)
		{
			WizardGroupEdit? edit = this.DropEditOf(dragged, targetRow, below, copy);
			if (edit == null)
			{
				return false;
			}

			string title = dragged.Title;
			int to = edit.Value.ToGroup;
			bool leaveOut = edit.Value.Action == WizardGroupAction.LeaveOut;
			this.Edit(edit.Value, r => leaveOut
				? ((r.Kind == WizardGroupRowKind.LeftOut) && (r.Title == title))
				: ((r.Kind == WizardGroupRowKind.Member) && (r.Group == to) && (r.Title == title)));
			return true;
		}

		// The edit a drop makes; null when it would change nothing (no character, no line, the character dropped where it is, or a character
		// left out dropped on Left out)
		private WizardGroupEdit? DropEditOf(WizardGroupRow dragged, int targetRow, bool below, bool copy)
		{
			if ((dragged == null) || (dragged.Title == null) || (targetRow < 0) || (targetRow >= this.GroupsList.Items.Count))
			{
				return null;
			}

			WizardGroupRow target = this.GroupsList.Items[targetRow] as WizardGroupRow;
			if (target == null)
			{
				return null;
			}

			if ((target.Kind == WizardGroupRowKind.LeftOutHeading) || (target.Kind == WizardGroupRowKind.LeftOut))
			{
				return (dragged.Kind == WizardGroupRowKind.Member) ? new WizardGroupEdit(WizardGroupAction.LeaveOut, dragged.Title, dragged.Group) : (WizardGroupEdit?)null;
			}

			if ((target.Group < 0) || (target.Group >= this._groupsModel.Groups.Count))
			{
				return null;
			}

			List<string> others = this._groupsModel.Groups[target.Group].Members.Where(member => !string.Equals(member, dragged.Title, StringComparison.Ordinal)).ToList();
			int at = 0;
			if (target.Kind == WizardGroupRowKind.Member)
			{
				if (string.Equals(target.Title, dragged.Title, StringComparison.Ordinal))
				{
					return null;
				}

				at = others.FindIndex(member => string.Equals(member, target.Title, StringComparison.Ordinal)) + (below ? 1 : 0);
			}

			List<string> after = new List<string>(others);
			after.Insert(Math.Min(at, after.Count), dragged.Title);
			bool sameGroup = dragged.Group == target.Group;
			if (sameGroup && this._groupsModel.Groups[target.Group].Members.SequenceEqual(after))
			{
				return null;
			}

			bool keep = copy && !sameGroup && (dragged.Kind == WizardGroupRowKind.Member);
			return new WizardGroupEdit(WizardGroupAction.Drop, dragged.Title, dragged.Group, target.Group, null, at, keep);
		}

		// Shows the drop line at a list line (-1: none); internal so the screenshot tests can show it without a mouse
		internal void ShowDropLine(int row, bool below)
		{
			if ((row == this._dropLineRow) && (below == this._dropLineBelow))
			{
				return;
			}

			this._dropLineRow = row;
			this._dropLineBelow = below;
			if (row < 0)
			{
				this._dropLine.Visible = false;
				return;
			}

			Rectangle bounds = this.GroupsList.GetItemRectangle(row);
			// A group's name takes the line under it, as a drop on it goes first
			bool atBottom = below || ((this.GroupsList.Items[row] as WizardGroupRow)?.Kind == WizardGroupRowKind.Group);
			this._dropLine.BackColor = Ui.CurrentPalette.Accent;
			this._dropLine.SetBounds(bounds.Left, atBottom ? bounds.Bottom - this._dropLine.Height : bounds.Top, this.GroupsList.ClientSize.Width, this._dropLine.Height);
			this._dropLine.Visible = true;
			this._dropLine.BringToFront();
		}
	}
}
