using System;
using System.Collections.Generic;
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

		private static ListView CreateSummaryView()
		{
			ListView lv = CreateListView(
				new[]
				{
					LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryHeaderName", "Name"),
					LocalizationExtensions.GetString(TextKeyPrefix + "ImportSummaryHeaderChange", "Change")
				},
				new[] { 200, 300 });
			lv.Name = "ImportSummaryView";
			lv.ShowGroups = true;
			return lv;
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
			lv.Groups.Clear();

			foreach (ProfileImportSection section in Enum.GetValues(typeof(ProfileImportSection)))
			{
				List<ProfileImportSummaryItem> rows = summary.Settings.Where(i => i.Section == section).ToList();
				if (rows.Count == 0)
				{
					continue;
				}

				string heading = FormatText("ImportSummarySettingsGroup", "Settings: {0} ({1})", SectionLabel(section), rows.Count);
				ListViewGroup group = new ListViewGroup("settings-" + section, heading);
				lv.Groups.Add(group);
				foreach (ProfileImportSummaryItem row in rows)
				{
					AddSummaryRow(lv, group, row.Label, FormatChange(row));
				}
			}

			foreach (IGrouping<string, ProfileImportSummaryItem> cycleGroup in summary.CycleGroups)
			{
				List<ProfileImportSummaryItem> rows = cycleGroup.OrderBy(i => i.Role).ToList();
				string heading = FormatText("ImportSummaryCycleGroup", "Cycle group: {0} ({1})", cycleGroup.Key, rows.Count);
				ListViewGroup group = new ListViewGroup("cycle-" + cycleGroup.Key, heading);
				lv.Groups.Add(group);
				foreach (ProfileImportSummaryItem row in rows)
				{
					AddSummaryRow(lv, group, CycleRowName(row), CycleRowChange(row));
				}
			}

			List<IGrouping<string, ProfileImportSummaryItem>> characters = summary.Characters.ToList();
			if (characters.Count > 0)
			{
				ListViewGroup group = new ListViewGroup("characters", FormatText("ImportSummaryCharactersGroup", "Characters ({0})", characters.Count));
				lv.Groups.Add(group);
				foreach (IGrouping<string, ProfileImportSummaryItem> character in characters)
				{
					string change = string.Join("; ", character.Select(i => i.Label + ": " + FormatChange(i)));
					AddSummaryRow(lv, group, character.Key, change);
				}
			}

			lv.EndUpdate();
			FitColumns(lv);
			this._summaryFooter.Text = BuildSummaryFooter(summary);
		}

		// The JSON name of a setting whose registration has another name (the historic spelling of CoreAffinity)
		private static readonly Dictionary<string, string> RegisteredNames = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "CoreAfffinity", "CoreAffinity" }
		};

		// The text that names a setting with one box per axis or several controls, so no single control's label does: the locale key
		// of the size check box, the group box of the login screen previews and the cycle groups label
		private static readonly Dictionary<string, string> WholeSettingTexts = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "ThumbnailSize", "MainForm.ContentTabControl.CharactersTabPage.CharacterSizeCheckBox" },
			{ "LoginThumbnailLocation", "MainForm.ContentTabControl.CharactersTabPage.LoginPreviewsGroupBox" },
			{ "CycleGroups", "MainForm.ContentTabControl.CharactersTabPage.CycleGroupsLabel" }
		};

		// The label the settings window shows for a setting, in the window's language; null for a key with no registration
		internal static string SettingPageLabel(string key)
		{
			if (RegisteredNames.TryGetValue(key, out string registered))
			{
				key = registered;
			}

			List<SettingControlEntry> entries = SettingControls.Entries.Where(e => e.PropertyName == key).ToList();
			if (entries.Count == 0)
			{
				return null;
			}

			string label;
			if (entries.Count > 1)
			{
				label = WholeSettingTexts.TryGetValue(key, out string textKey) ? LocalizationExtensions.GetString(textKey, key) : null;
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
				lines.Add(FormatText("ImportSummaryDropped", "{0} entries cannot be imported (see Dropped).", summary.DroppedCount));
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
				default:
					return LocalizationExtensions.GetString(TextKeyPrefix + "ImportSectionBehaviour", "Behaviour");
			}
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

		private static void AddSummaryRow(ListView lv, ListViewGroup group, string name, string change)
		{
			ListViewItem item = new ListViewItem(name ?? "") { Group = group };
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
					int needed = TextRenderer.MeasureText(item.SubItems[c].Text, lv.Font).Width + padding;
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
