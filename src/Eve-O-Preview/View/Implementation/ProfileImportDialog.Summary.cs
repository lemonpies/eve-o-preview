using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// The readable summary tab of the import preview: what the import brings in, in groups, with the raw lists as the other tabs
	sealed partial class ProfileImportDialog
	{
		private const string TextKeyPrefix = "MainForm.ContentTabControl.ProfilesTabPage.";
		private const string Arrow = " → ";
		private const int MaxColumnWidth = 320;
		private const int ColumnPadding = 20;

		internal TabControl ListsTabControl => this._listsTabControl;
		internal TabPage SummaryPage => this._summaryPage;
		internal ListView SummaryView => this._summaryView;
		internal Label SummaryFooter => this._summaryFooter;
		internal Label BrokenSettingsLabel => this._brokenSettingsLabel;

		// The most settings the line above the section boxes names; the rest are counted
		private const int MaxBrokenNamesShown = 3;

		// The line that names the settings the reader cut out of a broken file: the first three with their line, then "and N more";
		// empty when none was cut
		internal static string BrokenSettingsText(IReadOnlyList<ProfileImportEntry> dropped)
		{
			List<ProfileImportEntry> broken = dropped.Where(e => e.Reason == ProfileImportReader.BrokenReason).ToList();
			if (broken.Count == 0)
			{
				return "";
			}

			string names = string.Join(", ", broken.Take(MaxBrokenNamesShown)
				.Select(e => FormatText("ImportBrokenSettingItem", "{0} (line {1})", e.Key, ProfileImportReader.BrokenLineOf(e))));
			if (broken.Count > MaxBrokenNamesShown)
			{
				names = FormatText("ImportBrokenSettingsMore", "{0} and {1} more", names, broken.Count - MaxBrokenNamesShown);
			}

			return broken.Count == 1
				? FormatText("ImportBrokenSettingsOne", "A setting could not be read and will not be imported: {0}", names)
				: FormatText("ImportBrokenSettings", "{0} settings could not be read and will not be imported: {1}", broken.Count, names);
		}

		// The bold font of the heading rows, made from the list's own font so it follows the dialog to a monitor with another scale
		private Font _headingFont;

		private ListView CreateSummaryView()
		{
			ListView lv = CreateListView(
				new[]
				{
					LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryHeaderName", "Name"),
					LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryHeaderChange", "Change")
				},
				new[] { 200, 300 });
			lv.Name = "ImportSummaryView";
			lv.ShowGroups = false;
			// The group headings are rows drawn in the list's own colours: native group headings take Windows' colour, which
			// the app's theme can't change and which is dark blue on the dark list
			lv.BackColorChanged += (s, e) => RestyleHeadings(lv);
			lv.ForeColorChanged += (s, e) => RestyleHeadings(lv);
			this._headingFont = new Font(lv.Font, FontStyle.Bold);
			lv.FontChanged += (s, e) => RenewHeadingFont(lv);
			lv.Disposed += (s, e) =>
			{
				this._headingFont.Dispose();
				this._headingFont = null;
			};
			return lv;
		}

		// A heading row has this Tag; the rows under it have its name (the group's) as Tag
		private static readonly object HeadingTag = new object();
		private const double MinHeadingContrast = 4.5;

		internal static bool IsSummaryHeading(ListViewItem item)
		{
			return ReferenceEquals(item.Tag, HeadingTag);
		}

		// The colour of a heading on a list: the theme's accent when it reads on the list's background, else the list's text colour
		// (always the case in high contrast, where the system sets both)
		internal static Color HeadingColor(Color back, Color fore, bool highContrast)
		{
			if (highContrast)
			{
				return fore;
			}

			Color accent = Luminance(back) < 0.18 ? Ui.DarkPalette.Accent : Ui.LightPalette.Accent;
			return ContrastRatio(accent, back) >= MinHeadingContrast ? accent : fore;
		}

		internal static double ContrastRatio(Color a, Color b)
		{
			double la = Luminance(a);
			double lb = Luminance(b);
			return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
		}

		// The relative luminance of WCAG 2: 0 black, 1 white
		private static double Luminance(Color color)
		{
			double Channel(byte value)
			{
				double c = value / 255.0;
				return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
			}

			return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
		}

		private void RestyleHeadings(ListView lv)
		{
			Color color = HeadingColor(lv.BackColor, lv.ForeColor, SystemInformation.HighContrast);
			foreach (ListViewItem item in lv.Items)
			{
				if (IsSummaryHeading(item))
				{
					item.ForeColor = color;
					item.Font = this._headingFont;
				}
			}
		}

		// The new font goes on the headings before the old one is disposed
		private void RenewHeadingFont(ListView lv)
		{
			Font old = this._headingFont;
			this._headingFont = new Font(lv.Font, FontStyle.Bold);
			RestyleHeadings(lv);
			old.Dispose();
			FitColumns(lv);
		}

		private ListViewItem AddHeading(ListView lv, string name, string text)
		{
			ListViewItem item = new ListViewItem(text) { Name = name, Tag = HeadingTag };
			// The list's own bold font, so the heading follows the dialog's font and scale like the other rows
			item.Font = this._headingFont;
			item.SubItems.Add("");
			lv.Items.Add(item);
			return item;
		}

		private void RefreshSummary()
		{
			if (this._shownReport == null)
			{
				return;
			}

			ISet<ProfileImportSection> enabled = this.GetEnabledSections();
			ProfileImportReportSummary summary = ProfileImportReportSummary.Build(this._shownReport, enabled, SettingPageLabel);
			ListView lv = this._summaryView;
			lv.BeginUpdate();
			lv.Items.Clear();

			foreach (ProfileImportSection section in Enum.GetValues(typeof(ProfileImportSection)))
			{
				List<ProfileImportSummaryItem> rows = summary.Settings.Where(i => i.Section == section).ToList();
				if (rows.Count == 0)
				{
					continue;
				}

				string heading = FormatText("ImportSummarySettingsGroup", "Settings: {0} ({1})", SectionLabel(section), rows.Count);
				string group = "settings-" + section;
				AddHeading(lv, group, heading);
				foreach (ProfileImportSummaryItem row in rows)
				{
					AddSummaryRow(lv, group, row.Label, FormatChange(row));
				}
			}

			foreach (IGrouping<string, ProfileImportSummaryItem> cycleGroup in summary.CycleGroups)
			{
				List<ProfileImportSummaryItem> rows = cycleGroup.OrderBy(i => i.Role).ToList();
				string heading = FormatText("ImportSummaryCycleGroup", "Cycle group: {0} ({1})", cycleGroup.Key, rows.Count);
				string group = "cycle-" + cycleGroup.Key;
				AddHeading(lv, group, heading);
				foreach (ProfileImportSummaryItem row in rows)
				{
					AddSummaryRow(lv, group, CycleRowName(row), CycleRowChange(row));
				}
			}

			List<IGrouping<string, ProfileImportSummaryItem>> characters = summary.Characters.ToList();
			if (characters.Count > 0)
			{
				const string group = "characters";
				AddHeading(lv, group, FormatText("ImportSummaryCharactersGroup", "Characters ({0})", characters.Count));
				foreach (IGrouping<string, ProfileImportSummaryItem> character in characters)
				{
					string change = string.Join("; ", character.Select(i => i.Label + ": " + FormatChange(i)));
					AddSummaryRow(lv, group, character.Key, change);
				}
			}

			RestyleHeadings(lv);
			lv.EndUpdate();
			FitColumns(lv);
			this._summaryFooter.Text = BuildSummaryFooter(summary);
		}

		// The JSON name of a setting whose registration has another name (the historic spelling of CoreAffinity, and the program
		// list of an EVE-O Plus import)
		private static readonly Dictionary<string, string> RegisteredNames = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "CoreAfffinity", "CoreAffinity" },
			{ "PreviewApplications", "ExecutablesToPreview" }
		};

		// The text that names a setting with one box per axis or several controls, so no single control's label does, or whose
		// only control is a button: the locale key of the size check box, the group box of the login screen previews, the cycle
		// groups label, the "Other programs" choice of the characters list (the programs that get previews) and the text of the
		// order of the characters
		private static readonly Dictionary<string, string> WholeSettingTexts = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "ThumbnailSize", "MainForm.ContentTabControl.CharactersTabPage.CharacterSizeCheckBox" },
			{ "LoginThumbnailLocation", "MainForm.ContentTabControl.CharactersTabPage.LoginPreviewsGroupBox" },
			{ "CycleGroups", "MainForm.ContentTabControl.CharactersTabPage.CycleGroupsLabel" },
			{ "ExecutablesToPreview", "MainForm.ContentTabControl.CharactersTabPage.ShowOtherPrograms" },
			{ "CharacterOrder", TextKeyPrefix + "ImportSummaryCharacterOrder" }
		};

		// The label the settings window shows for a setting, in the window's language; null for a key with no registration. A setting with
		// several controls has no one label, except one the "Where things sit on a preview…" window holds: its row names it (the icon row's
		// corner is also in the game log's events window)
		internal static string SettingPageLabel(string key)
		{
			if (RegisteredNames.TryGetValue(key, out string registered))
			{
				key = registered;
			}

			// The game log refusal of the Permissions section has no settings page: the wizard's first page names it
			if (key == "DisableGameLogFeatures")
			{
				return LocalizationExtensions.GetString("MainForm.Wizard.DisableGameLogFeaturesCheckBox", null);
			}

			List<SettingControlEntry> entries = SettingControls.Entries.Where(e => e.PropertyName == key).ToList();
			if (entries.Count == 0)
			{
				return null;
			}

			string label;
			if (WholeSettingTexts.TryGetValue(key, out string textKey))
			{
				label = LocalizationExtensions.GetString(textKey, key);
			}
			else if (entries.Count > 1)
			{
				label = entries.FirstOrDefault(e => e.WindowName == SettingControlEntry.PreviewLayoutWindow)?.GetSearchLabel(LocalizationExtensions.GetString);
			}
			else
			{
				label = entries[0].GetSearchLabel(LocalizationExtensions.GetString);
			}

			return string.IsNullOrWhiteSpace(label) || label == key ? null : label;
		}

		private static string BuildSummaryFooter(ProfileImportReportSummary summary)
		{
			List<string> lines = new List<string>();
			if (summary.Items.Count == 0)
			{
				lines.Add(LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryEmpty", "Nothing to import from the enabled sections."));
			}

			lines.Add(LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryFooter", "Everything not listed here stays as it is in a new profile."));
			if (summary.DroppedCount > 0)
			{
				lines.Add(FormatText("ImportSummaryDropped", "Entries that cannot be imported: {0} (see Dropped).", summary.DroppedCount));
			}

			if (summary.SwitchedOffSections.Count > 0)
			{
				lines.Add(FormatText("ImportSummarySwitchedOff", "Sections switched off: {0}.", string.Join(", ", summary.SwitchedOffSections.Select(SectionLabel))));
			}

			return string.Join(Environment.NewLine, lines);
		}

		private static string FormatText(string key, string fallback, params object[] args)
		{
			return LocalizationExtensions.Format(LocalizationExtensions.GetString(TextKeyPrefix + key, fallback), fallback, args);
		}

		private static string SectionLabel(ProfileImportSection section)
		{
			switch (section)
			{
				case ProfileImportSection.Previews:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionPreviews", "Previews");
				case ProfileImportSection.PerClient:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionPerClient", "Per-client");
				case ProfileImportSection.CycleAndHotkeys:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionCycleAndHotkeys", "Cycle & Hotkeys");
				case ProfileImportSection.ColorsAndOverlay:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionColorsAndOverlay", "Colours & Overlay");
				case ProfileImportSection.Permissions:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionPermissions", "Permissions");
				default:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionBehaviour", "Behaviour");
			}
		}

		// The reason codes the import readers put on an entry (ProfileImportEntry.Reason) and the locale key of each one's text.
		// The codes stay the model's own English words (the import log and the tests use them); only the list columns show the text.
		internal static readonly IReadOnlyDictionary<string, string> ReasonKeys = new Dictionary<string, string>
		{
			{ "unparseable", "ImportReasonUnparseable" },
			{ "retired", "ImportReasonRetired" },
			{ "unknown", "ImportReasonUnknown" },
			{ "renamed", "ImportReasonRenamed" },
			{ "converted", "ImportReasonConverted" },
			{ "clamped", "ImportReasonClamped" },
			{ "syntax", "ImportReasonSyntax" },
			{ "broken", "ImportReasonBroken" },
			{ "placeholder", "ImportReasonPlaceholder" },
			{ "no equivalent", "ImportReasonNoEquivalent" },
			{ "extra key", "ImportReasonExtraKey" },
			{ "invalid process name", "ImportReasonInvalidProcessName" },
			{ "empty cycle group dropped", "ImportReasonEmptyCycleGroupDropped" },
			{ "refused", "ImportReasonRefused" },
			{ "not supported", "ImportReasonNotSupported" },
			{ "forbidden", "ImportReasonForbidden" },
			{ "dpi note", "ImportReasonDpiNote" },
			{ "app setting", "ImportReasonAppSetting" },
			{ "allowing not carried", "ImportReasonAllowNotCarried" }
		};

		// The text for a reason code; a code without a key (or an empty one) is shown as it is
		private static string ReasonLabel(string reason)
		{
			if (string.IsNullOrEmpty(reason) || !ProfileImportDialog.ReasonKeys.TryGetValue(reason, out string key))
			{
				return reason ?? "";
			}

			return LocalizationExtensions.GetString(TextKeyPrefix + key, reason);
		}

		// The new value, or "old -> new" for a value the import converted
		private static string FormatChange(ProfileImportSummaryItem item)
		{
			string newValue = item.NewValue ?? "";
			return item.IsChanged ? item.OldValue + Arrow + newValue : newValue;
		}

		private static string CycleRowName(ProfileImportSummaryItem row)
		{
			switch (row.Role)
			{
				case ProfileImportSummaryRole.CycleGroup:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryGroupRow", "Group");
				case ProfileImportSummaryRole.CycleGroupForwardKeys:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryForwardKeys", "Forward keys");
				case ProfileImportSummaryRole.CycleGroupBackwardKeys:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryBackwardKeys", "Backward keys");
				default:
					return row.Label;
			}
		}

		private static string CycleRowChange(ProfileImportSummaryItem row)
		{
			if (row.Role == ProfileImportSummaryRole.CycleGroupMember && int.TryParse(row.NewValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int position))
			{
				return FormatText("ImportSummaryPosition", "Position {0}", position);
			}

			return FormatChange(row);
		}

		private static void AddSummaryRow(ListView lv, string group, string name, string change)
		{
			ListViewItem item = new ListViewItem(name ?? "") { Tag = group };
			item.SubItems.Add(change ?? "");
			lv.Items.Add(item);
		}

		// Every column as wide as its widest text (header included) up to a maximum; a text past the maximum shows whole in
		// the row's tooltip
		private static void FitColumns(ListView lv)
		{
			int max = (int)Math.Round(MaxColumnWidth * lv.DeviceDpi / 96.0);
			int padding = (int)Math.Round(ColumnPadding * lv.DeviceDpi / 96.0);
			lv.ShowItemToolTips = true;

			int[] widths = new int[lv.Columns.Count];
			for (int c = 0; c < widths.Length; c++)
			{
				widths[c] = TextRenderer.MeasureText(lv.Columns[c].Text, lv.Font).Width + padding;
			}

			foreach (ListViewItem item in lv.Items)
			{
				bool clipped = false;
				for (int c = 0; c < widths.Length && c < item.SubItems.Count; c++)
				{
					// Measured in the font the cell is drawn in: a heading row is bold
					int needed = TextRenderer.MeasureText(item.SubItems[c].Text, item.SubItems[c].Font).Width + padding;
					widths[c] = Math.Max(widths[c], needed);
					clipped |= needed > max;
				}

				item.ToolTipText = clipped ? string.Join(Environment.NewLine, item.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s => s.Text)) : "";
			}

			for (int c = 0; c < widths.Length; c++)
			{
				lv.Columns[c].Width = Math.Min(widths[c], max);
			}
		}
	}
}
