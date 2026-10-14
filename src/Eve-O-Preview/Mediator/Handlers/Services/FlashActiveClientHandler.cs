using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Services;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Services
{
	sealed class FlashActiveClientHandler : IRequestHandler<FlashActiveClient>
	{
		private readonly IThumbnailManager _manager;

		public FlashActiveClientHandler(IThumbnailManager manager)
		{
			this._manager = manager;
		}

		public Task<Unit> Handle(FlashActiveClient message, CancellationToken cancellationToken)
		{
			this._manager.GetActiveClient()?.FlashBorder();

			return Unit.Task;
		}
	}
}
