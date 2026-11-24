using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Implementation.UpdateCheck;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// EVE-O says once, at start, that a newer version is out. The check starts when MainForm.Show starts EVE-O's message loop
	// (OnRunStarting, then OnStartUpdateCheckDue: after the setup wizard, on a start that opens it), asks every source at once on the
	// thread pool and never holds the start up. A newer version in hand within UpdateCheckRun.Window of that moment shows the notice;
	// otherwise nothing shows this session and the next start tries again. It looks at nothing of EVE: the five seconds are the whole
	// test. The Preferences window's update line follows every answer with no time limit, and its Check now asks again. A build for the
	// test suite never asks
	public partial class MainFormPresenter
	{
		// The sources a check asks (test seam). Null until OnRunStarting, which only MainForm.Show reaches and no test does, so a test
		// without sources of its own reaches no network, and Check now then does nothing
		internal Func<IReadOnlyList<IUpdateSource>> UpdateSourceList { get; set; }

		// The start's window (test seam: a test hands a deadline it completes itself)
		internal Func<TimeSpan, Task> UpdateDeadline { get; set; } = Task.Delay;

		// The version a file must pass to be offered: this build's
		internal Version UpdateCurrentVersion { get; set; } = typeof(MainFormPresenter).Assembly.GetName().Version;

		// EVE's process name the start tells a suite build by (test seam: a test hands a suite build's name)
		internal string UpdateEveProcessName { get; set; } = EveProcess.Name;

		// The newer version the update line's link opens; null while none is known
		private UpdateFile _updateNewest;

		// The start's check is not asked yet (RunStartUpdateCheck asks it, once)
		private bool _startUpdateCheckPending;

		private void InitUpdateCheck()
		{
			this.View.RunStarting = this.OnRunStarting;
			this.View.CheckForUpdatesChanged = this.UserEdit<bool>(this.SaveCheckForUpdates);
			this.View.WizardCheckForUpdatesChosen = this.UserEdit<bool>(this.SaveCheckForUpdates);
			this.View.UpdateCheckNowRequested = () => this.RunUpdateCheck(false);
			this.View.UpdatePageLinkActivated = () => this.OpenUpdatePage(this._updateNewest);
			using (this.PushingToView())
			{
				this.View.CheckForUpdates = this._configurationStorage.AppSettings.CheckForUpdates;
			}

			// Debug mode's card, whose reminder shares the start's moment with the notice (MainFormPresenter.Profiles.cs)
			this.WireDebugMode(this.View as IDebugModeView);
		}

		private void OnRunStarting()
		{
			// The suite's builds never reach the network and never count a debug mode start (told by EVE's process name, as
			// GameLogReader.LogsFolder tells them): a suite profile has debug mode on, and its reminder must not open during a run
			bool suiteBuild = GameLogReader.IsSuiteBuild(this.UpdateEveProcessName);

			// The debug mode reminder asks in the same first seconds as the update notice, never once play has begun. Posted, not called:
			// MainForm.Show raises RunStarting before FormActivated, whose Activate loads the profile, so it runs once Application.Run
			// pumps, on the loaded profile (called here it read the defaults, where debug mode is off, and never counted a start)
			if (!suiteBuild)
			{
				this._dispatcher.BeginInvoke(new Action(this.OnDebugModeStart));
			}

			// The intel button's window may show from now on; the profile's load, which follows, shows it when it is on
			this.StartIntelButton(suiteBuild);
			// And the Dotlan button's
			this.StartDotlanButton(suiteBuild);

			if ((this.UpdateSourceList == null) && !suiteBuild)
			{
				this.UpdateSourceList = () => HttpUpdateSource.For(Services.Implementation.UpdateCheck.UpdateSources.Addresses(this._configurationStorage.AppSettings.UpdateSource));
			}

			// The start's check is asked for once the profile has loaded (OnStartUpdateCheckDue), and only then is it known whether the setup
			// wizard opens. A suite build never has one pending, so nothing asks it, whichever sources a test hands
			if (!suiteBuild)
			{
				this._startUpdateCheckPending = true;
				this._dispatcher.BeginInvoke(new Action(this.OnStartUpdateCheckDue));
			}
		}

		// the start's check waits for the setup wizard. Posted from OnRunStarting, so it runs once Application.Run pumps, on the loaded
		// profile (as OnDebugModeStart does): only then ProfileCreatedFromDefaultsAtStart says whether this start opens the wizard. A start
		// with no wizard asks now; with one, OnSetupWizardClosed asks when it has closed
		private void OnStartUpdateCheckDue()
		{
			bool wizardDue = this._wizardOpen
				|| (this._configurationStorage.ProfileCreatedFromDefaultsAtStart && !this._configurationStorage.AppSettings.SetupWizardShown);
			if (!wizardDue)
			{
				this.RunStartUpdateCheck();
			}
		}

		// The start's one check, once per start however many wizards run in it: when it is on now, which is after the wizard has saved its
		// answer, as the check is never sent to a player who has just ticked it off
		private void RunStartUpdateCheck()
		{
			// never sent into a shutdown (a wizard open at the exit closes after the main window has gone)
			if (!this._startUpdateCheckPending || this._exitInProgress)
			{
				return;
			}

			this._startUpdateCheckPending = false;
			if (this._configurationStorage.AppSettings.CheckForUpdates)
			{
				this.RunUpdateCheck(true);
			}
		}

		// One check: at the start the notice may follow (within the window), and the update line follows every answer
		private void RunUpdateCheck(bool atStart)
		{
			IReadOnlyList<IUpdateSource> sources = this.UpdateSourceList?.Invoke();
			if (sources == null)
			{
				return;
			}

			this.View.SetUpdateStatus(UpdateStatusKind.Checking, null);
			UpdateCheckRun run = UpdateCheckRun.Start(sources);
			if (atStart)
			{
				run.Decide(this.UpdateDeadline(UpdateCheckRun.Window))
					.ContinueWith(decided => this.OnUiThread(() => this.OfferUpdate(decided.Result)), System.Threading.CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
			}

			run.WhenAllAnswered()
				.ContinueWith(answered => this.OnUiThread(() => this.ShowUpdateResult(answered.Result)), System.Threading.CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
		}

		private void OnUiThread(Action action)
		{
			if (this._dispatcher.CheckAccess())
			{
				action();
			}
			else
			{
				this._dispatcher.BeginInvoke(action);
			}
		}

		// The start's decision: the notice, when what was in hand in time names a version newer than this one and than the one skipped
		private void OfferUpdate(UpdateCheckResult result)
		{
			UpdateFile offer = result.Offer(this.UpdateCurrentVersion, this._configurationStorage.AppSettings.UpdateSkippedVersion);
			if (offer != null)
			{
				this.View.ShowUpdateNotice(offer.Name, offer.Why, choice => this.OnUpdateNoticeChosen(offer, choice));
			}
		}

		private void OnUpdateNoticeChosen(UpdateFile offer, UpdateNoticeChoice choice)
		{
			switch (choice)
			{
				case UpdateNoticeChoice.Open:
					this.OpenUpdatePage(offer);
					break;
				case UpdateNoticeChoice.Skip:
					// The only state the notice keeps: this version, and anything older, is not offered again
					this._configurationStorage.AppSettings.UpdateSkippedVersion = offer.Version.ToString();
					this.SaveAppSettingsOrWarn();
					break;
			}
		}

		// The update line, and the source field a file named for the next start
		private void ShowUpdateResult(UpdateCheckResult result)
		{
			AppSettings app = this._configurationStorage.AppSettings;
			UpdateFile newest = result.Newest;
			if ((newest != null) && (newest.Version > UpdateFile.Normalize(this.UpdateCurrentVersion)))
			{
				this._updateNewest = newest;
				this.View.SetUpdateStatus(UpdateStatusKind.Newer, newest.Name);
			}
			else
			{
				this._updateNewest = null;
				this.View.SetUpdateStatus((newest != null) ? UpdateStatusKind.Newest : UpdateStatusKind.NoAnswer, null);
			}

			string source = result.SourceToStore(app.UpdateSource);
			source = string.IsNullOrEmpty(source) ? null : source;
			if (!string.Equals(source, app.UpdateSource, StringComparison.Ordinal))
			{
				app.UpdateSource = source;
				// Quietly: a file that could not be written keeps the setting for this session, and the next answer tries again
				this._configurationStorage.SaveAppSettings();
			}
		}

		private void SaveCheckForUpdates(bool on)
		{
			using (this.PushingToView())
			{
				this.View.CheckForUpdates = on;
			}

			if (this._configurationStorage.AppSettings.CheckForUpdates != on)
			{
				this._configurationStorage.AppSettings.CheckForUpdates = on;
				this.SaveAppSettingsOrWarn();
			}
		}

		private void OpenUpdatePage(UpdateFile file)
		{
			if (file != null)
			{
				this.OpenLink(file.Url, "update page");
			}
		}
	}
}
