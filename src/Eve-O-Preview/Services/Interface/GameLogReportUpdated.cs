using EveOPreview.Services;

namespace EveOPreview.Mediator.Messages
{
	// The counts of the game log changed, or the reader started or stopped: the settings window shows them
	sealed class GameLogReportUpdated : NotificationBase<GameLogReport>
	{
		public GameLogReportUpdated(GameLogReport report)
			: base(report)
		{
		}
	}
}
