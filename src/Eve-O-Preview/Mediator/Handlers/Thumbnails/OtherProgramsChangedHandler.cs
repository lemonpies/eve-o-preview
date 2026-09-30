using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Thumbnails
{
	sealed class OtherProgramsChangedHandler : INotificationHandler<OtherProgramsChanged>
	{
		private readonly IThumbnailManager _manager;

		public OtherProgramsChangedHandler(IThumbnailManager manager)
		{
			this._manager = manager;
		}

		public Task Handle(OtherProgramsChanged notification, CancellationToken cancellationToken)
		{
			this._manager.RefreshOtherPrograms();
			return Task.CompletedTask;
		}
	}
}
