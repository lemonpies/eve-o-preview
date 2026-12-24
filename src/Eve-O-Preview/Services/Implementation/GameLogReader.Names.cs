using System;
using System.Collections.Generic;

namespace EveOPreview.Services.Implementation
{
	// One system, one name. A client that translates the systems' names writes both into a Gamelog's jump line and only the translation into
	// Local's. The hub takes another name for another system, which would end the markers of the system just jumped to, and EVE-O's tables
	// of systems are English. So the reader keeps the pairs the jump lines tell and gives Local's system its English name; one that no jump
	// line has told yet keeps the translation.
	public sealed partial class GameLogReader
	{
		// The English name of each translated one read since a client is open
		private readonly Dictionary<string, string> _englishSystems = new Dictionary<string, string>(StringComparer.Ordinal);

		private GameLogEvent WithEnglishSystem(LogFile file, string line, GameLogEvent result)
		{
			if ((file.Language == GameLogLanguage.English) || (result.Kind != GameLogEventKind.SystemChanged))
			{
				return result;
			}

			if (file.IsLocal)
			{
				return this._englishSystems.TryGetValue(result.Detail, out string english)
					? new GameLogEvent(result.Kind, result.Time, english)
					: result;
			}

			GameLogMarkup.ReadTranslations(line, this._englishSystems);
			return result;
		}
	}
}
