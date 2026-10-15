using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Mediator.Messages;
using EveOPreview.NamedPipe;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using MediatR;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Rectangle = System.Drawing.Rectangle;

namespace EveOPreview.Services
{
	// Client priority boost and core affinity
	sealed partial class ThumbnailManager
	{
        // Posts the wanted priority of every shown client: the active client gets the front boost; the clients the most
        // likely cycle key and the last-used cycle key would switch to get the CPU boost (two different clients after a
        // jump to a client of another group), and so do clients in PriorityBoostAlwaysCpu. With depth 2 or more, the most
        // recently used client hotkey's target is boosted too (review P3-03), unless prewarm would not prepare it.
        private void UpdatePriorityBoost()
        {
            bool enabled = this._configuration.PriorityBoostEnabled;
            var next = new List<IThumbnailView>(3);
            if (enabled && this._configuration.PriorityBoostNextInCycle)
            {
                var predictions = this.PredictNextClients();
                var cyclePredictions = predictions.Where(p => p.Order != null).ToList();
                if (cyclePredictions.Count > 0)
                {
                    next.Add(cyclePredictions[0].View);
                    IThumbnailView lastUsed = cyclePredictions
                        .Where(p => this._cycleKeyLastUse.ContainsKey((p.Order, p.IsForwards)))
                        .OrderByDescending(p => this._cycleKeyLastUse[(p.Order, p.IsForwards)])
                        .Select(p => p.View)
                        .FirstOrDefault();
                    if ((lastUsed != null) && !next.Contains(lastUsed))
                    {
                        next.Add(lastUsed);
                    }
                }

                // With depth 2 or more: the most recently used client hotkey's target gets the CPU boost too, unless
                // prewarm would not prepare it (a priority client has its own boost only when in PriorityBoostAlwaysCpu, or other block reason)
                if (this.PrewarmEnabled && (this.PrewarmDepth >= 2))
                {
                    IThumbnailView hotkeyTarget = predictions
                        .Where(p => p.Order == null)
                        .Select(p => p.View)
                        .FirstOrDefault();
                    if ((hotkeyTarget != null) && this.CanPrewarmHotkeyTarget(hotkeyTarget, this._activeClient.Handle) && !next.Contains(hotkeyTarget))
                    {
                        next.Add(hotkeyTarget);
                    }
                }
            }
            List<string> always = this._configuration.PriorityBoostAlwaysCpu;

            var wanted = new List<(int Pid, string Title, PriorityBooster.Role Role)>(this._thumbnailViews.Count);
            foreach (IThumbnailView view in this._thumbnailViews.Values)
            {
                PriorityBooster.Role role = PriorityBooster.Role.None;
                if (enabled)
                {
                    if (view.Id == this._activeClient.Handle)
                    {
                        role = PriorityBooster.Role.Front;
                    }
                    else if (next.Contains(view))
                    {
                        role = PriorityBooster.Role.Next;
                    }
                    else if (always != null && always.Contains(view.Title))
                    {
                        role = PriorityBooster.Role.Always;
                    }
                }
                wanted.Add((view.ProcessId, view.Title, role));
            }

            // The GPU class is raised only for a client on the primary monitor: on the test PC the raise froze a client
            // alone on a second monitor for up to 5 s (9 of 9 such freezes), and no raise on the main monitor ever did
            // (8.0.2.75). The CPU boost is unaffected
            bool frontGpu = enabled && this._configuration.PriorityBoostFrontGpu && this.IsOnPrimaryMonitor(this._activeClient.Handle);
            this._priorityBooster.Update(wanted, frontGpu);
        }

        // The window's monitor is the primary one (the one at the desktop origin): the window's rectangle, or where it
        // restores to while it is minimized (GetWindowPlacement). None of these calls waits for the client's thread
        private bool IsOnPrimaryMonitor(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return false;
            }

            (int Left, int Top, int Right, int Bottom) position;
            if (this._windowManager.IsWindowMinimized(handle))
            {
                if (!this._windowManager.GetWindowPlacement(handle, out position, out _))
                {
                    return false;
                }
            }
            else
            {
                position = this._windowManager.GetWindowPosition(handle);
            }

            var (bounds, _) = this._windowManager.GetNearestMonitor(System.Drawing.Rectangle.FromLTRB(position.Left, position.Top, position.Right, position.Bottom));
            return !bounds.IsEmpty && bounds.Contains(System.Drawing.Point.Empty);
        }

		private void ApplyCoreAffinity(IThumbnailView view)
		{
			IntPtr clientHandle = view.Id;
			string clientTitle = view.Title;

			if (!this._configuration.CoreAffinity)
			{
				return;
			}

			if (this.IsOtherProgramWindow(view))
			{
				return;
			}

			var coreAffinity = this._configuration.DefaultCoreAffinity;
			if (this._configuration.PerClientCoreAffinity.Any(x => x.Key == view.Title))
			{
				coreAffinity = this._configuration.PerClientCoreAffinity[view.Title];
			}

			if (!CoreAffinityMask.IsValidAndNonZero(coreAffinity, ProcessorCount))
			{
				if (this._invalidAffinityLogged.Add(view.Title))
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"invalid or zero core affinity mask '{coreAffinity}' for client '{view.Title}', treated as no mask: all cores"));
				}
			}

			try
			{
				// An empty mask (the default of a new profile) allows every logical core
				IntPtr affinity = new IntPtr(CoreAffinityMask.Build(coreAffinity, ProcessorCount));
				this._platform.ProcessControl.SetProcessAffinity(view.ProcessId, affinity);
			}
			// Invalid mask or process access denied during affinity application: log once and continue
			catch (Exception ex)
			{
				if (this._invalidAffinityLogged.Add(view.Title))
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
				}
			}
		}

	}
}
