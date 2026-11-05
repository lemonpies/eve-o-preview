using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.Services
{
	// What the settings window shows of the game log (game-log design 3 and 4.1): counts only, no log text and no name
	public sealed class GameLogReport
	{
		// Main switch off, all tick boxes off, or EVE-O stopped reading
		public static readonly GameLogReport NotReading = new GameLogReport();

		private readonly Dictionary<GameLogFeature, long> _matched = new Dictionary<GameLogFeature, long>();

		private GameLogReport()
		{
		}

		public GameLogReport(GameLogStatus status, long linesRead, IReadOnlyDictionary<GameLogFeature, long> matched)
		{
			this.Reading = true;
			this.FolderFound = status.FolderFound;
			this.RecentFiles = status.RecentFiles;
			this.RecentWithoutClient = status.NoClientYet + status.NoListener;
			this.ClientsBound = status.BoundCharacters;
			this.LinesRead = linesRead;
			foreach (KeyValuePair<GameLogFeature, long> count in matched)
			{
				this._matched[count.Key] = count.Value;
			}
		}

		public bool Reading { get; }

		public bool FolderFound { get; }

		// Files inside the window of design 1.4
		public int RecentFiles { get; }

		// Of those, files with no Listener, or whose character has no open client (design 1.2)
		public int RecentWithoutClient { get; }

		public int ClientsBound { get; }

		public long LinesRead { get; }

		// The lines that gave an event of the feature since the reader started, whether its tick box is on or not
		public long MatchedOf(GameLogFeature feature)
		{
			return this._matched.TryGetValue(feature, out long count) ? count : 0;
		}

		public bool Same(GameLogReport other)
		{
			return (this.Reading == other.Reading) && (this.FolderFound == other.FolderFound) && (this.RecentFiles == other.RecentFiles)
				&& (this.RecentWithoutClient == other.RecentWithoutClient) && (this.ClientsBound == other.ClientsBound) && (this.LinesRead == other.LinesRead)
				&& (this._matched.Count == other._matched.Count) && this._matched.All(count => other.MatchedOf(count.Key) == count.Value);
		}
	}
}
