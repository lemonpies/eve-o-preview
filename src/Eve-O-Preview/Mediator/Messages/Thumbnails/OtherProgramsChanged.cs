using MediatR;

namespace EveOPreview.Mediator.Messages
{
	// The Other programs tab changed a program, its Preview setting or its entries: their windows are named again
	sealed class OtherProgramsChanged : INotification
	{
	}
}
