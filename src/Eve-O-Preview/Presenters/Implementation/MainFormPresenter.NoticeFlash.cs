using System;
using EveOPreview.Mediator.Messages;
using EveOPreview.UI.Hotkeys;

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
			// The send runs FlashBorder at once (overlay calls, and a WinForms timer, which creates a native window) on the UI
			// thread, from the profile hotkey's posted handler, which has no catch: a throw there would end EVE-O through
			// ExceptionHandler. Logged to the cycle log and EVE-O goes on, as the cycle key's flash does (WriteNoCycleTargetNote)
			catch (Exception ex)
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"flash after a failed profile hotkey: {ex.Message}"));
			}
		}
	}
}
