namespace EveOPreview.Configuration
{
	// The setup wizard's "Disable all game log related features" (the first wizard page): the player's one refusal of the features
	// that read EVE's logs (Import Characters with its name lookup, the status effect and event markers, Open Dotlan for current
	// system and login screen support). App-wide and in this file only, never in a profile or in the import's profile sections, so a
	// profile switch never changes it
	public sealed partial class AppSettings
	{
		private sealed partial class FileData
		{
			public bool DisableGameLogFeatures { get; set; }
		}

		private bool _disableGameLogFeatures;
		private bool _disableGameLogFeaturesSet;

		// Ticked on the wizard's first page: the player refused the game log features. Off by default, so they are offered
		public bool DisableGameLogFeatures
		{
			get => this._disableGameLogFeatures;
			set
			{
				this._disableGameLogFeatures = value;
				this._disableGameLogFeaturesSet = true;
			}
		}

		// What the file says, as FromJson reads every key: not counted as set since the settings were created
		private void ReadGameLogFeatures(FileData data)
		{
			this._disableGameLogFeatures = data.DisableGameLogFeatures;
			this._disableGameLogFeaturesSet = false;
		}

		// A file locked at load and read later (TakeInTheFile): what was set since stays, otherwise the file's value is taken
		private void TakeInGameLogFeatures(AppSettings older)
		{
			if (!this._disableGameLogFeaturesSet)
			{
				this._disableGameLogFeatures = older._disableGameLogFeatures;
			}
		}
	}
}
