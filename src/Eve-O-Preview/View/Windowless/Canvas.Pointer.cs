using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	// The mouse on the canvas: hover, press and click, a double-click, the wheel, a drag of a row (dropped on a valid place it moves there,
	// anywhere else it goes back and nothing changes) and the borderless window moved by its background (README section 6). Each handler
	// turns the device point into logical px and calls the same entry point a test calls (the test seam)
	public partial class Canvas
	{
		private Element _drag;
		private Element _dropTarget;
		private PointF _pressPoint;
		private bool _movingWindow;
		private Point _moveStartScreen;
		private Point _moveStartWindow;
		// The user-data name or key box under the pointer, cut or not (its tooltip shows while it is cut: Canvas.TooltipSource)
		private Element _hoverName;

		/// <summary>The element being dragged, or null.</summary>
		public Element DraggedElement => this._drag;

		/// <summary>The element a drag would drop on now (a valid place), or null: where it would drop is drawn by Canvas.Drag.cs (00 section 5).</summary>
		public Element DropTarget => this._dropTarget;

		/// <summary>
		/// The full text of the cut user-data name the tooltip shows, or null (README section 6: the one tooltip allowed, only while the name is
		/// cut): the one under the pointer, else the one in the keyboard focus's mark (00 section 8: "on hover or keyboard focus"); drawn as 00
		/// section 8 draws it (Canvas.Tooltip.cs)
		/// </summary>
		public string TooltipText => this.TooltipSource is Element source ? Canvas.TipTextOf(source) : null;

		/// <summary>The deepest shown element at a logical point (the last painted on top), the root when none.</summary>
		public Element HitTest(PointF point)
		{
			// The elements stand where the due layout puts them (M1)
			this.FlushLayout();
			return this.HitPositioned(point) ?? Canvas.HitTest(this.Root, point) ?? this.Root;
		}

		private static Element HitTest(Element element, PointF point)
		{
			if (!element.Visible)
			{
				return null;
			}

			// A clipping element (a list, a scrolling body) shows its children inside it only: outside it they take no pointer (a row
			// scrolled out of a list took clicks, hover, the wheel and drops)
			if (!element.ClipsChildren || element.Bounds.Contains(point))
			{
				for (int i = element.Children.Count - 1; i >= 0; i--)
				{
					Element hit = Canvas.HitTest(element.Children[i], point);
					if (hit != null)
					{
						return hit;
					}
				}
			}

			return element.HitTest(point) ? element : null;
		}

		// The element a press acts on: the hit one when it is live; a press on a disabled element does nothing (README section 6)
		private Element LiveHit(PointF point)
		{
			Element hit = this.HitTest(point);
			return hit.IsLive ? hit : null;
		}

		// The element a pointer on the hit one acts on: itself or the nearest above it that takes the pointer (a row for its text), or null
		private static Element ActorOf(Element hit)
		{
			for (Element walk = hit; walk != null; walk = walk.Parent)
			{
				if (walk.TakesPointer)
				{
					return walk;
				}
			}

			return null;
		}

		private void SetHovered(Element element)
		{
			// The hover is the element the pointer would act on; the tooltip is the cut text under it: a user-data name, or a key box's key (its
			// "×" is part of the box)
			Element hovered = Canvas.ActorOf(element) ?? element;
			Element name = element switch
			{
				LabelElement { UserData: true } label => label,
				LabelElement { CutRun: not null } label => label,
				KeyBoxElement key => key,
				DropDownElement { CutValue: true } drop => drop,
				BoxElement { TextCutInset: not null } box => box,
				KeyClearElement { Parent: KeyBoxElement key } => key,
				_ => null,
			};
			if (!ReferenceEquals(name, this._hoverName))
			{
				this._hoverName = name;
				this.SyncTooltip();
			}

			if (ReferenceEquals(hovered, this._hovered))
			{
				return;
			}

			// Only an element that takes the pointer changes its look under it (every kind with a hover look does): an inert box, card or bar
			// keeps its pixels, so it isn't repainted whole (performance review W1); it stays the hovered element for the pointer's moves
			Element old = this._hovered;
			this._hovered = hovered;
			// The pointer's shape follows the element it would act on (a link's hand), the default arrow elsewhere
			Cursor cursor = hovered?.PointerCursor ?? Cursors.Default;
			if (this.Cursor != cursor)
			{
				this.Cursor = cursor;
			}
			old?.HoverChanged(false);
			hovered?.HoverChanged(true);
			if (old?.TakesPointer == true)
			{
				old.Invalidate();
			}

			if (hovered?.TakesPointer == true)
			{
				hovered.Invalidate();
			}

			// A row that takes the pointer for its tick shows the hover on its cells while the pointer is anywhere on it, its tick included
			// (TableRowElement.CellFill): it repaints whole as the pointer comes onto it or leaves it
			TableRowElement oldRow = TableRowElement.TickRowOf(old), newRow = TableRowElement.TickRowOf(hovered);
			if (!ReferenceEquals(oldRow, newRow))
			{
				oldRow?.Invalidate();
				newRow?.Invalidate();
			}
		}

		/// <summary>Whether the press under way gave the focus to the element it is on (a key box records no button with it).</summary>
		internal bool PressBroughtFocus { get; private set; }

		// The button of the press under way: another button pressed or released meanwhile neither replaces it nor ends it, a drag included
		private MouseButtons _pressedButton;

		/// <summary>The press under way on an element goes on to the one that stands for it now (a table row made again: KeyBoxElement.TakeFocusFrom).</summary>
		internal void MovePress(Element was, Element now)
		{
			if (ReferenceEquals(this._pressed, was))
			{
				this._pressed = now;
			}
		}

		/// <summary>Shift and Ctrl as they were held at the last press: a click acts by them (a row of a list that lets several be selected).</summary>
		internal Keys PressModifiers { get; private set; }

		/// <summary>A button pressed at a logical point (clicks: 2 for the second press of a double-click).</summary>
		public void PointerDown(PointF point, MouseButtons button, int clicks = 1, bool shift = false, bool control = false)
		{
			if (this._pressed != null && button != this._pressedButton)
			{
				return;
			}

			this.PressModifiers = (shift ? Keys.Shift : Keys.None) | (control ? Keys.Control : Keys.None);
			this.PointerUsed();
			Element hit = this.LiveHit(point);
			Element actor = Canvas.ActorOf(hit);
			// A press anywhere but on the open drop-down or menu button closes its popup
			if (this._openPopup != null && !ReferenceEquals(actor, this._openPopup.Anchor))
			{
				this._openPopup.Close();
			}

			this._pressed = actor ?? hit;
			this._pressedButton = button;
			this._pressPoint = point;
			this.PressBroughtFocus = false;
			if (hit == null)
			{
				return;
			}

			Element before = this._focused;
			bool focusTaken = false;
			for (Element walk = hit; walk != null; walk = walk.Parent)
			{
				if (walk.Focusable)
				{
					this.FocusElement(walk);
					focusTaken = true;
					break;
				}
			}

			// A press off an element that gives up the focus so (the search box), where nothing else takes it
			if (!focusTaken && before != null && before.LeavesOnPressElsewhere && !System.Linq.Enumerable.Contains(before.Descendants(), hit))
			{
				this.FocusElement(null);
			}

			this.PressBroughtFocus = !ReferenceEquals(before, this._focused);

			// A press on the background, or on a text or icon standing on it (nothing that acts), moves the borderless window
			if (actor == null && button == MouseButtons.Left && this.FindForm() is Form form)
			{
				for (Element walk = hit; walk != null; walk = walk.Parent)
				{
					if (walk.MovesWindow)
					{
						this._movingWindow = true;
						this._moveStartScreen = this.PointToScreen(this.ToDevice(new RectangleF(point, SizeF.Empty)).Location);
						this._moveStartWindow = form.Location;
						return;
					}
				}
			}

			// Every press is a press, the second of a double-click too (a number arrow steps on each), and then a double-click
			Element target = this._pressed;
			// The focus step commits a text box, and what that does can disable or remove the pressed element: the press is then dropped
			if (target == null || !target.IsLive)
			{
				return;
			}

			target.PointerDown(point, button, shift);
			if (clicks >= 2 && button == MouseButtons.Left)
			{
				target.DoubleClick(point);
			}

			target.Invalidate();
			TableRowElement.TickRowOf(target)?.Invalidate();
		}

		// Where the pointer stands over the canvas (logical px), or null when it left: a scroll or a layout moves what is under it
		private PointF? _pointerAt;

		// The element under the pointer again, where a scroll or a layout moved what stands there while the pointer stayed: its hover, the hovered
		// list row and the cut name's tooltip follow; not during a press, whose element keeps the pointer
		private void Rehover()
		{
			if (this._pointerAt is PointF at && this._pressed == null)
			{
				this.SetHovered(this.LiveHit(at));
				this._hovered?.PointerHover(at);
			}
		}

		/// <summary>The pointer moved to a logical point, with these buttons held.</summary>
		public void PointerMove(PointF point, MouseButtons buttons)
		{
			this._pointerAt = point;
			if (this._movingWindow && (buttons & MouseButtons.Left) == MouseButtons.Left && this.FindForm() is Form form)
			{
				Point screen = this.PointToScreen(this.ToDevice(new RectangleF(point, SizeF.Empty)).Location);
				form.Location = new Point(this._moveStartWindow.X + screen.X - this._moveStartScreen.X, this._moveStartWindow.Y + screen.Y - this._moveStartScreen.Y);
				return;
			}

			if (this._pressed == null || (buttons & MouseButtons.Left) != MouseButtons.Left)
			{
				this.SetHovered(this.LiveHit(point));
				this._hovered?.PointerHover(point);
				return;
			}

			if (this._drag == null && this._pressed.Draggable && this.PastDragSize(point))
			{
				this._drag = this._pressed;
				this._drag.Invalidate();
				foreach (Element along in this.DraggedRows)
				{
					along.Invalidate();
				}
			}

			if (this._drag != null)
			{
				// What the drag draws before and after the move is repainted, not the whole window (performance review W4); the drop target
				// only where it changed (moving inside one target, its border and look stay as they are)
				Element targetBefore = this._dropTarget;
				RectangleF? before = this.DragPicture(false);
				this._dropTarget = this.DropTargetAt(point);
				this._dragPoint = point;
				RectangleF? after = this.DragPicture(false);
				if (before is RectangleF was && after is RectangleF now)
				{
					if (!ReferenceEquals(targetBefore, this._dropTarget))
					{
						this.InvalidateLogical(targetBefore?.Bounds ?? RectangleF.Empty);
						this.InvalidateLogical(this._dropTarget?.Bounds ?? RectangleF.Empty);
					}

					if (was != now)
					{
						this.InvalidateLogical(was);
						this.InvalidateLogical(now);
					}
				}
				else
				{
					this.Invalidate();
				}

				return;
			}

			this._pressed.PointerDrag(point, buttons);
		}

		/// <summary>A button released at a logical point: a click when it was pressed and released on the same live element, a drop when a drag is under way.</summary>
		public void PointerUp(PointF point, MouseButtons button)
		{
			if (this._pressed != null && button != this._pressedButton)
			{
				return;
			}

			Element pressed = this._pressed;
			this._pressed = null;
			this._movingWindow = false;
			if (this._drag != null)
			{
				Element dragged = this._drag;
				Element target = this.DropTargetAt(point);
				this.CancelDrag();
				// Dropped on a valid place it moves there; anywhere else it goes back and nothing changes
				target?.Drop(dragged, point);
				return;
			}

			if (pressed == null)
			{
				return;
			}

			pressed.Invalidate();
			TableRowElement.TickRowOf(pressed)?.Invalidate();
			pressed.PointerReleased();
			if (button == MouseButtons.Left && pressed.IsLive && pressed.HitTest(point))
			{
				pressed.Click(point);
			}
		}

		/// <summary>
		/// The wheel turned over a logical point: the element under it, or the first live one above it that scrolls. A disabled element under the
		/// pointer (a row's greyed button or tick) hands the wheel on to the list or body it stands in, as the browser scrolls under it
		/// </summary>
		public bool PointerWheel(PointF point, int delta)
		{
			for (Element walk = this.HitTest(point); walk != null; walk = walk.Parent)
			{
				if (walk.IsLive && walk.Wheel(delta))
				{
					this._pointerAt = point;
					this.Rehover();
					return true;
				}
			}

			return false;
		}

		/// <summary>The wheel tilted over a logical point (positive: right): the key box under it takes it while it captures; nothing else scrolls sideways.</summary>
		internal bool PointerTilt(PointF point, int delta)
		{
			for (Element walk = this.HitTest(point); walk != null; walk = walk.Parent)
			{
				if (walk is KeyBoxElement { IsLive: true } key)
				{
					return key.Tilt(delta);
				}
			}

			return false;
		}

		/// <summary>The pointer left the canvas.</summary>
		public void PointerLeave()
		{
			this._pointerAt = null;
			this.SetHovered(null);
		}

		private void CancelDrag()
		{
			Element dragged = this._drag;
			this._drag = null;
			this._dropTarget = null;
			this.DropDragScene();
			// The drop mark and the lifted row go with it
			if (dragged != null)
			{
				this.Invalidate();
			}
		}

		private bool PastDragSize(PointF point)
		{
			Size drag = SystemInformation.DragSize;
			return Math.Abs(point.X - this._pressPoint.X) * this.EngineScale > drag.Width / 2f || Math.Abs(point.Y - this._pressPoint.Y) * this.EngineScale > drag.Height / 2f;
		}

		private Element DropTargetAt(PointF point)
		{
			for (Element walk = this.HitTest(point); walk != null; walk = walk.Parent)
			{
				if (walk.IsLive && !ReferenceEquals(walk, this._drag) && walk.AcceptsDrop(this._drag, point))
				{
					return walk;
				}
			}

			return null;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			Keys held = Control.ModifierKeys;
			this.PointerDown(this.ToLogical(e.Location), e.Button, e.Clicks, (held & Keys.Shift) == Keys.Shift, (held & Keys.Control) == Keys.Control);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			this.PointerMove(this.ToLogical(e.Location), e.Button);
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			this.PointerUp(this.ToLogical(e.Location), e.Button);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			this.PointerLeave();
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			bool used = this.PointerWheel(this.ToLogical(e.Location), e.Delta);
			if (used && e is HandledMouseEventArgs handled)
			{
				handled.Handled = true;
			}
		}

		private const int WM_MOUSEHWHEEL = 0x020E;

		// WinForms has no event for the tilt; its message holds the pointer's place in screen px, as the wheel's does. Answering TRUE keeps some
		// mouse drivers repeating a held tilt (HotkeyInputControl.WndProc). True where a key box took it
		private bool TakeTilt(ref Message m)
		{
			if (m.Msg != WM_MOUSEHWHEEL)
			{
				return false;
			}

			long at = m.LParam.ToInt64();
			Point screen = new Point((short)(at & 0xFFFF), (short)((at >> 16) & 0xFFFF));
			if (!this.PointerTilt(this.ToLogical(this.PointToClient(screen)), (short)((m.WParam.ToInt64() >> 16) & 0xFFFF)))
			{
				return false;
			}

			m.Result = (IntPtr)1;
			return true;
		}

		// A capture lost mid-press (another window took the mouse, Alt+Tab) ends the press, its pressed look too, a drag goes back and the window
		// stops moving
		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			base.OnMouseCaptureChanged(e);
			if (!this.Capture)
			{
				// The pressed element hears the press is over (a side-menu item held down goes back)
				Element pressed = this._pressed;
				this._pressed = null;
				pressed?.Invalidate();
				TableRowElement.TickRowOf(pressed)?.Invalidate();
				pressed?.PointerReleased();
				this._movingWindow = false;
				this.CancelDrag();
			}
		}
	}
}
