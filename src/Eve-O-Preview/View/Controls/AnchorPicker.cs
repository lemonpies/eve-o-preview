using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// 3x3 anchor picker control bound to <see cref="ZoomAnchor"/>.
	/// </summary>
	public class AnchorPicker : Control
	{
		private readonly string[] _cellNames = new string[9]
		{
			"Top left",
			"Top",
			"Top right",
			"Left",
			"Center",
			"Right",
			"Bottom left",
			"Bottom",
			"Bottom right"
		};

		private ZoomAnchor _value;
		private ZoomAnchor _focusedAnchor;
		private bool _valueInitialized;

		public AnchorPicker()
		{
			this.SetStyle(
				ControlStyles.Selectable |
				ControlStyles.StandardClick |
				ControlStyles.SupportsTransparentBackColor |
				ControlStyles.UserPaint |
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer,
				true);

			this.TabStop = true;
			this.Size = new Size(this.LogicalToDeviceUnits(60), this.LogicalToDeviceUnits(60));
			this.AccessibleRole = AccessibleRole.Grouping;
			this.AccessibleName = "Anchor";

			this.Value = ZoomAnchor.NW;
		}

		public event EventHandler ValueChanged;
		public event EventHandler AnchorChanged;

		public ZoomAnchor Value
		{
			get => this._value;
			set
			{
				if (this._value == value && this._valueInitialized)
				{
					return;
				}

				this._value = value;
				this._valueInitialized = true;
				this._focusedAnchor = value;
				this.Invalidate();
				this.OnValueChanged(EventArgs.Empty);
				this.OnAnchorChanged(EventArgs.Empty);
			}
		}

		public ZoomAnchor FocusedAnchor
		{
			get => this._focusedAnchor;
			set
			{
				if (this._focusedAnchor != value)
				{
					this._focusedAnchor = value;
					this.Invalidate();
				}
			}
		}

		public string TopLeftText { get => this.GetCellAccessibleName(ZoomAnchor.NW); set => this.SetCellAccessibleName(ZoomAnchor.NW, value); }
		public string TopCenterText { get => this.GetCellAccessibleName(ZoomAnchor.N); set => this.SetCellAccessibleName(ZoomAnchor.N, value); }
		public string TopRightText { get => this.GetCellAccessibleName(ZoomAnchor.NE); set => this.SetCellAccessibleName(ZoomAnchor.NE, value); }
		public string MiddleLeftText { get => this.GetCellAccessibleName(ZoomAnchor.W); set => this.SetCellAccessibleName(ZoomAnchor.W, value); }
		public string CenterText { get => this.GetCellAccessibleName(ZoomAnchor.C); set => this.SetCellAccessibleName(ZoomAnchor.C, value); }
		public string MiddleRightText { get => this.GetCellAccessibleName(ZoomAnchor.E); set => this.SetCellAccessibleName(ZoomAnchor.E, value); }
		public string BottomLeftText { get => this.GetCellAccessibleName(ZoomAnchor.SW); set => this.SetCellAccessibleName(ZoomAnchor.SW, value); }
		public string BottomCenterText { get => this.GetCellAccessibleName(ZoomAnchor.S); set => this.SetCellAccessibleName(ZoomAnchor.S, value); }
		public string BottomRightText { get => this.GetCellAccessibleName(ZoomAnchor.SE); set => this.SetCellAccessibleName(ZoomAnchor.SE, value); }

		protected override Size DefaultSize => new Size(this.LogicalToDeviceUnits(60), this.LogicalToDeviceUnits(60));

		public string GetCellAccessibleName(ZoomAnchor anchor)
		{
			int index = (int)anchor;
			if (index >= 0 && index < this._cellNames.Length)
			{
				return this._cellNames[index];
			}

			return string.Empty;
		}

		public void SetCellAccessibleName(ZoomAnchor anchor, string name)
		{
			int index = (int)anchor;
			if (index >= 0 && index < this._cellNames.Length)
			{
				this._cellNames[index] = name ?? string.Empty;
			}
		}

		public void MoveFocus(int rowDelta, int colDelta)
		{
			int current = (int)this._focusedAnchor;
			int r = current / 3;
			int c = current % 3;

			r = Math.Clamp(r + rowDelta, 0, 2);
			c = Math.Clamp(c + colDelta, 0, 2);

			ZoomAnchor next = (ZoomAnchor)((r * 3) + c);
			if (this._focusedAnchor != next)
			{
				this._focusedAnchor = next;
				this.Invalidate();
			}
		}

		public void PickFocused()
		{
			this.Value = this._focusedAnchor;
		}

		public void HandleKey(Keys key)
		{
			this.OnKeyDown(new KeyEventArgs(key));
		}

		public ZoomAnchor? PointToAnchor(Point pt)
		{
			Rectangle bounds = this.ClientRectangle;
			if (bounds.Width <= 0 || bounds.Height <= 0 || !bounds.Contains(pt))
			{
				return null;
			}

			int cellWidth = bounds.Width / 3;
			int cellHeight = bounds.Height / 3;
			if (cellWidth <= 0 || cellHeight <= 0)
			{
				return null;
			}

			int col = Math.Clamp((pt.X - bounds.X) / cellWidth, 0, 2);
			int row = Math.Clamp((pt.Y - bounds.Y) / cellHeight, 0, 2);
			return (ZoomAnchor)((row * 3) + col);
		}

		protected override bool IsInputKey(Keys keyData)
		{
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Left:
				case Keys.Right:
				case Keys.Up:
				case Keys.Down:
					return true;
				default:
					return base.IsInputKey(keyData);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.Handled)
			{
				return;
			}

			switch (e.KeyCode)
			{
				case Keys.Left:
					this.MoveFocus(0, -1);
					e.Handled = true;
					break;
				case Keys.Right:
					this.MoveFocus(0, 1);
					e.Handled = true;
					break;
				case Keys.Up:
					this.MoveFocus(-1, 0);
					e.Handled = true;
					break;
				case Keys.Down:
					this.MoveFocus(1, 0);
					e.Handled = true;
					break;
				case Keys.Space:
				case Keys.Enter:
					this.PickFocused();
					e.Handled = true;
					break;
			}
		}

		// The tooltip of the grid says which cell is under the pointer ("Top left"), after the tooltip the grid had, which says what the
		// grid is for. A cell cannot have a tooltip of its own: the grid is one control.
		private string _baseToolTip;

		/// <summary>The ToolTip that holds this grid's tooltip, when it is not the form's shared one (see <see cref="FormToolTips"/>).</summary>
		public ToolTip CellToolTipHost { get; set; }

		private ZoomAnchor? _toolTipCell;

		// What this picker last put on the ToolTip. A different text there means the grid's own text was set again (a language change) while the pointer rests on the grid.
		private string _shownToolTip;

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			ZoomAnchor? cell = this.PointToAnchor(e.Location);
			ToolTip tip = this.CellToolTipHost ?? (this.FindForm() is Form form ? FormToolTips.For(form) : null);
			if (cell == this._toolTipCell || tip == null)
			{
				return;
			}

			this.ReadBaseToolTip(tip);
			this._toolTipCell = cell;
			string separator = string.IsNullOrEmpty(this._baseToolTip) ? string.Empty : Environment.NewLine;
			this._shownToolTip = cell.HasValue ? AnchorCellNames.Of(cell.Value) + separator + this._baseToolTip : this._baseToolTip;
			tip.SetToolTip(this, this._shownToolTip);
		}

		private void ReadBaseToolTip(ToolTip tip)
		{
			string current = tip.GetToolTip(this);
			if (current != this._shownToolTip)
			{
				this._baseToolTip = current;
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			ToolTip tip = this.CellToolTipHost ?? (this.FindForm() is Form form ? FormToolTips.For(form) : null);
			if (this._toolTipCell.HasValue && tip != null)
			{
				this.ReadBaseToolTip(tip);
				tip.SetToolTip(this, this._baseToolTip);
			}

			this._shownToolTip = null;
			this._toolTipCell = null;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (!this.Focused)
			{
				this.Focus();
			}

			ZoomAnchor? clicked = this.PointToAnchor(e.Location);
			if (clicked.HasValue)
			{
				this._focusedAnchor = clicked.Value;
				this.Value = clicked.Value;
			}
		}

		// Greyed when disabled (PO-01): a live-looking grid under a switched-off zoom invited clicks that did nothing
		protected override void OnEnabledChanged(EventArgs e)
		{
			base.OnEnabledChanged(e);
			this.Invalidate();
		}

		protected override void OnGotFocus(EventArgs e)
		{
			base.OnGotFocus(e);
			this.Invalidate();
		}

		protected override void OnLostFocus(EventArgs e)
		{
			base.OnLostFocus(e);
			this.Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);

			Rectangle bounds = this.ClientRectangle;
			if (bounds.Width <= 0 || bounds.Height <= 0)
			{
				return;
			}

			int cellWidth = bounds.Width / 3;
			int cellHeight = bounds.Height / 3;
			int borderWidth = this.LogicalToDeviceUnits(1);
			int dotRadius = this.LogicalToDeviceUnits(4);
			int smallDotRadius = this.LogicalToDeviceUnits(2);
			int focusPad = this.LogicalToDeviceUnits(2);

			bool enabled = this.Enabled;
			Color lineColor = enabled ? SystemColors.ControlDark : AnchorPicker.Dimmed(SystemColors.ControlDark, this.BackColor);
			Color dotColor = enabled ? SystemColors.Highlight : AnchorPicker.Dimmed(SystemColors.GrayText, this.BackColor);
			using (Pen borderPen = new Pen(lineColor, borderWidth))
			{
				e.Graphics.DrawRectangle(borderPen, bounds.X, bounds.Y, bounds.Width - borderWidth, bounds.Height - borderWidth);

				e.Graphics.DrawLine(borderPen, bounds.X + cellWidth, bounds.Y, bounds.X + cellWidth, bounds.Bottom);
				e.Graphics.DrawLine(borderPen, bounds.X + (cellWidth * 2), bounds.Y, bounds.X + (cellWidth * 2), bounds.Bottom);
				e.Graphics.DrawLine(borderPen, bounds.X, bounds.Y + cellHeight, bounds.Right, bounds.Y + cellHeight);
				e.Graphics.DrawLine(borderPen, bounds.X, bounds.Y + (cellHeight * 2), bounds.Right, bounds.Y + (cellHeight * 2));
			}

			for (int r = 0; r < 3; r++)
			{
				for (int c = 0; c < 3; c++)
				{
					ZoomAnchor anchor = (ZoomAnchor)((r * 3) + c);
					Rectangle cellRect = new Rectangle(
						bounds.X + (c * cellWidth),
						bounds.Y + (r * cellHeight),
						cellWidth,
						cellHeight);

					bool isPicked = (this.Value == anchor);
					bool isFocused = (this.Focused && this._focusedAnchor == anchor);

					if (isPicked)
					{
						using (Brush brush = new SolidBrush(dotColor))
						{
							int cx = cellRect.X + (cellRect.Width / 2);
							int cy = cellRect.Y + (cellRect.Height / 2);
							e.Graphics.FillEllipse(brush, cx - dotRadius, cy - dotRadius, dotRadius * 2, dotRadius * 2);
						}
					}
					else
					{
						using (Brush brush = new SolidBrush(lineColor))
						{
							int cx = cellRect.X + (cellRect.Width / 2);
							int cy = cellRect.Y + (cellRect.Height / 2);
							e.Graphics.FillEllipse(brush, cx - smallDotRadius, cy - smallDotRadius, smallDotRadius * 2, smallDotRadius * 2);
						}
					}

					if (isFocused)
					{
						Rectangle focusRect = new Rectangle(
							cellRect.X + focusPad,
							cellRect.Y + focusPad,
							Math.Max(0, cellRect.Width - (focusPad * 2) - borderWidth),
							Math.Max(0, cellRect.Height - (focusPad * 2) - borderWidth));
						ControlPaint.DrawFocusRectangle(e.Graphics, focusRect);
					}
				}
			}
		}

		// The colour half way to the picker's own background: what a switched-off control looks like
		private static Color Dimmed(Color color, Color back)
		{
			Color behind = (back.A == 0) ? SystemColors.Control : back;
			return Color.FromArgb((color.R + behind.R) / 2, (color.G + behind.G) / 2, (color.B + behind.B) / 2);
		}

		protected virtual void OnValueChanged(EventArgs e)
		{
			this.ValueChanged?.Invoke(this, e);
		}

		protected virtual void OnAnchorChanged(EventArgs e)
		{
			this.AnchorChanged?.Invoke(this, e);
		}

		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new AnchorPickerAccessibleObject(this);
		}

		public class AnchorPickerAccessibleObject : Control.ControlAccessibleObject
		{
			private readonly AnchorPicker _owner;
			private readonly AnchorCellAccessibleObject[] _cells;

			public AnchorPickerAccessibleObject(AnchorPicker owner) : base(owner)
			{
				this._owner = owner;
				this._cells = new AnchorCellAccessibleObject[9];
				for (int i = 0; i < 9; i++)
				{
					this._cells[i] = new AnchorCellAccessibleObject(owner, (ZoomAnchor)i);
				}
			}

			public override AccessibleRole Role => this._owner.AccessibleRole != AccessibleRole.Default ? this._owner.AccessibleRole : AccessibleRole.Grouping;

			public override int GetChildCount() => 9;

			public override AccessibleObject GetChild(int index)
			{
				if (index >= 0 && index < 9)
				{
					return this._cells[index];
				}

				return null;
			}
		}

		public class AnchorCellAccessibleObject : AccessibleObject
		{
			private readonly AnchorPicker _owner;
			private readonly ZoomAnchor _anchor;

			public AnchorCellAccessibleObject(AnchorPicker owner, ZoomAnchor anchor)
			{
				this._owner = owner;
				this._anchor = anchor;
			}

			public override string Name => this._owner.GetCellAccessibleName(this._anchor);

			public override AccessibleRole Role => AccessibleRole.RadioButton;

			public override AccessibleStates State
			{
				get
				{
					AccessibleStates state = AccessibleStates.Selectable | AccessibleStates.Focusable;
					if (this._owner.Value == this._anchor)
					{
						state |= AccessibleStates.Checked | AccessibleStates.Selected;
					}

					if (this._owner.Focused && this._owner.FocusedAnchor == this._anchor)
					{
						state |= AccessibleStates.Focused;
					}

					return state;
				}
			}

			public override AccessibleObject Parent => this._owner.AccessibilityObject;
		}
	}
}
