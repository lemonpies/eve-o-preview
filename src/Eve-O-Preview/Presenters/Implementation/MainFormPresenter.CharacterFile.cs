using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.Mediator.Messages;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// Add character's Import from config file (A4): a configuration file read for its characters, the titles its per-client settings hold,
	// each with what the file keeps for it and whether it is on the page. Bring in puts the ticked titles on the page; with "Also import
	// saved labels, hotkeys and per-character settings" ticked their settings in the file come too, after the overwrite question for the ones
	// already on the page (O1). The dialog stays open (A6): the rows brought in show "on the page" at the next read
	public partial class MainFormPresenter
	{
		// The per-client settings the tab lists and brings in: every one of the profile's but the cycle groups' (their own import brings
		// groups in), the cycle exclusions, the login-screen preset and the client window places
		private static readonly HashSet<string> NotFromCharacterFile = new HashSet<string>(StringComparer.Ordinal)
			{ "CycleGroups", "CycleGroupExclusions", "LoginScreenCharacters", "ClientLayout" };

		// The file read last and its configuration, which Bring in takes the settings from
		private string _characterFilePath;
		private ThumbnailConfiguration _characterFile;

		private void InitCharacterFile()
		{
			this.View.CharacterFileChosen = this.UserEdit<string>(this.ReadCharacterFile);
			this.View.CharacterFileBringInRequested = this.UserEdit<IReadOnlyList<string>, bool>(this.BringInCharacterFile);
		}

		private void ReadCharacterFile(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return;
			}

			ThumbnailConfiguration file = ProfileImportReader.ReadPerClient(path, out string refusalReason, out int refusalLine);
			if (file == null)
			{
				ProfileImportLog.WriteRefusal(path, refusalReason);
				this._characterFile = null;
				this._characterFilePath = null;
				this.View.ShowCharacterFile(path, Array.Empty<CharacterFileEntry>());
				this.View.ShowCharacterFileUnreadable(refusalLine > 0 ? refusalLine : (int?)null);
				return;
			}

			this._characterFile = file;
			this._characterFilePath = path;
			this.ShowCharacterFileRows();
		}

		// The file's characters as the tab lists them, in the order the file names them first
		private void ShowCharacterFileRows()
		{
			ThumbnailConfiguration file = this._characterFile;
			if (file == null)
			{
				return;
			}

			HashSet<string> onPage = new HashSet<string>(this.CurrentCharacterTitlesOrder(), StringComparer.Ordinal);
			List<ThumbnailConfiguration.ClientSettingEntry> settings = MainFormPresenter.CharacterFileSettings(file);
			List<string> titles = settings.SelectMany(setting => setting.Keys())
				.Where(title => KnownCharacters.KindOf(title) == KnownCharacterKind.Character)
				.Distinct(StringComparer.Ordinal).ToList();
			this.View.ShowCharacterFile(this._characterFilePath, titles.Select(title => new CharacterFileEntry(title,
				settings.Where(setting => setting.Has(title)).Select(setting => setting.Name).ToList(), file.GetClientHotkey(title), onPage.Contains(title))).ToList());
		}

		private static List<ThumbnailConfiguration.ClientSettingEntry> CharacterFileSettings(ThumbnailConfiguration configuration)
		{
			return configuration.GetAllClientSettings().Where(setting => !MainFormPresenter.NotFromCharacterFile.Contains(setting.Name)).ToList();
		}

		private async void BringInCharacterFile(IReadOnlyList<string> titles, bool alsoSettings)
		{
			ThumbnailConfiguration file = this._characterFile;
			if ((file == null) || (titles == null) || (titles.Count == 0))
			{
				return;
			}

			HashSet<string> onPage = new HashSet<string>(this.CurrentCharacterTitlesOrder(), StringComparer.Ordinal);
			if (alsoSettings)
			{
				List<string> overwritten = titles.Where(onPage.Contains).ToList();
				if ((overwritten.Count > 0) && !this.View.PromptOverwriteCharacters(overwritten))
				{
					return;
				}
			}

			List<string> added = this.AddedCharacterTitles();
			foreach (string title in titles.Where(title => !onPage.Contains(title) && !added.Contains(title, StringComparer.Ordinal)))
			{
				added.Add(title);
			}

			if (alsoSettings)
			{
				this.TakeCharacterFileSettings(file, titles);
				await this.RefreshAllHotkeys();
			}

			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.View.ShowCharactersImported(titles.Count, titles[0]);
			this.PushCharactersToView();
			this.ShowCharacterFileRows();
		}

		// The file's settings of each title replace the profile's: the title's entries of those settings go, and every entry the file has for it
		// is written (ThumbnailConfiguration.TakeClientSettings), so the character is as the file keeps it. A title's own preview layout stays
		// unless the file has one. All titles are removed before any is written: one title's places lie in another's layout
		private void TakeCharacterFileSettings(ThumbnailConfiguration file, IReadOnlyList<string> titles)
		{
			if (!(this._configuration is ThumbnailConfiguration profile))
			{
				return;
			}

			foreach (string title in titles)
			{
				profile.RemoveForTake(MainFormPresenter.CharacterFileSettings(profile), title);
			}

			foreach (string title in titles)
			{
				profile.TakeClientSettings(file, title);
				this.Previews()?.ForgetCachedThumbnailLocations(title);
			}
		}
	}
}
