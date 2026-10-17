using System;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public sealed class ImportCharacterRow
	{
		public ImportCharacterRow(DiscoveredCharacter discovered, string tenant, string name = null)
		{
			this.Discovered = discovered ?? throw new ArgumentNullException(nameof(discovered));
			this.Tenant = tenant ?? "";
			this.Name = name;
		}

		public DiscoveredCharacter Discovered { get; }
		public long CharacterId => this.Discovered.CharacterId;
		public string ServerFolder => this.Discovered.ServerFolder;
		public string Tenant { get; }
		public string SettingsProfilesSummary => this.Discovered.SettingsProfilesSummary;
		public bool IsTicked { get; set; }
		public string Name { get; set; }
		public bool HasName => !string.IsNullOrWhiteSpace(this.Name);
	}
}
