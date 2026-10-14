using System;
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
				// In headless tests or environments without thumbnail manager
			}
		}
	}
}
