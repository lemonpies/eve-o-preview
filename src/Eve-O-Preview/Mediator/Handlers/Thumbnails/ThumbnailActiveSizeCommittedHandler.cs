using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Thumbnails
{
	sealed class ThumbnailActiveSizeCommittedHandler : INotificationHandler<ThumbnailActiveSizeCommitted>
	{
		private readonly IMainFormPresenter _presenter;

		public ThumbnailActiveSizeCommittedHandler(MainFormPresenter presenter)
		{
			this._presenter = presenter;
		}

		public Task Handle(ThumbnailActiveSizeCommitted notification, CancellationToken cancellationToken)
		{
			this._presenter.CommitThumbnailSize(notification.Value);

			return Task.CompletedTask;
		}
	}
}
