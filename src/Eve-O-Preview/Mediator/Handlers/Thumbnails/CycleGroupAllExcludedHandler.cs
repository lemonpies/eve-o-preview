using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Thumbnails
{
	sealed class CycleGroupAllExcludedHandler : INotificationHandler<CycleGroupAllExcluded>
	{
		private readonly IMainFormPresenter _presenter;

		public CycleGroupAllExcludedHandler(MainFormPresenter presenter)
		{
			this._presenter = presenter;
		}

		public Task Handle(CycleGroupAllExcluded notification, CancellationToken cancellationToken)
		{
			this._presenter.ShowCycleGroupAllExcludedNotice(notification.Group);
			return Task.CompletedTask;
		}
	}
}
