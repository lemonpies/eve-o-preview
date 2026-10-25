using System;
using System.Drawing;
using System.Windows.Forms;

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
			this.AccessibleName = "Font";
			this._value = new Font(FontFamily.GenericSansSerif, 10f, FontStyle.Bold);
			this._ownsValueFont = true;
			this.UpdateText();
		}

		public Func<Font, Font> FontDialogSeam { get; set; }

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

				if (this._ownsValueFont)
				{
					this._value?.Dispose();
				}

				this._value = value;
				this._ownsValueFont = false;
				this.UpdateText();
				this.OnFontChanged(EventArgs.Empty);
				this.ValueChanged?.Invoke(this, EventArgs.Empty);
			}
		}

		public Font SelectedFont
		{
			get => this.Value;
			set => this.Value = value;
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
				using (FontDialog dialog = new FontDialog())
				{
					dialog.Font = this.Value ?? this.Font;
					dialog.ShowColor = false;
					dialog.ShowApply = false;
					dialog.ShowHelp = false;
					DialogResult result = CommonDialogOfControl.Show(this, dialog);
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
