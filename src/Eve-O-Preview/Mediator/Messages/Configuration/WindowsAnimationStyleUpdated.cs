using MediatR;

namespace EveOPreview.Mediator.Messages
{
	// The animation style in effect (EffectiveWindowsAnimationStyle) changed without a settings edit
	sealed class WindowsAnimationStyleUpdated : INotification
	{
	}
}
