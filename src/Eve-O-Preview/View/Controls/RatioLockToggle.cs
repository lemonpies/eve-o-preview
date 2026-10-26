using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.View.Implementation;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// Toggle button next to width and height for locking preview aspect ratio.
	/// Accessible check button with real accessible state and keyboard support.
	/// </summary>
	public sealed class RatioLockToggle : Button
	{
		private bool _checked;

		public RatioLockToggle()
		{
			this.SetStyle(ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
			this.TabStop = true;
			this.AccessibleRole = AccessibleRole.CheckButton;
			this.FlatStyle = FlatStyle.Flat;
			this.FlatAppearance.BorderSize = 1;
			this.UseVisualStyleBackColor = false;
		}

		public override string Text
		{
			get => string.Empty;
			set { }
		}

		public bool Checked
		{
			get => this._checked;
			set
			{
				if (this._checked == value)
				{
					return;
				}

				this._checked = value;
				this.Invalidate();
				this.CheckedChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public event EventHandler CheckedChanged;

		public new void PerformClick()
		{
			this.OnClick(EventArgs.Empty);
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			this.Checked = !this.Checked;
		}

		protected override bool IsInputKey(Keys keyData)
		{
			return (keyData == Keys.Space) || (keyData == Keys.Enter) || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Enter)
			{
				e.Handled = true;
				this.PerformClick();
			}
		}

		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new RatioLockToggleAccessibilityObject(this);
		}

		private sealed class RatioLockToggleAccessibilityObject : ControlAccessibleObject
		{
			private readonly RatioLockToggle _owner;

			public RatioLockToggleAccessibilityObject(RatioLockToggle owner)
				: base(owner)
			{
				this._owner = owner;
			}

			public override AccessibleRole Role => AccessibleRole.CheckButton;

			public override AccessibleStates State
			{
				get
				{
					AccessibleStates state = base.State;
					if (this._owner.Checked)
					{
						state |= AccessibleStates.Checked;
					}
					return state;
				}
			}

			public override string Name
			{
				get => !string.IsNullOrEmpty(this._owner.AccessibleName) ? this._owner.AccessibleName : this._owner.Text;
				set => base.Name = value;
			}
		}

		protected override void OnPaint(PaintEventArgs pevent)
		{
			Graphics g = pevent.Graphics;
			UiPalette pal = Ui.CurrentPalette;

			Color backColor = this._checked ? (pal.AccentSoft != Color.Empty ? pal.AccentSoft : pal.ButtonBack) : pal.ButtonBack;
			Color borderColor = this._checked ? pal.Accent : pal.ButtonBorder;
			Color glyphColor = this.Enabled ? (this._checked ? pal.Accent : pal.BodyText) : pal.MutedText;

			Rectangle client = this.ClientRectangle;
			using (SolidBrush backBrush = new SolidBrush(backColor))
			{
				g.FillRectangle(backBrush, client);
			}

			using (Pen borderPen = new Pen(borderColor, 1f))
			{
				g.DrawRectangle(borderPen, client.X, client.Y, client.Width - 1, client.Height - 1);
			}

			if (this.Focused && this.ShowFocusCues)
			{
				Rectangle focusRect = new Rectangle(client.X + 2, client.Y + 2, client.Width - 5, client.Height - 5);
				ControlPaint.DrawFocusRectangle(g, focusRect);
			}

			// Draw padlock glyph in center
			SmoothingMode prevSmoothing = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			int cx = client.Width / 2;
			int cy = client.Height / 2;

			int bodyW = Math.Max(8, (int)Math.Round(client.Width * 0.40));
			int bodyH = Math.Max(7, (int)Math.Round(client.Height * 0.32));
			int bodyX = cx - (bodyW / 2);
			int bodyY = cy - (bodyH / 2) + 2;

			// Padlock body
			using (SolidBrush bodyBrush = new SolidBrush(glyphColor))
			{
				g.FillRectangle(bodyBrush, bodyX, bodyY, bodyW, bodyH);
			}

			// Padlock shackle (arch at the top)
			int shackleW = Math.Max(6, (int)Math.Round(bodyW * 0.70));
			int shackleH = Math.Max(5, (int)Math.Round(bodyH * 0.75));
			int shackleX = cx - (shackleW / 2);
			int shackleY = bodyY - shackleH + 1;

			using (Pen shacklePen = new Pen(glyphColor, 1.5f))
			{
				if (this._checked)
				{
					// Closed lock: arch connects both sides into body
					g.DrawArc(shacklePen, shackleX, shackleY, shackleW, shackleH * 2, 180, 180);
					g.DrawLine(shacklePen, shackleX, shackleY + shackleH, shackleX, bodyY);
					g.DrawLine(shacklePen, shackleX + shackleW, shackleY + shackleH, shackleX + shackleW, bodyY);
				}
				else
				{
					// Open lock: arch connected on left, open and lifted on right
					int openY = shackleY - 2;
					g.DrawArc(shacklePen, shackleX, openY, shackleW, shackleH * 2, 180, 180);
					g.DrawLine(shacklePen, shackleX, openY + shackleH, shackleX, bodyY);
				}
			}

			// Keyhole dot on body
			Color keyholeColor = this._checked ? backColor : pal.ButtonBack;
			using (SolidBrush keyholeBrush = new SolidBrush(keyholeColor))
			{
				g.FillEllipse(keyholeBrush, cx - 1, bodyY + (bodyH / 2) - 1, 2, 2);
			}

			g.SmoothingMode = prevSmoothing;
		}
	}
}
