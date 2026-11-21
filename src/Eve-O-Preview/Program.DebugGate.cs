using EveOPreview.Configuration;

namespace EveOPreview
{
	// Debug mode's gate, in a file of its own so the unit tests can call it: they leave Program.cs out (it is Main)
	static partial class Program
	{
		// CsvLog's gate is the app-wide DebugMode setting, read at every line through the one configuration, so the setting acts at
		// once. The configuration holds the app settings loaded in Main before the storage attaches its own, so the rows of the
		// profile lookup, written before and during the storage's load, already find the gate as the player left it
		internal static void WireDebugGate(IThumbnailConfiguration configuration, AppSettings appSettings)
		{
			configuration.AppWide = appSettings;
			UI.Hotkeys.CsvLog.DebugModeOn = () => configuration.DebugMode;
		}
	}
}
