using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Windowless;
using EveOPreview.View.Windowless.Layout;
using EveOPreview.View.Windowless.Pages;

namespace EveOPreview.View
{
	// the Profiles item shows the drawn page 06. Its record draws the whole window, the shell round its page under the shell's own names
	// (06-profiles.layout.json, view page), so the item has a canvas of its own: the page builds the view with the shell's texts and
	// SettingsShell.Around binds the shell's parts in it (the side menu, the search, minimize and close, the footer). The window shows the
	// shell record's canvas on every other item; both are built on the window's first show (M2) and again on a language change. The page is
	// the presenter's Profiles view (IMainFormView's profile members): its list, its settings block, its dialogs and its messages
	public partial class MainForm
	{
		// The approved rows of the page's messages (ProfilesMessage): title and text (approved-texts.md 06-2 to 06-16)
		private static readonly Dictionary<ProfilesMessage, (string Title, string Text)> ProfilesMessageRows = new Dictionary<ProfilesMessage, (string Title, string Text)>
		{
			[ProfilesMessage.Imported] = ("dea2e861ea", "1629d4cb88"),
			[ProfilesMessage.ImportedSeveral] = ("be1b6e8102", "5b01f7d54b"),
			[ProfilesMessage.ImportNotSaved] = ("ecc72e1d32", "c218363ced"),
			[ProfilesMessage.ImportNothingSaved] = ("18830aab9c", "a67279ef8e"),
			[ProfilesMessage.Exported] = ("46d9220ff2", "8e0a3c6063"),
			[ProfilesMessage.NotExported] = ("93d50e9696", "ceeeffd2f7"),
			[ProfilesMessage.DeleteRefused] = ("a8ec88b7e5", "0b6ad1fe6d"),
			[ProfilesMessage.NotActivated] = ("4899c09bea", "d128d7994b"),
			[ProfilesMessage.NotActivatedUnsaved] = ("4899c09bea", "ba5861bc1d"),
			[ProfilesMessage.IconNotSaved] = ("5abc2e2f0d", "47cf03ccac"),
			[ProfilesMessage.HotkeySwitchesToProfile] = ("6034b755f4", "d8f2b70aac"),
			[ProfilesMessage.HotkeyUsedInProfile] = ("6034b755f4", "bf1ccc4fce"),
			[ProfilesMessage.HotkeysAlsoUsed] = ("6034b755f4", "87a2bf854e"),
			[ProfilesMessage.FileNotRead] = ("a912a36971", "dab95d005a"),
			[ProfilesMessage.FileNotReadAtLine] = ("a912a36971", "b953793a6f"),
		};

		private Canvas _profilesCanvas;
		private SettingsShell _profilesShell;
		private ProfilesPage _profilesView;

		private string _activeProfileName;
		// The profiles as the presenter gave them, in the list's order; the tray's Profiles submenu lists them too
		private List<string> _profileNames = new List<string>();
		private readonly Dictionary<string, Keys> _profileHotkeys = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase);
		// The profiles whose hotkey failed to register (SetProfileHotkeysRefused)
		private HashSet<string> _refusedProfileHotkeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		// The icon a profile names, as the presenter sent it or as its file was read: it picks the profile's colour square
		private readonly Dictionary<string, string> _profileIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>The Profiles item's canvas: page 06's whole window (test seam).</summary>
		internal Canvas ProfilesCanvas => this._profilesCanvas;

		/// <summary>The drawn Profiles page, built on the window's first show (M2); a test of a window never shown has it built here (test seam).</summary>
		internal ProfilesPage ProfilesView
		{
			get
			{
				this.EnsureShell();
				return this._profilesView;
			}
		}

		public Action<string> ProfileActivateRequested { get; set; }
		public Action ProfileNewRequested { get; set; }
		public Action ProfileDuplicateRequested { get; set; }
		public Action<string> ProfileRenameRequested { get; set; }
		public Action<string> ProfileDeleteRequested { get; set; }
		public Action ProfileResetRequested { get; set; }
		public Action ProfileExportRequested { get; set; }
		public Action<string> ProfileImportRequested { get; set; }
		public Func<IReadOnlyList<Configuration.Import.DiscoveredConfigFile>> DiscoveredImportFilesRequested { get; set; }
		public Action<string> ProfileSelected { get; set; }
		public Action<string, Keys> ProfileHotkeyChanged { get; set; }
		public Action<string, string> ProfileIconChanged { get; set; }

		/// <summary>The profile the list has selected, or null.</summary>
		public string SelectedProfileName => this._profilesView?.Selected?.Name;

		public void SetProfiles(IReadOnlyList<string> names, string activeName)
		{
			// The profile switched: the Intel, General and Characters pages' capture refusal lines go (05 D44, T7)
			if (!string.Equals(activeName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				this._intelView?.ClearRefusals();
				this._generalView?.ClearRefusals();
				this._charactersView?.ClearRefusal();
			}

			this._activeProfileName = activeName;
			this._profileNames = names?.ToList() ?? new List<string>();
			this.ShowProfiles();
		}

		public void SetProfileDetails(IReadOnlyDictionary<string, string> icons, IReadOnlyDictionary<string, Keys> hotkeys)
		{
			// The icons the profiles' files hold now replace every one kept: a pick whose save failed, a profile deleted or renamed (and one
			// made later under its old name) or a file edited outside keeps no colour its file doesn't name. A profile the presenter sent none
			// for is read from its file again at the next fill (ProfileIconOf)
			this._profileIcons.Clear();
			foreach (KeyValuePair<string, string> pair in icons ?? new Dictionary<string, string>())
			{
				this.SetProfileIcon(pair.Key, pair.Value);
			}

			this._profileHotkeys.Clear();
			foreach (KeyValuePair<string, Keys> pair in hotkeys ?? new Dictionary<string, Keys>())
			{
				this._profileHotkeys[pair.Key] = pair.Value;
			}

			this.ShowProfiles();
		}

		// The key the presenter kept for a profile (a key it refused): the key box and the list show it again. The presenter also hands it at
		// each selection: the key already shown fills nothing again, so a double click's second click finds the row the first one hit
		public void SetProfileHotkey(string profileName, Keys hotkey)
		{
			if (string.IsNullOrEmpty(profileName) || (this._profileHotkeys.TryGetValue(profileName, out Keys shown) ? shown : Keys.None) == hotkey)
			{
				return;
			}

			this._profileHotkeys[profileName] = hotkey;
			this.ShowProfiles();
		}

		// The profiles whose hotkey failed to register at the presenter's last sync (06 BM5/LM6): the key box of a selected one takes the
		// refused look (KeyBoxElement.Refused)
		public void SetProfileHotkeysRefused(IReadOnlyCollection<string> profileNames)
		{
			HashSet<string> refused = new HashSet<string>(profileNames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
			if (refused.SetEquals(this._refusedProfileHotkeys))
			{
				return;
			}

			this._refusedProfileHotkeys = refused;
			this.ShowProfiles();
		}

		// The page name the Profiles card's two settings are registered on (SettingControls.RegisterProfilesSearchControls)
		private const string ProfilesSearchPageName = SettingControls.ProfilesPageName;

		// A settings-search hit on the card's icon or hotkey (06 B46), or on one of the page's buttons (SettingControls.Actions.cs): the
		// Profiles item comes to the front with the active profile selected (the page opens with none, B2, and the card's boxes are off then),
		// and the hit takes the keyboard focus. A button acts on the selected profile, so one selected on the page in front stays
		private void ShowProfilesSearchHit(string controlName)
		{
			bool hotkey = string.Equals(controlName, "ProfileHotkeyInputControl", StringComparison.Ordinal);
			bool setting = hotkey || string.Equals(controlName, "IconCombo", StringComparison.Ordinal);
			string selected = (!setting && this._shownMenuItem == SettingsShell.ProfilesItem) ? this._profilesView?.Selected?.Name : null;
			this.ShowMenuItem(SettingsShell.ProfilesItem);
			this.SelectProfileInList(selected ?? this._activeProfileName);
			// the hit's mark shows, as a focus the keyboard moved
			this._profilesCanvas.KeyboardUsed();
			if (setting)
			{
				this._profilesView?.FocusSearchHit(hotkey);
			}
			else
			{
				this._profilesView?.FocusSearchHit(controlName);
			}
		}

		public void SelectProfileInList(string name)
		{
			string listed = this._profileNames.FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
			if (listed != null)
			{
				this._profilesView?.SelectProfile(listed);
			}
		}

		public string PromptForProfileName()
		{
			return this.AskProfileName(ProfilesPage.NewProfileDialog(LocalizationExtensions.CurrentLanguage, string.Empty));
		}

		// 06's Duplicate Profile asks for the copy's name only, the source's name with the next free number selected in its field, as 04's
		// Duplicate dialog offers it; the presenter copies the profile it names
		public string PromptForProfileDuplicate(string sourceName)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			return this.AskProfileName(ProfilesPage.DuplicateDialog(language, MainForm.NextCopyName(language, sourceName, this._profileNames)));
		}

		public string PromptForProfileRename(string currentName)
		{
			return this.AskProfileName(ProfilesPage.RenameProfileDialog(LocalizationExtensions.CurrentLanguage, currentName ?? string.Empty));
		}

		// 06's Reset to Defaults, its message naming the active profile
		public bool PromptResetToDefaults()
		{
			string language = LocalizationExtensions.CurrentLanguage;
			return this.AskQuestion(ProfilesPage.ResetToDefaultsDialog(language, ProfilesPage.Row("299ef4aaf3", language),
				ProfilesPage.Row("43e7c41ad5", language, this._activeProfileName ?? string.Empty), ProfilesPage.Row("5397e0583f", language),
				ProfilesPage.Row("816c52fd2b", language)));
		}

		// The page's message in the drawn message dialog (README section 6): the approved title and text, OK, the page's menu icon
		public void ShowProfilesMessage(ProfilesMessage message, params string[] args)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			(string title, string text) = MainForm.ProfilesMessageRows[message];
			if (message == ProfilesMessage.HotkeysAlsoUsed)
			{
				// 06-16's list: each key and the profile it switches to in the approved item row ("key (profile “name”)"), comma-separated
				List<string> items = new List<string>();
				for (int i = 1; i + 1 < args.Length; i += 2)
				{
					items.Add(ProfilesPage.Row("56c29c80ae", language, args[i], args[i + 1]));
				}

				args = new[] { args[0], string.Join(", ", items) };
			}
			else if (message == ProfilesMessage.HotkeyUsedInProfile)
			{
				// 06-15b's {2}: the use's drawn name, its row with its argument (the Q8, A)
				args = new[] { args[0], args[1], ProfilesPage.Row(args[2], language, args.Skip(3).ToArray()) };
			}

			// The window hidden in the tray (a switch from the tray menu that failed): no modal over a window nobody sees, which would stand
			// alone on the desktop or behind it; the tray's balloon says it, as a profile hotkey's failed switch does (ShowNotice)
			if (!this.Visible && this.NotifyIcon != null && this.NotifyIcon.Visible)
			{
				this.ShowNotice(ProfilesPage.Row(text, language, args));
				return;
			}

			EngineMessages.Show(EngineMessages.BuildMessage(ProfilesPage.Row(title, language), ProfilesPage.Row(text, language, args),
				ProfilesPage.Row("9ce3bd4224", language), Windowless.IconName.MenuProfiles), this);
			// A message about the page's Hotkey box (a key used elsewhere): its key was taken, so its capture stays over
			this._profilesCanvas?.EndKeyCapture();
		}

		// Export: Windows' save dialog with the file-type list's approved row (06 B20, FD8); no title or file name is approved, so none is set
		public string PromptExportPath()
		{
			using (SaveFileDialog dialog = new SaveFileDialog())
			{
				dialog.Filter = ProfilesPage.Row("a8e70038a5", LocalizationExtensions.CurrentLanguage);
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		// Import from config file: Windows' open dialog with the file-type list's approved row (06 B20, FD8)
		private string PromptImportConfigFile()
		{
			using (OpenFileDialog dialog = new OpenFileDialog())
			{
				dialog.Filter = ProfilesPage.Row("cd54dc1125", LocalizationExtensions.CurrentLanguage);
				dialog.CheckFileExists = true;
				return (this.ShowCommonDialog(dialog) == DialogResult.OK) ? dialog.FileName : null;
			}
		}

		// A name dialog: its text on OK, without the spaces before and after it (as the old prompt gave it), null on Cancel, Esc or the "x"
		private string AskProfileName(DialogFromData dialog)
		{
			using (dialog.Dialog)
			{
				return (dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) == DialogResult.OK) ? (dialog.Field.TextValue ?? string.Empty).Trim() : null;
			}
		}

		private bool AskQuestion(DialogFromData dialog)
		{
			using (dialog.Dialog)
			{
				return dialog.Dialog.ShowOver(this.ModalWindowToOpenOver(null) ?? this) == DialogResult.OK;
			}
		}

		// Builds page 06 on its canvas in the window's language, the shell round it bound as the shell record's is, the item shown and the
		// footer's line as they are; the page's 1280 form blends its columns as the window is made wider (B5)
		private void BuildProfilesCanvas()
		{
			Canvas canvas = this._profilesCanvas;
			foreach (Element child in canvas.Root.Children.ToList())
			{
				canvas.Root.Remove(child);
			}

			canvas.Language = LocalizationExtensions.CurrentLanguage;
			ViewData view = ProfilesPage.Data.View("page");
			canvas.WideForm = FormBlend.WideFormOf(ProfilesPage.Data, view);
			this._profilesShell = SettingsShell.Around(canvas, view, texts =>
			{
				this._profilesView = ProfilesPage.Build(canvas, view, texts);
				return this._profilesView.Built;
			});
			this._profilesShell.PageChosen = this.MenuItemChosen;
			this._profilesShell.MinimizeRequested = this.ClickMinimizeButton;
			this._profilesShell.CloseRequested = this.ClickCloseButton;
			this.BindSearch(this._profilesShell);
			if (this._shownMenuItem >= 0)
			{
				this._profilesShell.ShowItem(this._shownMenuItem);
			}

			this._profilesShell.ShowFooter(this._footer.Line, this._footer.Time, this._footer.Profile);
			this.BindProfilesPage();
			this.ShowProfiles();
			this.ShowItemCanvas();
		}

		// The page's acts as the presenter's events, each after the click's own turn where it may open a dialog (RunAfterClick)
		private void BindProfilesPage()
		{
			ProfilesPage page = this._profilesView;
			page.NewClicked = () => this.RunAfterClick(() => this.ProfileNewRequested?.Invoke());
			page.ImportChosen = this.ImportRowChosen;
			page.ProfilesSelected = name => this.ProfileSelected?.Invoke(name);
			page.ProfilesActivated = name => this.RunAfterClick(() => this.ProfileActivateRequested?.Invoke(name));
			page.ActivateClicked = name => this.RunAfterClick(() => this.ProfileActivateRequested?.Invoke(name));
			page.DuplicateClicked = name => this.RunAfterClick(() => this.ProfileDuplicateRequested?.Invoke());
			page.RenameClicked = name => this.RunAfterClick(() => this.ProfileRenameRequested?.Invoke(name));
			page.DeleteClicked = name => this.RunAfterClick(() =>
			{
				if (this.AskDeleteProfile(name))
				{
					this.ProfileDeleteRequested?.Invoke(name);
				}
			});
			page.ColorClicked = this.ProfileColorClicked;
			page.HotkeyChanged = (name, key) =>
			{
				this._profileHotkeys[name] = key;
				this.ShowProfiles();
				this.ProfileHotkeyChanged?.Invoke(name, key);
			};
			page.ExportActiveClicked = () => this.RunAfterClick(() => this.ProfileExportRequested?.Invoke());
			page.ResetActiveClicked = () => this.RunAfterClick(() => this.ProfileResetRequested?.Invoke());
		}

		// Delete in the shape of 06's Reset to Defaults (its checklist: "same shape used for Delete"), its approved rows: "Delete Profile",
		// the question naming the profile, Yes (red) and No
		private bool AskDeleteProfile(string name)
		{
			string language = LocalizationExtensions.CurrentLanguage;
			return this.AskQuestion(ProfilesPage.ResetToDefaultsDialog(language, ProfilesPage.Row("a8ec88b7e5", language),
				ProfilesPage.Row("8f05a0f3fb", language, name), ProfilesPage.Row("5397e0583f", language), ProfilesPage.Row("816c52fd2b", language)));
		}

		// The Import... menu's rows (part-import-menu): Import from config file opens Windows' open dialog; Import automatically reads the files
		// the presenter finds where configurations are kept (06 B21, ImportAutomatically)
		private void ImportRowChosen(int row)
		{
			this.RunAfterClick(() =>
			{
				if (row != 0)
				{
					this.ImportAutomatically();
					return;
				}

				string path = this.PromptImportConfigFile();
				if (!string.IsNullOrEmpty(path))
				{
					this.ProfileImportRequested?.Invoke(path);
				}
			});
		}

		// The colour tile opens the Select colour window (the one the Previews page's colour tiles open) on the selected profile's colour:
		// OK saves the pick as "#RRGGBB" (a profile that names one of the six colours or an old icon shows it in the window first)
		private void ProfileColorClicked(string name)
		{
			this.PickColor(Palette.ProfileColorOf(this.ProfileIconOf(name)), color => this.ProfileIconPicked(name, ColorPickerBody.HexOf(color)));
		}

		// The colour tile edits the selected profile: the live IconName for the active profile (the presenter saves it with the configuration),
		// that profile's file for another one (through the presenter)
		private void ProfileIconPicked(string name, string iconId)
		{
			if (string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				// The live icon, saved by the presenter on its own (the pick names the active profile: MainFormPresenter.SaveProfileIcon)
				this.IconName = iconId;
				// The list's colour square and the colour tile show the pick at once, whatever the save pushed back meanwhile
				this.SetProfileIcon(name, iconId);
				this.ShowProfiles();
				this.ProfileIconChanged?.Invoke(name, iconId);
				return;
			}

			this.SetProfileIcon(name, iconId);
			this.ShowProfiles();
			this.ProfileIconChanged?.Invoke(name, iconId);
		}

		// The page's list and blocks from the profiles the presenter gave, once the page is built
		private void ShowProfiles()
		{
			this._profilesView?.SetProfiles(this._profileNames.Select(name => new ProfileEntry(name,
				string.Equals(name, this._activeProfileName, StringComparison.OrdinalIgnoreCase),
				this.ProfileIconOf(name),
				this._profileHotkeys.TryGetValue(name, out Keys key) ? key : Keys.None,
				this._refusedProfileHotkeys.Contains(name))).ToList());
		}

		// The canvas of the item shown in front: a drawn page's on its item (General, Profiles, Intel, About), the shell record's on every other. A keyboard
		// focus in a canvas left goes to the one shown (Canvas.TakeKeyboardFrom: the side menu, so the menu's keys go on working, or the other
		// tab's strip). The Profiles page opens with nothing
		// selected (B2); the Intel page left takes its refusal lines and its slots away (MainForm.LeaveIntelPage)
		private void ShowItemCanvas()
		{
			// Not before the page shown is built (each page is built on its first visit: MainForm.LazyPages.cs), nor between the pages built in
			// one go, which show it once after the last
			if (this._buildingPages || !this.PageBuilt(this._shownMenuItem))
			{
				return;
			}

			Canvas shown = this.CanvasOfItem(this._shownMenuItem);
			// What was pushed while another item was shown, before the page comes in front
			if (shown == this._charactersCanvas)
			{
				this.FillStaleCharactersPage();
			}
			else if (shown == this._cycleGroupsCanvas)
			{
				this.FillStaleCycleGroupsPage();
			}

			if (shown == this._profilesCanvas && !this._profilesCanvas.Visible)
			{
				this._profilesView.SelectProfile(null);
			}

			bool leavingIntel = shown != this._intelCanvas && this._intelCanvas.Visible;
			bool leavingGeneral = shown != this._generalCanvas && this._generalCanvas.Visible;
			bool leavingCycleGroups = shown != this._cycleGroupsCanvas && this._cycleGroupsCanvas.Visible;
			bool leavingCharacters = shown != this._charactersCanvas && this._charactersCanvas.Visible;
			bool leavingPreviews = shown != this._previewsSettingsCanvas && shown != this._previewsMarkersCanvas
				&& (this._previewsSettingsCanvas.Visible || this._previewsMarkersCanvas.Visible);
			Canvas focused = this.WindowCanvases.FirstOrDefault(canvas => canvas != shown && canvas.ContainsFocus);
			shown.Visible = true;
			foreach (Canvas left in this.WindowCanvases.Where(canvas => canvas != shown))
			{
				left.Visible = false;
			}

			if (leavingGeneral)
			{
				this.LeaveGeneralPage();
			}

			if (leavingCycleGroups)
			{
				this.LeaveCycleGroupsPage();
			}

			// The Characters page left takes its capture refusal line away, as the other pages' do
			if (leavingCharacters)
			{
				this._charactersView?.ClearRefusal();
			}

			if (leavingPreviews)
			{
				this.CloseDummyPreviewWindow();
			}

			if (leavingIntel)
			{
				this.LeaveIntelPage();
			}
			else if (shown == this._intelCanvas)
			{
				this.TellIntelSlots();
			}

			if (focused != null)
			{
				shown.Focus();
				shown.TakeKeyboardFrom(focused, this.ShownShell.Menu);
			}
		}

		public void SetProfileIcon(string profileName, string iconName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return;
			}

			this._profileIcons[profileName] = string.IsNullOrEmpty(iconName) ? AppIcon.DEFAULT_NAME : iconName;
		}

		// The icon of a profile as the page shows it: the live icon for the active profile, the one the presenter sent for another, and when it
		// sent none, the one the profile's file names (kept, so the file is read once)
		private string ProfileIconOf(string profileName)
		{
			if (string.IsNullOrEmpty(profileName))
			{
				return AppIcon.DEFAULT_NAME;
			}

			if (string.Equals(profileName, this._activeProfileName, StringComparison.OrdinalIgnoreCase))
			{
				return string.IsNullOrEmpty(this._appIcon.Name) ? AppIcon.DEFAULT_NAME : this._appIcon.Name;
			}

			if (this._profileIcons.TryGetValue(profileName, out string icon) && !string.IsNullOrEmpty(icon))
			{
				return icon;
			}

			if (!string.IsNullOrEmpty(this._profilesDirectory))
			{
				try
				{
					string filePath = Path.Combine(this._profilesDirectory, profileName + ".json");
					if (File.Exists(filePath))
					{
						// A file too big, or without a string IconName, gets the default icon once: it is not read again at every fill of the list
						string normalized = MainForm.ProfileIconOfFile(filePath);
						this._profileIcons[profileName] = normalized;
						return normalized;
					}
				}
				// Moved with the top bar's profile row, as it was: a profile file locked or unreadable for a moment gives the default square now,
				// and the file is read again at the next fill
				catch (Exception)
				{
				}
			}

			return AppIcon.DEFAULT_NAME;
		}

		// The icon a profile file names, with the profile reads' size limit (a file planted in the Profiles folder is not read
		// whole): the default icon when the file is too big or names none. A file that can't be read throws, as File.ReadAllText
		internal static string ProfileIconOfFile(string filePath)
		{
			if (ConfigurationStorage.TryReadProfileText(filePath, out string content))
			{
				Match match = Regex.Match(content, @"""IconName""\s*:\s*""([^""]*)""");
				if (match.Success && !string.IsNullOrEmpty(match.Groups[1].Value))
				{
					return match.Groups[1].Value;
				}
			}

			return AppIcon.DEFAULT_NAME;
		}
	}
}
