using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
		private static Font _bodyBoldFont;
		private static Font _hintFont;

		public static Font SectionTitleFont => _sectionTitleFont ??= new Font(FontFamily.GenericSansSerif, 9.25f, FontStyle.Bold);
		public static Font BodyFont => _bodyFont ??= new Font(FontFamily.GenericSansSerif, 8.75f, FontStyle.Regular);
		public static Font BodyBoldFont => _bodyBoldFont ??= new Font(FontFamily.GenericSansSerif, 8.75f, FontStyle.Bold);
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
				case GroupBox group:
					StyleV6GroupBox(group);
					break;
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
				case LinkLabel link:
					link.LinkColor = pal.Accent;
					link.ActiveLinkColor = pal.Accent;
					link.VisitedLinkColor = pal.Accent;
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
				case DataGridView grid:
					StyleV6Grid(grid);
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

		public static Rectangle GetCardTitleRectangle(GroupBox group, Graphics g = null)
		{
			if (string.IsNullOrEmpty(group?.Text))
			{
				return Rectangle.Empty;
			}

			int pad = Ui.CardInnerPadding;
			int padTop = 1;
			if (group.FindForm() is MainForm main)
			{
				pad = Ui.Px(main, Ui.CardInnerPadding);
				padTop = Ui.Px(main, 1);
			}
			else
			{
				using Graphics tempG = group.CreateGraphics();
				pad = (int)Math.Round(Ui.CardInnerPadding * (tempG.DpiX / 96.0f));
				padTop = (int)Math.Round(1 * (tempG.DpiY / 96.0f));
			}

			Font titleFont = SectionTitleFont;
			Font customFont = null;
			if (group.Font != null && group.Font.SizeInPoints > titleFont.SizeInPoints)
			{
				customFont = new Font(group.Font.FontFamily, group.Font.SizeInPoints, FontStyle.Bold);
				titleFont = customFont;
			}

			try
			{
				Size titleSize = (g != null)
					? TextRenderer.MeasureText(g, group.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine)
					: TextRenderer.MeasureText(group.Text, titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

				return new Rectangle(pad, padTop, Math.Max(1, group.ClientSize.Width - pad * 2), titleSize.Height);
			}
			finally
			{
				customFont?.Dispose();
			}
		}

		private void StyleV6GroupBox(GroupBox group)
		{
			UiPalette pal = Ui.CurrentPalette;
			int inner = Ui.Px(this, Ui.CardInnerPadding);
			int padTop = Ui.Px(this, Ui.CardHeaderPadTop);
			int half = Ui.Px(this, Math.Max(1, Ui.GroupGap / 2));

			group.BackColor = pal.CardBack;
			group.ForeColor = pal.BodyText;
			group.Padding = new Padding(inner, padTop, inner, inner);
			group.Margin = new Padding(half);

			// Attach paint handler for standard GroupBox if not already attached
			if (group.Tag as string != "V6CardStyled")
			{
				group.Tag = "V6CardStyled";
				group.Paint += (s, e) => PaintV6Card(group, e.Graphics);
			}
		}

		private void PaintV6Card(GroupBox group, Graphics g)
		{
			UiPalette pal = Ui.CurrentPalette;
			Rectangle r = group.ClientRectangle;
			if (r.Width <= 2 || r.Height <= 2)
			{
				return;
			}

			Color pageBack = group.Parent?.BackColor ?? pal.PageBack;
			bool isDefaultPageBack = (pageBack == pal.PageBack);
			Brush outside = isDefaultPageBack ? pal.PageBackBrush : new SolidBrush(pageBack);
			try
			{
				g.FillRectangle(outside, r);
			}
			finally
			{
				if (!isDefaultPageBack) outside.Dispose();
			}

			Rectangle card = new Rectangle(0, 0, r.Width - 1, r.Height - 1);
			int radius = Math.Max(2, Ui.Px(this, 4));

			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			using (GraphicsPath path = MainForm.CreateRoundedRectanglePath(card, radius))
			{
				g.FillPath(pal.CardBackBrush, path);
				g.DrawPath(pal.CardBorderPen, path);
			}
			g.SmoothingMode = previous;

			if (!string.IsNullOrEmpty(group.Text))
			{
				Rectangle titleRect = GetCardTitleRectangle(group, g);
				Font titleFont = SectionTitleFont;
				Font customFont = null;
				if (group.Font != null && group.Font.SizeInPoints > titleFont.SizeInPoints)
				{
					customFont = new Font(group.Font.FontFamily, group.Font.SizeInPoints, FontStyle.Bold);
					titleFont = customFont;
				}

				try
				{
					TextRenderer.DrawText(
						g,
						group.Text,
						titleFont,
						titleRect,
						pal.HeadingText,
						TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
				}
				finally
				{
					customFont?.Dispose();
				}
			}
		}

		// A rectangle with round corners of this radius (a V6 card's outline)
		private static GraphicsPath CreateRoundedRectanglePath(Rectangle r, int radius)
		{
			GraphicsPath path = new GraphicsPath();
			int d = radius * 2;
			if (d > r.Width) d = r.Width;
			if (d > r.Height) d = r.Height;

			path.AddArc(r.X, r.Y, d, d, 180, 90);
			path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
			path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
			path.CloseFigure();
			return path;
		}

		private static void StyleV6Grid(DataGridView grid)
		{
			UiPalette pal = Ui.CurrentPalette;
			grid.Font = BodyFont;
			grid.BackgroundColor = pal.CardBack;
			grid.GridColor = pal.CardBorder;
			grid.BorderStyle = BorderStyle.None;
			grid.EnableHeadersVisualStyles = false;
			grid.DefaultCellStyle.BackColor = pal.CardBack;
			grid.DefaultCellStyle.ForeColor = pal.BodyText;
			grid.DefaultCellStyle.SelectionBackColor = pal.GridSelectionBack;
			grid.DefaultCellStyle.SelectionForeColor = pal.BodyText;
			grid.ColumnHeadersDefaultCellStyle.BackColor = pal.GridHeaderBack;
			grid.ColumnHeadersDefaultCellStyle.ForeColor = pal.BodyText;
			grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = pal.GridHeaderBack;
			grid.ColumnHeadersDefaultCellStyle.Font = BodyBoldFont;
			grid.RowsDefaultCellStyle.BackColor = pal.CardBack;
			grid.RowsDefaultCellStyle.ForeColor = pal.BodyText;
			grid.AlternatingRowsDefaultCellStyle.BackColor = pal.CardBack;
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
