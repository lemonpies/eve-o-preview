using MediatR;

namespace EveOPreview.Mediator.Messages
{
	// The Other programs tab changed a program or its entries: their windows are named again
	sealed class OtherProgramsChanged : INotification
	{
	}
}
