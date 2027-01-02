using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// The setup wizard's found screen (W6, W7), its Finish with the storage's answers (W34) and its messages, each over the wizard in its
	// language with its approved rows: the storage messages titled as Step 7's storage card (wizard-17, wizard-20), the found ones by
	// their own titles (wizard-2, wizard-3), the overwrite question by its own (wizard-18)
	public partial class MainForm
	{
		// The storage messages' title (Step 7's card title "Storing your preferences") and every message's OK
		private const string StorageTitleRow = "5777a433a7";
		private const string WizardOkRow = "9ce3bd4224";

		// Finish: the settings moved next to EVE-BridgeView.exe ({0}: the folder); a file not copied
		private const string PortableDoneRow = "fae0b0d644";
		private const string CopyFailedRow = "d82464d59a";

		// The exe folder holds profiles already: the question's title, its message for one profile ({0}: its name, Default as its row) or
		// several ({0}: how many, the names listed, then the line after the list), and its Overwrite (its Cancel is CancelRow, the dialogs'
		// own: MainForm.CharactersDialogs.cs)
		private const string OverwriteTitleRow = "392ad55c74";
		private const string OneProfileRow = "512d72598d";
		private const string DefaultProfileRow = "808d7dca8a";
		private const string SeveralProfilesRow = "43a1b31332";
		private const string AfterListRow = "1a34282b25";
		private const string OverwriteRow = "0625c54e03";

		// The exe folder can't be written ({0}: the folder), its Use AppData and Back
		private const string NotWritableRow = "d49444418e";
		private const string UseAppDataRow = "909db85470";
		private const string BackRow = "b52b36b726";

		// The found settings not loaded, not all deleted: each message's title and text
		private const string NotLoadedTitleRow = "09f909400c";
		private const string NotLoadedRow = "499b0d71f2";
		private const string NotDeletedTitleRow = "82a70ce7d3";
		private const string NotDeletedRow = "09df26fa67";

		private const string DefaultProfileName = "Default";

		/// <summary>Test seam: answers a message or question of the wizard in place of showing it (null: shown over the wizard).</summary>
		internal Func<DialogWindow, DialogResult> WizardMessageRun { get; set; }

		public void ShowWizardFoundNotLoaded()
		{
			this.ShowWizardMessage(NotLoadedTitleRow, SetupPage.Plain(NotLoadedRow, this.WizardLanguage));
		}

		public void ShowWizardFoundNotDeleted()
		{
			this.ShowWizardMessage(NotDeletedTitleRow, SetupPage.Plain(NotDeletedRow, this.WizardLanguage));
		}

		private string WizardLanguage => this._wizard?.Canvas.Language ?? LocalizationExtensions.CurrentLanguage;

		// The found screen (W6): the version and folder found; Use these settings ends the wizard on the settings found, Keep them and Delete
		// them (after its drawn question: W7) go on to Step 1; Close and the close decide nothing (SetupWizardWindow)
		private void BindWizardFound(SetupWizardFoundPage page)
		{
			page.ShowFound(this._wizardState.FoundAppVersion, this._wizardState.FoundPath);
			page.UseClicked = () => this.RunAfterClick(() =>
			{
				if (this.WizardFoundUseRequested?.Invoke() ?? false)
				{
					this._wizard?.Dialog.Close();
				}
			});
			page.KeepClicked = () => this.RunAfterClick(() =>
			{
				if (this.WizardFoundKeepRequested?.Invoke() ?? false)
				{
					this._wizard?.ShowStep(SetupWizardWindow.Step.Welcome);
				}
			});
			page.DeleteClicked = () => this.RunAfterClick(() =>
			{
				if (this.AskDeleteFound() && (this.WizardFoundDeleteRequested?.Invoke() ?? false))
				{
					this._wizard?.ShowStep(SetupWizardWindow.Step.Welcome);
				}
			});
		}

		// W7: the drawn Delete existing settings? question
		private bool AskDeleteFound()
		{
			DialogFromData question = DialogFromData.Question(SetupWizardFoundPage.Data.View(SetupWizardFoundPage.DeleteQuestionView), this.WizardLanguage,
				null, SetupWizardFoundPage.DeleteQuestionWindow);
			using (question.Dialog)
			{
				return this.RunWizardMessage(question.Dialog) == DialogResult.OK;
			}
		}

		// Finish (W34): where Step 7's box is ticked the settings go next to EVE-BridgeView.exe, and the wizard says what came of it. It ends
		// once that is done, or the player kept AppData; the profiles already in the folder are replaced only after the question's Overwrite
		private void FinishWizard()
		{
			bool replace = false;
			while (this._wizard != null)
			{
				(WizardPortableOutcome outcome, IReadOnlyList<string> profiles) = this.WizardFinishRequested?.Invoke(replace) ?? (WizardPortableOutcome.Done, null);
				string language = this.WizardLanguage;
				string folder = this._wizardState.ExeFolder ?? string.Empty;
				switch (outcome)
				{
					case WizardPortableOutcome.HasProfiles:
						if (!this.AskOverwriteProfiles(profiles ?? Array.Empty<string>()))
						{
							return;
						}

						replace = true;
						continue;
					case WizardPortableOutcome.CopyFailed:
						this.ShowWizardMessage(StorageTitleRow, SetupPage.Plain(CopyFailedRow, language));
						return;
					case WizardPortableOutcome.NotWritable:
						if (!this.AskWizard(StorageTitleRow, SetupPage.Plain(NotWritableRow, language, folder), UseAppDataRow, BackRow))
						{
							return;
						}

						// Use AppData: the settings stay where they are
						this._wizardPortable = false;
						this.WizardPortableChosen?.Invoke(false);
						break;
					default:
						if (this._wizardPortable)
						{
							this.ShowWizardMessage(StorageTitleRow, SetupPage.Plain(PortableDoneRow, language, folder));
						}

						break;
				}

				this._wizard?.Dialog.Close();
				return;
			}
		}

		// The exe folder's profiles named in the question: one by its name (Default as its row), several counted and listed
		private bool AskOverwriteProfiles(IReadOnlyList<string> profiles)
		{
			string language = this.WizardLanguage;
			IEnumerable<string> names = profiles.Select(name => string.Equals(name, DefaultProfileName, StringComparison.OrdinalIgnoreCase)
				? SetupPage.Plain(DefaultProfileRow, language) : name);
			string message = profiles.Count == 1
				? SetupPage.Plain(OneProfileRow, language, names.First())
				: string.Join(Environment.NewLine, new[] { SetupPage.Plain(SeveralProfilesRow, language, profiles.Count.ToString(CultureInfo.GetCultureInfo(language))) }
					.Concat(names).Concat(new[] { SetupPage.Plain(AfterListRow, language) }));
			// the drawn critical question's shape (its warning square and red confirm), as Delete the logs asks it
			DialogFromData question = DialogFromData.CriticalQuestion(MainForm.SetupWizardStatesData.View(DeleteQuestionView), language,
				SetupPage.Plain(OverwriteTitleRow, language), message, SetupPage.Plain(OverwriteRow, language), SetupPage.Plain(CancelRow, language),
				SetupWizardStatesRecord + "/" + DeleteQuestionView);
			using (question.Dialog)
			{
				return this.RunWizardMessage(question.Dialog) == DialogResult.OK;
			}
		}

		private void ShowWizardMessage(string titleRow, string text)
		{
			string language = this.WizardLanguage;
			this.RunWizardMessage(EngineMessages.BuildMessage(SetupPage.Plain(titleRow, language), text, SetupPage.Plain(WizardOkRow, language), Windowless.IconName.MenuSetup));
		}

		private bool AskWizard(string titleRow, string text, string yesRow, string noRow)
		{
			string language = this.WizardLanguage;
			return this.RunWizardMessage(EngineMessages.BuildQuestion(SetupPage.Plain(titleRow, language), text, SetupPage.Plain(yesRow, language),
				SetupPage.Plain(noRow, language), false, Windowless.IconName.MenuSetup)) == DialogResult.Yes;
		}

		// A message or question over the wizard (over the window while none is open), disposed after
		private DialogResult RunWizardMessage(DialogWindow dialog)
		{
			if (this.WizardMessageRun != null)
			{
				using (dialog)
				{
					return this.WizardMessageRun(dialog);
				}
			}

			return EngineMessages.Show(dialog, (IWin32Window)this._wizard?.Dialog ?? this);
		}
	}
}
