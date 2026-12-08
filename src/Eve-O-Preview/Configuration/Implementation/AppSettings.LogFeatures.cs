using Newtonsoft.Json;

namespace EveOPreview.Configuration
{
	// The setup wizard's "Disable all game log related features" (the first wizard page): the player's one refusal of the features
	// that read EVE's logs (Import Characters with its name lookup, the status effect and event markers, Open Dotlan for current
	// system and login screen support). App-wide and in this file only, never in a profile or in the import's profile sections, so a
	// profile switch never changes it. The ESI name lookup has no switch of its own: it asks exactly while the features are allowed
	public sealed partial class AppSettings
	{
		// The lookup's own switch of files written before 2026-12-07: read, never written (RetiredLookUpKey). An imported configuration's
		// app-settings file is read by this name too (ProfileImportSections.ReadPermissionAnswers)
		public const string RetiredLookUpKey = "LookUpCharacterNames";

		private sealed partial class FileData
		{
			public bool DisableGameLogFeatures { get; set; }

			// Null when the file has no such key; never set on a save, so the key is left out from then on
			[JsonProperty(RetiredLookUpKey, NullValueHandling = NullValueHandling.Ignore)]
			public bool? RetiredLookUp { get; set; }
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

		// The one rule of the ESI name lookup: it may ask exactly while the game log features are allowed. Every reader of the lookup
		// reads this: the launcher route's scheduler and the character import's service
		public bool CharacterNameLookupAllowed => !this._disableGameLogFeatures;

		// What the file says, as FromJson reads every key: not counted as set since the settings were created. A file whose lookup was
		// switched off on its own while the features were allowed loads as refused ("an imported configuration or settings file with the
		// lookup off and the features allowed refuses the game-log features as a whole"), so the lookup never comes on for it unasked; the
		// next save writes the refusal and no lookup key
		private void ReadGameLogFeatures(FileData data)
		{
			this._disableGameLogFeatures = data.DisableGameLogFeatures || (data.RetiredLookUp == false);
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
