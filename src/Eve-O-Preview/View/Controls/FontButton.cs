using System;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View.Controls
{
	/// <summary>
	/// Button displaying a font's family name and point size, opening a FontDialog when activated.
	/// </summary>
	public class FontButton : Button
	{
		private Font _value;
		private bool _ownsValueFont;

		public FontButton()
		{
			this.Size = new Size(this.LogicalToDeviceUnits(120), this.LogicalToDeviceUnits(26));
			this.AccessibleRole = AccessibleRole.PushButton;
			this.AccessibleName = LocalizationExtensions.GetString("MainForm.Accessible.Font", "Font");
			this._value = new Font(FontFamily.GenericSansSerif, 10f, FontStyle.Bold);
			this._ownsValueFont = true;
			this.UpdateText();
		}

		public Func<Font, Font> FontDialogSeam { get; set; }

		// The real FontDialog is made, and a test answers its ShowDialog (null: shown through the settings window)
		internal Func<FontDialog, DialogResult> FontDialogShowSeam { get; set; }

		public event EventHandler ValueChanged;

		public Font Value
		{
			get => this._value;
			set
			{
				if (value == null)
				{
					return;
				}

				if (this._value != null &&
					string.Equals(this._value.Name, value.Name, StringComparison.Ordinal) &&
					Math.Abs(this._value.SizeInPoints - value.SizeInPoints) < 0.01f &&
					this._value.Style == value.Style)
				{
					return;
				}

				this._value = value;
				this._ownsValueFont = false;
				this.UpdateText();
				this.OnFontChanged(EventArgs.Empty);
				this.ValueChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		protected override Size DefaultSize => new Size(this.LogicalToDeviceUnits(120), this.LogicalToDeviceUnits(26));

		public void PromptFont()
		{
			if (this.IsDisposed || ((this.FindForm() is Form ownerForm) && ownerForm.IsDisposed))
			{
				return;
			}

			Font selected;
			if (this.FontDialogSeam != null)
			{
				selected = this.FontDialogSeam(this.Value);
			}
			else
			{
				try
				{
					using (FontDialog dialog = new FontDialog())
					{
						dialog.Font = this.Value ?? this.Font;
						dialog.ShowColor = false;
						dialog.ShowApply = false;
						dialog.ShowHelp = false;
						DialogResult result = (this.FontDialogShowSeam != null) ? this.FontDialogShowSeam(dialog) : CommonDialogOfControl.Show(this, dialog);
						if (result != DialogResult.Cancel)
						{
							selected = dialog.Font;
						}
						else
						{
							selected = null;
						}
					}
				}
				// A font that is not TrueType (Fixedsys, Terminal, Modern, which the Windows font dialog still lists): GDI+ can't make a
				// Font of it (Font.FromLogFont throws "Only TrueType fonts are supported"). The click is posted, so the throw would reach
				// Application.ThreadException and end EVE-O. The font stays as it was
				catch (ArgumentException)
				{
					selected = null;
				}
			}

			if (this.IsDisposed || ((this.FindForm() is Form afterForm) && afterForm.IsDisposed))
			{
				return;
			}

			if (selected != null)
			{
				this.Value = selected;
			}
		}

		protected override void OnClick(EventArgs e)
		{
			base.OnClick(e);
			if ((this.FontDialogSeam == null) && this.IsHandleCreated && this.Visible)
			{
				this.BeginInvoke((Action)(() => { if (!this.IsDisposed && this.IsHandleCreated && this.Visible) { this.PromptFont(); } }));
			}
			else
			{
				this.PromptFont();
			}
		}

		private void UpdateText()
		{
			if (this._value == null)
			{
				this.Text = "(No font)";
				return;
			}

			string style = "";
			if (this._value.Style != FontStyle.Regular)
			{
				style = $" {this._value.Style}";
			}

			this.Text = $"{this._value.Name}, {this._value.SizeInPoints:0.#} pt{style}";
			this.AccessibleDescription = this.Text;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (this._ownsValueFont)
				{
					this._value?.Dispose();
					this._value = null;
				}
			}
			base.Dispose(disposing);
		}
	}
}
