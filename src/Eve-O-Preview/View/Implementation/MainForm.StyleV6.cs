using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;

namespace EveOPreview.View
{
	// V6 Fluent cards style implementation (plan 10.11 P8, P15)
	public partial class MainForm
	{
		private static Font _sectionTitleFont;
		private static Font _bodyFont;
		private static Font _hintFont;

		public static Font SectionTitleFont => _sectionTitleFont ??= new Font(FontFamily.GenericSansSerif, 9.25f, FontStyle.Bold);
		public static Font BodyFont => _bodyFont ??= new Font(FontFamily.GenericSansSerif, 8.75f, FontStyle.Regular);
		public static Font HintFont => _hintFont ??= new Font(FontFamily.GenericSansSerif, 8.0f, FontStyle.Regular);

		// The window's own colours and font (the shell is drawn by its canvas in the theme's palette, MainForm.WindowlessShell.cs)
		public void ApplyV6ShellStyle()
		{
			UiPalette pal = Ui.CurrentPalette;

			this.BackColor = pal.WindowBack;
			this.ForeColor = pal.BodyText;
			this.Font = BodyFont;
			this.RefreshShellTheme();
		}

		// A control of a popup window in the V6 look (StyleSettingsPopup)
		private void StyleV6Control(Control control)
		{
			UiPalette pal = Ui.CurrentPalette;

			switch (control)
			{
				case CheckBox box:
					FollowEnabledText(box);
					DisabledBoxText.Attach(box);
					SetV6RowGap(box);
					break;
				case RadioButton radio:
					FollowEnabledText(radio);
					DisabledBoxText.Attach(radio);
					SetV6RowGap(radio);
					break;
				case Label label when label.Name == "CharactersPlaceholderRowLabel":
					// The sample row stays muted in the body font, through every theme change
					label.ForeColor = pal.MutedText;
					break;
				case Label label:
					bool hint = label.Name.EndsWith("IntroLabel", StringComparison.Ordinal)
						|| label.Name.Contains("Hint")
						|| (label.Name == "CharactersImportedLabel")
						|| label.ForeColor == SystemColors.GrayText
						|| label.ForeColor == SystemColors.HotTrack;
					if (hint)
					{
						label.Font = HintFont;
					}

					// A label a page switches off (the Previews and Overlay colour rows) takes the disabled text while it is off
					DisabledLabelText.Follow(label, hint ? pal.MutedText : pal.BodyText);
					break;
				case Button button:
					if (!button.Name.Contains("Color"))
					{
						button.UseVisualStyleBackColor = false;
						button.BackColor = pal.ButtonBack;
						FollowEnabledText(button);
						DisabledBoxText.AttachButton(button);
						button.FlatStyle = FlatStyle.Flat;
						button.FlatAppearance.BorderSize = 1;
						button.FlatAppearance.BorderColor = pal.ButtonBorder;
					}
					break;
				case ComboBox combo:
					combo.BackColor = pal.InputBack;
					combo.ForeColor = pal.BodyText;
					break;
				case NumericUpDown numeric:
					numeric.BackColor = pal.InputBack;
					numeric.ForeColor = pal.BodyText;
					numeric.BorderStyle = BorderStyle.FixedSingle;
					break;
				case TextBox text:
					text.BackColor = pal.InputBack;
					text.ForeColor = pal.BodyText;
					text.BorderStyle = BorderStyle.FixedSingle;
					break;
			}
		}

		private static readonly ConditionalWeakTable<ButtonBase, object> EnabledTextFollowers = new ConditionalWeakTable<ButtonBase, object>();

		// A styled button, check box or radio button takes the body text colour while it is enabled and the disabled one while it is not,
		// now and each time it is enabled or disabled later (a colour set once at styling stayed wrong for a control that changed
		// afterwards, and a theme change then moved it)
		private static void FollowEnabledText(ButtonBase control)
		{
			SetEnabledText(control);
			if (!EnabledTextFollowers.TryGetValue(control, out _))
			{
				EnabledTextFollowers.Add(control, new object());
				control.EnabledChanged += (sender, e) => SetEnabledText((ButtonBase)sender);
			}
		}

		private static void SetEnabledText(ButtonBase control)
		{
			UiPalette pal = Ui.CurrentPalette;
			control.ForeColor = control.Enabled ? pal.BodyText : pal.DisabledText;
		}

		private static void SetV6RowGap(Control control)
		{
			Padding m = control.Margin;
			// Half of the gap above and half below: two stacked rows are Ui.RowGap apart (check boxes had Ui.RowGap each)
			control.Margin = new Padding(m.Left, Ui.RowGap / 2, m.Right, Ui.RowGap / 2);
		}

		internal static IEnumerable<Control> GetAllControls(Control parent)
		{
			foreach (Control c in parent.Controls)
			{
				yield return c;
				if (c.HasChildren)
				{
					foreach (Control child in GetAllControls(c))
					{
						yield return child;
					}
				}
			}
		}
	}
}
