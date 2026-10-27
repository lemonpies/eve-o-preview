using EveOPreview.Mediator.Messages;

namespace EveOPreview.Presenters
{
	public partial class MainFormPresenter
	{
		internal void FlashActiveClient()
		{
			_ = this._mediator.Send(new FlashActiveClient());
		}
	}
}
