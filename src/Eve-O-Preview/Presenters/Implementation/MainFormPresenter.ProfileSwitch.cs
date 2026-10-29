using System;
using System.Drawing;
using System.Threading.Tasks;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		private bool _uiSettingsStale;
		private string _lastLoadedLanguage;
		private Size _lastConfiguredThumbnailSize;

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
			this._dispatcher.BeginInvoke(new Action(async () =>
			{
				if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}

				if (!this.SaveAndSwitchProfile(profileName))
				{
					this.View.ShowNotice(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", profileName));
					this.FlashActiveClient();
					return;
				}

				await this.ApplyConfigurationToUi();
				if (this.IsSettingsWindowShowing)
				{
					if (string.Equals(profileName, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
					{
						this.RefreshProfilesView();
					}
				}
				else
				{
					this._uiSettingsStale = true;
				}
			}));
		}

		private async void ActivateProfile(string name)
		{
			if (string.IsNullOrEmpty(name)
				|| string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			if (!this.SaveAndSwitchProfile(name))
			{
				this.View.ShowMessage(MainFormPresenter.ProfileHotkeyText("SwitchFailed", "Could not switch to profile \"{0}\".", name));
				this.RefreshProfilesView();
				return;
			}

			await this.ApplyConfigurationToUi();
			if (string.Equals(name, this._configurationStorage.ActiveProfileName, StringComparison.OrdinalIgnoreCase))
			{
				this.RefreshProfilesView();
			}
		}

		// Saves what the active profile hasn't saved yet, then switches, without asking: every edit in the window is saved
		// at once, so what's left is what EVE-O tracks by itself (the clients' window positions with layout tracking on, a
		// thumbnail just dragged), which it would save at its next save or at exit anyway. Discarding it would lose it,
		// and a question about it would ask about something the player didn't edit. Nothing is written when nothing changed,
		// or over an edit of the file that isn't applied (still waiting for quiet, or unreadable): the edit wins
		private bool SaveAndSwitchProfile(string name)
		{
			this.View.CommitActiveNumericUpDown();

			bool pendingSizeSave = this._sizeSaveCts != null;
			this.CancelPendingSizeSave();
			bool pendingCoalescedSave = this._coalescedSaveCts != null;
			this.CancelPendingCoalescedSave();
			if ((pendingSizeSave || pendingCoalescedSave || this._configurationStorage.IsDirty()) && !this._configurationStorage.HasUnappliedEdit())
			{
				this._configurationStorage.Save();
			}

			Size beforeSize = this._configuration.ThumbnailSize;
			bool switched = this._configurationStorage.SwitchProfile(name);
			if (switched && (beforeSize != this._configuration.ThumbnailSize))
			{
				this._lastConfiguredThumbnailSize = beforeSize;
			}

			return switched;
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
			}
			else
			{
				this._configurationLoads++;
				this.View.CancelCharactersEdit();
				this._profileLoads++;
				this._uiSettingsStale = true;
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
			}

			await this.UpdatePreviewSettings();
			await this._mediator.Publish(new Mediator.Messages.ThumbnailApplyAllClientsLayouts());
			await this.RefreshAllHotkeys();
		}

		private async Task UpdatePreviewSettings()
		{
			bool sizeChanged = this._lastConfiguredThumbnailSize != this._configuration.ThumbnailSize;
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
