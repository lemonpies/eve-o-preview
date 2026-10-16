using System.Collections.Generic;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	public sealed class ProfileImportChoice
	{
		public ProfileImportChoice(string targetProfileName, ISet<ProfileImportSection> enabledSections)
		{
			this.TargetProfileName = targetProfileName;
			this.EnabledSections = enabledSections;
		}

		public string TargetProfileName { get; }
		public ISet<ProfileImportSection> EnabledSections { get; }
	}
}
