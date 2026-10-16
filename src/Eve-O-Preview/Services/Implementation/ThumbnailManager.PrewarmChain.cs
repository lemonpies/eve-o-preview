using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// Prewarm chain prediction (depth 1: the client the cycle key will most likely switch to next)
	sealed partial class ThumbnailManager
	{
		// The client to keep ahead of the given client: the one the cycle key will most likely switch to next (the priority
		// boost's "next")
		internal List<IThumbnailView> PredictPrewarmChain((IntPtr Handle, string Title) front)
		{
			var predictions = this.PredictNextClients(front);
			var cycleKey = predictions.FirstOrDefault(p => p.Order != null);
			this._thumbnailViews.TryGetValue(front.Handle, out IThumbnailView frontView);

			if (cycleKey.View == null || cycleKey.View == frontView)
			{
				return new List<IThumbnailView>();
			}

			return new List<IThumbnailView> { cycleKey.View };
		}
	}
}
