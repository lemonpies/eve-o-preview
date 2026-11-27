using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using EveOPreview.View;

namespace EveOPreview.Presenters
{
	// The Characters page (settings GUI plan 4): one row per title EVE-O knows (KnownCharacters: the open clients, every
	// title a per-client setting holds, the launcher's names), with the daily columns. The rows are pushed whole whenever
	// what they show may have changed: a client appears or closes (AddThumbnails, RemoveThumbnails), the configuration is
	// loaded or reloaded, the cycle groups change (PushCycleGroupsToView), or an edit of this page was saved.
	// Each setting writes the profile the way the control it replaces did (plan 4.2, 4.6), whether a column of the grid or, by
	// design, a control of the Settings column (Show name, Label, Hide preview, Never minimize):
	// - Hide preview: ToggleThumbnail + SaveConfiguration, as the Active Clients tab's tick (UpdateThumbnailState); the
	//   previews read it at their next refresh (ThumbnailManager.RefreshThumbnails: IsThumbnailDisabled)
	// - Hotkey: SaveClientHotkey (MainFormPresenter.cs), as the Hotkeys tab's per-client row
	// - a cycle group: SaveCycleGroupMembership (MainFormPresenter.CycleGroups.cs), as the group editor's tick
	// - Show name and Label (PerClientHideName, PerClientLabels) and Never auto-minimize: they save as a hand edit of the file is
	//   applied (the previews' names and labels are set again through ThumbnailFrameSettingsUpdated)
	public partial class MainFormPresenter
	{
		// Rows added with "+ Add character…" in this session, per profile: titles no setting of that profile holds yet, listed
		// until one does
		private readonly Dictionary<string, List<string>> _addedCharacterTitles = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

		// The added titles of the active profile
		private List<string> AddedCharacterTitles()
		{
			string profile = this._configurationStorage.ActiveProfileName ?? string.Empty;
			if (!this._addedCharacterTitles.TryGetValue(profile, out List<string> titles))
			{
				titles = new List<string>();
				this._addedCharacterTitles[profile] = titles;
			}

			return titles;
		}

		private void InitCharacters()
		{
			this.View.ThumbnailStateChanged = this.UserEdit<string, bool>(this.UpdateThumbnailState);
			this.View.CharacterShowNameChanged = this.UserEdit<string, bool>(this.SaveCharacterShowName);
			this.View.CharacterLabelChanged = this.UserEdit<string, string>(this.SaveCharacterLabel);
			this.View.CharacterNeverAutoMinimizeChanged = this.UserEdit<string, bool>(this.SaveNeverAutoMinimize);
			this.View.CharacterAddRequested = this.UserEdit<string>(this.AddCharacterRow);
			this.View.ApplicationAddRequested = this.UserEdit(this.AddApplication);
			// A window dragged from the Other programs tab is made an entry first (MainFormPresenter.CharactersOpenWindows.cs)
			this.View.CycleGroupMembersAddRequested = this.UserEdit<int, List<string>>(this.AddCycleGroupMembersFromPicker);
			// New group, and a drop of characters on it: the one question, then the group with them in it
			this.View.CycleGroupCreateRequested = this.UserEdit<List<string>>(this.CreateCycleGroupFromPicker);
			// Import cycle groups: the file's groups only, beside the ones there are (MainFormPresenter.CharactersImportCycleGroups.cs)
			this.InitImportCycleGroups();
			this.View.CharacterCycleGroupsSet = this.UserEdit<string, List<int>>(this.SetCharacterCycleGroups);
			this.View.CharacterCycleGroupPositionChanged = this.UserEdit<int, string, int>(this.SetCycleGroupMemberPosition);
			// A row dragged on the Available characters tab, or Alt+Up and Alt+Down there
			this.View.CharacterOrderMoveRequested = this.UserEdit<string, int>(this.MoveCharacterOrder);
			this.View.CharactersGroupsViewChanged = this.UserEdit<bool>(this.SaveCharactersGroupsView);
			this.View.CycleGroupMoveRequested = this.UserEdit<int, int>(this.MoveCycleGroup);
			this.View.CharactersRefreshRequested = this.UserEdit(this.PushCharactersToView);
			this.InitCharacterDetails();
			this.InitOpenWindows();
		}

		private List<string> OpenClientTitles()
		{
			lock (this._openClients)
			{
				return this._openClients.ToList();
			}
		}

		// The rows: ordered characters first, then un-ordered (open clients first, other titles, by label)
		private void PushCharactersToView()
		{
			using IDisposable push = this.PushingToView();

			List<string> open = this.OpenClientTitles();
			IReadOnlyList<KnownCharacter> known = (this._configuration is ThumbnailConfiguration profile)
				? KnownCharacters.List(profile, this._configurationStorage.AppSettings, open)
				: KnownCharacters.List(open, null, null, null);

			HashSet<string> listed = new HashSet<string>(known.Select(character => character.Title), StringComparer.Ordinal);
			List<string> added = this.AddedCharacterTitles();
			added.RemoveAll(listed.Contains);
			List<KnownCharacter> all = known.ToList();
			all.AddRange(added.Select(title => new KnownCharacter(title, false, false)));

			List<CycleGroupConfiguration> groups = this.CycleGroups;
			List<CharacterRow> rows = all.Select(character => this.CharacterRowOf(character, groups, added.Contains(character.Title, StringComparer.Ordinal))).ToList();
			rows = this.OrderCharacterRows(rows);

			// The tab the player chose last goes first: SetCharacters shows the rows on it
			this.View.CharactersGroupsView = this._configurationStorage.AppSettings.CharactersGroupsView;
			this.PushCycleGroupHeadersToView();
			this.View.SetCharacters(rows, groups.Select(group => group.Name).ToList());
			// The Other programs tab's ticks follow the entries the rows were just made from (an entry made or removed elsewhere)
			this.PublishOpenWindows();
		}

		// The player picked the Cycle groups or the Available characters tab: remembered in the app settings, for every profile and every start
		private void SaveCharactersGroupsView(bool groups)
		{
			this._configurationStorage.AppSettings.CharactersGroupsView = groups;
			this._configurationStorage.SaveAppSettings();
		}

		private List<string> CurrentCharacterTitlesOrder()
		{
			List<string> open = this.OpenClientTitles();
			IReadOnlyList<KnownCharacter> known = (this._configuration is ThumbnailConfiguration profile)
				? KnownCharacters.List(profile, this._configurationStorage.AppSettings, open)
				: KnownCharacters.List(open, null, null, null);

			HashSet<string> listed = new HashSet<string>(known.Select(character => character.Title), StringComparer.Ordinal);
			List<string> added = this.AddedCharacterTitles();
			added.RemoveAll(listed.Contains);
			List<KnownCharacter> all = known.ToList();
			all.AddRange(added.Select(title => new KnownCharacter(title, false, false)));

			List<CycleGroupConfiguration> groups = this.CycleGroups;
			List<CharacterRow> rows = all.Select(character => this.CharacterRowOf(character, groups, added.Contains(character.Title, StringComparer.Ordinal))).ToList();

			return this.OrderCharacterRows(rows).Select(r => r.Title).ToList();
		}

		private List<CharacterRow> OrderCharacterRows(List<CharacterRow> rows)
		{
			Dictionary<string, int> orderMap = new Dictionary<string, int>(StringComparer.Ordinal);
			if (this._configuration.CharacterOrder != null)
			{
				for (int i = 0; i < this._configuration.CharacterOrder.Count; i++)
				{
					string title = this._configuration.CharacterOrder[i];
					if (title != null && !orderMap.ContainsKey(title))
					{
						orderMap[title] = i;
					}
				}
			}

			return rows
				.OrderBy(row => orderMap.TryGetValue(row.Title, out int idx) ? 0 : 1)
				.ThenBy(row => orderMap.TryGetValue(row.Title, out int idx) ? idx : 0)
				.ThenBy(row => row.IsOpen ? 0 : 1)
				.ThenBy(row => row.Label, StringComparer.CurrentCultureIgnoreCase)
				.ToList();
		}

		private async void MoveCharacterOrder(string title, int offset)
		{
			if (string.IsNullOrEmpty(title) || offset == 0)
			{
				return;
			}

			List<string> currentOrder = this.CurrentCharacterTitlesOrder();
			int index = currentOrder.IndexOf(title);
			if (index < 0)
			{
				return;
			}

			int targetIndex = index + offset;
			if (targetIndex < 0 || targetIndex >= currentOrder.Count)
			{
				return;
			}

			string item = currentOrder[index];
			currentOrder.RemoveAt(index);
			currentOrder.Insert(targetIndex, item);

			this._configuration.CharacterOrder = currentOrder;
			await this._mediator.Send(new SaveConfiguration());
			this.PushCharactersToView();
		}

		private CharacterRow CharacterRowOf(KnownCharacter character, List<CycleGroupConfiguration> groups, bool added)
		{
			string title = character.Title;
			string clientLabel = this._configuration.GetClientLabel(title);
			int[] positions = groups.Select(group => MainFormPresenter.CyclePositionOf(group, title)).ToArray();

			CharacterRow row = new CharacterRow(title, this.ClientLabelOf(title), character.Kind, character.IsOpen, character.HasSettings,
				clientLabel, this._configuration.GetClientHotkey(title), this._configuration.IsThumbnailDisabled(title), this._configuration.IsPriorityClient(title), positions,
				this.DetailsOf(title, this.CanForgetTitle(title, character.IsOpen, character.HasSettings, added)), this._configuration.IsClientNameShown(title));
			// The login-screen preset lists character names; the launcher route compares them as written, in any case
			// (LauncherIdentityStore.SameName), so a padded name is not a match
			string name = KnownCharacters.NameOfTitle(title);
			row.IsLoginScreenCharacter = (name != null) && (this._configuration.LoginScreenCharacters ?? new List<string>())
				.Any(listed => string.Equals(listed, name, StringComparison.OrdinalIgnoreCase));
			return row;
		}

		// A member's position in the group's cycle order as typed, gaps kept (CycleGroupPositions.Shown); 0 for a non-member
		private static int CyclePositionOf(CycleGroupConfiguration group, string title)
		{
			return CycleGroupPositions.Shown(group?.ClientsOrder, title);
		}

		// The Show name box (PerClientHideName: an entry of true hides the name, no entry shows it). A hand edit reaches the open
		// previews through the reload of the profile file (ApplyReloadedConfigurationToUi, UpdatePreviewSettings:
		// ThumbnailFrameSettingsUpdated has ThumbnailManager.UpdateThumbnailFrames set every preview's label again); an edit
		// here takes the same route
		private async void SaveCharacterShowName(string title, bool showName)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, bool> hidden = this._configuration.PerClientHideName ??= new Dictionary<string, bool>();
			if (showName)
			{
				hidden.Remove(title);
			}
			else
			{
				hidden[title] = true;
			}

			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.PushCharactersToView();
		}

		// The Label column (PerClientLabels; empty removes the entry), saved and shown on the previews the same way
		private async void SaveCharacterLabel(string title, string label)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			Dictionary<string, string> labels = this._configuration.PerClientLabels ??= new Dictionary<string, string>();
			string trimmed = (label ?? string.Empty).Trim();
			if (trimmed.Length == 0)
			{
				labels.Remove(title);
			}
			else
			{
				labels[title] = trimmed;
			}

			await this._mediator.Send(new SaveConfiguration());
			await this._mediator.Publish(new ThumbnailFrameSettingsUpdated());
			this.PushCharactersToView();
		}

		// The Never minimize box (PriorityClients). The switching core asks IsPriorityClient when it minimizes, so the
		// saved list is read at the next switch, as after a hand edit of the file
		private async void SaveNeverAutoMinimize(string title, bool neverAutoMinimize)
		{
			if (string.IsNullOrEmpty(title))
			{
				return;
			}

			this._configuration.SetPriorityClient(title, neverAutoMinimize);
			await this._mediator.Send(new SaveConfiguration());
			this.PushCharactersToView();
		}

		// Application… of "+ Add…" (GUI G7 step 1): the Other programs page's "Add program…" and "New entry from window…" in one go
		// (the page itself went with step 3), through their checks (ProgramNameOrNull, ProgramNameIsEntryName, EntryNameProblemText,
		// AddEntryFromChoice). First the program, picked from the running ones or typed; then its entry: from one of its open windows
		// (one look at its windows), or, with none open, by a name and the text its title contains. A program new to the list shows
		// only its windows with an entry, as "Add program…" added it. EVE's own program is refused: its clients are the character rows
		private async void AddApplication()
		{
			int loads = this._profileLoads;
			IReadOnlyList<string> running = this._processMonitor.GetProgramsWithWindows();
			string typed = this.View.PromptAddApplication(running);
			if (string.IsNullOrWhiteSpace(typed) || (loads != this._profileLoads))
			{
				return;
			}

			string program = this.ProgramNameOrNull(typed, running);
			if (program == null)
			{
				return;
			}

			if (MainFormPresenter.IsEveProgram(program))
			{
				const string english = "\"{0}\" is EVE's own program: its clients are listed here as characters already.";
				this.View.ShowMessage(LocalizationExtensions.Format(LocalizationExtensions.GetString("MainForm.ContentTabControl.CharactersTabPage.AddApplicationIsEve", english), english, program));
				return;
			}

			string listed = this._configuration.GetExecutablesToPreview().FirstOrDefault(name => string.Equals(name, program, StringComparison.OrdinalIgnoreCase));
			if ((listed == null) && this.ProgramNameIsEntryName(program))
			{
				return;
			}

			// A program new to the list: an entry can't have its name either
			string newProgram = (listed == null) ? program : null;
			program = listed ?? program;
			List<OtherProgramWindow> windows = this.ProgramWindowsForEntry(program);
			NewEntryChoice choice = (windows.Count > 0)
				? this.View.PromptNewEntryFromWindow(program, windows,
					title => this.FreeEntryName(WindowIdentity.SuggestMatch(title), newProgram),
					name => this.EntryNameProblemText(name, null, newProgram))
				: this.View.PromptApplicationEntry(program, this.FreeEntryName(null, newProgram), name => this.EntryNameProblemText(name, null, newProgram));
			if ((choice == null) || (loads != this._profileLoads) || (this.EntryNameProblemText(choice.Name, null, newProgram) != null))
			{
				return;
			}

			if (!this.AddEntryFromChoice(program, newProgram != null, choice, loads, out bool moved))
			{
				return;
			}

			// The new entry's row, selected
			this.View.SelectCharacterOnNextPush(choice.Name);
			await this.SaveOtherPrograms(moved, true);
		}

		// "+ Add character…": a row for an alt that hasn't logged in yet, so its hotkey and groups can be set first. The row
		// is kept in this session until a setting holds the title (then the settings list it)
		private void AddCharacterRow(string name)
		{
			string trimmed = (name ?? string.Empty).Trim();
			if (trimmed.Length == 0)
			{
				return;
			}

			string title = KnownCharacters.TitleOfName(trimmed);
			List<string> added = this.AddedCharacterTitles();
			if (!added.Contains(title, StringComparer.Ordinal))
			{
				added.Add(title);
			}

			this.PushCharactersToView();
			this.CheckFirstOpenCycleGroupSetup();
		}

		internal async void CheckFirstOpenCycleGroupSetup()
		{
			if (this._wizardOpen)
			{
				return;
			}

			if (this._configuration.CycleGroupSetupOffered || (this.CycleGroups != null && this.CycleGroups.Count > 0))
			{
				return;
			}

			List<string> titles = this.CurrentCharacterTitlesOrder();
			if (titles == null || titles.Count == 0)
			{
				return;
			}

			// A profile switch or reload while the prompt is up: the titles are the old profile's, and the answer is not for the
			// profile now loaded (it is asked again when its own Characters page opens)
			int loads = this._profileLoads;
			string groupName = this.View.PromptCycleGroupSetup();
			if (loads != this._profileLoads)
			{
				return;
			}

			this._configuration.CycleGroupSetupOffered = true;
			this._configurationStorage.Save();

			if (string.IsNullOrWhiteSpace(groupName))
			{
				return;
			}

			string name = groupName.Trim();
			if (this.CycleGroupNameInUse(name, -1))
			{
				this.View.ShowMessage(MainFormPresenter.CycleGroupNameInUseText(name));
				return;
			}

			// the keys are asked right after the name, as for every group the player adds
			CycleGroupKeysChoice choice = this.AskNewCycleGroupKeys(name);
			if (loads != this._profileLoads)
			{
				return;
			}

			CycleGroupConfiguration group = new CycleGroupConfiguration { Name = name };
			for (int i = 0; i < titles.Count; i++)
			{
				group.ClientsOrder[titles[i]] = i + 1;
			}

			this.CycleGroups.Add(group);
			(Keys Forward, Keys Backward)? given = this.SetNewCycleGroupKeys(group, choice);
			this._selectedCycleGroupIndex = this.CycleGroups.Count - 1;
			this._configurationStorage.Save();
			this.TellDefaultCycleKeys(group, given);
			await this.RefreshAllHotkeys();
			this.PushCycleGroupsToView();

			this.View.ShowCycleGroupsWindow(this._selectedCycleGroupIndex);
		}
	}
}
