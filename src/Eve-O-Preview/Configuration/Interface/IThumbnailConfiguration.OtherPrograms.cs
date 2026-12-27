using System.Collections.Generic;

namespace EveOPreview.Configuration
{
	// The other programs' settings (the Other programs tab; see ThumbnailConfiguration.OtherPrograms.cs). A part of its
	// own, with the types it uses in files of their own
	public partial interface IThumbnailConfiguration
	{
		// The listed programs but EVE's, with their entries; null or empty in a profile that has none
		List<OtherProgramConfiguration> OtherPrograms { get; set; }

		// ExecutablesToPreview: the programs whose windows get a preview, EVE's included
		IReadOnlyList<string> GetExecutablesToPreview();
		bool AddExecutableToPreview(string processName);
		bool RemoveExecutableToPreview(string processName);

		// A program's record (any case), or null: then none of its windows gets a preview
		OtherProgramConfiguration GetOtherProgram(string processName);

		// Anything saved under this client name (see MoveClientSettings)
		bool HasClientSettings(string client);
		// Every per-client setting saved under from goes under to, where to has none of its own (see ClientKeyMove)
		bool MoveClientSettings(string from, string to);
	}
}
