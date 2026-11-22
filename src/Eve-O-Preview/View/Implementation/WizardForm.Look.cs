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

		// The look of the form as the theme gives it: the fallback colours where the system's can't dark the controls, the muted greys, and
		// the caption (the handle's own creation does the caption when the form is not shown yet)
		internal void ApplyLook()
		{
			this.PopupTheming?.Invoke(this);
			this.ApplyMutedColors();
			this.ApplyCaptionTheme();
		}

		// The theme changed while the wizard is open (the Start screen's own picker, the tray's Dark Mode, the Preferences window)
		internal void ReapplyLook()
		{
			this.ApplyLook();
			this.PerformLayout();
		}
	}
}
