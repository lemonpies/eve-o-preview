using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// Prewarm chain prediction with cycle keys and client hotkey targets (P3-03)
	sealed partial class ThumbnailManager
	{
		// Clients kept ahead at most (UnminimizeNextInCycleDepth, 1-3)
		private int PrewarmDepth => PrewarmPace.ClampDepth(this._configuration.UnminimizeNextInCycleDepth);

		// The clients to keep ahead of the given client, count at most: the one the cycle key will most likely switch to
		// next (the priority boost's "next"), then where that same key goes from there, and so on (see PrewarmChain).
		// With depth 2 or more: includes the most recently used client hotkey's target (after the cycle keys' likely next
		// client, not before it), unless prewarm would not prepare it (priority client, excluded, or other block reason).
		internal List<IThumbnailView> PredictPrewarmChain((IntPtr Handle, string Title) front, int count)
		{
			var predictions = this.PredictNextClients(front);
			var cycleKey = predictions.FirstOrDefault(p => p.Order != null);
			this._thumbnailViews.TryGetValue(front.Handle, out IThumbnailView frontView);

			IThumbnailView hotkeyTarget = (count >= 2)
				? predictions
					.Where(p => p.Order == null)
					.Select(p => p.View)
					.FirstOrDefault()
				: null;

			if ((hotkeyTarget != null) && !this.CanPrewarmHotkeyTarget(hotkeyTarget, front.Handle))
			{
				hotkeyTarget = null;
			}

			if (cycleKey.View == null)
			{
				if ((hotkeyTarget != null) && (hotkeyTarget != frontView))
				{
					return new List<IThumbnailView> { hotkeyTarget };
				}

				return new List<IThumbnailView>();
			}

			// With depth 1: cycle key's likely next client only (nothing changes)
			if (count <= 1)
			{
				return PrewarmChain.Build(cycleKey.View, view => this.FindNextClient(cycleKey.Order, cycleKey.IsForwards, (view.Id, view.Title))?.Client.Value, frontView, count);
			}

			return this.BuildPrewarmChain(cycleKey, hotkeyTarget, frontView, count);
		}

		// A client hotkey's target is excluded from the prewarm chain if it is a priority client (it is up anyway,
		// so it needs no slot; lab r108), an other program window, or blocked by PrewarmBlockReason
		private bool CanPrewarmHotkeyTarget(IThumbnailView view, IntPtr front)
		{
			if ((view == null) || this.IsOtherProgramWindow(view))
			{
				return false;
			}

			return this.PrewarmBlockReason(view, front) == null;
		}

		private List<IThumbnailView> BuildPrewarmChain(
			(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View) cycleKey,
			IThumbnailView hotkeyTarget,
			IThumbnailView frontView,
			int count)
		{
			var chain = new List<IThumbnailView>(count);
			if (cycleKey.View == null || cycleKey.View == frontView)
			{
				return chain;
			}

			chain.Add(cycleKey.View);

			if ((hotkeyTarget != null) && (hotkeyTarget != frontView) && !chain.Contains(hotkeyTarget))
			{
				chain.Add(hotkeyTarget);
				if (chain.Count >= count)
				{
					return chain;
				}
			}

			IThumbnailView current = cycleKey.View;
			while (chain.Count < count)
			{
				current = this.FindNextClient(cycleKey.Order, cycleKey.IsForwards, (current.Id, current.Title))?.Client.Value;
				if ((current == null) || (current == frontView) || (current == cycleKey.View))
				{
					break;
				}

				if (!chain.Contains(current))
				{
					chain.Add(current);
				}
			}

			return chain;
		}
	}
}
