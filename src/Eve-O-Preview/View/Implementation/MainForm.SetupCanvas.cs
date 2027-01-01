using System;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the Setup item shows the drawn page 07 (07-setup.layout.json, view page), on a canvas of its own as the About item shows 08: the record
	// draws the whole window, the shell round its page. Its tools (Setup wizard…, Import characters…, Import configuration…) run 03's Add
	// character, 06's import and the wizard; its preferences (Language, Theme, Always on top, Minimize to tray, Start minimized, Minimize instead of
	// closing, Check for updates, Caption bar, Animation) are kept here and read by the presenter as the old Preferences window's were;
	// EVE-BridgeView files and logs… opens 2a (MainForm.FilesAndLogs.cs)
	public partial class MainForm
	{
		private Canvas _setupCanvas;
		private SettingsShell _setupShell;
		private SetupPage _setupView;

		// The locale code of the window's language, the clients' caption bar style and the style of the windows' animation (the one in
		// effect, as the presenter shows it); the three minimize boxes' properties are in MainForm.General.cs, the theme is _currentTheme
		private string _language = string.Empty;
		private bool _minimizeToTray;
		private bool _startMinimized;
		private bool _minimizeInsteadOfClosing;
		private ViewCaptionBarStyle _captionOnClientsStyle = ViewCaptionBarStyle.DoNothing;
		private ViewAnimationStyle _windowsAnimationStyle = ViewAnimationStyle.OriginalAnimation;

		/// <summary>The Setup item's canvas: page 07's whole window (test seam).</summary>
		internal Canvas SetupCanvas => this._setupCanvas;

		/// <summary>The drawn Setup page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal SetupPage SetupView
		{
			get
			{
				this.EnsureShell();
				return this._setupView;
			}
		}

		/// <summary>The shell round the Setup page: its footer lines (test seam).</summary>
		internal SettingsShell SetupShell
		{
			get
			{
				this.EnsureShell();
				return this._setupShell;
			}
		}

		public ViewCaptionBarStyle CaptionOnClientsStyle
		{
			get => this._captionOnClientsStyle;
			set
			{
				this._captionOnClientsStyle = value;
				this.ShowSetupValues();
			}
		}

		public ViewAnimationStyle WindowsAnimationStyle
		{
			get => this._windowsAnimationStyle;
			set
			{
				this._windowsAnimationStyle = value;
				this.ShowSetupValues();
			}
		}

		// Builds the page with the shell round it, as BuildAboutCanvas builds 08, in the window's language
		private void BuildSetupCanvas()
		{
			Canvas canvas = this._setupCanvas;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = SetupPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(SetupPage.Data, view);
			this._setupShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._setupView = SetupPage.Build(canvas, view, texts);
				return this._setupView.Built;
			});
			this._setupShell.PageChosen = this.MenuItemChosen;
			this._setupShell.MinimizeRequested = this.ClickMinimizeButton;
			this._setupShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._setupShell);
			if (this._shownMenuItem >= 0)
			{
				this._setupShell.ShowItem(this._shownMenuItem);
			}

			this._setupShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BindSetupPage(this._setupView);
			this.ShowSetupValues();
			this.ShowItemCanvas();
		}

		// The page's acts: its tools open what they name, its preferences are kept and reported as the presenter reads them
		private void BindSetupPage(SetupPage page)
		{
			page.WizardClicked = () => this.RunAfterClick(() => this.SetupWizardRequested?.Invoke());
			page.ImportCharactersClicked = () => this.RunAfterClick(() => this.CharacterImportRequested?.Invoke());
			page.ImportConfigurationChosen = this.ImportRowChosen;
			// A language picked builds every page again in it, this one too: after the pick's own event. The list that had the keyboard focus
			// (a pick with Enter) has it again in the page built anew, so the player's place is kept
			page.LanguageChanged = index => this.RunAfterClick(() =>
			{
				bool focused = this._setupCanvas.FocusedElement is DropDownElement list && list.Name == SetupPage.LanguageList;
				this.Language = SetupPage.Languages[index];
				if (focused)
				{
					this._setupView?.FocusSearchHit(SetupPage.LanguageList);
				}
			});
			page.ThemeChanged = index => this.RunAfterClick(() => this.ThemeEdited(SetupPage.Themes[index]));
			page.AlwaysOnTopChanged = this.AlwaysOnTopEdited;
			page.StartMinimizedChanged = on => this.StartMinimized = on;
			page.MinimizeToTrayChanged = on => this.MinimizeToTray = on;
			page.MinimizeInsteadOfClosingChanged = on => this.MinimizeInsteadOfClosing = on;
			page.CheckForUpdatesChanged = this.CheckForUpdatesEdited;
			page.CaptionBarChanged = index =>
			{
				this._captionOnClientsStyle = SetupPage.CaptionBarStyles[index];
				this.OptionChanged_Handler(page, EventArgs.Empty);
			};
			page.AnimationChanged = this.AnimationEdited;
			page.FilesAndLogsClicked = () => this.RunAfterClick(() => this.ShowFilesAndLogsWindow());
		}

		// Animation picked on the page or on the setup wizard's Step 1 (the same setting): kept, both shown with it, and reported to the presenter
		private void AnimationEdited(int index)
		{
			this.WindowsAnimationStyle = SetupPage.AnimationStyles[index];
			this.OptionChanged_Handler(this, EventArgs.Empty);
		}

		// Check for updates ticked or unticked: on the page, or inverted by the setup wizard's Step 1 "Disable notifications about available
		// updates." (the same setting)
		private void CheckForUpdatesEdited(bool on)
		{
			this._checkForUpdates = on;
			this.CheckForUpdatesChanged?.Invoke(on);
		}

		// The values the window keeps, on the page without raising its acts: the preferences, the storage and the Debug mode
		// summary; the setup wizard's Step 1 shows the same preferences while it shows
		private void ShowSetupValues()
		{
			this.ShowWelcomeValues();
			SetupPage page = this._setupView;
			if (page == null)
			{
				return;
			}

			page.Quietly(() =>
			{
				int language = SetupPage.Languages.ToList().FindIndex(code => string.Equals(code, this.ShownLanguage, StringComparison.OrdinalIgnoreCase));
				if (language >= 0)
				{
					page.LanguageValue = language;
				}

				page.ThemeValue = SetupPage.Themes.ToList().IndexOf(this._currentTheme);
				page.AlwaysOnTopValue = this.TopMost;
				page.StartMinimizedValue = this._startMinimized;
				page.MinimizeToTrayValue = this._minimizeToTray;
				page.MinimizeInsteadOfClosingValue = this._minimizeInsteadOfClosing;
				page.CheckForUpdatesValue = this._checkForUpdates;
				page.CaptionBarValue = SetupPage.CaptionBarStyles.ToList().IndexOf(this._captionOnClientsStyle);
				page.AnimationValue = SetupPage.AnimationStyles.ToList().IndexOf(this._windowsAnimationStyle);
			});
			page.ShowStorage(this._storageSource);
			page.ShowDebugMode(this._debugModeOn, this._logFiles, this._logFolderBytes);
		}

		// The language the Setup page and Step 1 show: the window's, or before one is set (the page built before the profile is read) the
		// language the texts are in
		private string ShownLanguage => string.IsNullOrEmpty(this._language) ? LocalizationExtensions.CurrentLanguage : this._language;

		// The language was set, by a pick on the page, by the presenter (a profile was switched to) or by the wizard: saved with the other app
		// settings, and applied to the window's texts
		private void LanguageChanged()
		{
			this.ShowSetupValues();
			if (this._suppressEvents)
			{
				return;
			}

			// The language switches before the save: the save sets the footer's "Saved <time>" text, and in the old language it would stay
			// behind in it
			LocalizationExtensions.SetLanguage(this._language);
			this.ApplicationSettingsChanged?.Invoke();
			this.InitializeLanguageControls();
		}

		// A theme was picked on the page: applied, and reported to the presenter
		internal void ThemeEdited(AppTheme theme)
		{
			this.Theme = theme;
			this.ThemeChanged?.Invoke(theme);
		}

		// A settings-search hit on the page (SettingControls.Setup.cs names the places): the page, its element focused
		private void ShowSetupSearchHit(string element)
		{
			this.ShowMenuItem(SettingsShell.SetupItem);
			// the hit's mark shows, as a focus the keyboard moved
			this._setupCanvas.KeyboardUsed();
			this._setupView?.FocusSearchHit(element);
		}
	}
}
