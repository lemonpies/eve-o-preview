using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace EveOPreview.Configuration.Import
{
	public enum ProfileImportSummaryRole
	{
		Setting,
		CycleGroup,
		CycleGroupMember,
		CycleGroupForwardKeys,
		CycleGroupBackwardKeys,
		CycleGroupOption,
		CharacterSetting
	}

	// One imported value in the readable summary. Owner is the settings section name (Setting), the cycle group's name or
	// the character's name; Label is the setting's key (Setting, CharacterSetting, CycleGroupOption) or the member's name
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
		private static readonly Regex GroupPartKey = new Regex(@"^(?<group>.+)\.(?<part>ForwardHotkeys|BackwardHotkeys|includeNotLoggedIn|noLoop)$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex GroupKey = new Regex(@"^CycleGroups\[(?<group>.+)\]$", RegexOptions.Compiled, RegexTimeout);
		private static readonly Regex CharacterKey = new Regex(@"^(?<setting>[^\[\]]+)\[(?<client>[^\]]+)\]", RegexOptions.Compiled, RegexTimeout);

		private ProfileImportReportSummary(IReadOnlyList<ProfileImportSummaryItem> items, int droppedCount, IReadOnlyList<ProfileImportSection> switchedOff)
		{
			this.Items = items;
			this.DroppedCount = droppedCount;
			this.SwitchedOffSections = switchedOff;
		}

		public IReadOnlyList<ProfileImportSummaryItem> Items { get; }
		public int DroppedCount { get; }
		public IReadOnlyList<ProfileImportSection> SwitchedOffSections { get; }

		public IEnumerable<ProfileImportSummaryItem> Settings => this.Items.Where(i => i.Role == ProfileImportSummaryRole.Setting);

		public IEnumerable<IGrouping<string, ProfileImportSummaryItem>> CycleGroups =>
			this.Items.Where(i => i.Role >= ProfileImportSummaryRole.CycleGroup && i.Role <= ProfileImportSummaryRole.CycleGroupOption)
				.GroupBy(i => i.Owner);

		public IEnumerable<IGrouping<string, ProfileImportSummaryItem>> Characters =>
			this.Items.Where(i => i.Role == ProfileImportSummaryRole.CharacterSetting).GroupBy(i => i.Owner);

		public static ProfileImportReportSummary Build(ProfileImportReport report, ISet<ProfileImportSection> enabledSections)
		{
			List<ProfileImportSummaryItem> items = new List<ProfileImportSummaryItem>();
			foreach (ProfileImportEntry entry in report.Changed.Concat(report.Kept))
			{
				if (enabledSections != null && !enabledSections.Contains(entry.Section))
				{
					continue;
				}

				items.Add(Classify(entry));
			}

			List<ProfileImportSection> switchedOff = enabledSections == null
				? new List<ProfileImportSection>()
				: Enum.GetValues(typeof(ProfileImportSection)).Cast<ProfileImportSection>().Where(s => !enabledSections.Contains(s)).ToList();
			return new ProfileImportReportSummary(items, report.DroppedCount, switchedOff);
		}

		private static ProfileImportSummaryItem Classify(ProfileImportEntry entry)
		{
			string key = entry.Key ?? "";
			string oldValue = entry.Kind == ImportEntryKind.Changed ? entry.OldValue : null;
			Match m = GroupKey.Match(key);
			if (m.Success)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroup, entry.Section, m.Groups["group"].Value, m.Groups["group"].Value, oldValue, entry.NewValue);
			}

			m = GroupMemberKey.Match(key);
			if (m.Success)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CycleGroupMember, entry.Section, m.Groups["group"].Value, m.Groups["client"].Value, oldValue, entry.NewValue);
			}

			m = GroupPartKey.Match(key);
			if (m.Success)
			{
				string part = m.Groups["part"].Value;
				ProfileImportSummaryRole role = part == "ForwardHotkeys" ? ProfileImportSummaryRole.CycleGroupForwardKeys
					: part == "BackwardHotkeys" ? ProfileImportSummaryRole.CycleGroupBackwardKeys
					: ProfileImportSummaryRole.CycleGroupOption;
				return new ProfileImportSummaryItem(role, entry.Section, m.Groups["group"].Value, part, oldValue, entry.NewValue);
			}

			m = CharacterKey.Match(key);
			if (m.Success)
			{
				return new ProfileImportSummaryItem(ProfileImportSummaryRole.CharacterSetting, entry.Section, m.Groups["client"].Value, m.Groups["setting"].Value, oldValue, entry.NewValue);
			}

			return new ProfileImportSummaryItem(ProfileImportSummaryRole.Setting, entry.Section, entry.Section.ToString(), key, oldValue, entry.NewValue);
		}
	}
}
