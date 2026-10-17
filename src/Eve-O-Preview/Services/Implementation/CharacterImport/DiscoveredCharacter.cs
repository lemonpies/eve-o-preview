using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation.CharacterImport
{
	public sealed class DiscoveredCharacter
	{
		public const string TenantTranquility = "tranquility";
		public const string TenantUnknown = "unknown";

		public DiscoveredCharacter(string serverFolder, string tenant, long characterId, IReadOnlyList<string> settingsProfiles)
		{
			this.ServerFolder = serverFolder ?? "";
			this.Tenant = tenant ?? TenantUnknown;
			this.CharacterId = characterId;
			this.SettingsProfiles = settingsProfiles ?? Array.Empty<string>();
			this.SettingsProfilesSummary = string.Join(", ", this.SettingsProfiles);
		}

		public string ServerFolder { get; }
		public string Tenant { get; }
		public long CharacterId { get; }
		public IReadOnlyList<string> SettingsProfiles { get; }
		public string SettingsProfilesSummary { get; }

		public static string DetermineTenant(string serverFolder)
		{
			if (!string.IsNullOrEmpty(serverFolder) && serverFolder.EndsWith("_tranquility", StringComparison.OrdinalIgnoreCase))
			{
				return TenantTranquility;
			}

			return TenantUnknown;
		}
	}
}
