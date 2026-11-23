using System;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// The "Minimize menu" toggle at the bottom of the settings window's page list (owner drawn by the window, which paints it
	/// through <see cref="Control.Paint"/>): a chevron icon with the name next to it while the list is open. It is a toggle (a click, or
	/// Space or Enter while it has the focus, flips <see cref="Checked"/>), and it tells the window when the pointer is on it so that
	/// moving from the list onto the toggle does not close the strip.
	/// </summary>
	public sealed class NavPinToggle : Control
	{
		private bool _checked;

		public NavPinToggle()
		{
			this.SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
			this.TabStop = true;
			this.AccessibleRole = AccessibleRole.CheckButton;
		}

		/// <summary>True when the menu is minimized.</summary>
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

		/// <summary>True while the pointer is on the toggle.</summary>
		public bool Hovered { get; private set; }

		/// <summary>The colour of the edge; set with <see cref="EdgeVisible"/> by the window.</summary>
		public Color EdgeColor { get; set; } = Color.Gray;

		/// <summary>True while the list lies over the page or the menu is open: the toggle draws the list's right edge.</summary>
		public bool EdgeVisible { get; set; }

		public event EventHandler CheckedChanged;

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			this.Checked = !this.Checked;
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			this.Hovered = true;
			this.Invalidate();
			base.OnMouseEnter(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			this.Hovered = false;
			this.Invalidate();
			base.OnMouseLeave(e);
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

		protected override bool IsInputKey(Keys keyData)
		{
			return keyData == Keys.Space || keyData == Keys.Enter || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
			{
				e.Handled = true;
				this.Checked = !this.Checked;
			}
		}
	}
}
