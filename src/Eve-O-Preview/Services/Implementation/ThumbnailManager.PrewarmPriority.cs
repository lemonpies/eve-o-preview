using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Services
{
	partial class ThumbnailManager
	{
		private readonly HashSet<IntPtr> _prewarmPriorityPrepared = new HashSet<IntPtr>();

		private void ClearPrewarmPriorityPrepared()
		{
			this._prewarmPriorityPrepared.Clear();
		}

		private bool? NotePrewarmPriorityPrepared(IThumbnailView view, IntPtr active, string blocked, DateTime now)
		{
			if (!this._configuration.IsPriorityClient(view.Title))
			{
				return null;
			}

			string skip = blocked ?? this.PrewarmBlockReason(view, active, allowPriority: true)
				?? (this._prewarmReminimizes.IsPending(view.Id, now) ? "reminimize pending" : null)
				?? ((this._windowManager.IsWindowMinimized(view.Id) && this._windowManager.IsActiveInOwnThread(view.Id)) ? "active in its thread" : null);
			if (skip != null)
			{
				if (this._prewarmSkipsLogged.Add(view.Id.ToString("X") + "|" + skip))
				{
					this.WritePrewarmLog(view.Title, "skip", skip, "front=" + this._activeClient.Title);
				}
				if (blocked != null)
				{
					return false;
				}
				return true;
			}

			if (this._prewarmSkipsLogged.Add(view.Id.ToString("X") + "|prepared"))
			{
				this.WritePrewarmLog(view.Title, "kept", "priority", "front=" + this._activeClient.Title);
			}
			this._prewarmPriorityPrepared.Add(view.Id);
			return true;
		}

		private bool IsPrewarmPriorityHit((IntPtr Handle, string Title) left)
		{
			return this._configuration.IsPriorityClient(this._activeClient.Title)
				&& (this._prewarmPriorityPrepared.Contains(this._activeClient.Handle)
					|| this.PredictPrewarmChain(left, this.PrewarmDepth).Any(v => v.Id == this._activeClient.Handle));
		}
	}
}
