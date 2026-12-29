using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The setup wizard (SetupWizardWindow): the view methods the presenter drives it with and the events its steps report. The window is
	// made when the wizard opens and disposed when it closes. Steps 2 to 6 are this window's pages on the wizard's drawing of them, bound with
	// the pages' own binders and shown with the values the window keeps (each Show* method shows every live page: the item's and the step's),
	// so a step writes what its page writes; Steps 1, 4 and 7 and the found screen are bound here. Its Finish, found choices and messages are
	// in MainForm.WizardFinish.cs
	public partial class MainForm
	{
		private SetupWizardWindow _wizard;
		// True from ShowSetupWizard until the wizard is on screen: a dialog of the window does not open over it yet
		private bool _wizardAwaitingShow;
		private WizardState _wizardState;
		// True while Step 6's login box is shown as the settings are: the tick it is given writes nothing
		private bool _showingWizardLogin;
		// Step 7's "keep my settings in the same folder as Eve-O-Preview.exe", kept while the wizard is open
		private bool _wizardPortable;

		// The step shown, by its page (null: another step shows)
		private SetupWizardWelcomePage _wizardWelcome;
		private CharactersPage _wizardCharacters;
		private CycleGroupsPage _wizardGroups;
		private SetupWizardSwitchingPage _wizardSwitching;
		private PreviewsPage _wizardPreviews;
		private PreviewsMarkersPage _wizardMarkers;
		private Windowless.Pages.IntelPage _wizardIntel;

		// Step 5's Dummy preview, open beside the wizard (null: none)
		private DialogWindow _wizardDummyDialog;
		private PreviewsDummyWindow _wizardDummy;

		// Step 5 on a fresh profile shows the suggested size, which Next writes (W24); the size and lock the window had before it, given back
		// where the wizard goes back past the step or closes without Next
		private (System.Drawing.Size Size, bool Locked)? _wizardSizeBefore;

		public Action SetupWizardRequested { get; set; }
		public Func<bool> WizardFoundUseRequested { get; set; }
		public Func<bool> WizardFoundKeepRequested { get; set; }
		public Func<bool> WizardFoundDeleteRequested { get; set; }
		public Action<bool, bool> WizardLoginChosen { get; set; }
		public Action<bool> WizardPortableChosen { get; set; }
		public Func<bool, (WizardPortableOutcome Outcome, IReadOnlyList<string> Profiles)> WizardFinishRequested { get; set; }
		public Action<string> WizardLanguageChosen { get; set; }
		public Action<AppTheme> WizardThemeChosen { get; set; }
		public Action<bool> WizardGameLogFeaturesDisabledChosen { get; set; }
		public Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		public Func<WizardSummary> WizardSummaryRequested { get; set; }

		/// <summary>The open wizard, or null (test seam).</summary>
		internal SetupWizardWindow SetupWizard => this._wizard;

		/// <summary>Test seam: runs the wizard in place of showing it (null: shown, modal over the window). The wizard is disposed after.</summary>
		internal Action<SetupWizardWindow> SetupWizardRun { get; set; }

		// The wizard, shown by the presenter's request until the player closes it
		public void ShowSetupWizard(WizardState state, Action closed)
		{
			SetupWizardWindow wizard = this.BuildSetupWizard(state);
			this._wizardAwaitingShow = true;
			wizard.Dialog.Disposed += (sender, e) =>
			{
				this.EndSetupWizard();
				closed?.Invoke();
			};
			// A wizard never shown (the window hidden or closed before its turn) is disposed all the same, so its end still runs
			this.RunAfterClick(() =>
			{
				using (wizard.Dialog)
				{
					this._wizardAwaitingShow = false;
					if (this.SetupWizardRun != null)
					{
						this.SetupWizardRun(wizard);
					}
					else
					{
						wizard.Dialog.ShowOver(this);
					}
				}
			}, () =>
			{
				if (state != null)
				{
					state.WasNotShown = true;
				}

				wizard.Dialog.Dispose();
			});
		}

		// The wizard in the window's language, its steps bound as they show. Becomes the open wizard until EndSetupWizard
		internal SetupWizardWindow BuildSetupWizard(WizardState state)
		{
			this._wizardState = state ?? new WizardState();
			this._wizardPortable = false;
			SetupWizardWindow wizard = SetupWizardWindow.Open(LocalizationExtensions.CurrentLanguage, !string.IsNullOrEmpty(this._wizardState.FoundPath));
			wizard.StepShown = this.WizardStepShown;
			wizard.StepLeaving = this.WizardStepLeaving;
			// W23: Status markers unticked, Next and Back pass over Step 5's second tab
			wizard.StatusMarkersOn = () => this._gameLogChoices.Enabled;
			wizard.NextClicked = this.WizardNextClicked;
			wizard.Finished = this.FinishWizard;
			wizard.Left = () => wizard.Dialog.Close();
			// Step 6's spawn slots follow its layout and the wizard's moves, as the Intel item's follow the window's (1263e)
			wizard.Canvas.LayoutDone += (sender, e) => this.TellIntelSlots();
			wizard.Dialog.Move += (sender, e) => this.TellIntelSlots();
			HotkeyInputControl.SetNoKeyMessageHost(wizard.Dialog, this.ShowHotkeyNoKeyDetected);
			this._wizard = wizard;
			wizard.ShowFirst();
			return wizard;
		}

		// The wizard is gone: a suggested size not taken is given back, Step 5's Dummy closes
		internal void EndSetupWizard()
		{
			if (this._wizard == null)
			{
				return;
			}

			this.GiveBackSuggestedSize();
			this.CloseWizardDummy();
			this.WizardStepLeaving(this._wizard.Shown);
			this._wizard = null;
			this._wizardAwaitingShow = false;
		}

		// Step 1's "Disable any log related features" follows a refusal the presenter lifted or set behind it (a yes at a door). Nothing
		// while the wizard is not open
		public void SetWizardGameLogFeaturesDisabled(bool disabled)
		{
			if (this._wizard == null)
			{
				return;
			}

			this._wizardState.DisableGameLogFeatures = disabled;
			this._wizardWelcome?.ShowGameLogDisabled(disabled);
			this.ShowWizardLoginIfShown();
		}

		// Step 1 shows the preferences the window keeps while it shows
		private void ShowWelcomeValues()
		{
			this._wizardWelcome?.ShowValues(this.ShownLanguage, this._currentTheme, this._windowsAnimationStyle, this._checkForUpdates, this._wizardState?.DisableGameLogFeatures ?? false);
		}

		// A step was built: its page is bound with the window's binders and shows what the window keeps
		private void WizardStepShown(SetupWizardWindow.Step step)
		{
			SetupWizardWindow wizard = this._wizard;
			if (step < SetupWizardWindow.Step.PreviewSettings)
			{
				this.GiveBackSuggestedSize();
			}

			if (step != SetupWizardWindow.Step.PreviewSettings && step != SetupWizardWindow.Step.StatusMarkers)
			{
				this.CloseWizardDummy();
			}

			switch (wizard.Page)
			{
				case SetupWizardFoundPage found:
					this.BindWizardFound(found);
					break;
				case SetupWizardWelcomePage welcome:
					this._wizardWelcome = welcome;
					this.BindWizardWelcome(welcome);
					this.ShowWelcomeValues();
					break;
				case CharactersPage characters:
					this._wizardCharacters = characters;
					this.BindCharactersPage(characters);
					this.ShowCharactersPage();
					break;
				case CycleGroupsPage groups:
					this._wizardGroups = groups;
					this.BindCycleGroupsPage(groups);
					// a refusal or held line under a key box came or went: the step lays its rows out again, as the Cycle groups item does
					groups.LinesChanged = () => this._wizard?.LinesChanged();
					this.ShowCycleGroupsPage();
					break;
				case SetupWizardSwitchingPage switching:
					this._wizardSwitching = switching;
					this.BindWizardSwitching(switching);
					// a line under a key box came or went: the step lays its rows out again, as the General item does
					switching.LinesChanged = () => this._wizard?.LinesChanged();
					this.ShowSwitchingValues();
					switching.SetHeld(this._generalHeld);
					break;
				case PreviewsPage settings:
					this._wizardPreviews = settings;
					this.BindPreviewsSettings(settings);
					PreviewsTabs.BindDialogs(settings, () => wizard.Dialog, () => this.PreviewsDialogOpening);
					settings.TabChanged = tab => this.RunAfterClick(() => this._wizard?.ChooseTab(tab));
					settings.OpenDummyClicked = this.OpenWizardDummy;
					this.ShowSuggestedSize();
					this.ShowPreviewsValues();
					break;
				case PreviewsMarkersPage markers:
					this._wizardMarkers = markers;
					this.BindPreviewsMarkers(markers);
					markers.TabChanged = tab => this.RunAfterClick(() => this._wizard?.ChooseTab(tab));
					markers.OpenDummyClicked = this.OpenWizardDummy;
					this.ShowPreviewsMarkers();
					break;
				case Windowless.Pages.IntelPage intel:
					this._wizardIntel = intel;
					this.BindIntelPage(intel);
					intel.LinesChanged = () => this._wizard?.LinesChanged();
					intel.DrawSlotsEmpty();
					this.ShowIntelCard();
					this.ShowDotlanCard();
					this.ShowIntelFocusBar();
					intel.SetHeld(this._intelHeld);
					this.BindWizardLogin(wizard);
					// the step's spawn slots are the ones Reset positions and a first switch-on put a button on (1263e)
					this.TellIntelSlots();
					break;
				case SetupWizardDonePage done:
					this.ShowWizardDone(done);
					break;
			}
		}

		// A step goes: its page is let go (a number, label or group name typed and not yet taken is taken first: a pill of the step bar takes no
		// focus, so a click on it leaves the box as it is), its refusal lines with it
		private void WizardStepLeaving(SetupWizardWindow.Step step)
		{
			(this._wizard?.Canvas.FocusedElement as NumberBoxElement)?.Commit();
			this._wizardCharacters?.CommitActiveLabel();
			this._wizardGroups?.CommitActiveName();
			this._wizardCharacters?.Detach();
			this._wizardGroups?.ClearRefusals();
			this._wizardGroups?.Detach();
			this._wizardMarkers?.Detach();
			this._wizardIntel?.ClearRefusals();
			this._wizardWelcome = null;
			this._wizardCharacters = null;
			this._wizardGroups = null;
			this._wizardSwitching = null;
			this._wizardPreviews = null;
			this._wizardMarkers = null;
			this._wizardIntel = null;
			// Step 6's spawn slots go with it: the Intel item's again, where it shows them
			this.TellIntelSlots();
			// Step 4 edits the General page's settings: the page behind the wizard shows them as they are now
			if (step == SetupWizardWindow.Step.Switching)
			{
				this.ShowGeneralValues();
			}
		}

		// Step 1: the language and theme apply at once (the wizard in the language at its size: C9), the update box is Check for updates
		// inverted (C6), Animation the Setup page's own, the game log box the refusal (the EULA's opt-out: unticked out of the box, as stored on every opening)
		private void BindWizardWelcome(SetupWizardWelcomePage page)
		{
			page.LanguageChanged = index => this.RunAfterClick(() => this.KeepingWizardFocus(() =>
			{
				this.WizardLanguageChosen?.Invoke(SetupPage.Languages[index]);
				this._wizard?.SetLanguage(this._language);
			}));
			page.ThemeChanged = index => this.RunAfterClick(() => this.KeepingWizardFocus(() =>
			{
				this.WizardThemeChosen?.Invoke(SetupPage.Themes[index]);
				// the step drawn again in the theme's palette
				this._wizard?.ShowStep(this._wizard.Shown);
			}));
			page.AnimationChanged = this.AnimationEdited;
			page.DisableUpdatesChanged = disabled => this.CheckForUpdatesEdited(!disabled);
			page.DisableGameLogChanged = disabled =>
			{
				this._wizardState.DisableGameLogFeatures = disabled;
				this.WizardGameLogFeaturesDisabledChosen?.Invoke(disabled);
			};
		}

		// A pick on Step 1 that draws the step again (its language, its theme): the element that had the keyboard focus (the Language list,
		// the Theme bar) has it again in the step drawn anew, by its id, so the next key goes on from there
		private void KeepingWizardFocus(Action pick)
		{
			string focused = this._wizard?.Canvas.FocusedElement?.Name;
			pick();
			this._wizardWelcome?.FocusElement(focused);
		}

		// Step 4: 01 General's settings, through the General page's own edits
		private void BindWizardSwitching(SetupWizardSwitchingPage page)
		{
			page.MinimizeChosen = selected =>
			{
				if (selected)
				{
					this.MinimizeInactiveEdited(true);
				}
			};
			page.KeepOpenChosen = selected =>
			{
				if (selected)
				{
					this.MinimizeInactiveEdited(false);
				}
			};
			page.PrewarmChanged = this.PrewarmEdited;
			page.KeepStackedChanged = this.KeepStackedEdited;
			page.LazyMinimizeChanged = this.LazyMinimizeEdited;
			page.RaiseActiveChanged = this.RaiseActiveEdited;
			page.RaiseNextChanged = this.RaiseNextEdited;
			page.RaiseEveOChanged = this.RaiseEveOEdited;
			page.MinimizeAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.MinimizeAll, key);
			page.RefreshAllHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.RefreshAll, key);
			page.HideAllPreviewsHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.HideAllPreviews, key);
			page.ToggleHotkeysHotkeyChanged = key => this.GlobalHotkeyEdited(ViewHotkeyList.ToggleHotkeys, key);
			page.MinimizeAllKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.MinimizeAll);
			page.RefreshAllKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.RefreshAll);
			page.HideAllPreviewsKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.HideAllPreviews);
			page.ToggleHotkeysKeysClicked = () => this.GlobalKeysClicked(ViewHotkeyList.ToggleHotkeys);
			page.ContextualDisableChanged = this.ContextualDisableEdited;
			page.CaretDisableChanged = this.CaretDisableEdited;
			page.SwitchKeysWithHeldModifiersChanged = this.SwitchKeysWithHeldModifiersEdited;
		}

		// Step 6's login screen support: one box for both settings of the Login screens window, ticked while both are on
		private void BindWizardLogin(SetupWizardWindow wizard)
		{
			if (wizard.Built.Elements.TryGetValue(SetupWizardWindow.LoginBox, out Element element) && element is CheckBoxElement box)
			{
				this.ShowWizardLogin(box);
				box.CheckedChanged += (sender, e) =>
				{
					if (!this._showingWizardLogin)
					{
						this.WizardLoginChosen?.Invoke(box.Checked, box.Checked);
						// as the settings are now: a No to the game log question leaves it unticked
						this.ShowWizardLogin(box);
					}
				};
			}
		}

		// The box as the settings and Step 1's refusal are: the support reads the launcher's log, so while the game-log features are refused it
		// is unticked (as the Step 7 summary reads it). It stays clickable: a tick asks the game log question. Nothing is written by showing it
		private void ShowWizardLogin(CheckBoxElement box)
		{
			bool refused = this._wizardState?.DisableGameLogFeatures ?? false;
			this._showingWizardLogin = true;
			try
			{
				box.Checked = !refused && this.KeepCharacterAfterLogOff && this.TellLoginScreensApart;
			}
			finally
			{
				this._showingWizardLogin = false;
			}
		}

		// Step 6 shown while the refusal changes (a yes at a door): its box follows
		private void ShowWizardLoginIfShown()
		{
			if (this._wizardIntel != null && this._wizard?.Built != null
				&& this._wizard.Built.Elements.TryGetValue(SetupWizardWindow.LoginBox, out Element element) && element is CheckBoxElement box)
			{
				this.ShowWizardLogin(box);
			}
		}

		// Step 7: the summary read back from the settings, the storage card as the place the settings are kept, the portable box as ticked
		private void ShowWizardDone(SetupWizardDonePage page)
		{
			WizardSummary summary = this.WizardSummaryRequested?.Invoke() ?? new WizardSummary();
			page.ShowSummary(summary, MainForm.ModeOf(summary.IntelEnabled, summary.IntelHidden), MainForm.ModeOf(summary.DotlanEnabled, summary.DotlanHidden));
			page.ShowStorage(this._storageSource, this._profilesDirectory);
			page.ShowPortable(this._wizardPortable);
			page.PortableChanged = wanted =>
			{
				// a box locked to the place the settings are kept chooses nothing
				if (!page.PortableChoosable)
				{
					return;
				}

				this._wizardPortable = wanted;
				this.WizardPortableChosen?.Invoke(wanted);
			};
		}

		// Next on Step 5 (either tab): the suggested size shown is written (W24)
		private void WizardNextClicked(SetupWizardWindow.Step step)
		{
			if ((step == SetupWizardWindow.Step.PreviewSettings || step == SetupWizardWindow.Step.StatusMarkers) && this._wizardSizeBefore.HasValue)
			{
				this._wizardSizeBefore = null;
				this.WizardPreviewSizeChosen?.Invoke(new WizardPreviewSize(this._thumbnailSize, this._lockThumbnailSizeRatio, this._thumbnailSizeMonitor));
			}
		}

		// Step 5 on a fresh profile: the suggested shape at its width, locked, shown in place of the defaults until Next writes it. Not once
		// the player picked Custom: at the default size, unlocked, the profile still counts as fresh
		private void ShowSuggestedSize()
		{
			if (this._wizardSizeBefore.HasValue || this._customShapeChosen)
			{
				return;
			}

			WizardPreviewSizeSource source = this._wizardState?.PreviewSizeRequested?.Invoke();
			if (source == null || !source.WriteOnNext)
			{
				return;
			}

			this._wizardSizeBefore = (this._thumbnailSize, this._lockThumbnailSizeRatio);
			this._thumbnailSize = source.Size;
			this._lockThumbnailSizeRatio = source.Locked;
		}

		// The size and lock before a suggestion not taken, back in the window
		private void GiveBackSuggestedSize()
		{
			if (!this._wizardSizeBefore.HasValue)
			{
				return;
			}

			(this._thumbnailSize, this._lockThumbnailSizeRatio) = this._wizardSizeBefore.Value;
			this._wizardSizeBefore = null;
			this.ShowPreviewsValues();
		}

		// Step 5's Open dummy preview: the page's Dummy beside the wizard (one window: shown again, it comes to the front)
		private void OpenWizardDummy()
		{
			if (this._wizardDummyDialog != null && !this._wizardDummyDialog.IsDisposed && this._wizardDummyDialog.Answer == DialogResult.None)
			{
				this._wizardDummyDialog.ShowBeside(this._wizard.Dialog);
				return;
			}

			DialogWindow dialog = PreviewsTabs.NewDummy(this._wizard.Canvas.Language, out PreviewsDummyWindow dummy);
			// Disposed, not FormClosed, as the Previews page's own (PreviewsTabs.OpenDummy): a Dummy its owner disposes raises no FormClosed
			dialog.Disposed += (sender, e) =>
			{
				if (ReferenceEquals(this._wizardDummyDialog, dialog))
				{
					this._wizardDummyDialog = null;
					this._wizardDummy = null;
				}
			};
			this._wizardDummyDialog = dialog;
			this._wizardDummy = dummy;
			this.DummyOpening(dummy);
			PreviewsTabs.ShowDummyBeside(dialog, this._wizard.Dialog);
		}

		private void CloseWizardDummy()
		{
			if (this._wizardDummyDialog != null && !this._wizardDummyDialog.IsDisposed)
			{
				this._wizardDummyDialog.Close();
			}
		}
	}
}
