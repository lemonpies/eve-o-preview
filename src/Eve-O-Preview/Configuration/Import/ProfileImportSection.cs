namespace EveOPreview.Configuration.Import
{
	public enum ProfileImportSection
	{
		Previews,
		PerClient,
		CycleAndHotkeys,
		ColorsAndOverlay,
		Behaviour,
		// The app-wide answers an EVE-O Preview configuration's app-settings file carries: never a profile's, so no profile key
		// maps here, and the presenter applies them to the app settings, not to the imported profile
		Permissions
	}
}
