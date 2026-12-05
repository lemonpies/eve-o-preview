using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.View.Controls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// Debug mode's card and its reminder, as the presenter sees them; wired as ILaunchGroupsView is, so IMainFormView keeps its
	// members. The card is in the Setup page's "EVE-O files and logs" window (MainForm.FilesAndLogs.cs)
	public interface IDebugModeView
	{
		Action<bool> DebugModeChanged { get; set; }
		Action DeleteLogsRequested { get; set; }
		// The card was made (its window opened): the card's folder size is read again
		Action DebugModeCardShown { get; set; }
		// The clients the active profile has settings for ("EVE - Name"), asked for when Collect diagnostics leaves character names
		// out. A default member, like the view's others: a view with no card ignores it
		Func<IReadOnlyList<string>> DiagnosticsClientTitles { get => null; set { } }
		void SetDebugMode(bool on, string folder, long folderBytes);
		void ShowDebugModeReminder(int days, int sessions, long folderBytes, Action<Services.Implementation.DebugModeReminderChoice> chosen);
	}

	public partial class MainForm : IDebugModeView
	{
		// The Profiles card's widest content earlier gave the card its own limits: the Files and logs card is never narrower than it
		// (MainForm.FilesAndLogs.cs)
		private const int ProfilesCardMaxContent = 440;

		private string _activeProfileName;
		// the Profiles page as the mock-up draws it (05-profiles.md): the intro, the list's card at the left, the settings card and the Backup &
		// reset card at the right. The tray's Profiles submenu
		private ProfileListControl _profilesList;
		private MockupButton _profileNewButton;
		private MockupButton _profileImportButton;
		private MockupButton _profileDuplicateButton;
		private MockupButton _profileRenameButton;
		private MockupButton _profileActivateButton;
		private MockupButton _profileDeleteButton;
		private MockupButton _profileExportButton;
		private MockupButton _profileResetButton;
		private ToolStripMenuItem _profilesTrayMenuItem;
		private HotkeyInputControl _profileHotkeyControl;
		private KeyBoxFrame _profileHotkeyFrame;
		private Label IconLabel;
		private ComboBox IconCombo;
		private TableLayoutPanel _profilesColumns;
		private FlowLayoutPanel _profilesDetailColumn;
		private MockupCard _profilesCard;
		private MockupCard _profileSettingsCard;
		private MockupCard _profileBackupCard;
		private TokenLabel _profilesCardTitle;
		private TokenLabel _profileSettingsTitle;
		private TokenLabel _profileHotkeyLabel;
		private TokenLabel _profileBackupTitle;
		private TokenLabel _profileBackupActive;
		private TokenLabel _profileExportTitle;
		private TokenLabel _profileExportText;
		private TokenLabel _profileResetTitle;
		private TokenLabel _profileResetText;
		private StatusPill _profileSettingsPill;
		private bool _updatingProfilesLayout;

		public ProfileListControl ProfilesList => this._profilesList;
		public Button ProfileNewButton => this._profileNewButton;
		public Button ProfileImportButton => this._profileImportButton;
		public Button ProfileDuplicateButton => this._profileDuplicateButton;
		public Button ProfileRenameButton => this._profileRenameButton;
		public Button ProfileExportButton => this._profileExportButton;
		public Button ProfileResetButton => this._profileResetButton;
		public HotkeyInputControl ProfileHotkeyControl => this._profileHotkeyControl;
		public Label ProfilesIntroLabel { get; private set; }
		public GroupBox ProfilesGroupBox => this._profilesCard;
		public GroupBox ProfileSettingsGroupBox => this._profileSettingsCard;
		public GroupBox ProfileBackupGroupBox => this._profileBackupCard;
		internal Label ProfileSettingsTitleLabel => this._profileSettingsTitle;
		internal Control ProfileSettingsActivePill => this._profileSettingsPill;
		internal Label ProfileBackupActiveLabel => this._profileBackupActive;
		internal Control ProfileHotkeyBox => this._profileHotkeyFrame;
		internal ComboBox ProfileIconCombo => this.IconCombo;

		internal sealed class IconChoiceItem
		{
			public string Id { get; }
			public string DisplayName { get; }
			public IconChoiceItem(string id, string displayName) { this.Id = id; this.DisplayName = displayName; }
			public override string ToString() => this.DisplayName;
			public override bool Equals(object obj) =>
				obj is IconChoiceItem other ? string.Equals(this.Id, other.Id, StringComparison.OrdinalIgnoreCase) :
				obj is string str && (string.Equals(this.Id, str, StringComparison.OrdinalIgnoreCase) || string.Equals(this.DisplayName, str, StringComparison.OrdinalIgnoreCase));
			public override int GetHashCode() => this.Id != null ? StringComparer.OrdinalIgnoreCase.GetHashCode(this.Id) : 0;
		}

		// A button of the page: its name is its locale key (ApplyLocalization sets its text), the English text until then
		private MockupButton NewProfilesButton(string name, string english, bool small, MockupButtonKind kind = MockupButtonKind.Standard)
		{
			return new MockupButton
			{
				Name = name,
				Text = english,
				Kind = kind,
				Small = small,
				Font = small ? HintFont : BodyFont
			};
		}

		// --- Profiles tab + tray submenu ---
		private void InitProfilesTab()
		{
			ProfilesPageControl profilesPage = new ProfilesPageControl
			{
				Name = "ProfilesTabPage",
				Dock = DockStyle.Fill,
				AutoScroll = false,
				MinimumSize = new Size(400, 345)
			};
			profilesPage.SuspendLayout();
			// The page lays itself out in the window's device px (UpdateProfilesLayout): nothing of it is scaled by WinForms as well
			profilesPage.AutoScaleMode = AutoScaleMode.None;
			profilesPage.Opened += (sender, e) => this._profilesList.SelectedIndex = -1;

			this.ProfilesIntroLabel = new TokenLabel(TokenTextRole.Intro) { Name = "ProfilesIntro", Text = this.ProfilesIntroText(), Font = BodyFont };

			this.BuildProfilesListCard();
			this.BuildProfileSettingsCard();
			this.BuildProfileBackupCard();

			this._profilesDetailColumn = new FlowLayoutPanel
			{
				Name = "ProfilesDetailColumn",
				FlowDirection = FlowDirection.TopDown,
				WrapContents = false,
				AutoSize = false,
				Margin = new Padding(0),
				Padding = new Padding(0)
			};
			this._profilesDetailColumn.Controls.Add(this._profileSettingsCard);
			this._profilesDetailColumn.Controls.Add(this._profileBackupCard);

			// Two columns, the list's card in the first and the other two cards in the second; one under the other where the page is too narrow
			this._profilesColumns = new TableLayoutPanel
			{
				Name = "ProfilesColumns",
				ColumnCount = 2,
				RowCount = 1,
				Margin = new Padding(0),
				Padding = new Padding(0),
				GrowStyle = TableLayoutPanelGrowStyle.FixedSize
			};
			this._profilesColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
			this._profilesColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
			this._profilesColumns.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
			this._profilesColumns.Controls.Add(this._profilesCard, 0, 0);
			this._profilesColumns.Controls.Add(this._profilesDetailColumn, 1, 0);

			profilesPage.Controls.Add(this.ProfilesIntroLabel);
			profilesPage.Controls.Add(this._profilesColumns);
			profilesPage.Resize += (sender, e) => this.UpdateProfilesLayout();
			foreach (Control card in new Control[] { this._profilesCard, this._profileSettingsCard, this._profileBackupCard })
			{
				// A text or a font that changes a button's or a line's size lays the page out again
				card.Layout += (sender, e) => this.UpdateProfilesLayout();
			}

			profilesPage.ResumeLayout(false);
			this._profilesPage = profilesPage;
			this.FillProfilesList();
			this.ShowCardProfile();
			this.UpdateProfileActionButtons();
		}

		private void BuildProfilesListCard()
		{
			this._profilesCard = new MockupCard
			{
				Name = "ProfilesGroupBox",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.{ProfilesPage}.ProfilesGroupBox", "Profiles")
			};
			this._profilesCardTitle = new TokenLabel(TokenTextRole.CardTitle) { Name = "ProfilesCardTitle", Font = SectionTitleFont };

			this._profileNewButton = this.NewProfilesButton("ProfileNewButton", "+ New", true, MockupButtonKind.Primary);
			this._profileNewButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileNewRequested?.Invoke());
			this._profileImportButton = this.NewProfilesButton("ProfileImportButton", "Import…", true);
			this._profileImportButton.Click += (sender, e) => this.HandleImportButtonClick(this._profileImportButton);

			this._profilesList = new ProfileListControl { Name = "ProfilesList", Font = BodyFont };
			this._profilesList.ActivateRequested = name => this.RunAfterClick(() => this.ProfileActivateRequested?.Invoke(name));
			this._profilesList.SelectedIndexChanged += (sender, e) =>
			{
				this.ShowCardProfile();
				this.UpdateProfileActionButtons();
				string selected = this.SelectedProfileName;
				if (!string.IsNullOrEmpty(selected))
				{
					this.ProfileSelected?.Invoke(selected);
				}
			};

			this._profileActivateButton = this.NewProfilesButton("ProfileActivateButton", "Activate", true);
			this._profileActivateButton.Click += (sender, e) => this.RunAfterClick(this.RaiseActivateSelected);
			this._profileDuplicateButton = this.NewProfilesButton("ProfileDuplicateButton", "Duplicate", true);
			this._profileDuplicateButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileDuplicateRequested?.Invoke());
			this._profileRenameButton = this.NewProfilesButton("ProfileRenameButton", "Rename", true);
			this._profileRenameButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				string selected = this.SelectedProfileName;
				if (selected != null)
				{
					this.ProfileRenameRequested?.Invoke(selected);
				}
			});
			this._profileDeleteButton = this.NewProfilesButton("ProfileDeleteButton", "Delete", true);
			this._profileDeleteButton.LeadingIcon = MockupButtonIcon.Trash;
			this._profileDeleteButton.Click += (sender, e) => this.RunAfterClick(() =>
			{
				string selected = this.SelectedProfileName;
				if (!string.IsNullOrEmpty(selected))
				{
					// The mock-up's Delete question: the warning icon and Yes in the danger style
					(string title, string prompt) = this.DeleteProfileDialogTexts(selected);
					if (this.ShowMockupConfirmDialog(prompt, title, danger: true))
					{
						this.ProfileDeleteRequested?.Invoke(selected);
					}
				}
			});

			this._profilesCard.Controls.AddRange(new Control[]
			{
				this._profilesCardTitle, this._profileNewButton, this._profileImportButton, this._profilesList,
				this._profileActivateButton, this._profileDuplicateButton, this._profileRenameButton, this._profileDeleteButton
			});
		}

		private void BuildProfileSettingsCard()
		{
			this._profileSettingsCard = new MockupCard { Name = "ProfileSettingsGroupBox" };
			this._profileSettingsTitle = new TokenLabel(TokenTextRole.CardTitle) { Name = "ProfileSettingsTitle", Font = SectionTitleFont };
			this._profileSettingsPill = new StatusPill { Name = "ProfileSettingsActivePill", Font = BodyFont };

			this.IconLabel = new TokenLabel(TokenTextRole.FormLabel)
			{
				Name = "ProfileIconLabel",
				Text = LocalizationExtensions.GetString($"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIconLabel", "Profile icon:"),
				Font = BodyFont
			};
			IconComboBox iconCombo = new IconComboBox { Name = "IconCombo", Font = BodyFont };
			this.IconCombo = iconCombo;
			this.IconCombo.Items.AddRange(this.BuildIconChoices());
			this.IconCombo.SelectedItem = this._appIcon.Name ?? AppIcon.DEFAULT_NAME;
			this.IconCombo.SelectedIndexChanged += this.IconCombo_SelectedIndexChanged;
			iconCombo.FocusedWhileDrawnDisabled = this.SelectActiveProfileForCard;

			ToolTip iconToolTip = FormToolTips.For(this);
			string iconTip = LocalizationExtensions.GetString(
				$"{this.Name}.ContentTabControl.ProfilesTabPage.ProfileIcon.ToolTip",
				"The colour of the profile's square in the profile list");
			iconToolTip.SetToolTip(this.IconCombo, iconTip);
			iconToolTip.SetToolTip(this.IconLabel, iconTip);

			this._profileHotkeyLabel = new TokenLabel(TokenTextRole.FormLabel) { Name = "ProfileHotkeyLabel", Text = "Profile hotkey:", Font = BodyFont };
			this._profileHotkeyControl = new HotkeyInputControl { Name = "ProfileHotkeyInputControl", Font = BodyFont };
			this._profileHotkeyControl.HotkeyChanged += (sender, e) =>
			{
				string selected = this.SelectedProfileName;
				if (string.IsNullOrEmpty(selected))
				{
					// Nothing is selected: no profile gets the key, and the box stays empty
					this._profileHotkeyControl.SetHotkeySilently(Keys.None);
					return;
				}

				this._profileHotkeys[selected] = this._profileHotkeyControl.Hotkey;
				this.FillProfilesList();
				this.ProfileHotkeyChanged?.Invoke(selected, this._profileHotkeyControl.Hotkey);
			};
			this._profileHotkeyFrame = new KeyBoxFrame(this._profileHotkeyControl) { Name = "ProfileHotkeyBox", Font = BodyFont };
			this._profileHotkeyFrame.FocusedWhileDrawnDisabled = this.SelectActiveProfileForCard;

			this._profileSettingsCard.Controls.AddRange(new Control[]
			{
				this._profileSettingsTitle, this._profileSettingsPill, this.IconLabel, this.IconCombo, this._profileHotkeyLabel, this._profileHotkeyFrame
			});
		}

		private void BuildProfileBackupCard()
		{
			this._profileBackupCard = new MockupCard { Name = "ProfileBackupGroupBox" };
			this._profileBackupTitle = new TokenLabel(TokenTextRole.CardTitle) { Name = "ProfileBackupTitle", Font = SectionTitleFont };
			this._profileBackupActive = new TokenLabel(TokenTextRole.HeaderMeta) { Name = "ProfileBackupActive", Font = HintFont };
			this._profileExportTitle = new TokenLabel(TokenTextRole.ActionTitle) { Name = "ProfileExportTitle", Font = BodyBoldFont };
			this._profileExportText = new TokenLabel(TokenTextRole.ActionDescription) { Name = "ProfileExportText", Font = HintFont };
			this._profileExportButton = this.NewProfilesButton("ProfileExportButton", "Export Active…", false);
			this._profileExportButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileExportRequested?.Invoke());
			this._profileResetTitle = new TokenLabel(TokenTextRole.ActionTitle) { Name = "ProfileResetTitle", Font = BodyBoldFont };
			this._profileResetText = new TokenLabel(TokenTextRole.ActionDescription) { Name = "ProfileResetText", Font = HintFont };
			this._profileResetButton = this.NewProfilesButton("ProfileResetButton", "Reset Active…", false, MockupButtonKind.Danger);
			this._profileResetButton.Click += (sender, e) => this.RunAfterClick(() => this.ProfileResetRequested?.Invoke());

			this._profileBackupCard.Controls.AddRange(new Control[]
			{
				this._profileBackupTitle, this._profileBackupActive, this._profileExportTitle, this._profileExportText, this._profileExportButton,
				this._profileResetTitle, this._profileResetText, this._profileResetButton
			});
		}

		private void RaiseActivateSelected()
		{
			string selected = this.SelectedProfileName;
			if (selected != null)
			{
				this.ProfileActivateRequested?.Invoke(selected);
			}
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName)
		{
			this.SetProfiles(names, activeName, null);
		}

		public void SetProfiles(IReadOnlyList<string> names, string activeName, IReadOnlyDictionary<string, string> icons)
		{
			this._activeProfileName = activeName;
			this._profileNames = names?.ToList() ?? new List<string>();
			this.StoreProfileIcons(icons);
			// The list keeps its selection while the profile is still there (nothing is selected for the active profile)
			this.FillProfilesList();
			this.ShowCardProfile();
			this.UpdateProfileActionButtons();

			this.RebuildProfilesTrayMenu(this._profileNames, activeName);
		}

		private void RebuildProfilesTrayMenu(IReadOnlyList<string> names, string activeName)
		{
			if (this.NotifyIcon?.ContextMenuStrip == null)
			{
				return;
			}

			if (this._profilesTrayMenuItem == null)
			{
				this._profilesTrayMenuItem = new ToolStripMenuItem(LocalizationExtensions.GetString($"{this.Name}.ProfilesTrayMenuItem", "Profiles")) { Name = "ProfilesTrayMenuItem" };
				this.NotifyIcon.ContextMenuStrip.Items.Insert(0, this._profilesTrayMenuItem);
			}

			this._profilesTrayMenuItem.DropDownItems.Clear();
			foreach (string name in names)
			{
				string captured = name;
				ToolStripMenuItem item = new ToolStripMenuItem(name)
				{
					Checked = string.Equals(name, activeName, StringComparison.OrdinalIgnoreCase)
				};
				item.Click += (sender, e) => this.ProfileActivateRequested?.Invoke(captured);
				this._profilesTrayMenuItem.DropDownItems.Add(item);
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

		// The icon box edits the profile the settings card shows: the live IconName for the active profile (saved with the configuration, as
		// every setting), that profile's file for another one (through the presenter). It picks only the profile's colour square: the window,
		// taskbar and tray keep EVE-O's original icon
		private void IconCombo_SelectedIndexChanged(object sender, EventArgs e)
		{
			if (this._suppressEvents)
			{
				return;
			}

			string selected = (this.IconCombo.SelectedItem as IconChoiceItem)?.Id ?? this.IconCombo.SelectedItem?.ToString();
			if (string.IsNullOrEmpty(selected))
			{
				return;
			}

			if (this._cardProfile == null)
			{
				// Nothing is selected: the box is drawn disabled and takes no click, key or wheel, so a change that reaches it is the box set as the
				// live IconName setting's control (SettingControls): it is the active profile's, which the card then shows
				this.SelectActiveProfileForCard();
				if (this._cardProfile == null)
				{
					return;
				}

				bool suppress = this._suppressEvents;
				this._suppressEvents = true;
				this.IconCombo.SelectedItem = selected;
				this._suppressEvents = suppress;
			}

			if (this.CardShowsOtherProfile)
			{
				string profile = this._cardProfile;
				this.SetProfileIcon(profile, selected);
				this.FillProfilesList();
				this.ProfileIconChanged?.Invoke(profile, selected);
				return;
			}

			this.IconName = selected;
			this.FillProfilesList();
			this.OptionChanged_Handler(sender, e);
		}

		// --- The page's layout (05-profiles.md "Layout"), in the window's device px. Every edge is worked out unrounded from the host's inner
		// origin and rounded once, so the page stands where the measured mock-up does (UiTokens.LayoutHairline) ---
		private void UpdateProfilesLayout()
		{
			if (this._updatingProfilesLayout || this.BatchingPageLayout || this._profilesColumns == null || this._profilesPage == null)
			{
				return;
			}

			this._updatingProfilesLayout = true;
			try
			{
				this.LayOutProfilesPage(this._profilesPage);
			}
			finally
			{
				this._updatingProfilesLayout = false;
			}
		}

		// The width a row of controls needs on one line (a wrapping row: its widest control); the Files and logs window measures its rows with it
		private int RowNeed(Control row)
		{
			if (row == null)
			{
				return 0;
			}

			// An empty proposed size means "no limit", which would measure a wrapping row as one long line
			if (row is FlowLayoutPanel flow && flow.WrapContents)
			{
				return flow.Controls.Cast<Control>().Select(child => child.Width + child.Margin.Horizontal).DefaultIfEmpty(0).Max() + flow.Padding.Horizontal + flow.Margin.Horizontal;
			}

			return row.GetPreferredSize(Size.Empty).Width + row.Margin.Horizontal;
		}

		private static int Edge(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

		// A control at these page edges (unrounded), inside its parent, whose place on the page is known
		private static void PlaceOnPage(Control control, Point parentOrigin, float left, float top, float right, float bottom)
		{
			Rectangle bounds = Rectangle.FromLTRB(Edge(left) - parentOrigin.X, Edge(top) - parentOrigin.Y, Edge(right) - parentOrigin.X, Math.Max(Edge(bottom), Edge(top) + 1) - parentOrigin.Y);
			if (control.Bounds != bounds)
			{
				control.Bounds = bounds;
			}
		}

		private static Point OriginOnPage(Control control, Control page)
		{
			Point origin = Point.Empty;
			for (Control walk = control; walk != null && walk != page; walk = walk.Parent)
			{
				origin.Offset(walk.Location);
			}

			return origin;
		}

		private static int TextWidth(Control control)
		{
			return string.IsNullOrEmpty(control.Text) ? 0 : TextRenderer.MeasureText(control.Text, control.Font, new Size(int.MaxValue, int.MaxValue),
				TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
		}

		private void LayOutProfilesPage(UserControl page)
		{
			float scale = page is ProfilesPageControl own ? own.LayoutScale : Ui.Dpi(page) / 96f;
			float S(float logical) => logical * scale;
			float line = S(UiTokens.LayoutHairline);
			float pad = S(UiTokens.PagePadding);
			float gap = S(UiTokens.Gap);
			float content = Math.Max(1f, Math.Min(page.ClientSize.Width - (2 * pad), S(UiTokens.ContentCap)));
			float inset = line + S(UiTokens.CardPaddingSide);
			float frame = 2 * inset;

			foreach (MockupButton button in new[] { this._profileNewButton, this._profileImportButton, this._profileActivateButton, this._profileDuplicateButton,
				this._profileRenameButton, this._profileDeleteButton, this._profileExportButton, this._profileResetButton })
			{
				button.FitSize();
			}

			// The intro, the whole content's width, as many lines as its text takes
			TokenLabel intro = (TokenLabel)this.ProfilesIntroLabel;
			float introHeight = S(UiTokens.IntroPaddingTop) + (intro.LinesAt(Edge(content)) * S(UiTokens.IntroLine));
			PlaceOnPage(intro, Point.Empty, pad, pad, pad + content, pad + introHeight);
			float top = pad + introHeight + gap;

			// The columns: the list's from 356 (the 930 x 560 window) to 396 (the content cap), the other one the rest; one column when the two
			// don't fit what can't shrink (the buttons, the label column and the 164 px boxes)
			float labelColumn = Math.Max(S(UiTokens.LabelColumnWidth), Math.Max(TextWidth(this.IconLabel), TextWidth(this._profileHotkeyLabel)));
			float actionButtons = Math.Max(this._profileExportButton.Width, this._profileResetButton.Width);
			float rightMin = frame + Math.Max(labelColumn + S(UiTokens.FormLabelGap) + S(UiTokens.InputWidth), S(UiTokens.InputWidth) + S(UiTokens.ActionRowGap) + actionButtons);
			float headerNeed = TextWidth(this._profilesCardTitle) + S(UiTokens.HeaderGap) + this._profileNewButton.Width + S(UiTokens.ButtonGap) + this._profileImportButton.Width;
			float actionNeed = this._profileActivateButton.Width + S(UiTokens.HeaderGap) + this._profileDuplicateButton.Width + this._profileRenameButton.Width
				+ this._profileDeleteButton.Width + (2 * S(UiTokens.ButtonGap));
			float leftMin = frame + Math.Max(headerNeed, actionNeed);
			float leftWidth = S(UiTokens.ProfilesListWidth) + ((content - S(UiTokens.ProfilesListBaseContent))
				* (UiTokens.ProfilesListWidthAtCap - UiTokens.ProfilesListWidth) / (UiTokens.ContentCap - UiTokens.ProfilesListBaseContent));
			leftWidth = Math.Min(Math.Min(leftWidth, S(UiTokens.ProfilesListWidthAtCap)), content - gap - rightMin);
			bool twoColumns = leftWidth >= leftMin;
			if (!twoColumns)
			{
				leftWidth = content;
			}

			float rightLeft = twoColumns ? pad + leftWidth + gap : pad;
			float rightRight = pad + content;

			// The heights: the settings card's two rows, the Backup & reset card's two action rows (a description wraps under its title)
			float header = line + S(UiTokens.CardPaddingTop) + S(UiTokens.CardHeaderHeight) + S(UiTokens.CardHeaderGap);
			float settingsHeight = header + (2 * S(UiTokens.FormRowHeight)) + S(UiTokens.FormRowGap) + S(UiTokens.CardPaddingBottom) + line;
			float innerRight = rightRight - rightLeft - frame;
			float exportRow = this.ActionRowHeight(this._profileExportText, this._profileExportButton, innerRight, S);
			float resetRow = this.ActionRowHeight(this._profileResetText, this._profileResetButton, innerRight, S);
			float backupHeight = header + exportRow + (2 * S(UiTokens.SeparatorMargin)) + line + resetRow + S(UiTokens.CardPaddingBottom) + line;
			float rightHeight = settingsHeight + gap + backupHeight;

			// The list's card grows with its rows to the page's bottom (in one column: to where the other two cards still fit under it); then its
			// list scrolls inside
			float leftFixed = header + S(UiTokens.CardHeaderGap) + S(UiTokens.SmallButtonHeight) + S(UiTokens.CardPaddingBottom) + line;
			float bottom = page.ClientSize.Height - pad;
			float listRoom = bottom - top - leftFixed - (twoColumns ? 0 : gap + rightHeight);
			float listMin = S(UiTokens.ProfilesListMinHeight);
			float listHeight = Math.Max(listMin, Math.Min(this._profilesList.NaturalHeight, listRoom));
			float leftHeight = leftFixed + listHeight;

			float rightTop = twoColumns ? top : top + leftHeight + gap;
			float contentBottom = twoColumns ? Math.Max(top + leftFixed + listMin, top + rightHeight) : top + leftFixed + listMin + gap + rightHeight;
			Size minimum = new Size(Edge(frame + Math.Max(leftMin, rightMin) + (2 * pad)), Edge(contentBottom + pad));
			if (page.MinimumSize != minimum)
			{
				page.MinimumSize = minimum;
			}

			this.ArrangeProfilesColumns(twoColumns, pad, top, leftWidth, leftHeight, rightLeft, rightRight, rightTop, settingsHeight, backupHeight, gap);

			this.PlaceProfilesListCard(page, S, pad, top, pad + leftWidth, listHeight);
			this.PlaceProfileSettingsCard(page, S, rightLeft, rightTop, rightRight, labelColumn);
			this.PlaceProfileBackupCard(page, S, rightLeft, rightTop + settingsHeight + gap, rightRight, exportRow, resetRow);
		}

		// An action row's height: its title and its description (wrapped at the room its button leaves), at least the button's
		private float ActionRowHeight(TokenLabel description, MockupButton button, float innerWidth, Func<float, float> S)
		{
			int copy = Math.Max(1, Edge(innerWidth - S(UiTokens.ActionRowGap) - button.Width));
			float text = S(UiTokens.BodyLine) + S(UiTokens.ProfileRowLineGap) + (description.LinesAt(copy) * S(UiTokens.DescriptionLine));
			return Math.Max(button.Height, text);
		}

		// The two columns (or the one): the table's cells and the second column's flow, so the cards stand at the page edges worked out
		private void ArrangeProfilesColumns(bool twoColumns, float left, float top, float leftWidth, float leftHeight, float rightLeft, float rightRight,
			float rightTop, float settingsHeight, float backupHeight, float gap)
		{
			TableLayoutPanel table = this._profilesColumns;
			int tableLeft = Edge(left);
			int tableTop = Edge(top);
			int leftColumn = Edge(left + leftWidth) - tableLeft;
			int rightBottom = Edge(rightTop + settingsHeight + gap + backupHeight);
			int height = Math.Max(Edge(top + leftHeight), rightBottom) - tableTop;
			int width = Edge(rightRight) - tableLeft;

			table.SuspendLayout();
			try
			{
				if (twoColumns && table.ColumnCount != 2)
				{
					table.RowCount = 1;
					table.ColumnCount = 2;
					table.SetCellPosition(this._profilesDetailColumn, new TableLayoutPanelCellPosition(1, 0));
				}
				else if (!twoColumns && table.ColumnCount != 1)
				{
					table.ColumnCount = 1;
					table.RowCount = 2;
					table.SetCellPosition(this._profilesDetailColumn, new TableLayoutPanelCellPosition(0, 1));
				}

				while (table.RowStyles.Count < table.RowCount)
				{
					table.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
				}

				int leftBottom = Edge(top + leftHeight);
				int detailTop = Edge(rightTop);
				table.ColumnStyles[0].Width = twoColumns ? leftColumn : width;
				table.ColumnStyles[1].Width = twoColumns ? width - leftColumn : 0;
				table.RowStyles[0].Height = twoColumns ? height : leftBottom - tableTop;
				if (!twoColumns)
				{
					table.RowStyles[1].Height = height - (leftBottom - tableTop);
				}

				this._profilesCard.Size = new Size(leftColumn, leftBottom - tableTop);
				this._profilesDetailColumn.Margin = twoColumns ? new Padding(Edge(rightLeft) - Edge(left + leftWidth), 0, 0, 0) : new Padding(0, detailTop - leftBottom, 0, 0);
				int detailWidth = Edge(rightRight) - Edge(rightLeft);
				int settingsBottom = Edge(rightTop + settingsHeight);
				this._profileSettingsCard.Size = new Size(detailWidth, settingsBottom - detailTop);
				this._profileBackupCard.Margin = new Padding(0, Edge(rightTop + settingsHeight + gap) - settingsBottom, 0, 0);
				this._profileBackupCard.Size = new Size(detailWidth, rightBottom - Edge(rightTop + settingsHeight + gap));
				this._profilesDetailColumn.Size = new Size(detailWidth, rightBottom - detailTop);
				table.Bounds = new Rectangle(tableLeft, tableTop, width, height);
			}
			finally
			{
				table.ResumeLayout(true);
			}

			this._profilesDetailColumn.PerformLayout();
		}

		private void PlaceProfilesListCard(UserControl page, Func<float, float> S, float left, float top, float right, float listHeight)
		{
			Point origin = OriginOnPage(this._profilesCard, page);
			float line = S(UiTokens.LayoutHairline);
			// From the card's rounded edge, so every card's rows start the same px in (the alignment rule)
			float inLeft = Edge(left) + line + S(UiTokens.CardPaddingSide);
			float inRight = right - line - S(UiTokens.CardPaddingSide);
			float headerTop = top + line + S(UiTokens.CardPaddingTop);
			float headerHeight = S(UiTokens.CardHeaderHeight);

			float importLeft = inRight - this._profileImportButton.Width;
			float newLeft = importLeft - S(UiTokens.ButtonGap) - this._profileNewButton.Width;
			PlaceOnPage(this._profileImportButton, origin, importLeft, headerTop + ((headerHeight - this._profileImportButton.Height) / 2), inRight,
				headerTop + ((headerHeight + this._profileImportButton.Height) / 2));
			PlaceOnPage(this._profileNewButton, origin, newLeft, headerTop + ((headerHeight - this._profileNewButton.Height) / 2), newLeft + this._profileNewButton.Width,
				headerTop + ((headerHeight + this._profileNewButton.Height) / 2));
			this.PlaceCardTitle(this._profilesCardTitle, origin, S, inLeft, headerTop, newLeft - S(UiTokens.HeaderGap));

			float listTop = headerTop + headerHeight + S(UiTokens.CardHeaderGap);
			PlaceOnPage(this._profilesList, origin, inLeft, listTop, inRight, listTop + listHeight);

			float buttonsTop = listTop + listHeight + S(UiTokens.CardHeaderGap);
			float x = inRight;
			foreach (MockupButton button in new[] { this._profileDeleteButton, this._profileRenameButton, this._profileDuplicateButton })
			{
				PlaceOnPage(button, origin, x - button.Width, buttonsTop, x, buttonsTop + button.Height);
				x -= button.Width + S(UiTokens.ButtonGap);
			}

			PlaceOnPage(this._profileActivateButton, origin, inLeft, buttonsTop, inLeft + this._profileActivateButton.Width, buttonsTop + this._profileActivateButton.Height);
		}

		// A card's title: in the middle of the header row, as wide as its text up to the room it has (an ellipsis past it), as high as its line
		// (UiTokens.LineBoxHeight)
		private void PlaceCardTitle(TokenLabel title, Point origin, Func<float, float> S, float left, float headerTop, float right)
		{
			float height = UiTokens.LineBoxHeight(title, title.Font, UiTokens.CardTitleLine);
			float titleTop = headerTop + ((S(UiTokens.CardHeaderHeight) - height) / 2);
			PlaceOnPage(title, origin, left, titleTop, Math.Max(left + 1, Math.Min(left + TextWidth(title), right)), titleTop + height);
		}

		private void PlaceProfileSettingsCard(UserControl page, Func<float, float> S, float left, float top, float right, float labelColumn)
		{
			Point origin = OriginOnPage(this._profileSettingsCard, page);
			float line = S(UiTokens.LayoutHairline);
			// From the card's rounded edge, so every card's rows start the same px in (the alignment rule)
			float inLeft = Edge(left) + line + S(UiTokens.CardPaddingSide);
			float inRight = right - line - S(UiTokens.CardPaddingSide);
			float headerTop = top + line + S(UiTokens.CardPaddingTop);
			float headerHeight = S(UiTokens.CardHeaderHeight);

			float titleRight = inRight;
			if (this._settingsPillShown)
			{
				float pillWidth = this._profileSettingsPill.PillWidth;
				float pillHeight = S(UiTokens.PillHeight);
				float pillTop = headerTop + ((headerHeight - pillHeight) / 2);
				PlaceOnPage(this._profileSettingsPill, origin, inRight - pillWidth, pillTop, inRight, pillTop + pillHeight);
				titleRight = inRight - pillWidth - S(UiTokens.HeaderGap);
			}

			this.PlaceCardTitle(this._profileSettingsTitle, origin, S, inLeft, headerTop, titleRight);

			float rowTop = headerTop + headerHeight + S(UiTokens.CardHeaderGap);
			foreach ((Label label, Control input) in new (Label, Control)[] { (this.IconLabel, this.IconCombo), (this._profileHotkeyLabel, this._profileHotkeyFrame) })
			{
				float rowHeight = S(UiTokens.FormRowHeight);
				float labelHeight = UiTokens.LineBoxHeight(label, label.Font, UiTokens.BodyLine);
				PlaceOnPage(label, origin, inLeft, rowTop + ((rowHeight - labelHeight) / 2), inLeft + labelColumn, rowTop + ((rowHeight + labelHeight) / 2));
				float inputLeft = inLeft + labelColumn + S(UiTokens.FormLabelGap);
				float inputHeight = S(UiTokens.InputHeight);
				float inputTop = rowTop + ((rowHeight - inputHeight) / 2);
				PlaceOnPage(input, origin, inputLeft, inputTop, inputLeft + S(UiTokens.InputWidth), inputTop + inputHeight);
				rowTop += rowHeight + S(UiTokens.FormRowGap);
			}

			((IconComboBox)this.IconCombo).FitHeight(Edge(S(UiTokens.InputHeight)));
		}

		private void PlaceProfileBackupCard(UserControl page, Func<float, float> S, float left, float top, float right, float exportRow, float resetRow)
		{
			Point origin = OriginOnPage(this._profileBackupCard, page);
			float line = S(UiTokens.LayoutHairline);
			// From the card's rounded edge, so every card's rows start the same px in (the alignment rule)
			float inLeft = Edge(left) + line + S(UiTokens.CardPaddingSide);
			float inRight = right - line - S(UiTokens.CardPaddingSide);
			float headerTop = top + line + S(UiTokens.CardPaddingTop);
			float headerHeight = S(UiTokens.CardHeaderHeight);

			// As high as Windows draws its line, so the rounding of its top (which moves with the intro's lines) never cuts it
			float metaHeight = UiTokens.LineBoxHeight(this._profileBackupActive, this._profileBackupActive.Font, UiTokens.SmallLine);
			float metaLeft = Math.Max(inLeft, inRight - TextWidth(this._profileBackupActive));
			float metaTop = headerTop + ((headerHeight - metaHeight) / 2);
			PlaceOnPage(this._profileBackupActive, origin, metaLeft, metaTop, inRight, metaTop + metaHeight);
			this.PlaceCardTitle(this._profileBackupTitle, origin, S, inLeft, headerTop, metaLeft - S(UiTokens.HeaderGap));

			float rowTop = headerTop + headerHeight + S(UiTokens.CardHeaderGap);
			this.PlaceActionRow(origin, S, inLeft, inRight, rowTop, exportRow, this._profileExportTitle, this._profileExportText, this._profileExportButton);
			float separatorTop = rowTop + exportRow + S(UiTokens.SeparatorMargin);
			// The line between the two rows: the card draws it (MockupCard.Separator), in its own px
			this._profileBackupCard.Separator = Rectangle.FromLTRB(Edge(inLeft) - origin.X, Edge(separatorTop) - origin.Y, Edge(inRight) - origin.X,
				Math.Max(Edge(separatorTop + line), Edge(separatorTop) + 1) - origin.Y);
			rowTop = separatorTop + line + S(UiTokens.SeparatorMargin);
			this.PlaceActionRow(origin, S, inLeft, inRight, rowTop, resetRow, this._profileResetTitle, this._profileResetText, this._profileResetButton);
		}

		private void PlaceActionRow(Point origin, Func<float, float> S, float left, float right, float top, float height, TokenLabel title, TokenLabel description, MockupButton button)
		{
			float buttonLeft = right - button.Width;
			float buttonTop = top + ((height - button.Height) / 2);
			PlaceOnPage(button, origin, buttonLeft, buttonTop, right, buttonTop + button.Height);
			float copyRight = buttonLeft - S(UiTokens.ActionRowGap);
			// The title's line box is the row's first BodyLine; the label is as high as its line, centred on that box
			float titleMiddle = top + (S(UiTokens.BodyLine) / 2);
			float titleHeight = UiTokens.LineBoxHeight(title, title.Font, UiTokens.BodyLine);
			PlaceOnPage(title, origin, left, titleMiddle - (titleHeight / 2), copyRight, titleMiddle + (titleHeight / 2));
			float descriptionTop = top + S(UiTokens.BodyLine) + S(UiTokens.ProfileRowLineGap);
			PlaceOnPage(description, origin, left, descriptionTop, copyRight, top + height);
		}
	}
}
