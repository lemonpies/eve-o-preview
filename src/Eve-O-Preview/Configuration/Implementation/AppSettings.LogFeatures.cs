using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EveOPreview.Configuration
{
	// The setup wizard's "Disable any log related features" (the first wizard page): the player's one refusal of the features
	// that read EVE's logs (Import Characters with its name lookup, the status effect and event markers, Open Dotlan for current
	// system and login screen support). App-wide and in this file only, never in a profile or in the import's profile sections, so a
	// profile switch never changes it. The ESI name lookup has no switch of its own: it asks exactly while the features are allowed
	public sealed partial class AppSettings
	{
		// The lookup's own switch of files written before 2026-12-07: no key of the file any more, so an older file's value arrives with the
		// unknown keys; it is read there and taken out, so it is never written back (ReadGameLogFeatures). An imported configuration's
		// app-settings file is read by this name too (ProfileImportSections.ReadPermissionAnswers)
		public const string RetiredLookUpKey = "LookUpCharacterNames";

		// The file's mark of a refusal nobody gave (FileData.GameLogAnswerUnknown), read by the import under this name too
		internal const string GameLogAnswerUnknownKey = nameof(FileData.GameLogAnswerUnknown);

		private sealed partial class FileData
		{
			public bool DisableGameLogFeatures { get; set; }
			// Beside a refusal that is only the fallback of a file that could not be read: the player never gave it. Left out otherwise
			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public bool? GameLogAnswerUnknown { get; set; }
		}

		private bool _disableGameLogFeatures;
		private bool _disableGameLogFeaturesSet;
		// The file holds the fallback an earlier start saved, not an answer (FileData.GameLogAnswerUnknown)
		private bool _gameLogFallbackSaved;

		// Ticked on the wizard's first page: the player refused the game log features. Off by default, so they are offered. On while the
		// file's answer is not known (_answersUnknown, or the fallback an earlier start saved), unless set since
		public bool DisableGameLogFeatures
		{
			get => this._disableGameLogFeatures || ((this._answersUnknown || this._gameLogFallbackSaved) && !this._disableGameLogFeaturesSet);
			set
			{
				this._disableGameLogFeatures = value;
				this._disableGameLogFeaturesSet = true;
			}
		}

		// The refusal the player gave, as the file or their own answer holds it. Never the fallback of a file that could not be read, which
		// DisableGameLogFeatures gives as refused, in that session or saved by it: nothing in a profile is switched off for an answer that
		// is not known
		internal bool GameLogRefusalGiven => this._disableGameLogFeatures;

		// The one rule of the ESI name lookup: it may ask exactly while the game log features are allowed. Every reader of the lookup
		// reads this: the launcher route's scheduler and the character import's service
		public bool CharacterNameLookupAllowed => !this.DisableGameLogFeatures;

		// What the file says, as FromJson reads every key: not counted as set since the settings were created. A file whose lookup was
		// switched off on its own while the features were allowed loads as refused ("an imported configuration or settings file with the
		// lookup off and the features allowed refuses the game-log features as a whole"), so the lookup never comes on for it unasked; the
		// next save writes the refusal and no lookup key
		private void ReadGameLogFeatures(FileData data)
		{
			// Taken out first, so a refused file loses the old key too
			bool lookUpOff = AppSettings.TakeOutRetiredLookUpOff(data.UnknownKeys);
			this._gameLogFallbackSaved = data.DisableGameLogFeatures && (data.GameLogAnswerUnknown == true) && !lookUpOff;
			this._disableGameLogFeatures = (data.DisableGameLogFeatures && !this._gameLogFallbackSaved) || lookUpOff;
			this._disableGameLogFeaturesSet = false;
		}

		// Whether the file's old lookup switch was off (a JSON false; any other value refuses nothing, as the import reads it). The key is
		// taken out of the unknown keys, whatever its value or the case of its name, so the next save leaves it out
		private static bool TakeOutRetiredLookUpOff(IDictionary<string, JToken> unknownKeys)
		{
			if (unknownKeys == null)
			{
				return false;
			}

			bool off = false;
			foreach (string key in unknownKeys.Keys.Where(k => string.Equals(k, RetiredLookUpKey, StringComparison.OrdinalIgnoreCase)).ToList())
			{
				JToken value = unknownKeys[key];
				off |= value.Type == JTokenType.Boolean && !value.Value<bool>();
				unknownKeys.Remove(key);
			}

			return off;
		}

		// A file locked at load and read later (TakeInTheFile): what was set since stays, otherwise the file's value is taken
		private void TakeInGameLogFeatures(AppSettings older)
		{
			if (!this._disableGameLogFeaturesSet)
			{
				this._disableGameLogFeatures = older._disableGameLogFeatures;
				this._gameLogFallbackSaved = older._gameLogFallbackSaved;
			}
		}
	}
}
