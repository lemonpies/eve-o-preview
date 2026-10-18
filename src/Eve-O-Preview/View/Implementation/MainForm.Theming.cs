using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	public partial class MainForm
	{
		private ComboBox _themeComboBox;
		private ToolStripMenuItem _darkModeTrayItem;
		private bool _suppressThemeEvents;
		private AppTheme _currentTheme = AppTheme.Dark;

		public Action<AppTheme> ThemeChanged { get; set; }
		public ComboBox ThemeComboBox => this._themeComboBox;
		public ToolStripMenuItem DarkModeTrayItem => this._darkModeTrayItem;

		public AppTheme Theme
		{
			get => this._currentTheme;
			set
			{
				this._currentTheme = value;
				this._suppressThemeEvents = true;
				if (this._themeComboBox != null && this._themeComboBox.Items.Count > (int)value)
				{
					this._themeComboBox.SelectedIndex = (int)value;
				}
				if (this._darkModeTrayItem != null)
				{
					this._darkModeTrayItem.Checked = (value == AppTheme.Dark);
				}
				this._suppressThemeEvents = false;
			}
		}

		// Adds the Theme dropdown choice to the General tab and a matching tray-menu toggle.
		private void InitThemeControls()
		{
			if (this._themeComboBox != null)
			{
				this.RefreshThemeComboBoxItems();

				this._themeComboBox.SelectedIndexChanged += (sender, e) =>
				{
					if (!this._suppressThemeEvents && this._themeComboBox.SelectedIndex >= 0)
					{
						AppTheme selected = (AppTheme)this._themeComboBox.SelectedIndex;
						this.Theme = selected;
						this.ThemeChanged?.Invoke(selected);
					}
				};
			}
			else
			{
				Panel panel = this.Controls.Find("GeneralSettingsPanel", true).FirstOrDefault() as Panel;
				if (panel != null)
				{
					int y = this.PriorityBoostFrontGpuCheckBox.Bottom + this.LogicalToDeviceUnits(6);

					Label themeLabel = new Label
					{
						Name = "ThemeLabel",
						Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeLabel", "Theme:"),
						AutoSize = true,
						Location = new Point(this.LogicalToDeviceUnits(6), y + this.LogicalToDeviceUnits(3))
					};

					this._themeComboBox = new ComboBox
					{
						Name = "ThemeComboBox",
						DropDownStyle = ComboBoxStyle.DropDownList,
						Location = new Point(this.LogicalToDeviceUnits(140), y),
						Width = this.LogicalToDeviceUnits(142)
					};

					this.RefreshThemeComboBoxItems();

					this._themeComboBox.SelectedIndexChanged += (sender, e) =>
					{
						if (!this._suppressThemeEvents && this._themeComboBox.SelectedIndex >= 0)
						{
							AppTheme selected = (AppTheme)this._themeComboBox.SelectedIndex;
							this.Theme = selected;
							this.ThemeChanged?.Invoke(selected);
						}
					};

					panel.Controls.Add(themeLabel);
					panel.Controls.Add(this._themeComboBox);
					this.UpdateGeneralLayout();
					if (this.CurrentPage == this.GeneralTabPage)
					{
						this.UpdatePageHostLayout();
					}
				}
			}

			if (this.NotifyIcon?.ContextMenuStrip != null)
			{
				this._darkModeTrayItem = new ToolStripMenuItem("Dark Mode") { Name = "DarkModeTrayMenuItem" };
				this._darkModeTrayItem.Checked = (this._currentTheme == AppTheme.Dark);
				this._darkModeTrayItem.Click += (sender, e) =>
				{
					if (!this._suppressThemeEvents)
					{
						AppTheme newTheme = (this._currentTheme == AppTheme.Dark) ? AppTheme.Light : AppTheme.Dark;
						this.Theme = newTheme;
						this.ThemeChanged?.Invoke(newTheme);
					}
				};
				this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._darkModeTrayItem);
			}

			if (MainForm.NeedsDarkThemeFallback() && this.IsEffectiveDarkTheme())
			{
				this.ApplyDarkFallbackTheme();
			}
			else
			{
				this.ApplyAllGridsSystemColors();
			}
		}

		public void RefreshThemeComboBoxItems()
		{
			if (this._themeComboBox == null) return;
			bool previousSuppress = this._suppressThemeEvents;
			this._suppressThemeEvents = true;
			try
			{
				int selected = this._themeComboBox.SelectedIndex;
				this._themeComboBox.BeginUpdate();
				this._themeComboBox.Items.Clear();
				this._themeComboBox.Items.Add(LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark"));
				this._themeComboBox.Items.Add(LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light"));
				this._themeComboBox.Items.Add(LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows"));
				if (selected >= 0 && selected < this._themeComboBox.Items.Count)
				{
					this._themeComboBox.SelectedIndex = selected;
				}
				else
				{
					this._themeComboBox.SelectedIndex = (int)this._currentTheme;
				}
				this._themeComboBox.EndUpdate();

				Control themeLabel = this.Controls.Find("ThemeLabel", true).FirstOrDefault();
				if (themeLabel != null)
				{
					themeLabel.Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeLabel", "Theme:");
				}
			}
			finally
			{
				this._suppressThemeEvents = previousSuppress;
			}
		}

		// True when native WinForms dark mode does not theme controls (Windows 10, and Wine: the Linux build).
		// Never runs on Windows 11 (build >= 22000), where native dark mode themes controls properly.
		internal static bool NeedsDarkThemeFallback()
		{
#if LINUX
			return true;
#else
			if (MainForm.IsWine())
			{
				return true;
			}

			return Environment.OSVersion.Version.Major == 10 && Environment.OSVersion.Version.Build < 22000;
#endif
		}

		private static bool IsWine()
		{
			try
			{
				using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Wine"))
				{
					if (key != null) return true;
				}
				using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"Software\Wine"))
				{
					if (key != null) return true;
				}
			}
			catch
			{
				// Ignore registry read failures
			}
			return false;
		}

		private bool IsEffectiveDarkTheme()
		{
			if (SystemInformation.HighContrast)
			{
				return false;
			}
			if (this._currentTheme == AppTheme.Dark)
			{
				return true;
			}
			if (this._currentTheme == AppTheme.FollowWindows)
			{
				// In follow Windows mode on Win10/Wine fallback, check registry for AppsUseLightTheme
				try
				{
					using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
					{
						object val = key?.GetValue("AppsUseLightTheme");
						if (val is int intVal)
						{
							return intVal == 0;
						}
					}
				}
				catch
				{
					// Ignore registry failures
				}
			}
			return false;
		}

		// Small Dark colour pass for Windows 10 and Wine where native dark mode doesn't style controls
		public void ApplyDarkFallbackTheme(Control target = null)
		{
			Color back = Color.FromArgb(37, 37, 38);
			Color fore = Color.Gainsboro;
			Color inputBack = Color.FromArgb(51, 51, 55);
			Color inputFore = Color.Gainsboro;

			Control root = target ?? this;
			root.BackColor = back;
			root.ForeColor = fore;
			ApplyControlDarkFallback(root, back, fore, inputBack, inputFore);

			if (target == null && this._pages != null)
			{
				foreach (UserControl page in this._pages)
				{
					page.BackColor = back;
					page.ForeColor = fore;
					ApplyControlDarkFallback(page, back, fore, inputBack, inputFore);
				}
			}
		}

		// Light colour pass to reset fallback theme
		public void ApplyLightFallbackTheme(Control target = null)
		{
			Control root = target ?? this;
			root.BackColor = Color.Empty;
			root.ForeColor = Color.Empty;
			ResetControlFallbackTheme(root);

			if (target == null && this._pages != null)
			{
				foreach (UserControl page in this._pages)
				{
					page.BackColor = Color.Empty;
					page.ForeColor = Color.Empty;
					ResetControlFallbackTheme(page);
				}
			}
		}

		private static void ResetControlFallbackTheme(Control parent)
		{
			foreach (Control control in parent.Controls)
			{
				control.BackColor = Color.Empty;
				control.ForeColor = Color.Empty;

				switch (control)
				{
					case Button button:
						button.FlatStyle = FlatStyle.Standard;
						break;
					case LinkLabel link:
						MainForm.ApplyLinkLabelColors(link);
						break;
					case DataGridView grid:
						MainForm.ApplyGridSystemColors(grid);
						break;
				}

				if (control.HasChildren)
				{
					ResetControlFallbackTheme(control);
				}
			}
		}

		internal static void ApplyLinkLabelColors(LinkLabel link)
		{
#pragma warning disable WFO5001 // Application.IsDarkModeEnabled is experimental in .NET 10; uses native dark mode (plan 10.6)
			bool isDark = Application.IsDarkModeEnabled;
#pragma warning restore WFO5001
			Color linkColor = isDark ? Color.FromArgb(120, 170, 255) : Color.Empty;
			link.LinkColor = linkColor;
			link.ActiveLinkColor = linkColor;
			link.VisitedLinkColor = linkColor;
		}

		internal static void ApplyGridSystemColors(DataGridView grid)
		{
#pragma warning disable WFO5001 // Application.IsDarkModeEnabled is experimental in .NET 10; uses native dark mode (plan 10.6)
			grid.EnableHeadersVisualStyles = !Application.IsDarkModeEnabled;
#pragma warning restore WFO5001
			grid.BorderStyle = BorderStyle.Fixed3D;
			grid.BackgroundColor = SystemColors.AppWorkspace;
			grid.GridColor = SystemColors.ControlDark;
			grid.DefaultCellStyle.BackColor = SystemColors.Window;
			grid.DefaultCellStyle.ForeColor = SystemColors.WindowText;
			grid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
			grid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
			grid.ColumnHeadersDefaultCellStyle.BackColor = SystemColors.Control;
			grid.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;
			grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SystemColors.Control;
			grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = SystemColors.ControlText;
			grid.RowHeadersDefaultCellStyle.BackColor = SystemColors.Control;
			grid.RowHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;
			grid.RowHeadersDefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
			grid.RowHeadersDefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
		}

		internal static void ApplyGridsSystemColorsIn(Control parent)
		{
			if (parent is DataGridView selfGrid)
			{
				MainForm.ApplyGridSystemColors(selfGrid);
			}
			else if (parent is LinkLabel selfLink)
			{
				MainForm.ApplyLinkLabelColors(selfLink);
			}
			foreach (Control control in parent.Controls)
			{
				if (control is DataGridView grid)
				{
					MainForm.ApplyGridSystemColors(grid);
				}
				else if (control is LinkLabel link)
				{
					MainForm.ApplyLinkLabelColors(link);
				}
				if (control.HasChildren)
				{
					MainForm.ApplyGridsSystemColorsIn(control);
				}
			}
		}

		internal void ApplyAllGridsSystemColors()
		{
			MainForm.ApplyGridsSystemColorsIn(this);
			if (this._pages != null)
			{
				foreach (UserControl page in this._pages)
				{
					MainForm.ApplyGridsSystemColorsIn(page);
				}
			}
		}

		private static void ApplyControlDarkFallback(Control parent, Color back, Color fore, Color inputBack, Color inputFore)
		{
			foreach (Control control in parent.Controls)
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
						Color darkLinkColor = Color.FromArgb(120, 170, 255);
						link.LinkColor = darkLinkColor;
						link.ActiveLinkColor = darkLinkColor;
						link.VisitedLinkColor = darkLinkColor;
						break;
					case DataGridView grid:
						grid.EnableHeadersVisualStyles = false;
						grid.BorderStyle = BorderStyle.Fixed3D;
						grid.BackgroundColor = back;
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

				if (control.HasChildren)
				{
					ApplyControlDarkFallback(control, back, fore, inputBack, inputFore);
				}
			}
		}
	}
}
