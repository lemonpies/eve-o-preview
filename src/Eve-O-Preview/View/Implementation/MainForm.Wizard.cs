using System;
using System.Collections.Generic;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// The setup wizard (settings GUI plan 3.10, step 13b): the view methods the presenter drives it with, and the events its screens
	// report. The wizard form is created when it is opened and disposed when it closes (plan 9.2 rules 1 and 8); the window builds
	// nothing of it before. Its screen 2 is the CharacterImportPanel of step 12c: the panel's events go to the same CharacterImport*
	// actions the import dialog's go to, and the window's open panel is the wizard's while it is up. The standalone "Bring
	// characters in" screen of the Setup page is this wizard form with only its ways and the character screen: the same events, the
	// same open form
	public partial class MainForm
	{
		private WizardForm _wizard;
		// True from ShowSetupWizard until the wizard is on screen: a popup deferred after a click is not shown yet
		private bool _wizardAwaitingShow;

		public Action SetupWizardRequested { get; set; }
		// The Setup page's "Bring characters in...": the same form as the wizard with only its ways and the character screen
		public Action BringCharactersInRequested { get; set; }
		public Action<WizardWay> WizardWayChosen { get; set; }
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
		public Action<string> WizardOpenPageRequested { get; set; }
		public Func<string> WizardRecommendedPageRequested { get; set; }
		public Func<IReadOnlyList<string>> WizardSummaryRequested { get; set; }
		public Action<string> WizardManualCharacterAdded { get; set; }
		public Func<IReadOnlyList<string>> WizardClientWindowsRequested { get; set; }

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
			wizard.FitToPageArea(this._pageHost.Size, this.DeviceDpi, Screen.FromRectangle(this.Bounds).WorkingArea);
			wizard.WayChosen = way => this.WizardWayChosen?.Invoke(way);
			wizard.BringInRequested = path => this.WizardBringInRequested?.Invoke(path);
			wizard.BringInFolderRequested = () => this.WizardBringInFolderRequested?.Invoke();
			wizard.ImportFilesRequested = () => this.WizardImportFilesRequested?.Invoke() ?? Array.Empty<DiscoveredConfigFile>();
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
			wizard.OpenPageRequested = page => this.WizardOpenPageRequested?.Invoke(page);
			wizard.RecommendedPageRequested = () => this.WizardRecommendedPageRequested?.Invoke();
			wizard.SummaryRequested = () => this.WizardSummaryRequested?.Invoke() ?? Array.Empty<string>();
			wizard.ManualCharacterAdded = name => this.WizardManualCharacterAdded?.Invoke(name);
			wizard.LiveClientsRequested = () => this.WizardClientWindowsRequested?.Invoke() ?? Array.Empty<string>();

			CharacterImportPanel panel = wizard.ImportPanel;
			panel.LookRequested = () => this.CharacterImportLookRequested?.Invoke();
			panel.LookupChanged = on => this.CharacterImportLookupChanged?.Invoke(on);
			panel.TicksChanged = ticked => this.CharacterImportTicksChanged?.Invoke(ticked);
			panel.NameTyped = (id, tenant, name) => this.CharacterImportNameTyped?.Invoke(id, tenant, name);
			panel.BringInRequested = () => this.CharacterImportBringInRequested?.Invoke();
			panel.ContinueRequested = () => this.CharacterImportContinueRequested?.Invoke();

			// The look of every popup the window opens: the fallback colours (Windows 10, Wine) and the muted greys on top of them
			wizard.ApplyLook();

			this._wizard = wizard;
			// The presenter's pushes of the import's state (SetCharacterImport) go to the wizard's panel
			this._characterImportPanel = panel;
			return wizard;
		}

		// The wizard is gone: the import it hosted ends, as the dialog's does (CharacterImportClosed stops a lookup on its way)
		internal void EndSetupWizard()
		{
			if (this._wizard == null)
			{
				return;
			}

			this._wizard = null;
			this._wizardAwaitingShow = false;
			// The Characters page comes back when the wizard's screen is left or the wizard is disposed (WizardForm.Dispose); a wizard that
			// ends otherwise gives it back here
			this.ReturnCharactersPage();
			this._characterImportPanel = null;
			this.CharacterImportClosed?.Invoke();
		}

		// The standalone "Bring characters in" screen has done its work: it closes as finished (the wizard is not touched)
		public void CompleteBringCharactersIn()
		{
			if ((this._wizard != null) && this._wizard.IsStandalone)
			{
				this._wizard.CompleteStandalone();
			}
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

		public void UpdateWizardClientWindows(IReadOnlyList<string> titles)
		{
			this._wizard?.UpdateLiveClients(titles);
		}

		// Selects the Characters page (the standalone Bring characters in screen lands there)
		public void ShowCharactersPage()
		{
			int index = this._pages.IndexOf(this._charactersPage);
			if ((index >= 0) && (this.SelectedPageIndex != index))
			{
				this.SelectedPageIndex = index;
			}
		}
	}
}
