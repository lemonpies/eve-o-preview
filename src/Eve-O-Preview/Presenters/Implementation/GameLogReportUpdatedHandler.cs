using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using MediatR;

namespace EveOPreview.Presenters
{
	sealed class GameLogReportUpdatedHandler : INotificationHandler<GameLogReportUpdated>
	{
		private readonly MainFormPresenter _presenter;

		public GameLogReportUpdatedHandler(MainFormPresenter presenter)
		{
			this._presenter = presenter;
		}

		public Task Handle(GameLogReportUpdated notification, CancellationToken cancellationToken)
		{
			this._presenter.ShowGameLogReport(notification.Value);
			return Task.CompletedTask;
		}
	}
}
