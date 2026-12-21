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
		private AppTheme _currentTheme = AppTheme.Dark;

		public Action<AppTheme> ThemeChanged { get; set; }

		public AppTheme Theme
		{
			get => this._currentTheme;
			set
			{
				// Null unless debug mode is on; the recreation that follows the choice writes the row (RecreateWindow)
				PageSwitchTiming timing = this.BeginThemeTiming();
				this._currentTheme = value;
				this.ShowSetupValues();

				this._followedHighContrast = SystemInformation.HighContrast;
				this._followedDark = this.IsEffectiveDarkTheme();
				Ui.CurrentPalette = this._followedDark ? Ui.DarkPalette : Ui.LightPalette;
				this.ApplyV6ShellStyle();
				foreach (KeptOpenWindow kept in this.KeptOpenWindows)
				{
					kept.ReapplyLook?.Invoke();
				}

				timing?.Lap(PageStep.Style);
			}
		}

		// Applies the starting theme (the dark fallback where Windows doesn't theme the controls). The theme's choice is in the Preferences
		// and look window (PreferencesForm.ThemeChoiceControl); the tray menu's Dark Mode item went with the drawn tray menu (TR14)
		private void InitThemeControls()
		{
			if (MainForm.NeedsDarkThemeFallback() && this.IsEffectiveDarkTheme())
			{
				this.ApplyDarkFallbackTheme();
			}

			this._followedHighContrast = SystemInformation.HighContrast;
			this._followedDark = this.IsEffectiveDarkTheme();
			Microsoft.Win32.SystemEvents.UserPreferenceChanged += this.SystemPreferenceChanged;
		}

		// High contrast and the dark theme as this window last applied them (Theme, FollowWindowsTheme): its own, so a notice that changed
		// nothing for it (another window's theme switch, its own colour mode's broadcast) changes nothing
		private bool _followedHighContrast;
		private bool _followedDark;

		// The window torn down follows Windows' settings no more (Dispose): the static event would keep it alive and call it
		private void StopFollowingWindowsTheme()
		{
			Microsoft.Win32.SystemEvents.UserPreferenceChanged -= this.SystemPreferenceChanged;
		}

		// Windows' settings changed (its app mode, its colours, high contrast): on the window's thread, the theme follows them
		private void SystemPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
		{
			if ((e.Category != Microsoft.Win32.UserPreferenceCategory.General && e.Category != Microsoft.Win32.UserPreferenceCategory.Color
				&& e.Category != Microsoft.Win32.UserPreferenceCategory.Accessibility) || this.IsDisposed || !this.IsHandleCreated)
			{
				return;
			}

			if (this.InvokeRequired)
			{
				try
				{
					this.BeginInvoke((Action)this.FollowWindowsTheme);
				}
				catch (InvalidOperationException)
				{
					// The window's handle went between the check and the call (the window closing): there is nothing left to theme
				}

				return;
			}

			this.FollowWindowsTheme();
		}

		// "Follow Windows" picks up Windows' app mode as it changes, and every theme high contrast as it is turned on or off: the window is
		// themed again as for a theme picked on the Setup page (the palette, the colour mode, the window remade). Nothing happens while the
		// theme in effect stays the same (Dark or Light picked, Windows' app mode changed)
		internal void FollowWindowsTheme()
		{
			if (this.IsDisposed)
			{
				return;
			}

			bool highContrast = SystemInformation.HighContrast;
			if (highContrast == this._followedHighContrast && ((!highContrast && this._currentTheme != AppTheme.FollowWindows) || this.IsEffectiveDarkTheme() == this._followedDark))
			{
				return;
			}

			// The Theme setter takes the new state as the one followed
			this.Theme = this._currentTheme;
			Program.ApplyColorMode(this._currentTheme);
			// Recreating MainForm's handle while an owned or modal dialog is open would destroy the owned dialog
			if (this.OwnedForms.Length == 0 && this.ModalWindowToOpenOver(null) == null && this._openCommonDialogs.Count == 0)
			{
				this.RecreateWindow();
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

#if !LINUX
		// The Windows build run under Wine (the Linux build always takes the fallback, above)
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
#endif

		private bool IsEffectiveDarkTheme()
		{
			// High contrast follows the contrast theme Windows shows: dark where its window colour is dark (Night sky, Aquatic), light otherwise
			if (SystemInformation.HighContrast)
			{
				return SystemColors.Window.GetBrightness() < 0.5f;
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
		}

		// Light colour pass to reset fallback theme
		public void ApplyLightFallbackTheme(Control target = null)
		{
			Control root = target ?? this;
			root.BackColor = Color.Empty;
			root.ForeColor = Color.Empty;
			ResetControlFallbackTheme(root);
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
			}
		}

		private static void ResetControlFallbackTheme(Control parent)
		{
			foreach (Control control in parent.Controls)
			{
				// The shell's canvas colours itself and the text boxes behind its drawn faces from its palette
				if (control is Windowless.Canvas)
				{
					continue;
				}

				ResetSingleControlFallbackTheme(control);

				if (control.HasChildren)
				{
					ResetControlFallbackTheme(control);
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
				// The shell's canvas colours itself and the text boxes behind its drawn faces from its palette
				if (control is Windowless.Canvas)
				{
					continue;
				}

				ApplySingleControlDarkFallback(control, back, fore, inputBack, inputFore);

				if (control.HasChildren)
				{
					ApplyControlDarkFallback(control, back, fore, inputBack, inputFore);
				}
			}
		}
	}
}
