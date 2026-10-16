using System;

namespace EveOPreview.Configuration.Import
{
	public sealed class DiscoveredConfigFile
	{
		public DiscoveredConfigFile(string path, DateTime lastModified, string displayName)
		{
			this.Path = path;
			this.LastModified = lastModified;
			this.DisplayName = displayName;
		}

		public string Path { get; }
		public DateTime LastModified { get; }
		public string DisplayName { get; }
	}
}
