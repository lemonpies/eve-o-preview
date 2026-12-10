using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Import Configuration window's own rules (06-profiles-import-preview): the report it previews, the player's name, section switches,
	/// profile ticks and tab, and the state of its drawn views they make: a drawn view, or a base view with the blocks other drawn views draw
	/// differently (ViewStates.ShowView). The page sets its texts by the approved rows (ProfilesImportPreviewRows); it decides nothing about
	/// saving, which the presenter does after Import
	/// </summary>
	internal sealed partial class ProfilesImportPreviewWindow
	{
		/// <summary>The broken settings the line names before "+ {0} more" (06-13, IP53).</summary>
		internal const int BrokenNamesShown = 3;

		// A found file's date in the Source drop-down, as the mock-up draws it in every language
		internal const string FileDate = "yyyy-MM-dd HH:mm";

		// The record's views this window shows, by what they draw (the main view and its states 2 to 19)
		private const string Main = "dialog-import-configuration";
		private const string NameInvalid = "dialog-import-configuration-dark-660-566-px-grows-20-px-for-refusal-";
		private const string NameTaken = "dialog-import-configuration-3-name-refused-profile-name-already-exis-dark-660-566-px-grows-20-px-for-refusal-";
		private const string ThreeHints = "dialog-import-configuration-dark-660-562-px-grows-16-px-for-3rd-foot";
		private const string FourHints = "dialog-import-configuration-dark-660-578-px-grows-32-px-for-4-footer";
		private const string Permissions = "dialog-import-configuration-7-opt-out-settings-switch-shown-app-wide-dark-660-546-px";
		private const string UnchangedTab = "dialog-import-configuration-8-unchanged-tab-selected-dark-660-546-px";
		private const string ChangedTab = "dialog-import-configuration-dark-660-546-px-widened-to-660-px-so-rea";
		private const string NotImportedTab = "dialog-import-configuration-10-not-imported-tab-selected-dark-660-546-px";
		private const string EmptyTab = "dialog-import-configuration-11-a-tab-with-no-entries-not-imported-0-dark-660-546-px";
		private const string BrokenOne = "dialog-import-configuration-dark-660-566-px-grows-20-px-for-broken-s";
		private const string BrokenSeveral = "dialog-import-configuration-13-broken-settings-several-settings-coul-dark-660-566-px-grows-20-px-for-broken-s";
		private const string Several = "dialog-import-configuration-dark-660-590-px";
		private const string SeveralOneHint = "dialog-import-configuration-15-several-profiles-another-row-selected-dark-660-590-px";
		private const string NoneTicked = "dialog-import-configuration-dark-660-610-px-grows-20-px-for-refusal-";
		private const string SourcePick = "dialog-import-configuration-17-import-automatically-several-files-fo-dark-660-546-px";
		private const string SourceCut = "dialog-import-configuration-19-long-source-path-cut-with-and-hovered-dark-660-546-px";

		// The tabs' labels (Summary, Unchanged ({0}), Changed ({0}), Not imported ({0})), each drawn as "tab:" or "tab.sel:" + its row
		private static readonly string[] TabRows = { "12b71c3e0f", "e2438f0d42", "f564d78e1b", "e4280aab9b" };

		// The footer hints by how many lines show (IP44-IP46): the drawn nodes of a state with that many, filled in order
		private static readonly string[][] HintNodes =
		{
			new[] { "hint:146545e898" },
			new[] { "hint:146545e898", "hint:d84b41333a" },
			new[] { "hint:146545e898", "hint:d84b41333a", "hint:f08192c41f" },
			new[] { "hint:1280c7a56a", "hint:146545e898", "hint:d84b41333a", "hint:f08192c41f" },
		};

		// The switches in the order drawn (cb#0 to cb#4, the Permissions switch cb#5 where the import brings app-wide answers)
		private static readonly ProfileImportSection[] SwitchOrder =
		{
			ProfileImportSection.Previews, ProfileImportSection.PerClient, ProfileImportSection.CycleAndHotkeys, ProfileImportSection.ColorsAndOverlay,
			ProfileImportSection.Behaviour, ProfileImportSection.Permissions
		};

		private readonly Dictionary<ProfileImportSection, bool> _sections = new Dictionary<ProfileImportSection, bool>();
		private readonly HashSet<string> _ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private readonly HashSet<CheckBoxElement> _wiredTicks = new HashSet<CheckBoxElement>();
		private readonly Dictionary<string, bool> _cutPaths = new Dictionary<string, bool>(StringComparer.Ordinal);

		private ProfileImportReport _report;
		private ProfileImportReport _shown;
		private string _selected;
		private string _name = string.Empty;
		private Func<string, bool> _isNameTaken = _ => false;
		private IReadOnlyList<DiscoveredConfigFile> _sources = Array.Empty<DiscoveredConfigFile>();
		private int _tab;
		private bool _syncing;
		private CheckBoxElement _permissionsCheckBox;
		private DropDownElement _sourceDropDown;

		/// <summary>Another file picked in the Source drop-down (IP62): the window is read again from it, as the Import… menu's row reads one.</summary>
		internal Action<string> SourcePicked { get; set; }

		/// <summary>Whether the file has several profiles (the profile list in place of the name row, IP54).</summary>
		internal bool IsSeveral => this._report?.AvailableProfiles != null && this._report.AvailableProfiles.Count > 1;

		/// <summary>The language of the window's texts.</summary>
		internal string Language => this.Canvas.Language ?? LocalizationExtensions.CurrentLanguage;

		/// <summary>The profiles ticked, in the file's order.</summary>
		internal IReadOnlyList<string> Ticked => this.IsSeveral ? this._report.AvailableProfiles.Where(this._ticked.Contains).ToList() : (IReadOnlyList<string>)Array.Empty<string>();

		/// <summary>The sections switched on.</summary>
		internal ISet<ProfileImportSection> EnabledSections => new HashSet<ProfileImportSection>(this._sections.Where(s => s.Value).Select(s => s.Key));

		/// <summary>The view shown (a drawn view's name, or the base view a combined state is named as).</summary>
		internal string ShownView => this.States.Shown?.Name;

		/// <summary>
		/// The player's answer after Import (or Enter): the name and sections, or the profiles ticked; null while Import can't be pressed (a name
		/// refused, no profile ticked)
		/// </summary>
		internal ProfileImportChoice Choice
		{
			get
			{
				if (this._report == null || !this.CanImport)
				{
					return null;
				}

				if (this.IsSeveral)
				{
					List<string> ticked = this.Ticked.ToList();
					return new ProfileImportChoice(ticked[0], this.EnabledSections, ticked);
				}

				return new ProfileImportChoice(this._name.Trim(), this.EnabledSections);
			}
		}

		private bool CanImport => this.IsSeveral ? this._ticked.Count > 0 : this.NameRefusal == null;

		// The row of the line under the name box (Q3 A: first under it), or null: the name can't be a profile's (06-2), or a profile has it (06-3)
		private string NameRefusal
		{
			get
			{
				if (this.IsSeveral)
				{
					return null;
				}

				string name = this._name.Trim();
				if (!ConfigurationStorage.IsValidProfileName(name))
				{
					return "b5544a3bb0";
				}

				return this._isNameTaken(name) ? "78e6d03b2b" : null;
			}
		}

		/// <summary>
		/// The window as a dialog in a language: Import answers OK (as Enter, while it can be pressed), Cancel and the "×" Cancel (as Esc; IP74,
		/// IP75). The caller fills it (Fill), shows it (DialogWindow.ShowOver) and disposes the dialog
		/// </summary>
		internal static ProfilesImportPreviewWindow Open(string language)
		{
			DialogWindow dialog = new DialogWindow(string.Empty, DialogKind.Message, IconName.MenuProfiles);
			bool handedOver = false;
			try
			{
				dialog.DialogCanvas.Language = language;
				ProfilesImportPreviewWindow window = ProfilesImportPreviewWindow.Host(dialog);
				dialog.BindHostedButtons(window._importButton, window._cancelButton, window._closeXButton);
				dialog.Text = ProfilesPage.Row("4122ce7eaa", language);
				window.Dialog = dialog;
				handedOver = true;
				return window;
			}
			finally
			{
				// A window the caller never gets is disposed here, whatever the build threw
				if (!handedOver)
				{
					dialog.Dispose();
				}
			}
		}

		/// <summary>The dialog the window is hosted in (Open), or null on a page's canvas.</summary>
		internal DialogWindow Dialog { get; private set; }

		/// <summary>
		/// Fills the window with a report: the name the presenter proposes (one profile), the file's own last profile ticked and selected
		/// (several, IP55), every section on, Summary shown; sources: the files "Import automatically" found, newest first, when there are several
		/// (IP60), else none
		/// </summary>
		internal void Fill(ProfileImportReport report, string defaultName, Func<string, bool> isNameTaken, IReadOnlyList<DiscoveredConfigFile> sources = null,
			ISet<ProfileImportSection> enabled = null)
		{
			this._report = report ?? throw new ArgumentNullException(nameof(report));
			this._isNameTaken = isNameTaken ?? (_ => false);
			this._name = defaultName ?? string.Empty;
			this._sources = (sources ?? Array.Empty<DiscoveredConfigFile>()).OrderByDescending(s => s.LastModified).ToList();
			this._tab = 0;
			foreach (ProfileImportSection section in ProfilesImportPreviewWindow.SwitchOrder)
			{
				this._sections[section] = enabled == null || enabled.Contains(section);
			}

			this._ticked.Clear();
			this._selected = null;
			this._shown = report;
			if (this.IsSeveral)
			{
				this._selected = report.AvailableProfiles.FirstOrDefault(p => string.Equals(p, report.DefaultProfileName, StringComparison.OrdinalIgnoreCase))
					?? report.AvailableProfiles[0];
				this._ticked.Add(this._selected);
				this._shown = report.GetReportForProfile(this._selected);
			}

			this.Quietly(() =>
			{
				this._nameTextField.TextValue = this._name;
				this._tabTabStrip.SelectedIndex = 0;
				this.SetSwitches();
				if (this._sourceDropDown != null && this._sources.Count > 1)
				{
					// a file's date as the mock-up draws it, in every language
					string language = this.Language;
					this._sourceDropDown.SetItems(this._sources.Select(s => new DropDownItem(ProfilesPage.Row("4aec5d0a8b", language, s.Path,
						s.LastModified.ToString(ProfilesImportPreviewWindow.FileDate, CultureInfo.InvariantCulture)))));
					int at = this._sources.ToList().FindIndex(s => string.Equals(s.Path, report.SourcePath, StringComparison.OrdinalIgnoreCase));
					this._sourceDropDown.SelectedIndex = Math.Max(at, 0);
				}
			});

			this.Refresh();
		}

		// The page's rules once its elements are found: every change of the player's goes into the model, and the state shown follows it
		private partial void Bound()
		{
			this._permissionsCheckBox = this.States.Find("cb#5") as CheckBoxElement;
			this._sourceDropDown = this.States.Find("cmb@922acd282c") as DropDownElement;
			this.NameChanged = name =>
			{
				this._name = name ?? string.Empty;
				this.Refresh();
			};
			this.PreviewsChanged = on => this.Switch(ProfileImportSection.Previews, on);
			this.PerCharacterChanged = on => this.Switch(ProfileImportSection.PerClient, on);
			this.CycleGroupsChanged = on => this.Switch(ProfileImportSection.CycleAndHotkeys, on);
			this.OverlayChanged = on => this.Switch(ProfileImportSection.ColorsAndOverlay, on);
			this.GeneralChanged = on => this.Switch(ProfileImportSection.Behaviour, on);
			if (this._permissionsCheckBox != null)
			{
				this._permissionsCheckBox.CheckedChanged += (sender, e) => this.Raise(() => this.Switch(ProfileImportSection.Permissions, this._permissionsCheckBox.Checked));
			}

			if (this._sourceDropDown != null)
			{
				this._sourceDropDown.SelectionChanged += (sender, e) => this.Raise(() => this.SourceChosen(this._sourceDropDown.SelectedIndex));
			}

			this.TabChanged = tab =>
			{
				this._tab = tab;
				this.Refresh();
			};
			this.ProfilesSelected = this.ProfileSelected;
			this.Canvas.LayoutDone += (sender, e) => this.WireTicks();
		}

		private void Switch(ProfileImportSection section, bool on)
		{
			this._sections[section] = on;
			this.Refresh();
		}

		private void SourceChosen(int index)
		{
			if (this._report == null || index < 0 || index >= this._sources.Count
				|| string.Equals(this._sources[index].Path, this._report.SourcePath, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			this.SourcePicked?.Invoke(this._sources[index].Path);
		}

		// Another profile row clicked: selected and ticked, the others keep their ticks; the tabs show its preview (IP56)
		private void ProfileSelected(string name)
		{
			if (!this.IsSeveral || string.IsNullOrEmpty(name))
			{
				return;
			}

			this._selected = name;
			this._ticked.Add(name);
			this._shown = this._report.GetReportForProfile(name);
			this.Refresh();
		}

		// A profile row's tick box: the rows are made again as the state changes (TableRows), so each new tick box is wired once, and every
		// tick box shows the model's tick
		private void WireTicks()
		{
			if (!this.IsSeveral || this._syncing)
			{
				return;
			}

			this._syncing = true;
			try
			{
				foreach (string key in this.Profiles.Keys)
				{
					CheckBoxElement tick = this.Profiles.Cell<CheckBoxElement>(key, 0);
					if (tick == null)
					{
						continue;
					}

					tick.Checked = this._ticked.Contains(key);
					if (this._wiredTicks.Add(tick))
					{
						string profile = key;
						tick.CheckedChanged += (sender, e) => this.TickChanged(profile, tick.Checked);
					}
				}
			}
			finally
			{
				this._syncing = false;
			}
		}

		private void TickChanged(string profile, bool on)
		{
			if (this._syncing || this._quiet)
			{
				return;
			}

			bool had = this._ticked.Contains(profile);
			if (had == on)
			{
				return;
			}

			if (on)
			{
				this._ticked.Add(profile);
			}
			else
			{
				this._ticked.Remove(profile);
			}

			this.Refresh();
		}

		private void SetSwitches()
		{
			this._previewsCheckBox.Checked = this._sections[ProfileImportSection.Previews];
			this._perCharacterCheckBox.Checked = this._sections[ProfileImportSection.PerClient];
			this._cycleGroupsCheckBox.Checked = this._sections[ProfileImportSection.CycleAndHotkeys];
			this._overlayCheckBox.Checked = this._sections[ProfileImportSection.ColorsAndOverlay];
			this._generalCheckBox.Checked = this._sections[ProfileImportSection.Behaviour];
			if (this._permissionsCheckBox != null)
			{
				this._permissionsCheckBox.Checked = this._sections[ProfileImportSection.Permissions];
			}
		}

		/// <summary>Shows the state the model makes: its texts, its view and blocks, and the rows of its tables.</summary>
		internal void Refresh()
		{
			if (this._report == null)
			{
				return;
			}

			string language = this.Language;
			bool cut = this._sources.Count <= 1 && this.SourceIsCut(language);
			using (this.States.Hold())
			{
				this.SetTexts(language);
				(string basis, List<ViewBlock> blocks) = this.StateOf(cut);
				this.States.ShowView(basis, blocks.ToArray());
				this.ImportedSettings.SetRows(this.RowsOfTab(language));
				if (this.IsSeveral)
				{
					this.Profiles.SetRows(this._report.AvailableProfiles.Select(p => new TableRow(p, null, p)));
					this.Quietly(() => this.Profiles.SelectedKey = this._selected);
				}
			}

			this.ImportEnabled = this.CanImport;
			this.WireTicks();
		}

		// The base view and blocks of the state (N3: several profiles from 14's view or 16's, a hint block only on the Summary tab; Q3 A: the
		// refusal line first, the broken-settings line second)
		private (string Basis, List<ViewBlock> Blocks) StateOf(bool cut)
		{
			List<ViewBlock> blocks = new List<ViewBlock>();
			string tab = this._tab == 1 ? ProfilesImportPreviewWindow.UnchangedTab
				: this._tab == 2 ? ProfilesImportPreviewWindow.ChangedTab
				: this._tab == 3 ? (this._shown.Dropped.Count == 0 ? ProfilesImportPreviewWindow.EmptyTab : ProfilesImportPreviewWindow.NotImportedTab)
				: null;
			string basis;
			if (this.IsSeveral)
			{
				basis = this._ticked.Count == 0 ? ProfilesImportPreviewWindow.NoneTicked : ProfilesImportPreviewWindow.Several;
				if (tab != null)
				{
					blocks.Add(new ViewBlock(tab, ProfilesImportPreviewWindow.Main));
				}
			}
			else
			{
				basis = tab ?? ProfilesImportPreviewWindow.Main;
				string refusal = this.NameRefusal;
				if (refusal != null)
				{
					blocks.Add(new ViewBlock(refusal == "b5544a3bb0" ? ProfilesImportPreviewWindow.NameInvalid : ProfilesImportPreviewWindow.NameTaken, ProfilesImportPreviewWindow.Main));
				}
			}

			int broken = this._shown.Dropped.Count(e => e.Reason == ProfileImportReader.BrokenReason);
			if (broken > 0)
			{
				blocks.Add(new ViewBlock(broken == 1 ? ProfilesImportPreviewWindow.BrokenOne : ProfilesImportPreviewWindow.BrokenSeveral, ProfilesImportPreviewWindow.Main));
			}

			if (this._report.HasPermissions)
			{
				blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.Permissions, ProfilesImportPreviewWindow.Main));
			}

			if (this._sources.Count > 1)
			{
				blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.SourcePick, ProfilesImportPreviewWindow.Main));
			}
			else if (cut)
			{
				blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.SourceCut, ProfilesImportPreviewWindow.Main));
			}

			if (tab == null)
			{
				int lines = this.HintLines().Count;
				if (lines == 1)
				{
					blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.SeveralOneHint, ProfilesImportPreviewWindow.Several));
				}
				else if (lines == 3)
				{
					blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.ThreeHints, ProfilesImportPreviewWindow.Main));
				}
				else if (lines == 4)
				{
					blocks.Add(new ViewBlock(ProfilesImportPreviewWindow.FourHints, ProfilesImportPreviewWindow.Main));
				}
			}

			return (basis, blocks);
		}

		// The footer hints in order (IP45): nothing to import when every section is off, the defaults note, the count not imported, the unticked
		internal List<string> HintLines()
		{
			string language = this.Language;
			List<string> lines = new List<string>();
			List<ProfileImportSection> off = ProfilesImportPreviewWindow.SwitchOrder.Where(s => this.Shows(s) && !this._sections[s]).ToList();
			if (ProfilesImportPreviewWindow.SwitchOrder.Where(this.Shows).All(s => !this._sections[s]))
			{
				lines.Add(ProfilesPage.Row("1280c7a56a", language));
			}

			lines.Add(ProfilesPage.Row("146545e898", language));
			if (this._shown.DroppedCount > 0)
			{
				lines.Add(ProfilesPage.Row("d84b41333a", language, this._shown.DroppedCount.ToString(CultureInfo.InvariantCulture)));
			}

			if (off.Count > 0)
			{
				lines.Add(ProfilesPage.Row("f08192c41f", language, ListText.JoinIn(off.Select(s => ProfilesImportPreviewRows.SectionName(s, language)).ToList(), language)));
			}

			return lines;
		}

		// A switch the window shows: the five always, Permissions where the import brings app-wide answers (IP27)
		private bool Shows(ProfileImportSection section) => section != ProfileImportSection.Permissions || this._report.HasPermissions;

		private void SetTexts(string language)
		{
			string source = ProfilesPage.Row("922acd282c", language) + " " + this._report.SourcePath;
			this.Canvas.SetNodeText("dlg-msg", source);
			this.Canvas.SetNodeText("dlg-msg.src-cut", source);
			if (this.States.Find("dlg-msg.src-cut") is LabelElement cutLine)
			{
				cutLine.NamePart = this._report.SourcePath;
			}

			string[] counts =
			{
				null, this._shown.KeptCount.ToString(CultureInfo.InvariantCulture), this._shown.ChangedCount.ToString(CultureInfo.InvariantCulture),
				this._shown.DroppedCount.ToString(CultureInfo.InvariantCulture)
			};
			for (int i = 0; i < ProfilesImportPreviewWindow.TabRows.Length; i++)
			{
				string text = counts[i] == null ? ProfilesPage.Row(ProfilesImportPreviewWindow.TabRows[i], language) : ProfilesPage.Row(ProfilesImportPreviewWindow.TabRows[i], language, counts[i]);
				this.Canvas.SetNodeText("tab:" + ProfilesImportPreviewWindow.TabRows[i], text);
				this.Canvas.SetNodeText("tab.sel:" + ProfilesImportPreviewWindow.TabRows[i], text);
			}

			List<string> hints = this.HintLines();
			string[] nodes = ProfilesImportPreviewWindow.HintNodes[hints.Count - 1];
			for (int i = 0; i < nodes.Length; i++)
			{
				this.Canvas.SetNodeText(nodes[i], hints[i]);
			}

			string broken = ProfilesImportPreviewRows.BrokenText(this._shown.Dropped, language);
			if (broken != null)
			{
				this.Canvas.SetNodeText("kmsg.err:720827bd73", broken);
				this.Canvas.SetNodeText("kmsg.err:59cc38c327", broken);
			}
		}

		private List<TableRow> RowsOfTab(string language)
		{
			switch (this._tab)
			{
				case 1:
					return ProfilesImportPreviewRows.UnchangedRows(this._shown, language);
				case 2:
					return ProfilesImportPreviewRows.ChangedRows(this._shown, language);
				case 3:
					return ProfilesImportPreviewRows.NotImportedRows(this._shown, language);
				default:
					return ProfilesImportPreviewRows.SummaryRows(ProfilesImportPreviewRows.Summary(this._shown, this.EnabledSections), language);
			}
		}

		// Whether the Source line's path passes its box (19, B23): measured once per path and language on the cut line's own view
		private bool SourceIsCut(string language)
		{
			string key = language + "|" + this._report.SourcePath;
			if (this._cutPaths.TryGetValue(key, out bool cut))
			{
				return cut;
			}

			this.Canvas.SetNodeText("dlg-msg.src-cut", ProfilesPage.Row("922acd282c", language) + " " + this._report.SourcePath);
			this.States.ShowView(ProfilesImportPreviewWindow.SourceCut);
			this.Canvas.FlushLayout();
			cut = this.States.Find("dlg-msg.src-cut") is LabelElement line && line.IsCut;
			this._cutPaths[key] = cut;
			return cut;
		}

		/// <summary>
		/// The saved report (IP71-IP73), in the window's language: one block per profile (the ticked ones, or every one when none is ticked), each
		/// in the switches' sections, as sync 8's english.md section 3 builds it from the window's rows
		/// </summary>
		internal string ReportText(DateTime now)
		{
			string language = this.Language;
			StringBuilder text = new StringBuilder();
			IReadOnlyList<string> profiles = this.IsSeveral ? (this._ticked.Count > 0 ? this.Ticked : this._report.AvailableProfiles) : (IReadOnlyList<string>)new[] { this._name.Trim() };
			for (int i = 0; i < profiles.Count; i++)
			{
				if (i > 0)
				{
					text.AppendLine();
				}

				ProfileImportReport report = this.IsSeveral ? this._report.GetReportForProfile(profiles[i]) : this._report;
				this.AppendReport(text, report, profiles[i], now, language);
			}

			return text.ToString();
		}

		private void AppendReport(StringBuilder text, ProfileImportReport report, string profile, DateTime now, string language)
		{
			string Row(string key, params string[] args) => ProfilesPage.Row(key, language, args);
			string title = Row("4122ce7eaa");
			text.AppendLine(title);
			text.AppendLine(new string('=', title.Length));
			text.AppendLine(Row("922acd282c") + " " + report.SourcePath);
			text.AppendLine(Row("17d487ba8a") + " " + profile);
			text.AppendLine(Row("6d7ea191cf", now.ToString("g", CultureInfo.GetCultureInfo(language))));
			if (!string.IsNullOrEmpty(report.Dialect))
			{
				text.AppendLine(Row("37f7887ef5") + " " + ProfilesImportPreviewRows.ProgramName(report.Dialect));
			}

			text.AppendLine();
			List<ProfileImportSection> shown = ProfilesImportPreviewWindow.SwitchOrder.Where(s => s != ProfileImportSection.Permissions || report.HasPermissions).ToList();
			List<string> on = shown.Where(s => this._sections[s]).Select(s => ProfilesImportPreviewRows.SectionName(s, language)).ToList();
			List<string> off = shown.Where(s => !this._sections[s]).Select(s => ProfilesImportPreviewRows.SectionName(s, language)).ToList();
			text.AppendLine(Row("5098fd6496") + " " + ListText.JoinIn(on, language));
			if (off.Count > 0)
			{
				text.AppendLine(Row("f08192c41f", ListText.JoinIn(off, language)));
			}

			text.AppendLine(Row("146545e898"));
			text.AppendLine();
			string kept = report.KeptCount.ToString(CultureInfo.InvariantCulture);
			string changed = report.ChangedCount.ToString(CultureInfo.InvariantCulture);
			string dropped = report.DroppedCount.ToString(CultureInfo.InvariantCulture);
			string separator = ListText.Separator(language);
			text.AppendLine(string.Join(separator, Row("e2438f0d42", kept), Row("f564d78e1b", changed), Row("e4280aab9b", dropped)));
			ProfilesImportPreviewWindow.AppendList(text, Row("e2438f0d42", kept), new[] { Row("f2c6b564bd"), Row("fb449f7183"), Row("8dce170de2") },
				ProfilesImportPreviewRows.UnchangedRows(report, language));
			ProfilesImportPreviewWindow.AppendList(text, Row("f564d78e1b", changed), new[] { Row("f2c6b564bd"), Row("fb449f7183"), Row("5bec022866"), Row("093c2f1bab"), Row("f219cc0614") },
				ProfilesImportPreviewRows.ChangedRows(report, language));
			ProfilesImportPreviewWindow.AppendList(text, Row("e4280aab9b", dropped), new[] { Row("f2c6b564bd"), Row("fb449f7183"), Row("f219cc0614"), Row("7c9a7c0610") },
				ProfilesImportPreviewRows.NotImportedRows(report, language));
		}

		// One list of the file: its heading, its column headings and its rows, the cells apart by tabs
		private static void AppendList(StringBuilder text, string heading, string[] headers, List<TableRow> rows)
		{
			text.AppendLine();
			text.AppendLine("--- " + heading + " ---");
			text.AppendLine(string.Join("\t", headers));
			foreach (TableRow row in rows)
			{
				text.AppendLine(string.Join("\t", row.Cells));
			}
		}
	}
}
