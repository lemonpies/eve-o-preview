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
		private Controls.SegmentedChoiceControl _themeChoiceControl;
		private ToolStripMenuItem _darkModeTrayItem;
		private bool _suppressThemeEvents;
		private AppTheme _currentTheme = AppTheme.Dark;

		public Action<AppTheme> ThemeChanged { get; set; }
		public ComboBox ThemeComboBox
		{
			get
			{
				if (this._themeComboBox == null)
				{
					this._themeComboBox = new ComboBox
					{
						Name = "ThemeComboBox",
						DropDownStyle = ComboBoxStyle.DropDownList,
						Visible = false
					};
					this.RefreshThemeComboBoxItems();
					if (this._themeComboBox.Items.Count > (int)this._currentTheme)
					{
						this._themeComboBox.SelectedIndex = (int)this._currentTheme;
					}
					this._themeComboBox.SelectedIndexChanged += (s, e) =>
					{
						if (!this._suppressThemeEvents && this._themeComboBox.SelectedIndex >= 0)
						{
							AppTheme selected = (AppTheme)this._themeComboBox.SelectedIndex;
							this.Theme = selected;
							this.ThemeChanged?.Invoke(selected);
						}
					};
				}
				return this._themeComboBox;
			}
		}
		public Controls.SegmentedChoiceControl ThemeChoiceControl => this._themeChoiceControl;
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
				if (this._themeChoiceControl != null && this._themeChoiceControl.Buttons.Count > (int)value)
				{
					this._themeChoiceControl.SelectedIndex = (int)value;
				}
				if (this._darkModeTrayItem != null)
				{
					this._darkModeTrayItem.Checked = (value == AppTheme.Dark);
				}
				this._suppressThemeEvents = false;

				Ui.CurrentPalette = this.IsEffectiveDarkTheme() ? Ui.DarkPalette : Ui.LightPalette;
				this.ApplyV6ShellStyle();
				this._characterOther?.ReapplyLook();
				this.ResetStyledPages();
				if (this._pages != null)
				{
					for (int i = 0; i < this._pages.Count; i++)
					{
						if (i < this._pageLocaleKeys.Count && this.IsPageBuilt(this._pageLocaleKeys[i]))
						{
							this.ApplyV6PageStyle(this._pages[i]);
						}
					}
				}
			}
		}

		// Initializes theme controls and a matching tray-menu toggle.
		private void InitThemeControls()
		{
			if (this._themeComboBox != null)
			{
				this.RefreshThemeComboBoxItems();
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
			bool previousSuppress = this._suppressThemeEvents;
			this._suppressThemeEvents = true;
			try
			{
				if (this._themeComboBox != null)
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
				}

				if (this._themeChoiceControl != null)
				{
					this._themeChoiceControl.SetOptions(new[]
					{
						LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark"),
						LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light"),
						LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows")
					});
					this._themeChoiceControl.SelectedIndex = (int)this._currentTheme;
				}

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

		internal static bool? ForceNeedsDarkThemeFallback { get; set; }

		// True when native WinForms dark mode does not theme controls (Windows 10, and Wine: the Linux build).
		// Never runs on Windows 11 (build >= 22000), where native dark mode themes controls properly.
		internal static bool NeedsDarkThemeFallback()
		{
			if (ForceNeedsDarkThemeFallback.HasValue)
			{
				return ForceNeedsDarkThemeFallback.Value;
			}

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
				// Ignore registry read failures (SecurityException, UnauthorizedAccessException, IOException if keys are restricted; defaults to non-Wine)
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
					// Ignore registry query failures (SecurityException, UnauthorizedAccessException, IOException if personalization key is inaccessible; falls back to default non-dark)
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
				for (int i = 0; i < this._pages.Count; i++)
				{
					if (i < this._pageLocaleKeys.Count && this.IsPageBuilt(this._pageLocaleKeys[i]))
					{
						UserControl page = this._pages[i];
						page.BackColor = back;
						page.ForeColor = fore;
						ApplyControlDarkFallback(page, back, fore, inputBack, inputFore);
					}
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
				for (int i = 0; i < this._pages.Count; i++)
				{
					if (i < this._pageLocaleKeys.Count && this.IsPageBuilt(this._pageLocaleKeys[i]))
					{
						UserControl page = this._pages[i];
						page.BackColor = Color.Empty;
						page.ForeColor = Color.Empty;
						ResetControlFallbackTheme(page);
					}
				}
			}
		}

		internal static void ResetSingleControlFallbackTheme(Control control)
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
		}

		private static void ResetControlFallbackTheme(Control parent)
		{
			foreach (Control control in parent.Controls)
			{
				ResetSingleControlFallbackTheme(control);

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
			if (grid is CharactersGridView || grid.Name == "OtherProgramEntriesGrid")
			{
				// Its columns have fixed widths, so an area right of the last one shows: the cells' colour, not a plate of its own
				grid.BackgroundColor = SystemColors.Window;
			}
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
				for (int i = 0; i < this._pages.Count; i++)
				{
					if (i < this._pageLocaleKeys.Count && this.IsPageBuilt(this._pageLocaleKeys[i]))
					{
						MainForm.ApplyGridsSystemColorsIn(this._pages[i]);
					}
				}
			}
		}

		internal static void ApplySingleControlDarkFallback(Control control, Color back, Color fore, Color inputBack, Color inputFore)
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
					if (grid is CharactersGridView || grid.Name == "OtherProgramEntriesGrid")
					{
						// The area right of the last fixed-width column shows the cells' colour, as in the light theme
						grid.BackgroundColor = inputBack;
					}
					break;
				default:
					control.BackColor = back;
					control.ForeColor = fore;
					break;
			}
		}

		private static void ApplyControlDarkFallback(Control parent, Color back, Color fore, Color inputBack, Color inputFore)
		{
			foreach (Control control in parent.Controls)
			{
				ApplySingleControlDarkFallback(control, back, fore, inputBack, inputFore);

				if (control.HasChildren)
				{
					ApplyControlDarkFallback(control, back, fore, inputBack, inputFore);
				}
			}
		}
	}
}
