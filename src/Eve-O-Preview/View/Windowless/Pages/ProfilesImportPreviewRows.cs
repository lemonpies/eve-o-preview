using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Configuration.Import;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The Import Configuration window's texts in the player's language (06-profiles-import-preview): the approved rows of the section names,
	/// the Summary's bands and rows, the other tabs' cells, the reason words and their detail patterns (sync 8), and the saved report. Values
	/// are the file's data, the same in every language (decisions.md); nothing here writes EVE-O's old texts
	/// </summary>
	internal static class ProfilesImportPreviewRows
	{
		// The section switches' names (approved rows 9ca67d1cd6, 1a60e06e42, 7b031ed7ac and the others the window draws), the Section column's too
		private static readonly Dictionary<ProfileImportSection, string> SectionKeys = new Dictionary<ProfileImportSection, string>
		{
			{ ProfileImportSection.Previews, "beb86d5620" },
			{ ProfileImportSection.PerClient, "9ca67d1cd6" },
			{ ProfileImportSection.CycleAndHotkeys, "1a60e06e42" },
			{ ProfileImportSection.ColorsAndOverlay, "6ce63de0d7" },
			{ ProfileImportSection.Behaviour, "7b031ed7ac" },
			{ ProfileImportSection.Permissions, "3258362ee3" }
		};

		// The reason words of the readers' 19 codes (approved-texts.md IPP-21, IPP-22, ipp-r1 to ipp-r17); broken and syntax share one
		internal static readonly Dictionary<string, string> ReasonWords = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "clamped", "9136fcdc64" },
			{ "retired", "df1b7a02e2" },
			{ "broken", "455c8aeb0c" },
			{ "syntax", "455c8aeb0c" },
			{ "unparseable", "eac69b3972" },
			{ "unknown", "50d8b4a941" },
			{ "renamed", "876207095e" },
			{ "converted", "7b0002f2d9" },
			{ "placeholder", "1a3eb13dbc" },
			{ "no equivalent", "bcc536ae0c" },
			{ "not supported", "8d8e5a0477" },
			{ "extra key", "3b2b0f618e" },
			{ "invalid process name", "6e8cf177c9" },
			{ "empty cycle group dropped", "0041a6bb93" },
			{ "refused", "e92b654445" },
			{ "forbidden", "574b282067" },
			{ "dpi note", "a9c4ff0ed3" },
			{ "app setting", "8aa85430b0" },
			{ "allowing not carried", "3b335ea03d" }
		};

		// The fixed "converted" details that move a value into another setting (sync 8 P13), each with the key or keys it went into
		private static readonly Dictionary<string, string[]> MovedInto = new Dictionary<string, string[]>(StringComparer.Ordinal)
		{
			{ "converted Description to Name and ClientsOrder to title-to-order", new[] { "CycleGroups" } },
			{ "converted Dont_Minimize_Clients to PriorityClients with title prefix", new[] { "PriorityClients" } },
			{ "converted OverlayLabelSize into OverlayLabelFont size", new[] { "OverlayLabelFont" } },
			{ "converted Suspend_Hotkeys_Hotkey to ToggleHotkeysHotkeys", new[] { "ToggleHotkeysHotkeys" } },
			{ "converted TitleFontSettings into OverlayLabelFont, OverlayLabelColor and outline settings", new[] { "OverlayLabelFont", "OverlayLabelColor", "OverlayLabelOutlineSize" } },
			{ "converted legacy cycle groups 1..5 into CycleGroups", new[] { "CycleGroups" } },
			{ "converted single string hotkey to MinimizeAllClientsHotkeys list", new[] { "MinimizeAllClientsHotkeys" } },
			{ "converted single string hotkey to ToggleHideAllPreviewsHotkeys list", new[] { "ToggleHideAllPreviewsHotkeys" } },
			{ "converted to ActiveClientHighlightDashStyle", new[] { "ActiveClientHighlightDashStyle" } },
			{ "converted to CycleGroup", new[] { "CycleGroups" } },
			{ "converted to OverlayLabelAnchor", new[] { "OverlayLabelAnchor" } },
			{ "converted to OverlayLabelFont", new[] { "OverlayLabelFont" } },
			{ "converted to SystemNameLabelAnchor", new[] { "SystemNameLabelAnchor" } },
			{ "converted to SystemNameLabelFont", new[] { "SystemNameLabelFont" } }
		};

		private const string ApmPositionsDetail = "positions saved by EVE-APM may be off on a scaled display";
		private const string ApmHotkeyOff = "hotkey is disabled";
		private const string MouseButtons = "the left and right mouse buttons can't be hotkeys";
		private const string WindowsKey = "Windows key modifier is not supported";
		private const string Wildcard = "wildcard '*' modifier is not supported";

		private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);
		private static readonly Regex RenamedTo = new Regex(@"^renamed to (?<key>\S+)", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex TwoKeyCombo = new Regex(@"^non-modifier combo '(?<combo>.+)' is not supported$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex LeadingCount = new Regex(@"^(?<count>\d+) ", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex DefaultFontSize = new Regex(@"^default (?<size>\d+([.,]\d+)?pt)$", RegexOptions.Compiled, RegexTimeout);

		// The JSON name of a setting whose registration has another name (the historic spelling of CoreAffinity)
		private static readonly Dictionary<string, string> RegisteredNames = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "CoreAfffinity", "CoreAffinity" }
		};

		// The text that names a setting with one box per axis or several controls, so no single control's label does, or whose only control is a
		// button (today's names, decisions.md "Setting names: as today")
		private static readonly Dictionary<string, string> WholeSettingTexts = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "ThumbnailSize", "MainForm.ContentTabControl.CharactersTabPage.CharacterSizeCheckBox" },
			{ "LoginThumbnailLocation", "MainForm.ContentTabControl.CharactersTabPage.LoginPreviewsGroupBox" },
			{ "CycleGroups", "MainForm.ContentTabControl.CharactersTabPage.CycleGroupsLabel" },
			{ "ExecutablesToPreview", "MainForm.ContentTabControl.CharactersTabPage.ShowOtherPrograms" },
			{ CharacterOrderKey, "MainForm.ContentTabControl.ProfilesTabPage.ImportSummaryCharacterOrder" }
		};

		// The place of a preview's component, moved on the Dummy preview, has no control either: the component's name and "Position" (cf1c85adba),
		// joined by the language's own "{0}: {1}" (4d3c418a83)
		private static readonly Dictionary<string, string> PlacedComponents = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "OverlayLabelPlace", "c0a090d1b6" },
			{ "SystemNameLabelPlace", "cc5da38f01" },
			{ "ClientLabelPlace", "e7bb309bbf" },
			{ "GameLogIconPlace", "f1dc927c9e" },
			{ "GameLogDamagePlace", "5fc2d242da" },
			{ "WormholeClassPlace", "f076710cda" }
		};

		private const string CharacterOrderKey = "CharacterOrder";

		// A character's hotkey (ClientHotkey[EVE - name]): the Summary draws it as "Hotkey: {0}" (7a6dc852bc)
		private const string ClientHotkeyKey = "ClientHotkey";
		private const string ClientHotkeyMark = "\u0001ClientHotkey";

		// The readers' one entry for the whole list of cycle groups: the Summary lists the groups by its own counted row instead
		private const string CycleGroupsKey = "CycleGroups";
		private const string CycleGroupsMark = "\u0001CycleGroups";

		/// <summary>A section's name in a language.</summary>
		internal static string SectionName(ProfileImportSection section, string language)
		{
			return ProfilesPage.Row(ProfilesImportPreviewRows.SectionKeys[section], language);
		}

		/// <summary>
		/// The label the settings window shows for a setting (today's name, decisions.md), or null for a key with no registration: the Summary
		/// then writes the key in words (ProfileImportReportSummary)
		/// </summary>
		internal static string SettingName(string key)
		{
			if (ProfilesImportPreviewRows.RegisteredNames.TryGetValue(key, out string registered))
			{
				key = registered;
			}

			// The game log refusal of the Permissions section has no settings page: the wizard's first page names it
			if (key == "DisableGameLogFeatures")
			{
				return LocalizationExtensions.GetString("MainForm.Wizard.DisableGameLogFeaturesCheckBox", null);
			}

			// The characters' order has no control, only its rows' own order: its own text names it
			if (key == CharacterOrderKey)
			{
				return LocalizationExtensions.GetString(ProfilesImportPreviewRows.WholeSettingTexts[key], null);
			}

			if (ProfilesImportPreviewRows.PlacedComponents.TryGetValue(key, out string component))
			{
				string language = LocalizationExtensions.CurrentLanguage;
				return ProfilesPage.Row("4d3c418a83", language, ProfilesPage.Row(component, language), ProfilesPage.Row("cf1c85adba", language));
			}

			List<SettingControlEntry> entries = SettingControls.Entries.Where(e => e.PropertyName == key).ToList();
			if (entries.Count == 0)
			{
				return null;
			}

			string label;
			if (ProfilesImportPreviewRows.WholeSettingTexts.TryGetValue(key, out string textKey))
			{
				label = LocalizationExtensions.GetString(textKey, key);
			}
			else
			{
				label = entries[0].GetSearchLabel(LocalizationExtensions.GetString);
			}

			return string.IsNullOrWhiteSpace(label) || label == key ? null : label;
		}

		/// <summary>A value as the window writes it: the file's data, a true/false as True/False (as drawn), a font size with no family "default {0}".</summary>
		internal static string Value(string value, string language)
		{
			if (string.IsNullOrEmpty(value))
			{
				return value ?? string.Empty;
			}

			if (bool.TryParse(value, out bool flag))
			{
				return flag ? "True" : "False";
			}

			Match size = ProfilesImportPreviewRows.DefaultFontSize.Match(value);
			return size.Success ? ProfilesPage.Row("b0f7dc0fe1", language, size.Groups["size"].Value) : value;
		}

		/// <summary>A Summary value: the imported value, or "old → new" where the import changed it (the drawn arrow between two file values).</summary>
		internal static string Change(ProfileImportSummaryItem item, string language)
		{
			string value = ProfilesImportPreviewRows.Value(item.NewValue, language);
			return item.IsChanged ? ProfilesImportPreviewRows.Value(item.OldValue, language) + " → " + value : value;
		}

		/// <summary>The Summary tab's rows (06's drawn bands and rows; a row the mock-up doesn't draw is not built, IP26).</summary>
		internal static List<TableRow> SummaryRows(ProfileImportReportSummary summary, string language)
		{
			List<TableRow> rows = new List<TableRow>();
			List<IGrouping<string, ProfileImportSummaryItem>> groups = summary.CycleGroups.ToList();
			foreach (ProfileImportSection section in Enum.GetValues(typeof(ProfileImportSection)))
			{
				List<ProfileImportSummaryItem> items = summary.Settings.Where(i => i.Section == section).ToList();
				bool listed = items.RemoveAll(i => i.Label == ProfilesImportPreviewRows.CycleGroupsMark) > 0;
				List<TableRow> under = items
					.Select((item, i) => new TableRow("s:" + section + ":" + i.ToString(CultureInfo.InvariantCulture), item.Label, ProfilesImportPreviewRows.Change(item, language)))
					.ToList();
				if (section == ProfileImportSection.CycleAndHotkeys && (groups.Count > 0 || listed))
				{
					string count = groups.Count.ToString(CultureInfo.InvariantCulture);
					under.Add(new TableRow("s:groups", ProfilesPage.Row("2c43b746d2", language), ProfilesPage.Row(groups.Count == 1 ? "52f48d9166" : "6d118bfc76", language, count)));
				}

				if (under.Count == 0)
				{
					continue;
				}

				rows.Add(TableRow.Band("b:" + section, ProfilesPage.Row("4aec5d0a8b", language, ProfilesImportPreviewRows.SectionName(section, language), under.Count.ToString(CultureInfo.InvariantCulture))));
				rows.AddRange(under);
			}

			int g = 0;
			foreach (IGrouping<string, ProfileImportSummaryItem> group in groups)
			{
				string prefix = "g" + (g++).ToString(CultureInfo.InvariantCulture) + ":";
				List<TableRow> under = new List<TableRow>();
				foreach (ProfileImportSummaryItem item in group.OrderBy(i => i.Role))
				{
					string key = prefix + under.Count.ToString(CultureInfo.InvariantCulture);
					switch (item.Role)
					{
						case ProfileImportSummaryRole.CycleGroupMember:
							under.Add(new TableRow(key, item.Label, ProfilesPage.Row("d3579588a9", language, item.NewValue ?? string.Empty)));
							break;
						case ProfileImportSummaryRole.CycleGroupForwardKeys:
							under.Add(new TableRow(key, ProfilesPage.Row("ba4e722612", language), item.NewValue ?? string.Empty));
							break;
						case ProfileImportSummaryRole.CycleGroupBackwardKeys:
							under.Add(new TableRow(key, ProfilesPage.Row("1f5bafe101", language), item.NewValue ?? string.Empty));
							break;
					}
				}

				rows.Add(TableRow.Band(prefix + "band", ProfilesPage.Row("080004796f", language, group.Key, under.Count.ToString(CultureInfo.InvariantCulture))));
				rows.AddRange(under);
			}

			List<IGrouping<string, ProfileImportSummaryItem>> characters = summary.Characters.ToList();
			if (characters.Count > 0)
			{
				rows.Add(TableRow.Band("c:band", ProfilesPage.Row("75dea14005", language, characters.Count.ToString(CultureInfo.InvariantCulture))));
				int c = 0;
				foreach (IGrouping<string, ProfileImportSummaryItem> character in characters)
				{
					// The drawn row repeats per setting (IP43): the hotkey as drawn, another setting by its name and value
					foreach (ProfileImportSummaryItem item in character)
					{
						string change = item.Label == ProfilesImportPreviewRows.ClientHotkeyMark
							? ProfilesPage.Row("7a6dc852bc", language, ProfilesImportPreviewRows.Change(item, language))
							: ProfilesPage.Row("4d3c418a83", language, item.Label, ProfilesImportPreviewRows.Change(item, language));
						rows.Add(new TableRow("c:" + (c++).ToString(CultureInfo.InvariantCulture), character.Key, change));
					}
				}
			}

			return rows;
		}

		/// <summary>The Summary of a report in the switches' sections, its settings named as the settings window names them.</summary>
		internal static ProfileImportReportSummary Summary(ProfileImportReport report, ISet<ProfileImportSection> enabled)
		{
			return ProfileImportReportSummary.Build(report, enabled, key => key == ProfilesImportPreviewRows.ClientHotkeyKey ? ProfilesImportPreviewRows.ClientHotkeyMark
				: key == ProfilesImportPreviewRows.CycleGroupsKey ? ProfilesImportPreviewRows.CycleGroupsMark
				: ProfilesImportPreviewRows.SettingName(key));
		}

		// The tabs' labels (Summary, Imported as-is ({0}), Converted ({0}), Not imported ({0})), each drawn as "tab:" or "tab.sel:" + its row
		private static readonly string[] TabRows = { "12b71c3e0f", "754271747b", "e583203c46", "e4280aab9b" };

		/// <summary>The four tabs' labels with a report's counts, on the canvas that draws them; null: no report yet, counts of 0.</summary>
		internal static void SetTabTexts(Canvas canvas, ProfileImportReport report, string language)
		{
			int?[] counts = { null, report?.KeptCount ?? 0, report?.ChangedCount ?? 0, report?.DroppedCount ?? 0 };
			for (int i = 0; i < TabRows.Length; i++)
			{
				string text = counts[i].HasValue ? ProfilesPage.Row(TabRows[i], language, counts[i].Value.ToString(CultureInfo.InvariantCulture)) : ProfilesPage.Row(TabRows[i], language);
				canvas.SetNodeText("tab:" + TabRows[i], text);
				canvas.SetNodeText("tab.sel:" + TabRows[i], text);
			}
		}

		/// <summary>A tab's rows: 0 Summary (of the sections switched on; null: every one), 1 Imported as-is, 2 Converted, 3 Not imported.</summary>
		internal static List<TableRow> RowsOfTab(int tab, ProfileImportReport report, ISet<ProfileImportSection> enabled, string language)
		{
			switch (tab)
			{
				case 1:
					return ProfilesImportPreviewRows.UnchangedRows(report, language);
				case 2:
					return ProfilesImportPreviewRows.ChangedRows(report, language);
				case 3:
					return ProfilesImportPreviewRows.NotImportedRows(report, language);
				default:
					return ProfilesImportPreviewRows.SummaryRows(ProfilesImportPreviewRows.Summary(report, enabled), language);
			}
		}

		/// <summary>The Imported as-is tab's rows: Section, Setting (the file's key), Value.</summary>
		internal static List<TableRow> UnchangedRows(ProfileImportReport report, string language)
		{
			return report.Kept.Select((e, i) => new TableRow("k" + i.ToString(CultureInfo.InvariantCulture), ProfilesImportPreviewRows.SectionName(e.Section, language), e.Key,
				ProfilesImportPreviewRows.Value(e.NewValue, language))).ToList();
		}

		/// <summary>The Converted tab's rows: Section, Setting, Saved in file, Imported as, Reason ("{reason}: {detail}", code-15).</summary>
		internal static List<TableRow> ChangedRows(ProfileImportReport report, string language)
		{
			return report.Changed.Select((e, i) =>
			{
				(string word, string detail) = ProfilesImportPreviewRows.Reason(e, report.Dialect, language);
				string reason = string.IsNullOrEmpty(detail) ? word : ProfilesPage.Row("4d3c418a83", language, word, detail);
				return new TableRow("c" + i.ToString(CultureInfo.InvariantCulture), ProfilesImportPreviewRows.SectionName(e.Section, language), e.Key,
					ProfilesImportPreviewRows.Value(e.OldValue, language), ProfilesImportPreviewRows.Value(e.NewValue, language), reason);
			}).ToList();
		}

		/// <summary>The Not imported tab's rows: Section, Setting, Reason, Detail.</summary>
		internal static List<TableRow> NotImportedRows(ProfileImportReport report, string language)
		{
			return report.Dropped.Select((e, i) =>
			{
				(string word, string detail) = ProfilesImportPreviewRows.Reason(e, report.Dialect, language);
				return new TableRow("d" + i.ToString(CultureInfo.InvariantCulture), ProfilesImportPreviewRows.SectionName(e.Section, language), e.Key, word, detail ?? string.Empty);
			}).ToList();
		}

		/// <summary>
		/// An entry's reason word and detail in a language: the approved word of its code and the sync 8 pattern of what the reader found
		/// (english.md section 2), the file's data in its placeholders
		/// </summary>
		internal static (string Word, string Detail) Reason(ProfileImportEntry entry, string dialect, string language)
		{
			string code = entry.Reason ?? string.Empty;
			string text = entry.Detail ?? string.Empty;
			string Word(string key) => ProfilesPage.Row(key, language);
			string Row(string key, params string[] args) => ProfilesPage.Row(key, language, args);
			switch (code)
			{
				case "clamped":
					return (Word("9136fcdc64"), Row("b3e017652b", ProfilesImportPreviewRows.Value(entry.OldValue, language), ProfilesImportPreviewRows.Value(entry.NewValue, language)));
				case "retired":
					return (Word("df1b7a02e2"), Row("dbf8301601"));
				case "broken":
					return (Word("455c8aeb0c"), Row("75b93eb1bb", ProfileImportReader.BrokenLineOf(entry).ToString(CultureInfo.InvariantCulture)));
				case "syntax":
					// The count of further unreadable lines past those listed (its key starts with the count); a single unreadable line has no line
					// number the reader keeps (sync 8 Q5): the word alone
					Match more = ProfilesImportPreviewRows.LeadingCount.Match(entry.Key ?? string.Empty);
					return (Word("455c8aeb0c"), more.Success ? Row("9b448c2524", more.Groups["count"].Value) : string.Empty);
				case "unparseable":
					return (Word("eac69b3972"), ProfilesImportPreviewRows.Unreadable(entry, language));
				case "unknown":
					return (Word("50d8b4a941"), Row("92c60cff24"));
				case "renamed":
					Match renamed = ProfilesImportPreviewRows.RenamedTo.Match(text);
					return (Word("876207095e"), renamed.Success ? Row("617fbaf1b1", renamed.Groups["key"].Value) : string.Empty);
				case "converted":
					return ProfilesImportPreviewRows.Converted(entry, language);
				case "placeholder":
					return (Word("1a3eb13dbc"), Row("735fc63d50"));
				case "no equivalent":
				case "not supported":
					// The other program's game log monitoring has its own pattern (P16); everything else is "only in" the program (P15)
					string word = Word(ProfilesImportPreviewRows.ReasonWords[code]);
					return text.IndexOf("game-log", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("game log", StringComparison.OrdinalIgnoreCase) >= 0
						? (word, Row("741a6a380d"))
						: (word, Row("a46865be33", ProfilesImportPreviewRows.ProgramName(dialect)));
				case "extra key":
					return (Word("3b2b0f618e"), Row("450fcf0348"));
				case "invalid process name":
					return (Word("6e8cf177c9"), Row("070e6735fc"));
				case "empty cycle group dropped":
					return (Word("0041a6bb93"), Row("1c667024b3"));
				case "refused":
					return ProfilesImportPreviewRows.Refused(entry, dialect, language);
				case "forbidden":
					return (Word("574b282067"), Row("7044622a12"));
				case "dpi note":
					return (Word("a9c4ff0ed3"), Row("9658c5ee87"));
				case "app setting":
					return (Word("8aa85430b0"), Row("1bec150abc"));
				case "allowing not carried":
					return (Word("3b335ea03d"), Row("bba7738aff"));
				default:
					// Every code the readers write is above; a new one shows no text until it has its rows
					return (string.Empty, string.Empty);
			}
		}

		// "invalid value": what the value isn't (sync 8 P05 to P09), by what the reader says it tried to read
		private static string Unreadable(ProfileImportEntry entry, string language)
		{
			string text = entry.Detail ?? string.Empty;
			if (text.IndexOf("hotkey", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return ProfilesPage.Row("a8d6a666ff", language, entry.OldValue ?? string.Empty);
			}

			if (text.IndexOf("color", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return ProfilesPage.Row("b0dae737ab", language);
			}

			if (text.IndexOf("size", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return ProfilesPage.Row("45db1219af", language);
			}

			return text.IndexOf("number", StringComparison.OrdinalIgnoreCase) >= 0 ? ProfilesPage.Row("8e1c89e828", language) : ProfilesPage.Row("cb65fc1fe8", language);
		}

		// "new format": now written as the new value (P12), or moved into another setting (P13); EVE-APM's positions note is the display
		// scaling one (P23, sync 8 Q5)
		private static (string Word, string Detail) Converted(ProfileImportEntry entry, string language)
		{
			string text = entry.Detail ?? string.Empty;
			string word = ProfilesPage.Row("7b0002f2d9", language);
			if (text == ProfilesImportPreviewRows.ApmPositionsDetail)
			{
				return (ProfilesPage.Row("a9c4ff0ed3", language), ProfilesPage.Row("9658c5ee87", language));
			}

			if (text == ProfileImportReader.OneMemberGroupDetail)
			{
				string target = entry.NewValue ?? ProfilesImportPreviewRows.ClientHotkeyKey;
				int equals = target.IndexOf(" = ", StringComparison.Ordinal);
				return (word, ProfilesPage.Row("dcb1bbecc6", language, equals > 0 ? target.Substring(0, equals) : target));
			}

			if (ProfilesImportPreviewRows.MovedInto.TryGetValue(text, out string[] keys))
			{
				return (word, ProfilesPage.Row("dcb1bbecc6", language, ListText.JoinIn(keys, language)));
			}

			return (word, ProfilesPage.Row("bcade0947b", language, ProfilesImportPreviewRows.Value(entry.NewValue, language)));
		}

		// "can't be a hotkey": the mouse buttons' sentence (P20) or the AutoHotkey part EVE-BridgeView can't use (P21); a hotkey switched off in
		// EVE-APM is "not imported: turned off in EVE-APM Preview" (sync 8 Q3, its default), and so is what the switch of an EVE-X-Preview or
		// EVE MultiPreview file leaves off, with that program's name; a hotkey that couldn't be read is "invalid value" (P05, Q5)
		private static (string Word, string Detail) Refused(ProfileImportEntry entry, string dialect, string language)
		{
			string text = entry.Detail ?? string.Empty;
			string word = ProfilesPage.Row("e92b654445", language);
			if (text == ProfilesImportPreviewRows.MouseButtons)
			{
				return (word, ProfilesPage.Row("fedf310e14", language));
			}

			if (text == ProfilesImportPreviewRows.WindowsKey)
			{
				return (word, ProfilesPage.Row("2e17b1d976", language, "#"));
			}

			if (text == ProfilesImportPreviewRows.Wildcard)
			{
				return (word, ProfilesPage.Row("2e17b1d976", language, "*"));
			}

			Match combo = ProfilesImportPreviewRows.TwoKeyCombo.Match(text);
			if (combo.Success)
			{
				return (word, ProfilesPage.Row("2e17b1d976", language, combo.Groups["combo"].Value));
			}

			if (text == ProfilesImportPreviewRows.ApmHotkeyOff || text == ProfileImportReader.TurnedOffDetail)
			{
				return (ProfilesPage.Row("3b335ea03d", language), ProfilesPage.Row("05a18cade9", language, ProfilesImportPreviewRows.ProgramName(dialect)));
			}

			return (ProfilesPage.Row("eac69b3972", language), ProfilesPage.Row("a8d6a666ff", language, entry.OldValue ?? string.Empty));
		}

		/// <summary>The program a file came from, by its reader (a proper name, the same in every language: the file-type list's names).</summary>
		internal static string ProgramName(string dialect)
		{
			switch (dialect)
			{
				case ProfileImportDialect.EveX:
					return "EVE-X-Preview";
				case ProfileImportDialect.EveMultiPreview:
					return "EVE MultiPreview";
				case ProfileImportDialect.EveApm:
					return "EVE-APM Preview";
				case ProfileImportDialect.EveOPlus:
					return "EVE-O Plus";
				case ProfileImportDialect.EveMaj:
					return "EVE-Maj Preview";
				case ProfileImportDialect.EveBridgeView:
					return "EVE-BridgeView";
				default:
					return "EVE-O-Preview";
			}
		}

		/// <summary>The line naming the settings a broken file's reader cut out (06-12/13): null when none was cut.</summary>
		internal static string BrokenText(IReadOnlyList<ProfileImportEntry> dropped, string language)
		{
			List<ProfileImportEntry> broken = dropped.Where(e => e.Reason == ProfileImportReader.BrokenReason).ToList();
			if (broken.Count == 0)
			{
				return null;
			}

			List<string> items = broken.Take(ProfilesImportPreviewWindow.BrokenNamesShown)
				.Select(e => ProfilesPage.Row("e2107ed63f", language, e.Key, ProfileImportReader.BrokenLineOf(e).ToString(CultureInfo.InvariantCulture))).ToList();
			string names = ListText.JoinIn(items, language);
			if (broken.Count > ProfilesImportPreviewWindow.BrokenNamesShown)
			{
				names += " " + ProfilesPage.Row("9b448c2524", language, (broken.Count - ProfilesImportPreviewWindow.BrokenNamesShown).ToString(CultureInfo.InvariantCulture));
			}

			string count = broken.Count.ToString(CultureInfo.InvariantCulture);
			return ProfilesPage.Row(broken.Count == 1 ? "720827bd73" : "59cc38c327", language, count, names);
		}
	}
}
