using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// The wizard's look under the theme: the muted grey of the hints and notes, and the pass that applies the theme's colours and the
	// caption (ApplyLook, ReapplyLook). Its own file so the look can grow without touching the screens' code, moved out of WizardForm.cs
	// unchanged
	public sealed partial class WizardForm
	{
		// The grey of every hint and note: the palette's muted text, the system's grey only in high contrast, where the system's colours rule
		internal static Color MutedColor()
		{
			return SystemInformation.HighContrast ? SystemColors.GrayText : Ui.CurrentPalette.MutedText;
		}

		// A label in the muted grey: set here, and set again by ApplyMutedColors when the theme changes
		private Label MarkMuted(Label label)
		{
			label.ForeColor = WizardForm.MutedColor();
			this._muted.Add(label);
			return label;
		}

		// The fallback pass colours every label alike, the muted ones included, so the muted grey goes on after it
		private void ApplyMutedColors()
		{
			Color muted = WizardForm.MutedColor();
			foreach (Label label in this._muted)
			{
				label.ForeColor = muted;
			}

			this.ImportPanel?.ApplyMutedColors();
		}

		// The look of the form as the theme gives it: the fallback colours where the system's can't dark the controls, the system colours of
		// its grids (the fallback pass is a no-op where the system's colours serve, so the header row would stay light), the palette's header
		// row over them, the muted greys, and the caption (the handle's own creation does the caption when the form is not shown yet). Every
		// screen is built with the form and sits in its host, so the walk reaches the Characters screen's grid whether or not that screen is
		// the one shown
		internal void ApplyLook()
		{
			this.PopupTheming?.Invoke(this);
			MainForm.ApplyGridsSystemColorsIn(this);
			WizardForm.ApplyGridHeaderPalette(this);
			this.ApplyMutedColors();
			this.ApplyCaptionTheme();
		}

		// The column headers of the wizard's grids take the palette's header colours, as the settings window's grids do (MainForm.StyleV6Grid).
		// The system's Control grey stayed the header row's colour on the dark theme, so this pass comes after the system colours. It is the
		// wizard's own: MainForm.ApplyGridsSystemColorsIn has other callers that keep the system colours
		private static void ApplyGridHeaderPalette(Control parent)
		{
			UiPalette pal = Ui.CurrentPalette;
			foreach (Control control in parent.Controls)
			{
				if (control is DataGridView grid)
				{
					grid.ColumnHeadersDefaultCellStyle.BackColor = pal.GridHeaderBack;
					grid.ColumnHeadersDefaultCellStyle.ForeColor = pal.BodyText;
					grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = pal.GridHeaderBack;
				}
				if (control.HasChildren)
				{
					WizardForm.ApplyGridHeaderPalette(control);
				}
			}
		}

		// The theme changed while the wizard is open (the Start screen's own picker, the tray's Dark Mode, the Preferences window)
		internal void ReapplyLook()
		{
			this.ApplyLook();
			this.PerformLayout();
		}
	}
}
