using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private bool _uiSettingsStale;
		private string _lastLoadedLanguage;
		private Size _lastConfiguredThumbnailSize;
		private bool _perClientSizesSwitched;

		private static bool SameSizes(Dictionary<string, Size> before, Dictionary<string, Size> after)
		{
			if (before.Count != after.Count)
			{
				return false;
			}

			foreach (KeyValuePair<string, Size> entry in before)
			{
				if (!after.TryGetValue(entry.Key, out Size size) || size != entry.Value)
				{
					return false;
				}
			}

			return true;
		}

		private bool IsSettingsWindowShowing => this.View.Visible && !this.View.IsCurrentlyMinimized;

		private void OnViewShown()
		{
			if (this._uiSettingsStale && this.IsSettingsWindowShowing)
			{
				this.PushDeferredConfigurationToUi();
			}

			this.ShowStartPage();

			// The first run's setup wizard (MainFormPresenter.Wizard.cs); it checks for itself that the window is up
			this.OpenSetupWizardOnFirstRun();
		}

		private void PushDeferredConfigurationToUi()
		{
			this._uiSettingsStale = false;
			this.LoadApplicationSettings(loadFile: false);
			this.View.RefreshZoomSettings();
			this.RefreshProfilesView();
		}

		// A profile hotkey: switches like Activate. A failure is told by a notice from the tray icon, never a dialog, since
		// the player is in EVE. When Focus Assist / Do Not Disturb hides toasts, the active preview's border flashes.
		// After the hotkey's message has been handled: the switch registers the profile hotkeys anew.
		private void OnProfileHotkeyPressed(string profileName)
		{
			this._uiThread.Post(async () =>
			{
				if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}

				// The setup wizard or a dialog is open over the settings window, editing the active profile: no switch under it
				if (this._wizardOpen || this.View.ModalWindowOpen)
				{
					return;
				}

				string leaving = this._configurationStorage.ActiveProfileName;
				if (!this.SaveAndSwitchProfile(profileName, false, out bool unsavedLeft, "hotkey"))
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", profileName));
					this.FlashActiveClient();
					return;
				}

				if (unsavedLeft)
				{
					// The switch is made (the player is in EVE and asked for it), but what the profile left hadn't saved is gone: told
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("SwitchUnsavedLost",
						"Switched to profile \"{0}\". The changes of profile \"{1}\" could not be saved (is its file read-only?) and are lost.", profileName, leaving));
					this.FlashActiveClient();
				}

				if (this.IsSettingsWindowShowing)
				{
					this.RefreshProfilesView();
				}

				await this.ApplyConfigurationToUi();
				if (!this.IsSettingsWindowShowing)
				{
					this._uiSettingsStale = true;
				}
			});
		}

		private async void ActivateProfile(string name)
		{
			if (string.IsNullOrEmpty(name)
				|| string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			if (!this.SaveAndSwitchProfile(name, true, out bool unsavedLeft))
			{
				if (unsavedLeft)
				{
					this.View.ShowProfilesMessage(ProfilesMessage.NotActivatedUnsaved, name, this._configurationStorage.ActiveProfileName);
				}
				else
				{
					this.View.ShowProfilesMessage(ProfilesMessage.NotActivated, name);
				}

				this.RefreshProfilesView();
				return;
			}

			this.RefreshProfilesView();

			await this.ApplyConfigurationToUi();
		}

		// Saves what the active profile hasn't saved yet, then switches, without asking: every edit in the window is saved
		// at once, so what's left is what EVE-O tracks by itself (the clients' window positions with layout tracking on, a
		// thumbnail just dragged), which it would save at its next save or at exit anyway. Discarding it would lose it,
		// and a question about it would ask about something the player didn't edit. Nothing is written when nothing changed,
		// or over an edit of the file that isn't applied (still waiting for quiet, or unreadable): the edit wins
		private bool SaveAndSwitchProfile(string name)
		{
			return this.SaveAndSwitchProfile(name, true, out _);
		}

		// unsavedLeft: the save of the profile that is left failed (its file is read-only, locked, or the disk is full) and what it
		// hadn't saved is still only in memory. refuseWhenUnsaved (the window and the wizard): the switch is not made then, since it
		// would replace those settings; the caller tells the player why. Without it (a profile hotkey, pressed while the player is in
		// EVE) the switch is made and the caller tells what was lost. Not counted: a profile that was unreadable at start (Save returns
		// early on purpose, or nobody could switch away from a broken profile) and an edit of the file that isn't applied yet (the
		// edit wins). source ("window" or "hotkey") and the outcome, with the storage's own row for the cause of a failure, go to
		// the cycle log: one row per switch asked for, which only a user action starts
		private bool SaveAndSwitchProfile(string name, bool refuseWhenUnsaved, out bool unsavedLeft, string source = "window")
		{
			unsavedLeft = false;
			this.View.CommitActiveNumericUpDown();

			bool pendingSizeSave = this._sizeSaveCts != null;
			this.CancelPendingSizeSave();
			bool pendingCoalescedSave = this._coalescedSaveCts != null;
			this.CancelPendingCoalescedSave();
			bool toSave = pendingSizeSave || pendingCoalescedSave || this._configurationStorage.IsDirty();
			// A file another program holds for a moment gets a few tries before the save counts as failed
			for (int attempt = 0; toSave && attempt < 3 && this._configurationStorage.CheckProfileFile() == ProfileFileState.Unreadable; attempt++)
			{
				Thread.Sleep(150);
			}

			if (toSave && this._configurationStorage.CheckProfileFile() != ProfileFileState.Edited)
			{
				this._configurationStorage.Save();
				unsavedLeft = this._configurationStorage.IsDirty() && !this._configurationStorage.ActiveProfileUnreadableAtStart;
				if (unsavedLeft && refuseWhenUnsaved)
				{
					MainFormPresenter.LogProfileSwitch(name, source, "refused: the changes of the profile that stays could not be saved");
					return false;
				}
			}

			Size beforeSize = this._configuration.ThumbnailSize;
			Dictionary<string, Size> beforePerClientSizes = new Dictionary<string, Size>(this._configuration.PerClientThumbnailSize);
			bool switched = this._configurationStorage.SwitchProfile(name);
			if (switched)
			{
				// The failure notice is once per streak of one profile's saves
				this._saveFailureNoticed = false;
			}

			if (switched)
			{
				this.NoteSizesBefore(beforeSize, beforePerClientSizes);
			}

			MainFormPresenter.LogProfileSwitch(name, source, switched
				? (unsavedLeft ? "made, but the changes of the profile left could not be saved" : "made")
				: "not made, the cause is in the row before");
			return switched;
		}

		// The sizes before another configuration took the live one's place: UpdatePreviewSettings runs the size pass where they differ
		private void NoteSizesBefore(Size size, Dictionary<string, Size> perClientSizes)
		{
			if (!MainFormPresenter.SameSizes(perClientSizes, this._configuration.PerClientThumbnailSize))
			{
				// A preview that had a size of its own before and has none now is set to the global size by the
				// size pass only; the layout pass keeps the size it has. So the pass runs, though the global size may be the same
				this._perClientSizesSwitched = true;
			}

			if (size != this._configuration.ThumbnailSize)
			{
				this._lastConfiguredThumbnailSize = size;
			}
		}

		private static void LogProfileSwitch(string name, string source, string outcome)
		{
			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",note," + CycleLog.Quote($"profile switch to {name} by {source}: {outcome}"));
		}

		// Like ApplyConfigurationToUi, without loading the file again (the storage has applied it) and without moving,
		// restoring or activating the clients (ThumbnailApplyAllClientsLayouts): the user is editing a file, not
		// switching profiles. The thumbnails get the configured size only when the edit changed it, as after an edit of
		// the size in the window. The priority boost is refreshed by ThumbnailManager's own reaction.
		private async void ApplyReloadedConfigurationToUi()
		{
			this.CancelPendingSizeSave();
			this.CancelPendingCoalescedSave();
			if (this.IsSettingsWindowShowing)
			{
				this._uiSettingsStale = false;
				this.LoadApplicationSettings(loadFile: false);
				this.View.RefreshZoomSettings();
				// The drawn Profiles page is always there: the edited file's icon and hotkeys show on it at once
				this.RefreshProfilesView();
			}
			else
			{
				this._configurationLoads++;
				this.View.CancelCharactersEdit();
				this._profileLoads++;
				this._uiSettingsStale = true;
				this.ApplyLanguageWhileHidden();
				this.ShowFloatingButtons();
			}

			await this.UpdatePreviewSettings();

			// The edit may have given the active profile a profile hotkey's key, or freed one. ThumbnailManager registers
			// the profile's own hotkeys on the reload too, after this (it subscribed later), which changes nothing then
			await this.RefreshAllHotkeys();
		}

		// Re-applies the whole live configuration to the UI after a profile switch or a reset. The storage has applied the
		// profile already (SwitchProfile, ResetActiveProfileToDefaults): loading the files again would read the pointer
		// again, and one that couldn't be written would undo the switch without a word
		private async Task ApplyConfigurationToUi()
		{
			this.CancelPendingSizeSave();
			if (this.IsSettingsWindowShowing)
			{
				this._uiSettingsStale = false;
				this.LoadApplicationSettings(loadFile: false);
				this.View.RefreshZoomSettings();
			}
			else
			{
				this._configurationLoads++;
				this.View.CancelCharactersEdit();
				this._profileLoads++;
				this._uiSettingsStale = true;
				this.ApplyLanguageWhileHidden();
				this.ShowFloatingButtons();
			}

			await this.UpdatePreviewSettings();
			await this._mediator.Publish(new Mediator.Messages.ThumbnailApplyAllClientsLayouts());
			await this.RefreshAllHotkeys();
		}

		// The tray menu draws in the language of the profile as it is now, the settings window hidden or not, after a switch and after an edit
		// of the file. The window takes it when it is shown: LoadApplicationSettings builds it again where the language differs from the one it
		// was built in (_lastLoadedLanguage), which stays as it is here
		private void ApplyLanguageWhileHidden()
		{
			string language = this._configuration.Language;
			if (!string.IsNullOrEmpty(language) && !string.Equals(language, LocalizationExtensions.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
			{
				LocalizationExtensions.SetLanguage(language);
			}
		}

		// with the settings window closed the controls stay deferred, but the floating intel and Dotlan buttons are part of the profile the
		// player plays with, so they follow a reload or a switch at once (enabled, hidden, size, place), through the same calls the
		// window-shown load ends with (ShowIntelButton, ShowDotlanButton). With the window shown, LoadApplicationSettings pushes them once
		private void ShowFloatingButtons()
		{
			this.ShowIntelButton();
			this.ShowDotlanButton();
		}

		private async Task UpdatePreviewSettings()
		{
			bool sizeChanged = this._lastConfiguredThumbnailSize != this._configuration.ThumbnailSize || this._perClientSizesSwitched;
			this._perClientSizesSwitched = false;
			if (sizeChanged)
			{
				this._lastConfiguredThumbnailSize = this._configuration.ThumbnailSize;
				await this._mediator.Publish(new Mediator.Messages.ThumbnailConfiguredSizeUpdated());
			}

			await this._mediator.Publish(new Mediator.Messages.ThumbnailFrameSettingsUpdated());
			await this._mediator.Publish(new Mediator.Messages.ThumbnailCycleGroupIndicatorUpdated());
		}
	}
}
