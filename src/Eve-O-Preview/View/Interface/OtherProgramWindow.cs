namespace EveOPreview.View
{
	// One open window of another program, as "New entry from window…" lists it
	public sealed class OtherProgramWindow
	{
		public OtherProgramWindow(string title, string appId, bool hasSettings)
			: this(title, appId, hasSettings, null)
		{
		}

		public OtherProgramWindow(string title, string appId, bool hasSettings, string program)
		{
			this.Title = title;
			this.AppId = appId;
			this.HasSettings = hasSettings;
			this.Program = program;
		}

		public string Title { get; }
		// The window's AppUserModelID, or null
		public string AppId { get; }
		// Settings are saved under its title (they can be moved to the new entry)
		public bool HasSettings { get; }
		// The executable / process name of the program (without .exe)
		public string Program { get; }
	}

	// What "New entry from window…" or "+ Add application…" was answered with
	public sealed class NewEntryChoice
	{
		public string Program { get; set; }
		public string WindowTitle { get; set; }
		public string Name { get; set; }
		public string TitleContains { get; set; }
		public string AppWindow { get; set; }
		// Move the settings saved under the window's title to the new entry
		public bool MoveSettings { get; set; }
	}
}
