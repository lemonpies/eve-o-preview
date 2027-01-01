using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EveOPreview.Configuration.Implementation;

namespace EveOPreview.Configuration.Import
{
	public sealed class ProfileImportReport
	{
		private readonly Func<ISet<ProfileImportSection>, ThumbnailConfiguration> _configFactory;
		private readonly Dictionary<string, ProfileImportReport> _profileReports;

		internal ProfileImportReport(
			string sourcePath,
			bool isValidProfile,
			string refusalReason,
			IReadOnlyList<ProfileImportEntry> kept,
			IReadOnlyList<ProfileImportEntry> changed,
			IReadOnlyList<ProfileImportEntry> dropped,
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> configFactory)
			: this(sourcePath, isValidProfile, refusalReason, null, kept, changed, dropped, configFactory)
		{
		}

		internal ProfileImportReport(
			string sourcePath,
			bool isValidProfile,
			string refusalReason,
			string dialect,
			IReadOnlyList<ProfileImportEntry> kept,
			IReadOnlyList<ProfileImportEntry> changed,
			IReadOnlyList<ProfileImportEntry> dropped,
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> configFactory)
			: this(sourcePath, isValidProfile, refusalReason, dialect, kept, changed, dropped, configFactory, null, null, null)
		{
		}

		internal ProfileImportReport(
			string sourcePath,
			bool isValidProfile,
			string refusalReason,
			string dialect,
			IReadOnlyList<ProfileImportEntry> kept,
			IReadOnlyList<ProfileImportEntry> changed,
			IReadOnlyList<ProfileImportEntry> dropped,
			Func<ISet<ProfileImportSection>, ThumbnailConfiguration> configFactory,
			IReadOnlyList<string> availableProfiles,
			string defaultProfileName,
			Dictionary<string, ProfileImportReport> profileReports)
		{
			this.SourcePath = sourcePath ?? "";
			this.IsValidProfile = isValidProfile;
			this.RefusalReason = refusalReason ?? "";
			this.Dialect = dialect ?? "";
			this.Kept = kept ?? new List<ProfileImportEntry>();
			this.Changed = changed ?? new List<ProfileImportEntry>();
			this.Dropped = dropped ?? new List<ProfileImportEntry>();
			this._configFactory = configFactory;
			this.AvailableProfiles = availableProfiles ?? (defaultProfileName != null ? new[] { defaultProfileName } : Array.Empty<string>());
			this.DefaultProfileName = defaultProfileName ?? "";
			this._profileReports = profileReports;
		}

		public string SourcePath { get; }
		public bool IsValidProfile { get; }
		public string RefusalReason { get; }

		// Where the JSON syntax error of a refused file is, 1-based; both 0 for a refusal that has no position
		public int RefusalLine { get; internal set; }
		public int RefusalColumn { get; internal set; }

		public string Dialect { get; }
		public IReadOnlyList<ProfileImportEntry> Kept { get; }
		public IReadOnlyList<ProfileImportEntry> Changed { get; }
		public IReadOnlyList<ProfileImportEntry> Dropped { get; }
		public IReadOnlyList<string> AvailableProfiles { get; }
		public string DefaultProfileName { get; }

		public ProfileImportReport GetReportForProfile(string profileName)
		{
			if (this._profileReports != null && !string.IsNullOrEmpty(profileName) &&
				this._profileReports.TryGetValue(profileName, out ProfileImportReport report))
			{
				return report;
			}

			return this;
		}

		public int KeptCount => this.Kept.Count;
		public int ChangedCount => this.Changed.Count;
		public int DroppedCount => this.Dropped.Count;

		// Whether the import brings app-wide answers: only then does the preview show the Permissions section
		public bool HasPermissions => this.Kept.Concat(this.Changed).Concat(this.Dropped).Any(e => e.Section == ProfileImportSection.Permissions);

		internal ThumbnailConfiguration CreateConfiguration(ISet<ProfileImportSection> enabledSections)
		{
			return this._configFactory != null ? this._configFactory(enabledSections) : new ThumbnailConfiguration();
		}

		// The report with the Permissions section's entries added, to its own lists and to those of each profile of a
		// multi-profile report: the answers are app-wide, so they come over whichever profiles the player picks
		internal ProfileImportReport WithPermissions(IReadOnlyList<ProfileImportEntry> kept, IReadOnlyList<ProfileImportEntry> changed, IReadOnlyList<ProfileImportEntry> dropped)
		{
			Dictionary<string, ProfileImportReport> profileReports = null;
			if (this._profileReports != null)
			{
				profileReports = new Dictionary<string, ProfileImportReport>(this._profileReports.Comparer);
				foreach (KeyValuePair<string, ProfileImportReport> profile in this._profileReports)
				{
					profileReports[profile.Key] = profile.Value.WithPermissions(kept, changed, dropped);
				}
			}

			return new ProfileImportReport(
				this.SourcePath,
				this.IsValidProfile,
				this.RefusalReason,
				this.Dialect,
				this.Kept.Concat(kept).ToList(),
				this.Changed.Concat(changed).ToList(),
				this.Dropped.Concat(dropped).ToList(),
				this._configFactory,
				this.AvailableProfiles,
				this.DefaultProfileName,
				profileReports);
		}

		// The report with the settings the reader cut out of a broken file added to the Dropped lists, as WithPermissions adds its entries
		internal ProfileImportReport WithBrokenSettings(IReadOnlyList<ProfileImportEntry> broken)
		{
			if (broken.Count == 0)
			{
				return this;
			}

			return this.WithPermissions(Array.Empty<ProfileImportEntry>(), Array.Empty<ProfileImportEntry>(), broken);
		}

		// The app-wide answers the import sets: those of the Permissions section that differ from the player's, none when the section is
		// switched off. Only read here: the presenter applies them after the player's Import
		public IReadOnlyDictionary<string, bool> PermissionsToApply(ISet<ProfileImportSection> enabledSections)
		{
			Dictionary<string, bool> values = new Dictionary<string, bool>(StringComparer.Ordinal);
			if (enabledSections != null && !enabledSections.Contains(ProfileImportSection.Permissions))
			{
				return values;
			}

			foreach (ProfileImportEntry entry in this.Changed.Where(e => e.Section == ProfileImportSection.Permissions))
			{
				if (bool.TryParse(entry.NewValue, out bool value))
				{
					values[entry.Key] = value;
				}
			}

			return values;
		}

		public string FormatAsText(string targetProfileName, ISet<ProfileImportSection> enabledSections)
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("EVE-BridgeView Profile Import Report");
			sb.AppendLine("===================================");
			sb.AppendLine($"Source file: {this.SourcePath}");
			sb.AppendLine($"Target profile: {targetProfileName ?? ""}");
			sb.AppendLine($"Date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
			if (!string.IsNullOrEmpty(this.Dialect))
			{
				sb.AppendLine($"Dialect: {this.Dialect}");
			}
			sb.AppendLine();

			if (!this.IsValidProfile)
			{
				sb.AppendLine($"STATUS: REFUSED ({this.RefusalReason})");
				return sb.ToString();
			}

			sb.AppendLine("Sections enabled:");
			foreach (ProfileImportSection section in Enum.GetValues(typeof(ProfileImportSection)))
			{
				// The Permissions section is listed only for an import that brings app-wide answers
				if (section == ProfileImportSection.Permissions && !this.HasPermissions)
				{
					continue;
				}

				bool enabled = enabledSections == null || enabledSections.Contains(section);
				sb.AppendLine($"  - {section}: {(enabled ? "Enabled" : "Disabled (defaults kept)")}");
			}
			sb.AppendLine();

			sb.AppendLine($"Summary: {this.KeptCount} Kept, {this.ChangedCount} Changed, {this.DroppedCount} Dropped");
			sb.AppendLine();

			sb.AppendLine($"--- Kept ({this.KeptCount}) ---");
			foreach (ProfileImportEntry entry in this.Kept)
			{
				sb.AppendLine($"  [{entry.Section}] {entry.Key} = {entry.NewValue}");
			}
			sb.AppendLine();

			sb.AppendLine($"--- Changed ({this.ChangedCount}) ---");
			foreach (ProfileImportEntry entry in this.Changed)
			{
				sb.AppendLine($"  [{entry.Section}] {entry.Key}: {entry.OldValue} -> {entry.NewValue} ({entry.Reason}: {entry.Detail})");
			}
			sb.AppendLine();

			sb.AppendLine($"--- Dropped ({this.DroppedCount}) ---");
			foreach (ProfileImportEntry entry in this.Dropped)
			{
				sb.AppendLine($"  [{entry.Section}] {entry.Key} ({entry.Reason}: {entry.Detail})");
			}

			return sb.ToString();
		}
	}
}
