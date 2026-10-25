namespace EveOPreview.Configuration
{
	public enum StorageLocationSource
	{
		ApplicationDirectory,
		UserAppdata,
		AutomaticAppDataFallback,
		// The default of a new install: %APPDATA%\EVE-O Preview, with no command-line argument and no fallback
		DefaultAppData
	}
}
