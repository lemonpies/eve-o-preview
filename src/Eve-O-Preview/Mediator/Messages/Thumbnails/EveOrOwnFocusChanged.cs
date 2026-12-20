using MediatR;

namespace EveOPreview.Mediator.Messages
{
	// The thumbnail refresh saw the focus go to, or leave, an EVE client or EVE-O's own window (ThumbnailManager.NoteEveOrOwnFocus)
	sealed class EveOrOwnFocusChanged : INotification
	{
		public EveOrOwnFocusChanged(bool focused)
		{
			this.Focused = focused;
		}

		public bool Focused { get; }
	}
}
