using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Thumbnails
{
	sealed class EveOrOwnFocusChangedHandler : INotificationHandler<EveOrOwnFocusChanged>
	{
		private readonly MainFormPresenter _presenter;

		public EveOrOwnFocusChangedHandler(MainFormPresenter presenter)
		{
			this._presenter = presenter;
		}

		public Task Handle(EveOrOwnFocusChanged notification, CancellationToken cancellationToken)
		{
			this._presenter.ShowEveOrOwnFocused(notification.Focused);
			return Task.CompletedTask;
		}
	}
}
