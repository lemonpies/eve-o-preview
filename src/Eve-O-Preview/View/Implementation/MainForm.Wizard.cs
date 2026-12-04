using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// The setup wizard (settings GUI plan 3.10, step 13b): the view methods the presenter drives it with, and the events its screens report.
	// The wizard form is created when it is opened and disposed when it closes (plan 9.2 rules 1 and 8); the window builds nothing of it
	// before. Its screen after the first page is this window's Characters page, lent to it (MainForm.CharactersLend.cs): the page's own
	// buttons import, the same as here, and its "Import configuration…" (shown only there) goes to the wizard's configuration import
	// (WizardBringInRequested, WizardBringInFolderRequested). Its Overlay screen has this window's Overlay page the same way
	// (MainForm.OverlayLend.cs)
	public partial class MainForm
	{
		private WizardForm _wizard;
		// True from ShowSetupWizard until the wizard is on screen: a popup deferred after a click is not shown yet
		private bool _wizardAwaitingShow;

		public Action SetupWizardRequested { get; set; }
		// The Characters page's "Import configuration…" while the page is in the wizard: a file found (its path) or one the player picks (null),
		// or a folder the player picks; the files found on this PC
		public Action<string> WizardBringInRequested { get; set; }
		public Action WizardBringInFolderRequested { get; set; }
		public Func<IReadOnlyList<DiscoveredConfigFile>> WizardImportFilesRequested { get; set; }
		public Func<bool> WizardFoundUseRequested { get; set; }
		public Func<bool> WizardFoundKeepRequested { get; set; }
		public Func<bool> WizardFoundDeleteRequested { get; set; }
		public Action<bool, bool> WizardLoginChosen { get; set; }
		public Func<WizardRoutingSource> WizardRoutingRequested { get; set; }
		public Action<bool> WizardIntelRoutingChosen { get; set; }
		public Action<bool> WizardDotlanRoutingChosen { get; set; }
		public Action<DotlanPage> WizardDotlanPageChosen { get; set; }
		public Action<DotlanAction, Keys> WizardDotlanHotkeyChosen { get; set; }
		public Action<bool> WizardIntelHideChosen { get; set; }
		public Action<Keys> WizardIntelHotkeyChosen { get; set; }
		public Action<bool> WizardDotlanHideChosen { get; set; }
		public Action<int> WizardButtonScaleChosen { get; set; }
		public Action<bool> WizardHideActiveChosen { get; set; }
		public Action<bool> WizardHighlightActiveChosen { get; set; }
		public Action<bool> WizardPortableChosen { get; set; }
		public Action<string> WizardLanguageChosen { get; set; }
		public Action<AppTheme> WizardThemeChosen { get; set; }
		public Action<bool> WizardGameLogFeaturesDisabledChosen { get; set; }
		public Action<WizardSwitchingChoice> WizardSwitchingChosen { get; set; }
		public Action<bool> WizardPreviewsOnTopChosen { get; set; }
		public Action WizardGroupsNext { get; set; }
		public Func<string> WizardCycleKeysNoticeRequested { get; set; }
		public Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		public Action<int> WizardOpacityChosen { get; set; }
		public Action<bool> WizardSnapChosen { get; set; }
		public Action<bool> WizardShowAdvancedChosen { get; set; }
		public Func<IReadOnlyList<string>> WizardSummaryRequested { get; set; }

		// The open wizard, or null
		public WizardForm SetupWizard => this._wizard;

		// The wizard, shown by the presenter's request until the player closes it
		public void ShowSetupWizard(WizardState state, Action closed)
		{
			WizardForm wizard = this.BuildSetupWizard(state);
			// Until the deferred ShowDialog opens it, the wizard is not a dialog owner (ShowModalDialog clears the flag)
			this._wizardAwaitingShow = true;
			wizard.Disposed += (sender, e) =>
			{
				this.EndSetupWizard();
				closed?.Invoke();
			};
			this.RunPopup(wizard, null, null);
		}

		// The wizard with its events wired to the window's. Becomes the open wizard until EndSetupWizard
		internal WizardForm BuildSetupWizard(WizardState state)
		{
			WizardForm wizard = new WizardForm(state);
			// As large as the page it sits over
			wizard.FitToPageArea(this._pageHost.Size, Ui.Dpi(this), Screen.FromRectangle(this.Bounds).WorkingArea);
			wizard.FoundUseRequested = () => this.WizardFoundUseRequested?.Invoke() ?? false;
			wizard.FoundKeepRequested = () => this.WizardFoundKeepRequested?.Invoke() ?? false;
			wizard.FoundDeleteRequested = () => this.WizardFoundDeleteRequested?.Invoke() ?? false;
			wizard.ConfirmDialogSeam = (msg, title, defNo) => this.ConfirmDialogSeam?.Invoke(msg, title, defNo);
			// The wizard builds its own confirm prompt (it has no window to ask), so it takes the fallback look for that too, through this
			wizard.PopupTheming = this.ThemeSettingsPopup;
			wizard.LoginChosen = (keep, tell) => this.WizardLoginChosen?.Invoke(keep, tell);
			wizard.RoutingRequested = () => this.WizardRoutingRequested?.Invoke();
			wizard.IntelRoutingChosen = on => this.WizardIntelRoutingChosen?.Invoke(on);
			wizard.DotlanRoutingChosen = on => this.WizardDotlanRoutingChosen?.Invoke(on);
			wizard.DotlanPageChosen = page => this.WizardDotlanPageChosen?.Invoke(page);
			wizard.DotlanHotkeyChosen = (action, key) => this.WizardDotlanHotkeyChosen?.Invoke(action, key);
			wizard.IntelHideChosen = hide => this.WizardIntelHideChosen?.Invoke(hide);
			wizard.IntelHotkeyChosen = key => this.WizardIntelHotkeyChosen?.Invoke(key);
			wizard.DotlanHideChosen = hide => this.WizardDotlanHideChosen?.Invoke(hide);
			wizard.ButtonScaleChosen = percent => this.WizardButtonScaleChosen?.Invoke(percent);
			wizard.HideActiveChosen = hide => this.WizardHideActiveChosen?.Invoke(hide);
			wizard.HighlightActiveChosen = highlight => this.WizardHighlightActiveChosen?.Invoke(highlight);
			wizard.PortableChosen = wanted => this.WizardPortableChosen?.Invoke(wanted);
			wizard.LanguageChosen = language => this.WizardLanguageChosen?.Invoke(language);
			wizard.ThemeChosen = theme => this.WizardThemeChosen?.Invoke(theme);
			wizard.SwitchingChosen = choice => this.WizardSwitchingChosen?.Invoke(choice);
			wizard.PreviewsOnTopChosen = onTop => this.WizardPreviewsOnTopChosen?.Invoke(onTop);
			wizard.GroupsNext = () => this.WizardGroupsNext?.Invoke();
			this.WireWizardGroups(wizard);
			wizard.CycleKeysNoticeRequested = () => this.WizardCycleKeysNoticeRequested?.Invoke();
			wizard.OutsideCheckChosen = on => this.WizardOutsideCheckChosen?.Invoke(on);
			wizard.PreviewSizeChosen = size => this.WizardPreviewSizeChosen?.Invoke(size);
			wizard.OpacityChosen = percent => this.WizardOpacityChosen?.Invoke(percent);
			wizard.SnapChosen = snap => this.WizardSnapChosen?.Invoke(snap);
			wizard.ShowAdvancedChosen = show => this.WizardShowAdvancedChosen?.Invoke(show);
			wizard.CheckForUpdatesChosen = on => this.WizardCheckForUpdatesChosen?.Invoke(on);
			wizard.GameLogFeaturesDisabledChosen = disabled => this.WizardGameLogFeaturesDisabledChosen?.Invoke(disabled);
			this.WireWizardOverlay(wizard);
			wizard.SummaryRequested = () => this.WizardSummaryRequested?.Invoke() ?? Array.Empty<string>();

			// The look of every popup the window opens: the fallback colours (Windows 10, Wine) and the muted greys on top of them
			wizard.ApplyLook();

			this._wizard = wizard;
			return wizard;
		}

		// The wizard is gone. by design it hosts no import of its own: the Characters page's Import characters opens the import
		// dialog over it, which ends by itself (EndCharacterImport)
		internal void EndSetupWizard()
		{
			if (this._wizard == null)
			{
				return;
			}

			this._wizard = null;
			this._wizardAwaitingShow = false;
			// The Characters and Overlay pages come back when the wizard's screen is left or the wizard is disposed (WizardForm.Dispose); a
			// wizard that ends otherwise gives them back here
			this.ReturnCharactersPage();
			this.ReturnOverlayPage();
		}

		// The first page's "Disable all game log related features" follows a refusal the presenter lifted or set behind it (a yes to an
		// import of the Characters page that needs the game log features). Nothing while the wizard is not open
		public void SetWizardGameLogFeaturesDisabled(bool disabled)
		{
			this._wizard?.ShowGameLogFeaturesDisabled(disabled);
		}

		public void SetWizardImportedProfile(WizardState state, string profileName)
		{
			this._wizard?.ShowImportedProfile(state, profileName);
		}

		public void SetWizardBringInStatus(string text)
		{
			this._wizard?.ShowBringInStatus(text);
		}

		public void SetWizardImported(IReadOnlyList<string> titles)
		{
			this._wizard?.ShowImported(titles);
		}

		// The EVE clients open changed: the Characters page screen's first-group offer is made of them too, and the presenter has them
		// (WizardCharacterTitles), so the wizard only asks again (WizardForm.OpenClientsChanged)
		public void UpdateWizardClientWindows(IReadOnlyList<string> titles)
		{
			this._wizard?.OpenClientsChanged();
		}
	}
}
