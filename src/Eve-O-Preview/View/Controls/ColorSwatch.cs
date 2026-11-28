using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Controls
{
	// The settings window that shows the common dialogs of its controls (MainForm). An interface, because the EveoLogic test project
	// compiles this file without the form
	internal interface ICommonDialogHost
	{
		DialogResult ShowCommonDialog(CommonDialog dialog, IWin32Window owner);
	}

	// Shows a control's common dialog through the settings window that hosts the control (so that closing the settings window closes
	// it), or with the control's own form when there is no settings window above the control
	internal static class CommonDialogOfControl
	{
		internal static DialogResult Show(Control control, CommonDialog dialog)
		{
			Form owner = control.FindForm();
			for (Form form = owner; form != null; form = form.Owner)
			{
				if (form is ICommonDialogHost host)
				{
					return host.ShowCommonDialog(dialog, owner);
				}
			}

			return dialog.ShowDialog(owner);
		}
	}

	// A common dialog that says when its window exists, before it is shown, so that the settings window that shows it (MainForm.ShowCommonDialog)
	// can put it over its owner: Windows opens the colour and font dialogs in the middle of the screen whatever their owner is. The call on
	// the window is in CenteredCommonDialog, which the EveoLogic test project does not compile with this file
	internal interface ICenteredCommonDialog
	{
		/// <summary>Called with the dialog's window handle on WM_INITDIALOG, after the dialog's own set-up.</summary>
		Action<IntPtr> Opened { get; set; }
	}

	internal sealed class CenteredColorDialog : ColorDialog, ICenteredCommonDialog
	{
		private const int WM_INITDIALOG = 0x0110;

		public Action<IntPtr> Opened { get; set; }

		// After the base class: its WM_INITDIALOG puts the dialog in the middle of the screen, and the move has to come after that
		protected override IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
		{
			IntPtr result = base.HookProc(hWnd, msg, wparam, lparam);
			if (msg == WM_INITDIALOG)
			{
				this.Opened?.Invoke(hWnd);
			}

			return result;
		}
	}

	internal sealed class CenteredFontDialog : FontDialog, ICenteredCommonDialog
	{
		private const int WM_INITDIALOG = 0x0110;

		public Action<IntPtr> Opened { get; set; }

		// After the base class: its WM_INITDIALOG puts the dialog in the middle of the screen, and the move has to come after that
		protected override IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
		{
			IntPtr result = base.HookProc(hWnd, msg, wparam, lparam);
			if (msg == WM_INITDIALOG)
			{
				this.Opened?.Invoke(hWnd);
			}

			return result;
		}
	}

	/// <summary>
	/// Displays a colour swatch, allowing the user to pick a colour via a dialog.
	/// </summary>
	public class ColorSwatch : Control
	{
		private const string DEFAULT_000001_WARNING = "Do not select #000001 else you will clash with transparency settings.";

		private Color _value;
		private ToolTip _toolTip;
		private string _toolTipText;

		public ColorSwatch()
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
			this.Size = new Size(this.LogicalToDeviceUnits(58), this.LogicalToDeviceUnits(20));
			this.AccessibleRole = AccessibleRole.PushButton;
			this.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.ColorSwatch", "Color swatch");

			this._value = Color.Black;
			this.ToolTipText = DEFAULT_000001_WARNING;
		}

		public event EventHandler ColorChanged;

		/// <summary>Raised when a colour pick starts, before the dialog (or its test seam) is asked: a handler can note the state the pick belongs to.</summary>
		public event EventHandler ColorPicking;

		public Func<Color, Color?> ColorDialogSeam { get; set; }

		public Color Value
		{
			get => this._value;
			set
			{
				if (value.IsEmpty || value.A == 0)
				{
					return;
				}

				if (this._value == value)
				{
					return;
				}

				this._value = value;
				this.Invalidate();
				this.OnColorChanged(EventArgs.Empty);
			}
		}

		public string ToolTipText
		{
			get => this._toolTipText;
			set
			{
				this._toolTipText = value;
				this.AccessibleDescription = value;
				if (this._toolTip != null)
				{
					this._toolTip.SetToolTip(this, string.IsNullOrEmpty(value) ? null : value);
				}
			}
		}

		// A ToolTip is a window and a GDI font: the swatch makes its own when the pointer first comes over it or it first gets the
		// keyboard focus (OnEnter runs before GotFocus, where WinForms shows the tooltip of a registered control), not for every swatch
		// of every page built (eight swatches on the Overlay page)
		protected override void OnMouseEnter(EventArgs e)
		{
			base.OnMouseEnter(e);
			this.EnsureToolTip();
		}

		protected override void OnEnter(EventArgs e)
		{
			this.EnsureToolTip();
			base.OnEnter(e);
		}

		private void EnsureToolTip()
		{
			if (this._toolTip == null && !string.IsNullOrEmpty(this._toolTipText))
			{
				this._toolTip = new ToolTip { AutoPopDelay = FormToolTips.PopDelay };
				this._toolTip.SetToolTip(this, this._toolTipText);
			}
		}

		protected override Size DefaultSize => new Size(this.LogicalToDeviceUnits(58), this.LogicalToDeviceUnits(20));

		public void PromptColor()
		{
			if (this.IsDisposed || ((this.FindForm() is Form ownerForm) && ownerForm.IsDisposed))
			{
				return;
			}

			this.ColorPicking?.Invoke(this, EventArgs.Empty);
			Color? selected;
			if (this.ColorDialogSeam != null)
			{
				selected = this.ColorDialogSeam(this.Value);
			}
			else
			{
				using (ColorDialog dialog = new CenteredColorDialog())
				{
					dialog.Color = this.Value;
					DialogResult result = CommonDialogOfControl.Show(this, dialog);
					if (result == DialogResult.OK)
					{
						selected = dialog.Color;
					}
					else
					{
						selected = null;
					}
				}
			}

			if (this.IsDisposed || ((this.FindForm() is Form afterForm) && afterForm.IsDisposed))
			{
				return;
			}

			if (selected.HasValue && !selected.Value.IsEmpty && selected.Value.A > 0)
			{
				this.Value = selected.Value;
			}
		}

		public void HandleKey(Keys key)
		{
			this.OnKeyDown(new KeyEventArgs(key));
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			if ((this.ColorDialogSeam == null) && this.IsHandleCreated && this.Visible)
			{
				this.BeginInvoke((Action)(() => { if (!this.IsDisposed && this.IsHandleCreated && this.Visible) { this.PromptColor(); } }));
			}
			else
			{
				this.PromptColor();
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			base.OnKeyDown(e);
			if (e.Handled)
			{
				return;
			}

			if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
			{
				if ((this.ColorDialogSeam == null) && this.IsHandleCreated && this.Visible)
				{
					this.BeginInvoke((Action)(() => { if (!this.IsDisposed && this.IsHandleCreated && this.Visible) { this.PromptColor(); } }));
				}
				else
				{
					this.PromptColor();
				}

				e.Handled = true;
			}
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

			using (Brush fillBrush = new SolidBrush(this.Value))
			{
				e.Graphics.FillRectangle(fillBrush, bounds);
			}

			int borderWidth = this.LogicalToDeviceUnits(1);
			using (Pen borderPen = new Pen(SystemColors.ControlDark, borderWidth))
			{
				e.Graphics.DrawRectangle(borderPen, bounds.X, bounds.Y, bounds.Width - borderWidth, bounds.Height - borderWidth);
			}

			if (this.Focused)
			{
				int pad = this.LogicalToDeviceUnits(2);
				Rectangle focusRect = new Rectangle(
					bounds.X + pad,
					bounds.Y + pad,
					Math.Max(0, bounds.Width - (pad * 2)),
					Math.Max(0, bounds.Height - (pad * 2)));
				ControlPaint.DrawFocusRectangle(e.Graphics, focusRect);
			}
		}

		protected virtual void OnColorChanged(EventArgs e)
		{
			this.ColorChanged?.Invoke(this, e);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this._toolTip?.Dispose();
				this._toolTip = null;
			}

			base.Dispose(disposing);
		}
	}
}
