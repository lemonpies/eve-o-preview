using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services;
using EveOPreview.UI.Hotkeys;
using MediatR;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace EveOPreview.Mediator.Handlers.Thumbnails
{
	sealed class ThumbnailPipeMessageHandler : INotificationHandler<ThumbnailPipeMessage>
	{
		private readonly IThumbnailManager _manager;

		public ThumbnailPipeMessageHandler(IThumbnailManager manager)
		{
			this._manager = manager;
		}

		public Task Handle(ThumbnailPipeMessage message, CancellationToken cancellationToken)
		{

			try
			{
				_manager.ProcessPipeMessage(message.Type, message.Payload);
			}
			// Isolate pipe message processing failures so mediator dispatch does not fault
			catch (Exception ex)
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"pipe message {message.Type}: {ex.Message}"));
			}

			return Task.CompletedTask;
		}
	}
}