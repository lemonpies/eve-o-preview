using System.Collections.Generic;

namespace EveOPreview.Configuration
{
	// The other programs' settings (the Other programs tab; see ThumbnailConfiguration.OtherPrograms.cs). A part of its
	// own, with the types it uses in files of their own
	public partial interface IThumbnailConfiguration
	{
		// The programs set up in the Other programs tab; null or empty in a profile that has none
		List<OtherProgramConfiguration> OtherPrograms { get; set; }

		// ExecutablesToPreview: the programs whose windows get a preview, EVE's included
		IReadOnlyList<string> GetExecutablesToPreview();
		bool AddExecutableToPreview(string processName);
		bool RemoveExecutableToPreview(string processName);

		// A program's record (any case), or null: then it behaves as "main window only (as before)"
		OtherProgramConfiguration GetOtherProgram(string processName);
		OtherProgramPreview GetOtherProgramPreview(string processName);

		// Anything saved under this client name (see MoveClientSettings)
		bool HasClientSettings(string client);
		// Every per-client setting saved under from goes under to, where to has none of its own (see ClientKeyMove)
		bool MoveClientSettings(string from, string to);
	}
}
