using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The setup wizard (settings GUI plan 3.10, step 13b). It writes no way of its own: every screen writes through what the
	// pages write through (the Setup page's controls and SaveApplicationSettings, the app settings, the cycle group methods of
	// the Hotkeys page with their key checks, the import's own presenter methods). It opens on the first run only, from
	// OnViewShown, and on the Setup page's "Setup wizard..." button (OpenSetupWizard), and sets the app-wide SetupWizardShown
	// flag when it closes, any way (Finish, Skip, the close box). The import panel of screen 2 is the one of step 12c
	public partial class MainFormPresenter
	{
		private bool _wizardOpen;
		// The theme was changed while the wizard was open: the window is recreated once it has closed (a modal dialog
		// can't have its owner's window handle recreated under it)
		private bool _wizardThemeChanged;
		private bool _wizardOpenCharacters;
		// The characters the import brought in (ticked and named), in the import's order: screen 3's cycle group
		private List<string> _wizardImportTitles = new List<string>();
		// The group the wizard writes to, and the titles it put in it (a second click on the box takes only those out again)
		private int _wizardGroupIndex = -1;
		private List<string> _wizardGroupAdded = new List<string>();

		// Test seam: whether the settings window is on screen as far as the wizard is concerned. null: it is
		// (IsSettingsWindowShowing). A test never shows a window, so Visible is never true in one
		internal Func<bool> WizardWindowShowing { get; set; }

		private void InitWizard()
		{
			this.View.SetupWizardRequested = this.UserEdit(this.OpenSetupWizard);
			this.View.WizardLanguageChosen = this.UserEdit<string>(this.WizardChooseLanguage);
			this.View.WizardThemeChosen = this.UserEdit<AppTheme>(this.WizardChooseTheme);
			this.View.WizardSwitchingChosen = this.UserEdit<WizardSwitchingChoice>(this.WizardChooseSwitching);
			this.View.WizardPreviewsOnTopChosen = this.UserEdit<bool>(this.WizardChoosePreviewsOnTop);
			this.View.WizardCycleGroupChosen = this.UserEdit<bool>(this.WizardChooseCycleGroup);
			this.View.WizardCycleKeyChosen = this.UserEdit<bool, Keys>(this.WizardChooseCycleKey);
			this.View.WizardPreviewSizeChosen = this.UserEdit<WizardPreviewSize>(this.WizardChoosePreviewSize);
			this.View.WizardOpacityChosen = this.UserEdit<int>(this.WizardChooseOpacity);
			this.View.WizardSnapChosen = this.UserEdit<bool>(this.WizardChooseSnap);
			this.View.WizardShowAdvancedChosen = this.UserEdit<bool>(this.WizardChooseShowAdvanced);
			this.View.WizardOpenCharactersRequested = this.UserEdit(() => this._wizardOpenCharacters = true);
			this.View.WizardSummaryRequested = this.WizardSummary;
		}

		// The first run only: the storage created the active profile from the defaults (an upgrade has profiles, and the
		// absence of the app settings file says nothing, upgraders lack it too), the wizard has not run, and the window is on
		// screen and not minimized to the tray. Called from OnViewShown, so the service is running and the window is up
		private void OpenSetupWizardOnFirstRun()
		{
			bool showing = this.WizardWindowShowing?.Invoke() ?? this.IsSettingsWindowShowing;
			if (this._wizardOpen || !showing || !this._configurationStorage.ProfileCreatedFromDefaultsAtStart || this._configurationStorage.AppSettings.SetupWizardShown)
			{
				return;
			}

			FirstStartDecision decision = this._configurationStorage.FirstStart;
			if (decision.Action == FirstStartAction.OfferFoundConfig)
			{
				this.OfferFoundConfigOnFirstRun(decision.Found);
				return;
			}

			this.OpenSetupWizard();
		}

		// A config of EVE-O 9.x.x.x or newer was found elsewhere: the user uses it, or runs the wizard. Using it brings in the
		// found folder's whole set and makes the offered profile the active one (IConfigurationStorage.UseFoundConfig); if that
		// does not work the wizard runs, so a first start never ends with neither. Either way the wizard-shown flag is set, so
		// this is asked once
		private async void OfferFoundConfigOnFirstRun(FoundConfig found)
		{
			if (!this.View.ConfirmUseFoundConfig(found.Path, found.AppVersion))
			{
				this.OpenSetupWizard();
				return;
			}

			string name = this._configurationStorage.UseFoundConfig(found.Path);
			if (name == null)
			{
				this.View.ShowMessage(MainFormPresenter.ProfilesTabText("ImportFailed", "Could not import that file. Make sure it is a valid EVE-O Preview configuration."));
				this.OpenSetupWizard();
				return;
			}

			this._configurationStorage.AppSettings.SetupWizardShown = true;
			this.SaveAppSettingsOrWarn();
			this.SyncProfileHotkeys();
			this.RefreshProfilesView();
			// Applies the profile's settings to the running previews; the first start has nothing else waiting on it
			await this.ApplyConfigurationToUi();
		}

		// Opens the wizard, modal: returns when it has closed. The Setup page's button calls this once it is enabled
		public void OpenSetupWizard()
		{
			if (this._wizardOpen)
			{
				return;
			}

			this._wizardOpen = true;
			this._wizardThemeChanged = false;
			this._wizardOpenCharacters = false;
			this._wizardImportTitles = new List<string>();
			this._wizardGroupIndex = -1;
			this._wizardGroupAdded = new List<string>();
			WizardState state = this.WizardStateOf();
			bool finished = false;
			try
			{
				this.View.ShowSetupWizard(state);
			}
			finally
			{
				this._wizardOpen = false;
				finished = WizardForm.ConsumeFinished(state) || this._wizardOpenCharacters;
			}

			if (finished)
			{
				this.ForgetExamplesOnWizardFinish();
			}

			// Closed, any way: it does not open by itself again
			this._configurationStorage.AppSettings.SetupWizardShown = true;
			this.SaveAppSettingsOrWarn();

			if (this._wizardThemeChanged)
			{
				this.View.RecreateWindow();
			}

			if (this._wizardOpenCharacters)
			{
				this.View.ShowCharactersPage();
			}
		}

		// Plan 10.10 MUST-2: finishing the wizard forgets every example row (the same path as ForgetExampleCharacters,
		// without its confirmation dialog). Open example clients are refused by ForgetExamples, as in the button's path
		private void ForgetExamplesOnWizardFinish()
		{
			if (!(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			List<string> open = this.OpenClientTitles();
			List<string> titles = profile.GetClientSettingTitles().Concat(this.AddedCharacterTitles())
				.Where(title => KnownCharacters.IsExample(title) && !open.Contains(title, StringComparer.Ordinal))
				.Distinct(StringComparer.Ordinal).ToList();
			if (titles.Count == 0)
			{
				return;
			}

			profile.ForgetExamples(open);
			this.FinishForget(titles);
		}

		private WizardState WizardStateOf()
		{
			AppSettings app = this._configurationStorage.AppSettings;
			List<CycleGroupConfiguration> groups = this.CycleGroups;
			CycleGroupConfiguration first = (groups.Count > 0) ? groups[0] : null;
			int percent = (int)Math.Round(this._configuration.ThumbnailOpacity * ThumbnailLimits.OpacityMax);
			return new WizardState
			{
				Language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US",
				Theme = app.Theme,
				Import = this.CharacterImportStateOf(),
				PreviewsOnTop = this._configuration.ShowThumbnailsAlwaysOnTop,
				PreviewSize = WizardPreviewSizes.Of(this._configuration.ThumbnailSize),
				OpacityPercent = Math.Min(Math.Max(percent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax),
				SnapToGrid = this._configuration.ThumbnailSnapToGrid,
				ShowAdvancedOptions = app.ShowAdvancedOptions,
				ForwardKey = (first != null) ? this.FirstHotkey(first.ForwardHotkeys) : Keys.None,
				BackwardKey = (first != null) ? this.FirstHotkey(first.BackwardHotkeys) : Keys.None
			};
		}

		// Screen 1, the language: through the Setup page's language box, as a click on it goes. The box saves the profile
		// (SaveApplicationSettings) and applies the language to the window (the window's texts follow at once)
		private void WizardChooseLanguage(string language)
		{
			if (!string.IsNullOrEmpty(language))
			{
				this.View.Language = language;
			}
		}

		// Screen 1, the theme: the app setting the Setup page's Theme box writes (ChangeTheme), without the window being
		// recreated yet: that waits for the wizard to close
		private void WizardChooseTheme(AppTheme theme)
		{
			this._configurationStorage.AppSettings.Theme = theme;
			this._configurationStorage.SaveAppSettings();
			this.View.Theme = theme;
			Program.ApplyColorMode(theme);
			this._wizardThemeChanged = true;
		}

		// Screen 3: the Setup page's check boxes are set (a push, so they save nothing themselves) and the page's own save runs
		private void WizardChooseSwitching(WizardSwitchingChoice choice)
		{
			if (choice == WizardSwitchingChoice.DecideLater)
			{
				return;
			}

			bool minimize = choice == WizardSwitchingChoice.MinimizeAndPrepare;
			using (this.PushingToView())
			{
				this.View.MinimizeInactiveClients = minimize;
				this.View.UnminimizeNextInCycle = minimize;
			}

			this.SaveApplicationSettings();
		}

		private void WizardChoosePreviewsOnTop(bool onTop)
		{
			using (this.PushingToView())
			{
				this.View.ShowThumbnailsAlwaysOnTop = onTop;
			}

			this.SaveApplicationSettings();
		}

		// The group of screen 3: the first one of the profile (made when the profile has none). The characters brought in are
		// added to it in the import's order by the Hotkeys page's own method (one save), after the example members the defaults put
		// in it, which name no real client, are taken out through the tick's method
		private void WizardChooseCycleGroup(bool on)
		{
			int index = this.WizardGroupIndexOrNew();
			if (index < 0)
			{
				return;
			}

			CycleGroupConfiguration group = this.CycleGroups[index];
			if (group.ClientsOrder == null)
			{
				group.ClientsOrder = new Dictionary<string, int>();
			}

			if (on)
			{
				foreach (string example in group.ClientsOrder.Keys.Where(KnownCharacters.IsExample).ToList())
				{
					this.SaveCycleGroupMembership(index, example, false);
				}

				this._wizardGroupAdded = this._wizardImportTitles.Where(title => !group.ClientsOrder.ContainsKey(title)).ToList();
				this.AddCycleGroupMembers(index, this._wizardGroupAdded);
			}
			else
			{
				foreach (string title in this._wizardGroupAdded)
				{
					this.SaveCycleGroupMembership(index, title, false);
				}

				this._wizardGroupAdded = new List<string>();
			}

			this.PushWizardCycleGroup(on);
		}

		// A key of the group's boxes: the Hotkeys page's save, with its refusal (a key something else holds is refused by name
		// in a message, and nothing is written). The boxes show the keys as they are set afterwards
		private void WizardChooseCycleKey(bool isForward, Keys key)
		{
			int index = this.WizardGroupIndexOrNew();
			if (index < 0)
			{
				return;
			}

			this.SaveCycleGroupHotkey(index, isForward, key);
			this.PushWizardCycleGroup(true);
		}

		private int WizardGroupIndexOrNew()
		{
			if ((this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count))
			{
				return this._wizardGroupIndex;
			}

			if (this.CycleGroups.Count == 0)
			{
				this.AddCycleGroup("Group 1");
			}

			this._wizardGroupIndex = (this.CycleGroups.Count > 0) ? 0 : -1;
			return this._wizardGroupIndex;
		}

		private void PushWizardCycleGroup(bool on)
		{
			CycleGroupConfiguration group = ((this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count)) ? this.CycleGroups[this._wizardGroupIndex] : null;
			using (this.PushingToView())
			{
				this.View.SetWizardCycleGroup(on, (group != null) ? this.FirstHotkey(group.ForwardHotkeys) : Keys.None, (group != null) ? this.FirstHotkey(group.BackwardHotkeys) : Keys.None);
			}
		}

		// The import panel's Bring in or Continue, while the wizard is open (FinishCharacterImport): the wizard learns which
		// characters came in, and the main window is left where it is (the import dialog's page change would be behind the wizard)
		private void WizardImported(List<string> titles)
		{
			this._wizardImportTitles = titles ?? new List<string>();
			this.View.SetWizardImported(this._wizardImportTitles);
		}

		// Screen 4. A size goes through the same steps as one typed on the Previews page (the configuration, the page's push when
		// it exists, the page's save, and the previews told of the new size)
		private async void WizardChoosePreviewSize(WizardPreviewSize choice)
		{
			Size? size = WizardPreviewSizes.SizeOf(choice);
			if (!size.HasValue || (this._configuration.ThumbnailSize == size.Value))
			{
				return;
			}

			Size min = this._configuration.ThumbnailMinimumSize;
			Size max = this._configuration.ThumbnailMaximumSize;
			Size clamped = new Size(Math.Min(Math.Max(size.Value.Width, min.Width), max.Width), Math.Min(Math.Max(size.Value.Height, min.Height), max.Height));
			this._configuration.ThumbnailSize = clamped;
			this._lastConfiguredThumbnailSize = clamped;
			this.WizardSavePreviews();
			await this._mediator.Publish(new ThumbnailConfiguredSizeUpdated());
		}

		private void WizardChooseOpacity(int percent)
		{
			int clamped = Math.Min(Math.Max(percent, ThumbnailLimits.OpacityMin), ThumbnailLimits.OpacityMax);
			this._configuration.ThumbnailOpacity = clamped / (double)ThumbnailLimits.OpacityMax;
			this.WizardSavePreviews();
		}

		private void WizardChooseSnap(bool snap)
		{
			this._configuration.ThumbnailSnapToGrid = snap;
			this.WizardSavePreviews();
		}

		// The Previews page's own save reads the page's controls when the page exists, so they are made to show the
		// configuration first (under a push); a page not built yet has nothing to read and is pushed when it is first shown
		private void WizardSavePreviews()
		{
			if (this.View.IsPageBuilt("ThumbnailTabPage"))
			{
				using (this.PushingToView())
				{
					this.PushPreviewsToView();
				}
			}

			this.SaveApplicationSettings();
		}

		// Screen 5's Show advanced options: the Setup page's box and its own handler
		private void WizardChooseShowAdvanced(bool show)
		{
			using (this.PushingToView())
			{
				this.View.ShowAdvancedOptions = show;
			}

			this.ShowAdvancedOptionsChanged_Handler(show);
		}

		// Screen 5's list: what is set now, read back from the settings, so it says what a restart would find
		private IReadOnlyList<string> WizardSummary()
		{
			List<string> lines = new List<string>();
			string language = !string.IsNullOrEmpty(this._configuration.Language) ? this._configuration.Language : "en-US";
			lines.Add(MainFormPresenter.WizardText("SummaryLanguage", "Language: {0}", language));
			lines.Add(MainFormPresenter.WizardText("SummaryTheme", "Theme: {0}", this.WizardThemeName(this._configurationStorage.AppSettings.Theme)));
			if (this._wizardImportTitles.Count > 0)
			{
				lines.Add(MainFormPresenter.WizardText("SummaryCharacters", "Characters brought in: {0}", this._wizardImportTitles.Count));
			}

			string switching = this._configuration.MinimizeInactiveClients
				? MainFormPresenter.WizardText("SummaryMinimize", "minimize inactive clients")
				: MainFormPresenter.WizardText("SummaryKeepOpen", "keep clients open");
			lines.Add(MainFormPresenter.WizardText("SummarySwitching", "Switching: {0}", switching));

			if ((this._wizardGroupIndex >= 0) && (this._wizardGroupIndex < this.CycleGroups.Count) && (this._wizardGroupAdded.Count > 0))
			{
				CycleGroupConfiguration group = this.CycleGroups[this._wizardGroupIndex];
				lines.Add(MainFormPresenter.WizardText("SummaryGroup", "Cycle group: {0} characters, forward {1}, back {2}", group.ClientsOrder.Count,
					this._configuration.KeyToString(this.FirstHotkey(group.ForwardHotkeys)), this._configuration.KeyToString(this.FirstHotkey(group.BackwardHotkeys))));
			}

			Size size = this._configuration.ThumbnailSize;
			int percent = (int)Math.Round(this._configuration.ThumbnailOpacity * ThumbnailLimits.OpacityMax);
			lines.Add(MainFormPresenter.WizardText("SummaryPreviews", "Previews: {0} x {1}, opacity {2}%", size.Width, size.Height, percent));
			return lines;
		}

		private string WizardThemeName(AppTheme theme)
		{
			switch (theme)
			{
				case AppTheme.Light:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Light", "Light");
				case AppTheme.FollowWindows:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.FollowWindows", "Follow Windows");
				default:
					return LocalizationExtensions.GetString("MainForm.ContentTabControl.GeneralTabPage.ThemeComboBox.Dark", "Dark");
			}
		}

		private static string WizardText(string key, string english, params object[] arguments)
		{
			string text = LocalizationExtensions.GetString("MainForm.Wizard." + key, english);
			return (arguments.Length == 0) ? text : LocalizationExtensions.Format(text, english, arguments);
		}
	}
}
