namespace EveOPreview.Configuration.Import
{
	public enum ImportEntryKind
	{
		Kept,
		Changed,
		Dropped
	}

	public sealed class ProfileImportEntry
	{
		public ProfileImportEntry(ProfileImportSection section, string key, ImportEntryKind kind, string oldValue, string newValue, string reason, string detail)
		{
			this.Section = section;
			this.Key = key;
			this.Kind = kind;
			this.OldValue = oldValue;
			this.NewValue = newValue;
			this.Reason = reason;
			this.Detail = detail;
		}

		public ProfileImportSection Section { get; }
		public string Key { get; }
		public ImportEntryKind Kind { get; }
		public string OldValue { get; }
		public string NewValue { get; }
		public string Reason { get; }
		public string Detail { get; }
	}
}
