using System;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.View
{
	// The "Preferences and look…" window of the Setup page (PreferencesForm), seen from the main window: the values of its three settings
	// (Language, Theme, Minimize to system tray), which the window shows while it is open and the presenter reads whether or not it is, and
	// the actions it reports its edits through. The settings were on the Setup page; they keep their keys, their presenter paths
	// (SaveApplicationSettings for Language and Minimize to tray, ThemeChanged for the theme) and their save timing. The window is made when
	// the button is clicked and disposed when it closes (plan 9.2 rule 1): nothing of it exists at start-up or while it is closed.
	public partial class MainForm
	{
		// The open window, or null
		private PreferencesForm _preferencesWindow;

		// The locale code of the window's language, and Minimize to system tray; the theme is _currentTheme (MainForm.Theming.cs)
		private string _language = string.Empty;
		private bool _minimizeToTray;

		// A theme picked while the Preferences window or the files and logs window was open asked for the window to be recreated
		// (RecreateWindow), which waits for the last of them to close
		private bool _recreateAfterPreferences;

		// Test seam: runs the window in place of ShowDialog (null: shown modally). A test acts on the window while it is open, and no
		// window is shown
		internal Action<DialogBase> PreferencesWindowRun = null;

		// The open window, or null
		internal PreferencesForm PreferencesWindow => this._preferencesWindow;

		// The language was set, by a pick in the window, by the presenter (a profile was switched to) or by the wizard: saved with the
		// other app settings, and applied to the window's texts
		private void LanguageChanged()
		{
			this._preferencesWindow?.ShowValues();
			if (this._suppressEvents)
			{
				return;
			}

			// The language switches before the save: the save sets the footer's "Saved <time>" text, and in the old language it would
			// stay behind in it
			LocalizationExtensions.SetLanguage(this._language);
			this.ApplicationSettingsChanged?.Invoke();
			this.InitializeLanguageControls();
		}

		// A theme was picked in the window: applied as a pick on the Setup page was, and reported to the presenter
		internal void ThemeEdited(AppTheme theme)
		{
			this.Theme = theme;
			this.ThemeChanged?.Invoke(theme);
		}

		// The window as the button makes it: built, wired, registered as the open one until it is disposed
		internal PreferencesForm BuildPreferencesWindow()
		{
			PreferencesForm window = new PreferencesForm(this);
			this.ThemeSettingsPopup(window);
			// A right click on a setting in the window resets it, as on the pages
			this.AttachResetMenusToWindow(window, SettingControlEntry.PreferencesWindow);
			this._preferencesWindow = window;
			window.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._preferencesWindow, window))
				{
					this._preferencesWindow = null;
				}

				this.RecreateIfWaiting();
			};
			return window;
		}

		// A window that defers the recreation has closed: the recreation a theme pick left waiting is done once neither is open
		private void RecreateIfWaiting()
		{
			if (this._recreateAfterPreferences && (this._preferencesWindow == null) && (this._filesAndLogsWindow == null))
			{
				this._recreateAfterPreferences = false;
				this.RecreateAfterPreferencesClosed();
			}
		}

		// The recreation a theme pick left waiting for the windows, done on the next turn of the message loop and not inside the window's
		// disposal: that disposal also happens when the main window itself closes (FormClosing runs CloseOpenPopups, for Exit from the tray
		// menu with the window open), and a handle recreation then would give a window that is going away a new handle, or throw. A main
		// window that has been disposed by then is left alone; a window opened again in the meantime defers the recreation again
		private void RecreateAfterPreferencesClosed()
		{
			Action recreate = () =>
			{
				if (!this.IsDisposed)
				{
					this.RecreateWindow();
				}
			};

			if (this.IsHandleCreated)
			{
				this.BeginInvoke(recreate);
			}
			else
			{
				// No handle: no message loop to wait for, and nothing is closing through one
				recreate();
			}
		}

		// True while the Preferences window or the files and logs window is open (both are owned by this window): the recreation of the
		// main window (a theme was picked, here or from the tray) is then done when the last of them has closed
		private bool DeferRecreateWhilePreferencesOpen()
		{
			if ((this._preferencesWindow == null) && (this._filesAndLogsWindow == null))
			{
				return false;
			}

			this._recreateAfterPreferences = true;
			return true;
		}

		// The "Preferences and look…" button was clicked (or the search chose a setting inside the window): the window, until it is
		// closed. focusControl: the name of the control to focus, or null
		internal void ShowPreferencesWindow(string focusControl = null)
		{
			if (this._preferencesWindow != null)
			{
				return;
			}

			PreferencesForm window = this.BuildPreferencesWindow();
			this.RunPopup(window, this.PreferencesWindowRun, focusControl);
		}
	}
}
