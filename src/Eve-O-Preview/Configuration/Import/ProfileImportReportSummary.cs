using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration.Import
{
	public enum ProfileImportSummaryRole
	{
		Setting,
		CycleGroup,
		CycleGroupMember,
		CycleGroupForwardKeys,
		CycleGroupBackwardKeys,
		CharacterSetting
	}

	// One imported value in the readable summary. Owner is the settings section name (Setting), the cycle group's name or
	// the character's name; Label is the setting's shown name (Setting, CharacterSetting), the hotkey list's name or the member's name
	public sealed class ProfileImportSummaryItem
	{
		public ProfileImportSummaryItem(ProfileImportSummaryRole role, ProfileImportSection section, string owner, string label, string oldValue, string newValue)
		{
			this.Role = role;
			this.Section = section;
			this.Owner = owner;
			this.Label = label;
			this.OldValue = oldValue;
			this.NewValue = newValue;
		}

		public ProfileImportSummaryRole Role { get; }
		public ProfileImportSection Section { get; }
		public string Owner { get; }
		public string Label { get; }
		public string OldValue { get; }
		public string NewValue { get; }
		public bool IsChanged => !string.IsNullOrEmpty(this.OldValue);
	}

	// What an import does, in groups: the settings, the cycle groups and the characters it brings in, from the kept and
	// changed entries of a report (the dropped ones are only counted). Entries of sections that are switched off are left out
	public sealed class ProfileImportReportSummary
	{
		private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);
		private static readonly Regex GroupMemberKey = new Regex(@"^(?<group>.+)\.ClientsOrder\[(?<client>.+)\]$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex GroupPartKey = new Regex(@"^(?<group>.+)\.(?<part>ForwardHotkeys|BackwardHotkeys)(\[(?<raw>.+)\])?$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex GroupKey = new Regex(@"^CycleGroups\[(?<group>.+)\]$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex CharacterKey = new Regex(@"^(?<setting>[^\[\]]+)\[(?<client>[^\]]+)\]", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex WordBreak = new Regex(@"(?<=[a-z0-9])(?=[A-Z])|[_/.]+", RegexOptions.Compiled, RegexTimeout);
		// Settings whose page control (the Characters grid's "Show name" column, Login screens' "Show preview" box) shows the opposite of the stored value
		private static readonly HashSet<string> InvertedSettings = new HashSet<string>(StringComparer.Ordinal) { "PerClientHideName", "HideLoginClientThumbnail" };
		private static readonly ThumbnailConfiguration Defaults = new ThumbnailConfiguration();
		private const string RenamedDetailPrefix = "renamed to ";

		// The file's keys, and the saved names of EVE-O's own, whose setting has another name in EVE-O and whose entry doesn't say "renamed to"
		private static readonly Dictionary<string, string> SettingKeys = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			{ "ClientHighligtBorderthickness", nameof(ThumbnailConfiguration.ActiveClientHighlightThickness) },
			{ "Dont_Minimize_Clients", PriorityClientsKey },
			{ "PreviewApplications", ProgramsKey },
			{ "Suspend_Hotkeys_Hotkey", nameof(ThumbnailConfiguration.ToggleHotkeysHotkeys) },
			{ "ThumbnailOpacity", OpacityKey },
			{ "ThumbnailTextFont/Size", nameof(ThumbnailConfiguration.OverlayLabelFont) },
			{ "WineCompatibilityMode", nameof(ThumbnailConfiguration.EnableWineCompatibilityMode) },
			{ "thumbnail/processNames", ProgramsKey }
		};

		private const string OpacityKey = "ThumbnailsOpacity";
		private const string PriorityClientsKey = "PriorityClients";
		private const string ProgramsKey = "ExecutablesToPreview";

		// The readers' own lines: the file's version, and the notes on a setting whose values each have an entry of their own (the hotkeys, sizes and
		// places by name, the label's font and colours). The other tabs list them; they are no setting with a value
		private static readonly HashSet<string> NoteKeys = new HashSet<string>(StringComparer.Ordinal)
		{
			"ConfigVersion", "config/version", "FlatLayout", "MinimizeAllClientsHotkey", "PerClientThumbnailSizes", "Thumbnail Positions", "TitleFontSettings",
			"ToggleHideActiveClientsHotkey"
		};

		private ProfileImportReportSummary(IReadOnlyList<ProfileImportSummaryItem> items, int droppedCount)
		{
			this.Items = items;
			this.DroppedCount = droppedCount;
		}

		public IReadOnlyList<ProfileImportSummaryItem> Items { get; }
		public int DroppedCount { get; }

		public IEnumerable<ProfileImportSummaryItem> Settings => this.Items.Where(i => i.Role == ProfileImportSummaryRole.Setting);

		public IEnumerable<IGrouping<string, ProfileImportSummaryItem>> CycleGroups =>
			this.Items.Where(i => i.Role >= ProfileImportSummaryRole.CycleGroup && i.Role <= ProfileImportSummaryRole.CycleGroupBackwardKeys)
				.GroupBy(i => i.Owner);

		public IEnumerable<IGrouping<string, ProfileImportSummaryItem>> Characters =>
			this.Items.Where(i => i.Role == ProfileImportSummaryRole.CharacterSetting).GroupBy(i => i.Owner);

		public static ProfileImportReportSummary Build(ProfileImportReport report, ISet<ProfileImportSection> enabledSections, Func<string, string> settingName = null)
		{
			// The cycle groups come from the configuration the import would create, the same for every dialect; the entries
			// only stand in for them when that configuration holds none
			List<ProfileImportSummaryItem> groupItems = new List<ProfileImportSummaryItem>();
			bool groupsFromConfig = false;
			ISet<ProfileImportSection> sections = enabledSections ?? new HashSet<ProfileImportSection>(Enum.GetValues(typeof(ProfileImportSection)).Cast<ProfileImportSection>());
			ThumbnailConfiguration imported = report.CreateConfiguration(sections);
			if (sections.Contains(ProfileImportSection.CycleAndHotkeys))
			{
				List<CycleGroupConfiguration> groups = imported.CycleGroups;
				if (groups != null && groups.Count > 0)
				{
					groupsFromConfig = true;
					foreach (CycleGroupConfiguration group in groups.Where(g => !string.IsNullOrEmpty(g.Name)))
					{
						groupItems.AddRange(GroupItems(group));
					}
				}
			}

			List<ProfileImportSummaryItem> items = new List<ProfileImportSummaryItem>();
			HashSet<string> keys = report.Changed.Concat(report.Kept).Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
			foreach (ProfileImportEntry entry in report.Changed.Concat(report.Kept))
			{
				if ((enabledSections != null && !enabledSections.Contains(entry.Section)) || IsListedUnderItsNewKey(entry, keys) || IsGroupMadeAHotkey(entry))
				{
					continue;
				}

				ProfileImportSummaryItem item = Classify(entry, settingName, imported);
				if (item == null || (groupsFromConfig && item.Role >= ProfileImportSummaryRole.CycleGroup && item.Role <= ProfileImportSummaryRole.CycleGroupBackwardKeys))
				{
					continue;
				}

				items.Add(item);
			}

			items.AddRange(groupItems);
			return new ProfileImportReportSummary(items, report.DroppedCount);
		}

		// A renamed setting that kept its value and has an entry under its new key too: that entry stands for it, by the name the settings window
		// gives it. The readers that list only the old key (EVE-X, EVE-APM) keep their row, the only one with the value, under the new key's name
		private static bool IsListedUnderItsNewKey(ProfileImportEntry entry, HashSet<string> keys)
		{
			return entry.Reason == "renamed" && string.Equals(entry.OldValue, entry.NewValue, StringComparison.Ordinal)
				&& entry.Detail != null && entry.Detail.StartsWith(RenamedDetailPrefix, StringComparison.Ordinal)
				&& keys.Contains(entry.Detail.Substring(RenamedDetailPrefix.Length));
		}

		// An EVE-O Plus group that became its one member's hotkey: the character's row has the hotkey, and no group is imported
		private static bool IsGroupMadeAHotkey(ProfileImportEntry entry)
		{
			return entry.Detail == ProfileImportReader.OneMemberGroupDetail;
		}

		// EVE-O's name of the setting an entry's value went into: the entry's own key, or the one a renamed or moved setting has now
		private static string SettingKeyOf(ProfileImportEntry entry, string key)
		{
			if (entry.Detail != null && entry.Detail.StartsWith(RenamedDetailPrefix, StringComparison.Ordinal))
			{
				key = entry.Detail.Substring(RenamedDetailPrefix.Length).Split(' ')[0];
			}

			return SettingKeys.TryGetValue(key, out string settingKey) ? settingKey : key;
		}

		private static IEnumerable<ProfileImportSummaryItem> GroupItems(CycleGroupConfiguration group)
		{
			ProfileImportSection section = ProfileImportSection.CycleAndHotkeys;
			int rows = 0;
			if (group.ClientsOrder != null)
			{
				foreach (KeyValuePair<string, int> member in group.ClientsOrder.OrderBy(m => m.Value))
				{
					rows++;
					yield return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroupMember, section, group.Name, member.Key, null, member.Value.ToString(CultureInfo.InvariantCulture));
				}
			}

			if (group.ForwardHotkeys != null && group.ForwardHotkeys.Count > 0)
			{
				rows++;
				yield return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroupForwardKeys, section, group.Name, "ForwardHotkeys", null, string.Join(", ", group.ForwardHotkeys));
			}

			if (group.BackwardHotkeys != null && group.BackwardHotkeys.Count > 0)
			{
				rows++;
				yield return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroupBackwardKeys, section, group.Name, "BackwardHotkeys", null, string.Join(", ", group.BackwardHotkeys));
			}

			if (rows == 0)
			{
				yield return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroup, section, group.Name, group.Name, null, "");
			}
		}

		// Values equal to a new profile's and the untouched defaults of the file's own program are left out, unless the import changed them
		private static bool IsLeftOut(ProfileImportEntry entry, string settingKey, string oldValue, ThumbnailConfiguration imported)
		{
			return oldValue == null && (entry.IsSourceDefault || IsNewProfilesValue(settingKey, entry.NewValue, imported));
		}

		private static bool IsNewProfilesValue(string settingKey, string value, ThumbnailConfiguration imported)
		{
			if (settingKey == ProgramsKey)
			{
				return string.Equals(ListOf(Defaults.GetExecutablesToPreview()), value, StringComparison.OrdinalIgnoreCase);
			}

			PropertyInfo property = typeof(ThumbnailConfiguration).GetProperty(settingKey, BindingFlags.Public | BindingFlags.Instance);
			if (property?.PropertyType == typeof(PartPlace?))
			{
				return property.GetValue(Defaults) is PartPlace place && ProfileImportReader.TextOf(place) == value;
			}

			if (property == null || !(property.PropertyType.IsPrimitive || property.PropertyType.IsEnum || property.PropertyType == typeof(string)))
			{
				return false;
			}

			string defaultValue = Convert.ToString(property.GetValue(Defaults), CultureInfo.InvariantCulture);
			return string.Equals(defaultValue, value, StringComparison.OrdinalIgnoreCase) && !StandsAtItsAnchor(settingKey, imported);
		}

		private static string ListOf(IEnumerable<string> names)
		{
			return string.Join(", ", names);
		}

		// The value the file had, where the import changed it: null for a kept entry, for one that only changed its name and for a file without a value
		private static string ChangedFrom(ProfileImportEntry entry)
		{
			bool changed = entry.Kind == ImportEntryKind.Changed && !string.IsNullOrEmpty(entry.OldValue)
				&& !string.Equals(entry.OldValue, entry.NewValue, StringComparison.OrdinalIgnoreCase);
			return changed ? entry.OldValue : null;
		}

		// The character name and the status markers of a new profile stand at a place of their own, not at their anchor
		// (ThumbnailConfiguration.Places.cs): an import that gives one of them no place puts it at the anchor, so it moves even when the
		// anchor is a new profile's
		private static bool StandsAtItsAnchor(string settingKey, ThumbnailConfiguration imported)
		{
			return settingKey switch
			{
				nameof(ThumbnailConfiguration.OverlayLabelAnchor) => imported.OverlayLabelPlace == null,
				nameof(ThumbnailConfiguration.GameLogIconAnchor) => imported.GameLogIconPlace == null,
				_ => false
			};
		}

		// The name a setting is shown under: the resolver's (the settings page's label, given by the dialog), else the key in words
		private static string SettingName(string key, Func<string, string> settingName)
		{
			string name = settingName?.Invoke(key);
			return string.IsNullOrWhiteSpace(name) ? Humanize(key) : name;
		}

		// A key in words: "ThumbnailsOpacity" reads "Thumbnails Opacity"
		private static string Humanize(string key)
		{
			return WordBreak.Replace(key, " ").Trim();
		}

		private static ProfileImportSummaryItem Classify(ProfileImportEntry entry, Func<string, string> settingName, ThumbnailConfiguration imported)
		{
			string key = entry.Key ?? "";
			try
			{
				return ClassifyKey(entry, key, settingName, imported);
			}
			// A very long key in a crafted import file can make a pattern backtrack past RegexTimeout on the UI thread: the
			// entry is listed as a setting under its key as written, and the import goes on
			catch (RegexMatchTimeoutException)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.Setting, entry.Section, entry.Section.ToString(), key,
					ChangedFrom(entry), entry.NewValue);
			}
		}

		// "PerClientLabels[name]": a setting's own entry, where the name in the brackets must not be read as a cycle group's part
		private static bool IsSettingEntry(string key)
		{
			int bracket = key.IndexOf('[');
			return bracket > 0 && ProfileImportSections.TryGetSection(key.Substring(0, bracket), out _);
		}

		private static ProfileImportSummaryItem ClassifyKey(ProfileImportEntry entry, string key, Func<string, string> settingName, ThumbnailConfiguration imported)
		{
			string oldValue = ChangedFrom(entry);
			Match m = GroupKey.Match(key);
			if (m.Success)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroup, entry.Section, m.Groups["group"].Value, m.Groups["group"].Value, oldValue, entry.NewValue);
			}

			bool isSettingEntry = IsSettingEntry(key);
			m = isSettingEntry ? Match.Empty : GroupMemberKey.Match(key);
			if (m.Success)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroupMember, entry.Section, m.Groups["group"].Value, m.Groups["client"].Value, oldValue, entry.NewValue);
			}

			m = isSettingEntry ? Match.Empty : GroupPartKey.Match(key);
			if (m.Success)
			{
				string part = m.Groups["part"].Value;
				if (m.Groups["raw"].Success && entry.Kind == ImportEntryKind.Changed)
				{
					oldValue = m.Groups["raw"].Value;
				}

				ProfileImportSummaryRole role = part == "ForwardHotkeys" ? ProfileImportSummaryRole.CycleGroupForwardKeys
					: ProfileImportSummaryRole.CycleGroupBackwardKeys;
				return new ProfileImportSummaryItem(role, entry.Section, m.Groups["group"].Value, part, oldValue, entry.NewValue);
			}

			m = CharacterKey.Match(key);
			if (m.Success && !m.Groups["setting"].Value.EndsWith("Hotkeys", StringComparison.Ordinal))
			{
				string setting = m.Groups["setting"].Value;
				if (IsLeftOut(entry, setting, oldValue, imported))
				{
					return null;
				}

				bool inverted = InvertedSettings.Contains(setting);
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CharacterSetting, entry.Section, m.Groups["client"].Value, SettingName(setting, settingName), Shown(oldValue, inverted), Shown(entry.NewValue, inverted));
			}

			// A hotkey list entry ("MinimizeAllClientsHotkeys[F1]") is named by its list; the bracket holds the key
			return ClassifySetting(entry, m.Success ? m.Groups["setting"].Value : SettingKeyOf(entry, key), oldValue, settingName, imported);
		}

		// A setting's row, or null for a note, a value left out and a list with nothing in it
		private static ProfileImportSummaryItem ClassifySetting(ProfileImportEntry entry, string settingKey, string oldValue, Func<string, string> settingName, ThumbnailConfiguration imported)
		{
			// EVE-X's entry only counts the clients that are never minimized: the row names them, as it does for a file of EVE-O
			string value = settingKey == PriorityClientsKey ? ListOf(imported.GetPriorityClients()) : entry.NewValue;
			if (NoteKeys.Contains(entry.Key ?? "") || (string.IsNullOrEmpty(value) && oldValue == null) || IsLeftOut(entry, settingKey, oldValue, imported))
			{
				return null;
			}

			bool inverted = InvertedSettings.Contains(settingKey);
			return new ProfileImportSummaryItem(ProfileImportSummaryRole.Setting, entry.Section, entry.Section.ToString(), SettingName(settingKey, settingName), Shown(oldValue, inverted), Shown(value, inverted));
		}

		// A true/false value as the settings page shows it: the opposite for a setting whose page control is the opposite
		private static string Shown(string value, bool inverted)
		{
			if (!inverted || !bool.TryParse(value, out bool flag))
			{
				return value;
			}

			return flag ? "False" : "True";
		}
	}
}
