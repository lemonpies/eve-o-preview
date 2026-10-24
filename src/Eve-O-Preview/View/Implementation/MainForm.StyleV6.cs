using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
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

		public void ApplyV6ShellStyle()
		{
			UiPalette pal = Ui.CurrentPalette;

			this.BackColor = pal.WindowBack;
			this.ForeColor = pal.BodyText;
			this.Font = BodyFont;

			if (this._topBarPanel != null)
			{
				this._topBarPanel.Height = this.LogicalToDeviceUnits(Ui.TopBarHeight);
				this._topBarPanel.BackColor = pal.TopBarBack;
				this._topBarPanel.ForeColor = pal.BodyText;
			}

			if (this.WindowTitleLabel != null)
			{
				this.WindowTitleLabel.Font = BodyBoldFont;
				this.WindowTitleLabel.ForeColor = pal.BodyText;
			}

			if (this._activeProfileTopLabel != null)
			{
				this._activeProfileTopLabel.Font = BodyFont;
				this._activeProfileTopLabel.ForeColor = pal.MutedText;
			}

			if (this._activeProfileComboBox != null)
			{
				this._activeProfileComboBox.Font = BodyFont;
				this._activeProfileComboBox.BackColor = pal.InputBack;
				this._activeProfileComboBox.ForeColor = pal.BodyText;
			}

			StyleChromeButton(this.WindowMinimizeButton);
			StyleChromeButton(this.WindowCloseButton);

			if (this._footerPanel != null)
			{
				this._footerPanel.Height = this.LogicalToDeviceUnits(Ui.FooterHeight);
				this._footerPanel.BackColor = pal.FooterBack;
				this._footerPanel.ForeColor = pal.MutedText;
			}

			if (this._saveStatusLabel != null)
			{
				this._saveStatusLabel.Font = HintFont;
				this._saveStatusLabel.ForeColor = pal.MutedText;
			}

			if (this._navList != null)
			{
				this.ApplyNavMetrics();
				this._navList.ItemHeight = this.LogicalToDeviceUnits(Ui.NavItemHeight);
				this._navList.Font = BodyFont;
				this._navList.BackColor = pal.NavBack;
				this._navList.ForeColor = pal.NavText;
				this._navList.Invalidate();
			}

			if (this._pageHost != null)
			{
				this._pageHost.BackColor = pal.PageBack;
				this._pageHost.ForeColor = pal.BodyText;
			}
		}

		private static void StyleChromeButton(Button button)
		{
			if (button == null)
			{
				return;
			}

			button.UseVisualStyleBackColor = false;
			button.BackColor = Ui.CurrentPalette.TopBarBack;
			button.ForeColor = Ui.CurrentPalette.BodyText;
			button.FlatStyle = FlatStyle.Flat;
			button.FlatAppearance.BorderSize = 0;
		}

		public void ApplyV6PageStyle(UserControl page)
		{
			if (page == null)
			{
				return;
			}

			// Each property below can make an AutoSize parent lay itself out and raise the page's Layout handlers; with the handlers off the
			// page is laid out once, after (this was a third of the time to show the Overlay page the first time)
			this.WithoutPageLayout(() =>
			{
				UiPalette pal = Ui.CurrentPalette;
				page.BackColor = pal.PageBack;
				page.ForeColor = pal.BodyText;
				page.Font = BodyFont;
				page.Padding = new Padding(this.LogicalToDeviceUnits(Ui.PagePadding));

				foreach (Control control in GetAllControls(page))
				{
					StyleV6Control(control);
				}
			});

			if (page == this.CurrentPage)
			{
				this.UpdatePageHostLayout();
			}

			if (page == this._charactersPage)
			{
				SpaceCharactersPageCards(page);
			}
		}

		private void StyleV6Control(Control control)
		{
			UiPalette pal = Ui.CurrentPalette;

			switch (control)
			{
				case CardControl card:
					card.BackColor = pal.CardBack;
					card.ForeColor = pal.BodyText;
					break;
				case GroupBox group:
					StyleV6GroupBox(group);
					break;
				case CheckBox box:
					box.ForeColor = box.Enabled ? pal.BodyText : pal.MutedText;
					SetV6RowGap(box);
					break;
				case WholeRadioButton wholeRadio:
					wholeRadio.BackColor = wholeRadio.Parent?.BackColor ?? pal.CardBack;
					SetV6RowGap(wholeRadio);
					wholeRadio.AdjustSize();
					break;
				case SegmentedButton segButton:
					segButton.AdjustSize();
					break;
				case RadioButton radio:
					radio.ForeColor = radio.Enabled ? pal.BodyText : pal.MutedText;
					SetV6RowGap(radio);
					break;
				case LinkLabel link:
					link.LinkColor = pal.Accent;
					link.ActiveLinkColor = pal.Accent;
					link.VisitedLinkColor = pal.Accent;
					break;
				case Label label:
					bool hint = label.Name.EndsWith("IntroLabel", StringComparison.Ordinal)
						|| label.Name.Contains("Hint")
						|| label.ForeColor == SystemColors.GrayText
						|| label.ForeColor == SystemColors.HotTrack;
					if (hint)
					{
						label.Font = HintFont;
						label.ForeColor = pal.MutedText;
					}
					else
					{
						label.ForeColor = pal.BodyText;
					}
					break;
				case Button button:
					if (!button.Name.Contains("Color"))
					{
						button.UseVisualStyleBackColor = false;
						button.BackColor = pal.ButtonBack;
						button.ForeColor = button.Enabled ? pal.BodyText : pal.MutedText;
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

		private static void SetV6RowGap(Control control)
		{
			Padding m = control.Margin;
			control.Margin = new Padding(m.Left, Ui.RowGap, m.Right, Ui.RowGap);
		}

		internal static Font GetNavItemFont(string text, bool bold, int availableWidth, int availableHeight)
		{
			Font baseFont = bold ? BodyBoldFont : BodyFont;
			Size singleSize = TextRenderer.MeasureText(text, baseFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
			if (singleSize.Width <= availableWidth)
			{
				return new Font(baseFont.FontFamily, baseFont.SizeInPoints, baseFont.Style);
			}

			Size wrappedSize = TextRenderer.MeasureText(text, baseFont, new Size(availableWidth, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
			if (wrappedSize.Height <= availableHeight && wrappedSize.Width <= availableWidth)
			{
				return new Font(baseFont.FontFamily, baseFont.SizeInPoints, baseFont.Style);
			}

			for (float size = 8.25f; size >= 6.5f; size -= 0.5f)
			{
				Font candidate = new Font(FontFamily.GenericSansSerif, size, bold ? FontStyle.Bold : FontStyle.Regular);
				Size sz = TextRenderer.MeasureText(text, candidate, new Size(availableWidth, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
				if (sz.Height <= availableHeight && sz.Width <= availableWidth)
				{
					return candidate;
				}
				Size singleSz = TextRenderer.MeasureText(text, candidate, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
				if (singleSz.Width <= availableWidth)
				{
					return candidate;
				}
				candidate.Dispose();
			}

			return new Font(FontFamily.GenericSansSerif, 6.5f, bold ? FontStyle.Bold : FontStyle.Regular);
		}

		public static Rectangle GetCardTitleRectangle(GroupBox group, Graphics g = null)
		{
			if (string.IsNullOrEmpty(group?.Text))
			{
				return Rectangle.Empty;
			}

			if (group is CardControl card)
			{
				return card.TitleRectangle;
			}

			int pad = Ui.CardInnerPadding;
			int padTop = 1;
			if (group.FindForm() is MainForm main)
			{
				pad = main.LogicalToDeviceUnits(Ui.CardInnerPadding);
				padTop = main.LogicalToDeviceUnits(1);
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
			int inner = this.LogicalToDeviceUnits(Ui.CardInnerPadding);
			int padTop = this.LogicalToDeviceUnits(Ui.CardHeaderPadTop);
			int half = this.LogicalToDeviceUnits(Math.Max(1, Ui.GroupGap / 2));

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
			int radius = Math.Max(2, this.LogicalToDeviceUnits(4));

			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;

			using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(card, radius))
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

		private void SpaceCharactersPageCards(UserControl page)
		{
			if (page.Controls["CharactersSettingsPanel"] is Panel panel)
			{
				int halfGap = this.LogicalToDeviceUnits(Math.Max(1, Ui.GroupGap / 2));
				panel.Padding = new Padding(halfGap);
			}
		}

		private void DrawV6NavItem(DrawItemEventArgs e)
		{
			if (this._navList == null || e.Index < 0 || e.Index >= this._navList.Items.Count)
			{
				return;
			}

			UiPalette pal = Ui.CurrentPalette;
			bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
			Rectangle bounds = e.Bounds;
			Graphics g = e.Graphics;

			g.FillRectangle(pal.NavBackBrush, bounds);

			if (selected)
			{
				g.FillRectangle(pal.NavSelectedBackBrush, bounds);

				// The 3 px pill with rounded ends at the left
				int pillLeft = bounds.X + this.LogicalToDeviceUnits(2);
				int pillTop = bounds.Y + this.LogicalToDeviceUnits(6);
				int pillWidth = this.LogicalToDeviceUnits(3);
				int pillHeight = bounds.Height - this.LogicalToDeviceUnits(12);
				Rectangle pill = new Rectangle(pillLeft, pillTop, pillWidth, pillHeight);

				SmoothingMode previous = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path = CardControl.CreateRoundedRectanglePath(pill, Math.Max(1, pillWidth / 2)))
				{
					g.FillPath(pal.AccentBrush, path);
				}
				g.SmoothingMode = previous;
			}

			// 12x12 drawn glyph
			int iconSize = this.LogicalToDeviceUnits(12);
			int iconX = bounds.X + this.LogicalToDeviceUnits(7);
			int iconY = bounds.Y + (bounds.Height - iconSize) / 2;
			Rectangle iconRect = new Rectangle(iconX, iconY, iconSize, iconSize);

			string pageName = (e.Index < this._pageLocaleKeys.Count) ? this._pageLocaleKeys[e.Index] : string.Empty;
			DrawV6Glyph(g, pageName, iconRect, selected ? pal.Accent : pal.MutedText);

			// Only the icon shows while the list is the strip; the names are laid out for the open width and the list's edge clips them
			if (this._navList.Width <= this.NavCollapsedWidth)
			{
				return;
			}

			int textLeft = iconRect.Right + this.LogicalToDeviceUnits(4);
			string text = this._navList.Items[e.Index]?.ToString() ?? string.Empty;
			int availableWidth = Math.Max(1, bounds.X + this.NavExpandedWidth - textLeft - this.LogicalToDeviceUnits(2));
			Rectangle textRect = new Rectangle(textLeft, bounds.Y, availableWidth, bounds.Height);

			using Font navFont = GetNavItemFont(text, selected, availableWidth, bounds.Height);
			TextRenderer.DrawText(
				g,
				text,
				navFont,
				textRect,
				selected ? pal.NavSelectedText : pal.NavText,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
		}

		private static void DrawV6Glyph(Graphics g, string pageName, Rectangle r, Color color)
		{
			SmoothingMode previous = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			int mx = r.X + r.Width / 2;
			int my = r.Y + r.Height / 2;

			using (Pen pen = new Pen(color, 1.2f))
			{
				switch (pageName)
				{
					case "GeneralTabPage": // house
						g.DrawPolygon(pen, new[] { new Point(r.X, my), new Point(mx, r.Y), new Point(r.Right, my) });
						g.DrawRectangle(pen, r.X + 2, my, r.Width - 4, r.Height - my + r.Y - 1);
						break;
					case "CharactersTabPage": // head and shoulders
						g.DrawEllipse(pen, mx - 3, r.Y, 6, 6);
						g.DrawArc(pen, r.X, r.Y + 5, r.Width, r.Height, 180, 180);
						break;
					case "HotkeysTabPage": // key cap
						g.DrawRectangle(pen, r.X, r.Y + 1, r.Width - 1, r.Height - 3);
						g.DrawLine(pen, r.X + 3, r.Bottom - 4, r.Right - 3, r.Bottom - 4);
						break;
					case "ThumbnailTabPage": // four previews
						int hw = (r.Width - 2) / 2;
						int hh = (r.Height - 2) / 2;
						g.DrawRectangle(pen, r.X, r.Y, hw, hh);
						g.DrawRectangle(pen, r.X + hw + 2, r.Y, hw, hh);
						g.DrawRectangle(pen, r.X, r.Y + hh + 2, hw, hh);
						g.DrawRectangle(pen, r.X + hw + 2, r.Y + hh + 2, hw, hh);
						break;
					case "OverlayTabPage": // two layered frames
						g.DrawRectangle(pen, r.X, r.Y, r.Width - 4, r.Height - 4);
						g.DrawRectangle(pen, r.X + 4, r.Y + 4, r.Width - 4, r.Height - 4);
						break;
					case "ProfileGeneralTabPage": // window with caption bar
						g.DrawRectangle(pen, r.X, r.Y + 1, r.Width - 1, r.Height - 2);
						g.DrawLine(pen, r.X, r.Y + 4, r.Right - 1, r.Y + 4);
						break;
					case "OtherProgramsTabPage": // diamond
						g.DrawPolygon(pen, new[] { new Point(mx, r.Y), new Point(r.Right, my), new Point(mx, r.Bottom), new Point(r.X, my) });
						break;
					case "ProfilesTabPage": // folder
						g.DrawRectangle(pen, r.X, r.Y + 3, r.Width - 1, r.Height - 4);
						g.DrawLine(pen, r.X + 1, r.Y + 1, mx, r.Y + 1);
						g.DrawLine(pen, mx, r.Y + 1, mx + 2, r.Y + 3);
						break;
					case "AboutTabPage": // i in circle
					default:
						g.DrawEllipse(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
						g.DrawLine(pen, mx, my - 1, mx, r.Bottom - 3);
						g.DrawLine(pen, mx, r.Y + 3, mx, r.Y + 4);
						break;
				}
			}

			g.SmoothingMode = previous;
		}

		internal void ApplyPageLocalizationAndStyle(UserControl page, string localePath)
		{
			if (page == null)
			{
				return;
			}

			UiPalette pal = Ui.CurrentPalette;
			page.BackColor = pal.PageBack;
			page.ForeColor = pal.BodyText;
			page.Font = BodyFont;
			page.Padding = new Padding(this.LogicalToDeviceUnits(Ui.PagePadding));

			bool needsFallback = MainForm.NeedsDarkThemeFallback();
			bool darkFallback = needsFallback && this.IsEffectiveDarkTheme();
			Color back = Color.FromArgb(37, 37, 38);
			Color fore = Color.Gainsboro;
			Color inputBack = Color.FromArgb(51, 51, 55);
			Color inputFore = Color.Gainsboro;
			Color darkLinkColor = Color.FromArgb(120, 170, 255);

			void ProcessControl(Control control)
			{
				string name = control.Name;
				bool hasName = !string.IsNullOrEmpty(name);

				if (hasName && localePath != null)
				{
					if (control is GroupBox gb)
					{
						gb.Text = LocalizationExtensions.GetString($"{localePath}.{name}", gb.Text);
					}
					else if (control is CheckBox cb)
					{
						cb.Text = LocalizationExtensions.GetString($"{localePath}.{name}", cb.Text);
					}
					else if (control is Label lbl)
					{
						lbl.Text = LocalizationExtensions.GetString($"{localePath}.{name}", lbl.Text);
					}
					else if (control is Button btn)
					{
						btn.Text = LocalizationExtensions.GetString($"{localePath}.{name}", btn.Text);
					}
				}

				this.StyleV6Control(control);

				if (needsFallback)
				{
					if (darkFallback)
					{
						switch (control)
						{
							case TextBox _:
							case NumericUpDown _:
							case ListBox _:
							case ComboBox _:
								control.BackColor = inputBack;
								control.ForeColor = inputFore;
								break;
							case Button button:
								button.BackColor = Color.FromArgb(62, 62, 66);
								button.ForeColor = fore;
								button.FlatStyle = FlatStyle.Flat;
								break;
							case LinkLabel link:
								link.BackColor = back;
								link.ForeColor = fore;
								link.LinkColor = darkLinkColor;
								link.ActiveLinkColor = darkLinkColor;
								link.VisitedLinkColor = darkLinkColor;
								break;
							case DataGridView grid:
								grid.EnableHeadersVisualStyles = false;
								grid.BorderStyle = BorderStyle.Fixed3D;
								grid.BackgroundColor = (grid is CharactersGridView) ? inputBack : back;
								grid.GridColor = Color.FromArgb(70, 70, 74);
								grid.DefaultCellStyle.BackColor = inputBack;
								grid.DefaultCellStyle.ForeColor = inputFore;
								grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(62, 62, 66);
								grid.DefaultCellStyle.SelectionForeColor = Color.White;
								grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(45, 45, 48);
								grid.ColumnHeadersDefaultCellStyle.ForeColor = fore;
								break;
							default:
								control.BackColor = back;
								control.ForeColor = fore;
								break;
						}
					}
					else
					{
						control.BackColor = Color.Empty;
						control.ForeColor = Color.Empty;
						if (control is Button btn)
						{
							btn.FlatStyle = FlatStyle.Standard;
						}
						else if (control is LinkLabel link)
						{
							MainForm.ApplyLinkLabelColors(link);
						}
						else if (control is DataGridView grid)
						{
							MainForm.ApplyGridSystemColors(grid);
						}
					}
				}
				else
				{
					if (control is DataGridView grid)
					{
						MainForm.ApplyGridSystemColors(grid);
					}
					else if (control is LinkLabel link)
					{
						MainForm.ApplyLinkLabelColors(link);
					}
				}

				if (control.HasChildren)
				{
					foreach (Control child in control.Controls)
					{
						ProcessControl(child);
					}
				}
			}

			foreach (Control rootChild in page.Controls)
			{
				ProcessControl(rootChild);
			}

			if (page == this._charactersPage)
			{
				SpaceCharactersPageCards(page);
			}

			this._styledPages.Add(page);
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
