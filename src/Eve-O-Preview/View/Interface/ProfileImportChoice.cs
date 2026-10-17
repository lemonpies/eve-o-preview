using System;
using System.Collections.Generic;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	public sealed class ProfileImportChoice
	{
		public ProfileImportChoice(string targetProfileName, ISet<ProfileImportSection> enabledSections)
			: this(targetProfileName, enabledSections, targetProfileName != null ? new[] { targetProfileName } : null)
		{
		}

		public ProfileImportChoice(string targetProfileName, ISet<ProfileImportSection> enabledSections, IReadOnlyList<string> selectedProfiles)
		{
			this.TargetProfileName = targetProfileName;
			this.EnabledSections = enabledSections;
			this.SelectedProfiles = selectedProfiles ?? (targetProfileName != null ? new[] { targetProfileName } : Array.Empty<string>());
		}

		public string TargetProfileName { get; }
		public ISet<ProfileImportSection> EnabledSections { get; }
		public IReadOnlyList<string> SelectedProfiles { get; }
	}
}
