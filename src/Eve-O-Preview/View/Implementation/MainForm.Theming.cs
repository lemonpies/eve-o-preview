using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public partial class MainForm
	{
        // Theme (light/dark) controls and owner-drawn tab colors.
        private CheckBox _darkModeCheckBox;
        private ToolStripMenuItem _darkModeTrayItem;
        private bool _suppressThemeEvents;
        private Color _tabSelectedBack = SystemColors.Control;
        private Color _tabUnselectedBack = SystemColors.ControlDark;
        private Color _tabTextColor = SystemColors.ActiveCaptionText;
		public Action<bool> ThemeChanged { get; set; }

        // Adds the "Dark mode" checkbox to the General tab and a matching tray-menu toggle.
        private void InitThemeControls()
        {
            Panel panel = this.Controls.Find("GeneralSettingsPanel", true).FirstOrDefault() as Panel;
            if (panel != null)
            {
                int y = 8;
                foreach (Control existing in panel.Controls)
                {
                    y = Math.Max(y, existing.Bottom);
                }
                y += 10;

                this._darkModeCheckBox = new CheckBox
                {
                    Name = "DarkModeCheckBox",
                    Text = "Dark mode",
                    AutoSize = true,
                    Location = new Point(9, y)
                };
                this._darkModeCheckBox.CheckedChanged += (sender, e) =>
                {
                    if (!this._suppressThemeEvents)
                    {
                        this.ThemeChanged?.Invoke(this._darkModeCheckBox.Checked);
                    }
                };

                panel.AutoScroll = true;
                panel.Controls.Add(this._darkModeCheckBox);
            }

            if (this.NotifyIcon?.ContextMenuStrip != null)
            {
                this._darkModeTrayItem = new ToolStripMenuItem("Dark Mode") { Name = "DarkModeTrayMenuItem" };
                this._darkModeTrayItem.Click += (sender, e) =>
                {
                    if (!this._suppressThemeEvents)
                    {
                        this.ThemeChanged?.Invoke(!this._darkModeTrayItem.Checked);
                    }
                };
                this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._darkModeTrayItem);
            }
        }

        // Recolors the whole window for the chosen theme. WinForms has no built-in theming, so
        // this walks the control tree applying a light/dark palette.
        public void ApplyTheme(bool dark)
        {
            this._suppressThemeEvents = true;

            var (back, fore, inputBack, inputFore) = GetThemePalette(dark);

            this.SuspendLayout();
            this.BackColor = back;
            this.ForeColor = fore;
            foreach (Control child in this.Controls)
            {
                this.ApplyThemeToControl(child, back, fore, inputBack, inputFore, dark);
            }
            this.ResumeLayout();

            // Owner-drawn tab colors (used by ContentTabControl_DrawItem).
            this._tabSelectedBack = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Control;
            this._tabUnselectedBack = dark ? Color.FromArgb(28, 28, 30) : SystemColors.ControlDark;
            this._tabTextColor = dark ? Color.Gainsboro : SystemColors.ActiveCaptionText;
            TabControl tabControl = this.Controls.Find("ContentTabControl", true).FirstOrDefault() as TabControl;
            tabControl?.Invalidate();

            if (this._darkModeCheckBox != null)
            {
                this._darkModeCheckBox.Checked = dark;
            }
            if (this._darkModeTrayItem != null)
            {
                this._darkModeTrayItem.Checked = dark;
            }

            this.ApplyTitleBarTheme(dark);

            this._suppressThemeEvents = false;
        }

        private static (Color Back, Color Fore, Color InputBack, Color InputFore) GetThemePalette(bool dark)
        {
            Color back = dark ? Color.FromArgb(37, 37, 38) : SystemColors.Control;
            Color fore = dark ? Color.Gainsboro : SystemColors.ControlText;
            Color inputBack = dark ? Color.FromArgb(51, 51, 55) : SystemColors.Window;
            Color inputFore = dark ? Color.Gainsboro : SystemColors.WindowText;
            return (back, fore, inputBack, inputFore);
        }

        // A control made after ApplyTheme (a hotkey row for a client found later, or rows made again by a profile switch
        // that kept the theme, which doesn't run ApplyTheme) gets the window's current theme, as ApplyTheme would give it
        private void ApplyCurrentThemeToControl(Control control)
        {
            bool dark = this._darkModeCheckBox?.Checked ?? false;
            var (back, fore, inputBack, inputFore) = GetThemePalette(dark);

            this.ApplyThemeToControl(control, back, fore, inputBack, inputFore, dark);
        }

        private void ApplyThemeToControl(Control control, Color back, Color fore, Color inputBack, Color inputFore, bool dark)
        {
            switch (control)
            {
                case TextBox _:
                case NumericUpDown _:
                case ListBox _: // also covers CheckedListBox (a ListBox subclass)
                case ComboBox _:
                    control.BackColor = inputBack;
                    control.ForeColor = inputFore;
                    break;
                case Button button:
                    button.BackColor = dark ? Color.FromArgb(62, 62, 66) : SystemColors.Control;
                    button.ForeColor = fore;
                    button.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                    break;
                case LinkLabel link:
                    link.BackColor = back;
                    link.ForeColor = fore;
                    link.LinkColor = dark ? Color.FromArgb(120, 170, 255) : Color.Blue;
                    break;
                case DataGridView grid:
                    // The Other programs tab's entries
                    grid.EnableHeadersVisualStyles = !dark;
                    grid.BackgroundColor = dark ? back : SystemColors.AppWorkspace;
                    grid.GridColor = dark ? Color.FromArgb(70, 70, 74) : SystemColors.ControlDark;
                    grid.DefaultCellStyle.BackColor = inputBack;
                    grid.DefaultCellStyle.ForeColor = inputFore;
                    grid.DefaultCellStyle.SelectionBackColor = dark ? Color.FromArgb(62, 62, 66) : SystemColors.Highlight;
                    grid.DefaultCellStyle.SelectionForeColor = dark ? Color.White : SystemColors.HighlightText;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Control;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = fore;
                    break;
                default:
                    control.BackColor = back;
                    control.ForeColor = fore;
                    break;
            }

            foreach (Control child in control.Controls)
            {
                this.ApplyThemeToControl(child, back, fore, inputBack, inputFore, dark);
            }
        }

        // Darkens/lightens the OS title bar on Windows 10+ (harmless no-op elsewhere).
        private void ApplyTitleBarTheme(bool dark)
        {
            try
            {
                int useDark = dark ? 1 : 0;
                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20 on Win10 2004+, 19 on older builds.
                if (DwmNativeMethods.DwmSetWindowAttribute(this.Handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmNativeMethods.DwmSetWindowAttribute(this.Handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
                // dwmapi is unavailable on Linux/Wine — ignore.
            }
        }

		private void ContentTabControl_DrawItem(object sender, DrawItemEventArgs e)
		{
			TabControl control = (TabControl)sender;
			TabPage page = control.TabPages[e.Index];
			Rectangle bounds = control.GetTabRect(e.Index);

			Graphics graphics = e.Graphics;
			bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

			// Flat look: unselected tabs blend with the form, the selected one
			// is highlighted with a lighter background and an accent bar
			using (
			//Brush backgroundBrush = new SolidBrush(isSelected ? SystemColors.Window : SystemColors.Control)
			Brush backgroundBrush = (e.State == DrawItemState.Selected)
										? new SolidBrush(this._tabSelectedBack)
										: new SolidBrush(this._tabUnselectedBack)
                )
			{
				graphics.FillRectangle(backgroundBrush, bounds);
			}

			if (isSelected)
			{
				using (Brush accentBrush = new SolidBrush(SystemColors.Highlight))
				{
					graphics.FillRectangle(accentBrush, new Rectangle(bounds.X, bounds.Y, this.LogicalToDeviceUnits(4), bounds.Height));
				}
			}

			using (Font font = new Font(this.Font.FontFamily, this.Font.Size * 1.5f, isSelected ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
			using (
                // Brush textBrush = new SolidBrush(SystemColors.ControlText)
                Brush textBrush = new SolidBrush(this._tabTextColor)
                )
			using (StringFormat stringFormat = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
			{
				Rectangle textBounds = new Rectangle(bounds.X + this.LogicalToDeviceUnits(12), bounds.Y, bounds.Width - this.LogicalToDeviceUnits(14), bounds.Height);
				graphics.DrawString(page.Text, font, textBrush, textBounds, stringFormat);
			}
		}

		// The content area has no frame of its own; a single line separates it from the tab strip
		private void InitTabSeparator()
		{
			TabControl tabControl = (TabControl)this.Controls.Find("ContentTabControl", false).First();

			foreach (TabPage page in tabControl.TabPages)
			{
				page.Paint += this.TabPage_Paint_Handler;
			}
		}

		private void TabPage_Paint_Handler(object sender, PaintEventArgs e)
		{
			TabPage page = (TabPage)sender;

			bool dark = this._darkModeCheckBox?.Checked == true;

			Color borderColor = dark
				? Color.FromArgb(70, 70, 74)
				: Color.FromArgb(220, 220, 220);

			Color background = dark
				? Color.FromArgb(45, 45, 48)
				: Color.White;

			Rectangle rect = new Rectangle(
				0,
				0,
				page.Width - 1,
				page.Height - 1);

			using (SolidBrush brush = new SolidBrush(background))
				e.Graphics.FillRectangle(brush, rect);

			using (Pen pen = new Pen(borderColor))
				e.Graphics.DrawRectangle(pen, rect);
		}

	}
}
