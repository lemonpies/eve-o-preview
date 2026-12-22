using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		internal void FlashActiveClient()
		{
			// Waited for, so a failure surfaces instead of staying in a discarded task
			this._mediator.Send(new FlashActiveClient()).GetAwaiter().GetResult();
		}
	}
}
