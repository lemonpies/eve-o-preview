using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the Cycle groups item shows the drawn page 04 (gl's page view, 04-cycle-groups-groups-list-duplicate-and-move), on a canvas of its own
	// as the Intel item shows 05: the record draws the whole window, the shell round its page. The page shows the groups as the presenter
	// pushes them (SetCycleGroups, CycleGroupHeaders, SetCharacters: the names, each group's first keys and priority, the members by their
	// places) and hands its acts on through the presenter's cycle group entry points, as the old Cycle groups window did (B62: that window
	// goes, its routes open this item). Its dialogs are the drawn New and Duplicate dialogs and the Delete question
	// (CycleGroupsPage.Dialogs.cs); a key refused at capture shows the line under its box (B39, as 01 does)
	public partial class MainForm
	{
		private Canvas _cycleGroupsCanvas;
		private SettingsShell _cycleGroupsShell;
		private CycleGroupsPage _cycleGroupsView;
		// The Cycle groups item's page holds groups older than the last push: a push while another item was shown fills it when it is shown
		// (ShowItemCanvas)
		private bool _cycleGroupsStale;
		// The selected group's first keys another program holds (forward, backward), for a page built again
		private (bool Forward, bool Backward) _cycleGroupsHeld;
		// The New cycle group question asked from the page (its New button): the drawn dialog answers it, not the old keys window
		private bool _newCycleGroupFromPage;

		/// <summary>The Cycle groups item's canvas: page 04's whole window (test seam).</summary>
		internal Canvas CycleGroupsCanvas => this._cycleGroupsCanvas;

		/// <summary>The drawn Cycle groups page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal CycleGroupsPage CycleGroupsView
		{
			get
			{
				this.EnsureShell();
				this.FillStaleCycleGroupsPage();
				return this._cycleGroupsView;
			}
		}

		/// <summary>The New cycle group dialog open now, or null (test seam: a test reads it from inside the modal run).</summary>
		internal NewCycleGroupDialog OpenNewCycleGroupDialog { get; private set; }

		/// <summary>The Duplicate dialog open now, or null (test seam).</summary>
		internal DialogFromData OpenDuplicateCycleGroupDialog { get; private set; }

		/// <summary>The Delete question open now, or null (test seam).</summary>
		internal DialogFromData OpenDeleteCycleGroupQuestion { get; private set; }

		/// <summary>A group duplicated by the page's Duplicate (B29): the source's index and the copy's name.</summary>
		public Action<int, string> CycleGroupDuplicateRequested { get; set; }

		// Builds the page with the shell round it, as BuildIntelCanvas builds 05, in the window's language
		private void BuildCycleGroupsCanvas()
		{
			Canvas canvas = this._cycleGroupsCanvas;
			this._cycleGroupsView?.Detach();
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = CycleGroupsPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(CycleGroupsPage.Data, view);
			this._cycleGroupsShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._cycleGroupsView = CycleGroupsPage.Build(canvas, view, texts);
				return this._cycleGroupsView.Built;
			});
			this._cycleGroupsShell.PageChosen = this.MenuItemChosen;
			this._cycleGroupsShell.MinimizeRequested = this.ClickMinimizeButton;
			this._cycleGroupsShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._cycleGroupsShell);
			if (this._shownMenuItem >= 0)
			{
				this._cycleGroupsShell.ShowItem(this._shownMenuItem);
			}

			this._cycleGroupsShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BindCycleGroupsPage(this._cycleGroupsView);
			// A line under a key box came or went: the page lays its rows out again (as General's lines do)
			this._cycleGroupsView.LinesChanged = () => this._cycleGroupsCanvas.LayOut();
			this.ShowCycleGroupsPage();
			// A page just built is filled, shown or not
			this.FillStaleCycleGroupsPage();
			this.ShowItemCanvas();
		}

		// The page's acts as the presenter's cycle group edits, the setup wizard's Step 3 included (it draws the page: MainForm.Wizard.cs)
		private void BindCycleGroupsPage(CycleGroupsPage page)
		{
			page.GroupChosen = index =>
			{
				this._selectedCycleGroupIndex = index;
				this.CycleGroupSelected?.Invoke(index);
			};
			// A drop acts at once, as a status's does on Status markers: the row stands in its place when the mouse-up returns. The canvas has
			// let the drag go before it gives the drop (Canvas.PointerUp), the list or table raises it last, and it opens no dialog
			page.GroupDragged = (from, to) => this.CycleGroupMoveRequested?.Invoke(from, to - from);
			page.GroupRenamed = this.RenameCycleGroupFromPage;
			page.Later = this.RunAfterClick;
			page.NewClicked = () => this.RunAfterClick(this.NewCycleGroupFromPage);
			page.ImportClicked = () => this.RunAfterClick(() => this.CycleGroupsImportRequested?.Invoke());
			page.DuplicateClicked = () => this.RunAfterClick(this.DuplicateSelectedCycleGroup);
			page.DeleteClicked = () => this.RunAfterClick(this.DeleteSelectedCycleGroup);
			page.ForwardKeyChanged = key => this.SelectedGroupEdit(index => this.CycleGroupHotkeyChanged?.Invoke(index, true, key));
			page.BackwardKeyChanged = key => this.SelectedGroupEdit(index => this.CycleGroupHotkeyChanged?.Invoke(index, false, key));
			page.ForwardKeysClicked = () => this.SelectedGroupEdit(index => this.RunAfterClick(() => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.CycleForward, index)));
			page.BackwardKeysClicked = () => this.SelectedGroupEdit(index => this.RunAfterClick(() => this.HotkeyListEditRequested?.Invoke(ViewHotkeyList.CycleBackward, index)));
			page.PriorityChanged = priority => this.SelectedGroupEdit(index => this.CycleGroupKeepPlaceChanged?.Invoke(index, priority));
			page.MemberMoved = (title, offset) => this.SelectedGroupEdit(index => this.MoveCycleGroupMember(index, title, offset));
			// Several members moved together, or clients dragged into a group: one edit, at once as the other drops
			page.MembersReordered = members => this.SelectedGroupEdit(index => this.CycleGroupMembershipRenumberRequested?.Invoke(index, members.ToList()));
			page.MembersAdded = (index, titles) => this.CycleGroupMembersAddRequested?.Invoke(index, titles.ToList());
			page.MemberRemoved = title => this.SelectedGroupEdit(index => this.RunAfterClick(() => this.CycleGroupMembershipChanged?.Invoke(index, title, false)));
			page.MemberAdded = title => this.SelectedGroupEdit(index => this.RunAfterClick(() => this.CycleGroupMembershipChanged?.Invoke(index, title, true)));
		}

		// The page the player acts on: the setup wizard's Step 3 while it shows (it is modal over the window), else the Cycle groups item's
		private CycleGroupsPage CycleGroupsActing => this._wizardGroups ?? this._cycleGroupsView;

		// The Cycle groups item's page and the setup wizard's Step 3 while it shows: both show the groups as pushed
		private IEnumerable<CycleGroupsPage> CycleGroupsPages => new[] { this._cycleGroupsView, this._wizardGroups }.Where(page => page != null);

		// An edit of the group selected on the page; none while no group is selected
		private void SelectedGroupEdit(Action<int> edit)
		{
			int index = this.CycleGroupsActing?.SelectedIndex ?? -1;
			if (index >= 0)
			{
				edit(index);
			}
		}

		// The Cycle groups item shown with a group selected (B62: what opened the old window, ShowCycleGroupsWindow)
		private void ShowCycleGroupsItem(int selectedIndex)
		{
			if (selectedIndex >= 0 && selectedIndex < this._cycleGroupNames.Count && selectedIndex != this._selectedCycleGroupIndex)
			{
				this._selectedCycleGroupIndex = selectedIndex;
				this.CycleGroupSelected?.Invoke(selectedIndex);
			}

			this.ShowMenuItem(SettingsShell.CycleGroupsItem);
			this._cycleGroupsView?.SelectGroup(this._selectedCycleGroupIndex);
		}

		// The groups as the presenter last pushed them, onto the page. The setup wizard's Step 3 is on screen while it is there; the item's page
		// is filled only while its item is shown, else once when it is shown (FillStaleCycleGroupsPage)
		private void ShowCycleGroupsPage()
		{
			// the Previews page's monitor box shows as many previews as the largest group has members
			this.ShowMonitorPreviews();
			if (this._wizardGroups != null)
			{
				this.FillCycleGroupsPage(this._wizardGroups);
			}

			this._cycleGroupsStale = this._cycleGroupsView != null;
			if (!this.AnotherItemShown(SettingsShell.CycleGroupsItem))
			{
				this.FillStaleCycleGroupsPage();
			}
		}

		// The item's page filled with the groups pushed while another item was shown, if any were
		private void FillStaleCycleGroupsPage()
		{
			if (!this._cycleGroupsStale || this._cycleGroupsView == null)
			{
				return;
			}

			this._cycleGroupsStale = false;
			this.FillCycleGroupsPage(this._cycleGroupsView);
		}

		// Each group's name, first keys, priority and members in their places, and every client the window knows (the login screens' shared "EVE"
		// is no client a group can cycle to)
		private void FillCycleGroupsPage(CycleGroupsPage page)
		{
			IReadOnlyList<string> names = this._cycleGroupNames ?? Array.Empty<string>();
			List<CharacterRow> rows = (this._characterRows ?? Array.Empty<CharacterRow>()).Where(r => r.Kind != KnownCharacterKind.LoginScreens).ToList();
			List<CycleGroupEntry> entries = new List<CycleGroupEntry>();
			for (int i = 0; i < names.Count; i++)
			{
				(Keys forward, Keys backward, bool priority) = i < this._cycleGroupHeaders.Count ? this._cycleGroupHeaders[i] : (Keys.None, Keys.None, false);
				List<string> members = rows.Where(r => i < r.CycleGroupPositions.Count && r.CycleGroupPositions[i] > 0)
					.OrderBy(r => r.CycleGroupPositions[i]).Select(r => r.Title).ToList();
				entries.Add(new CycleGroupEntry(names[i], forward, backward, priority, members));
			}

			List<CycleGroupClient> clients = rows.Select(r => new CycleGroupClient(r.Title, MainForm.ClientNameOf(r), r.Kind == KnownCharacterKind.OtherProgram, r.IsOpen)).ToList();
			page.SetGroups(entries, clients, this._selectedCycleGroupIndex);
			page.SetHeld(this._cycleGroupsHeld.Forward, this._cycleGroupsHeld.Backward);
		}

		// A client's name as the page shows it: a character's name, another program's label
		private static string ClientNameOf(CharacterRow row)
		{
			return (row.Kind == KnownCharacterKind.Character || row.Kind == KnownCharacterKind.FrontierCharacter)
				? KnownCharacters.NameOfTitle(row.Title) ?? row.Label
				: row.Label;
		}

		// A member one place up or down in the group's cycle (B44, B72): the members in their new order, renumbered by the presenter
		private void MoveCycleGroupMember(int index, string title, int offset)
		{
			CycleGroupsPage page = this.CycleGroupsActing;
			List<string> members = page?.Entries != null && index < page.Entries.Count
				? page.Entries[index].Members.ToList()
				: new List<string>();
			int at = members.IndexOf(title);
			int to = at + offset;
			if (at < 0 || to < 0 || to >= members.Count)
			{
				return;
			}

			members.RemoveAt(at);
			members.Insert(to, title);
			this.CycleGroupMembershipRenumberRequested?.Invoke(index, members);
		}

		// The Name box committed (B36): a taken name puts the old one back with the drawn message (row 6c1dad18e6), with none while the window
		// is leaving
		private void RenameCycleGroupFromPage(int index, string name, bool leaving)
		{
			string trimmed = (name ?? string.Empty).Trim();
			bool taken = (this._cycleGroupNames ?? Array.Empty<string>())
				.Where((other, i) => i != index)
				.Any(other => string.Equals(other, trimmed, StringComparison.OrdinalIgnoreCase));
			if (taken)
			{
				if (!leaving)
				{
					this.ShowCycleGroupNameTaken(CycleGroupsPage.PageTitleRow);
				}

				this.ShowCycleGroupsPage();
				return;
			}

			this.CycleGroupRenameRequested?.Invoke(index, trimmed);
		}

		/// <summary>The generic name of a new group: on page 04's + New the drawn row b9ffcda579 (review F1), else null (the Characters page's key).</summary>
		public string GenericCycleGroupNameFormat => this._newCycleGroupFromPage ? CycleGroupsPage.GenericNameFormat(LocalizationExtensions.CurrentLanguage) : null;

		// The page's New: the presenter asks the drawn New dialog (PromptNewCycleGroup) and makes the group with no members
		private void NewCycleGroupFromPage()
		{
			this._newCycleGroupFromPage = true;
			try
			{
				this.CycleGroupCreateRequested?.Invoke(new List<string>());
			}
			finally
			{
				this._newCycleGroupFromPage = false;
			}
		}

		// B5-B10: the drawn New cycle group dialog over the window. An empty name is the generic one; a taken name is the drawn message and the
		// dialog stays open (B7); a key the window refuses goes from its box with the line under it saying why (B9). Cancel, Esc and the "x":
		// no group
		private NewCycleGroupChoice PromptDrawnNewCycleGroup(string genericName, Func<string, string> nameProblem, Func<bool, Keys, Keys, HotkeyRefusal> refusal)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			using (NewCycleGroupDialog dialog = CycleGroupsPage.NewDialog(language))
			{
				dialog.Refusal = (forward, key, other) =>
				{
					HotkeyRefusal refused = refusal?.Invoke(forward, key, other);
					return refused == null ? null : this.CycleGroupRefusalText(refused, language);
				};
				this.OpenNewCycleGroupDialog = dialog;
				HotkeyInputControl.SetNoKeyMessageHost(dialog.Dialog, this.ShowHotkeyNoKeyDetected);
				try
				{
					// A taken name: the drawn message, then the dialog again as the player left it (B7: it stays open)
					while (true)
					{
						if (dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) != DialogResult.OK)
						{
							return null;
						}

						if (nameProblem?.Invoke(dialog.Name.TextValue ?? string.Empty) == null)
						{
							break;
						}

						this.ShowCycleGroupNameTaken(CycleGroupsPage.NewTitleRow);
					}
				}
				finally
				{
					this.OpenNewCycleGroupDialog = null;
				}

				string name = (dialog.Name.TextValue ?? string.Empty).Trim();
				CycleGroupKeysChoice keys = new CycleGroupKeysChoice(dialog.Forward.Hotkey, dialog.Backward.Hotkey);
				return new NewCycleGroupChoice(name, keys, dialog.PriorityChosen);
			}
		}

		// B29: the drawn Duplicate dialog for the selected group, its copy's name "{0} ({1})" with the next free number; a taken name is the
		// drawn message and the dialog stays open. Duplicate makes the copy (the presenter: below the source, its members in order, no keys)
		private void DuplicateSelectedCycleGroup()
		{
			int index = this.CycleGroupsActing?.SelectedIndex ?? -1;
			CycleGroupEntry source = this.CycleGroupsActing?.Selected;
			if (source == null)
			{
				return;
			}

			string profile = this._activeProfileName;
			string language = LocalizationExtensions.CurrentLanguage;
			IReadOnlyList<string> names = this._cycleGroupNames ?? Array.Empty<string>();
			bool Taken(string name) => names.Any(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase));
			string copy = MainForm.NextCopyName(language, source.Name, names);
			DialogFromData made = CycleGroupsPage.DuplicateDialog(language, copy, source.Members.Count);
			string chosen = null;
			using (made.Dialog)
			{
				this.OpenDuplicateCycleGroupDialog = made;
				try
				{
					// A taken name: the drawn message, then the dialog again as the player left it (it stays open); an empty name does nothing
					while (chosen == null)
					{
						if (made.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) != DialogResult.OK)
						{
							return;
						}

						string typed = (made.Field.TextValue ?? string.Empty).Trim();
						if (typed.Length > 0 && Taken(typed))
						{
							this.ShowCycleGroupNameTaken(CycleGroupsPage.DuplicateTitleRow);
						}
						else if (typed.Length > 0)
						{
							chosen = typed;
						}
					}
				}
				finally
				{
					this.OpenDuplicateCycleGroupDialog = null;
				}
			}

			if (this.CycleGroupStillAt(index, source.Name, profile))
			{
				this.CycleGroupDuplicateRequested?.Invoke(index, chosen);
			}
		}

		// The name a Duplicate dialog offers for a copy (page 04's groups, page 06's profiles): "{0} ({1})" with the next free number from 2
		private static string NextCopyName(string language, string source, IReadOnlyList<string> names)
		{
			int number = 2;
			string copy = ProfilesPage.Row(CycleGroupsPage.CopyNameRow, language, source, number.ToString(CultureInfo.CurrentCulture));
			while (names.Any(other => string.Equals(other, copy, StringComparison.OrdinalIgnoreCase)))
			{
				number++;
				copy = ProfilesPage.Row(CycleGroupsPage.CopyNameRow, language, source, number.ToString(CultureInfo.CurrentCulture));
			}

			return copy;
		}

		// Whether the group a dialog was opened on is still the one at its index in the same profile: a profile switched, or the groups
		// changed, while the dialog was open (a profile hotkey, a reload of the file) leaves the index naming another group, so nothing is done
		private bool CycleGroupStillAt(int index, string name, string profile)
		{
			IReadOnlyList<string> names = this._cycleGroupNames ?? Array.Empty<string>();
			return string.Equals(profile, this._activeProfileName, StringComparison.OrdinalIgnoreCase)
				&& index >= 0 && index < names.Count && string.Equals(names[index], name, StringComparison.Ordinal);
		}

		// B31: the Delete question for the selected group; Yes deletes it
		private void DeleteSelectedCycleGroup()
		{
			int index = this.CycleGroupsActing?.SelectedIndex ?? -1;
			CycleGroupEntry group = this.CycleGroupsActing?.Selected;
			if (group == null)
			{
				return;
			}

			string profile = this._activeProfileName;
			DialogFromData question = CycleGroupsPage.DeleteQuestion(LocalizationExtensions.CurrentLanguage, group.Name);
			bool yes;
			this.OpenDeleteCycleGroupQuestion = question;
			try
			{
				yes = this.AskQuestion(question);
			}
			finally
			{
				this.OpenDeleteCycleGroupQuestion = null;
			}

			if (yes && this.CycleGroupStillAt(index, group.Name, profile))
			{
				this.CycleGroupRemoveRequested?.Invoke(index);
			}
		}

		// Row 6c1dad18e6 "A cycle group with this name already exists." with one OK, titled by the window the name was typed in
		private void ShowCycleGroupNameTaken(string titleRow)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row(titleRow, language), ProfilesPage.Row(CycleGroupsPage.NameTakenRow, language),
				ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.Cycle), this.ModalWindowToOpenOver(null) ?? this);
		}

		// A refusal in the approved rows of a language: its row with the key and what holds it
		private string CycleGroupRefusalText(HotkeyRefusal refusal, string language)
		{
			string holder = refusal.Holder ?? ((refusal.HolderRow != null) ? ProfilesPage.Row(refusal.HolderRow, language) : null);
			string key = UI.Hotkeys.HotkeyDisplay.OfStored(refusal.Key);
			return holder == null ? ProfilesPage.Row(refusal.Row, language, key) : ProfilesPage.Row(refusal.Row, language, key, holder);
		}

		/// <summary>The window shows page 04 now (its Cycle groups item, or the setup wizard's Step 3 that draws it).</summary>
		public bool CycleGroupsPageShown => (this._cycleGroupsView != null && this._shownMenuItem == SettingsShell.CycleGroupsItem) || this._wizardGroups != null;

		// B39: a page key box refused a key (the box keeps its old key, which the presenter pushes back): the line under the box
		public void ShowCycleGroupHotkeyRefusal(bool isForward, HotkeyRefusal refusal)
		{
			if (refusal != null)
			{
				this.CycleGroupsActing?.ShowRefusal(isForward, this.CycleGroupRefusalText(refusal, LocalizationExtensions.CurrentLanguage));
			}
		}

		// The selected group's first keys another program holds: the boxes' refused look and their lines
		public void SetCycleGroupHotkeysHeld(bool forward, bool backward)
		{
			this._cycleGroupsHeld = (forward, backward);
			foreach (CycleGroupsPage page in this.CycleGroupsPages)
			{
				page.SetHeld(forward, backward);
			}
		}

		// The Cycle groups item was left: its capture refusal lines go (a held key's line stays while it is held)
		private void LeaveCycleGroupsPage()
		{
			this._cycleGroupsView?.ClearRefusals();
		}
	}
}
