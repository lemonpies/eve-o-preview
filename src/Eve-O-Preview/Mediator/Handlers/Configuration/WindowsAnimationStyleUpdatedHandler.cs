using System.Threading;
using System.Threading.Tasks;
using EveOPreview.Mediator.Messages;
using EveOPreview.Presenters;
using MediatR;

namespace EveOPreview.Mediator.Handlers.Configuration
{
	sealed class WindowsAnimationStyleUpdatedHandler : INotificationHandler<WindowsAnimationStyleUpdated>
	{
		private readonly IMainFormPresenter _presenter;

		public WindowsAnimationStyleUpdatedHandler(MainFormPresenter presenter)
		{
			this._presenter = presenter;
		}

		public Task Handle(WindowsAnimationStyleUpdated notification, CancellationToken cancellationToken)
		{
			this._presenter.UpdateWindowsAnimationStyle();

			return Task.CompletedTask;
		}
	}
}
