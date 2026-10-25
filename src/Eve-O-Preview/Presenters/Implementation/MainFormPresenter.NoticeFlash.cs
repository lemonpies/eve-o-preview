using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		internal void FlashActiveClient()
		{
			try
			{
				_ = this._mediator.Send(new FlashActiveClient());
			}
			catch
			{
				// Protects against an unregistered mediator handler (InvalidOperationException) when the presenter
				// is instantiated without a thumbnail manager / FlashActiveClientHandler (e.g. in window unit tests).
			}
		}
	}
}
