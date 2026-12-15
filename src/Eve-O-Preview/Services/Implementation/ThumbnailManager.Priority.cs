using EveOPreview.Configuration.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EveOPreview.Services
{
	// Client priority boost and core affinity
	sealed partial class ThumbnailManager
	{
		// The clients whose failed affinity call was logged, by title and process: apart from the invalid-mask set
		// (_invalidAffinityLogged), so a mask row doesn't hide a later failure, and a client started again is logged again
		private readonly HashSet<(string Title, int ProcessId)> _affinityFailureLogged = new HashSet<(string Title, int ProcessId)>();

		// Posts the wanted priority of every shown client: the active client gets the front boost; the clients the most
		// likely cycle key and the last-used cycle key would switch to get the CPU boost (two different clients after a
		// jump to a client of another group).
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
			}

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
				}
				wanted.Add((view.ProcessId, view.Title, role));
			}

			this._priorityBooster.Update(wanted);
		}

		/// <summary>
		/// EVE-O's own process class from the profile's Raise CPU priority for Eve-O-Preview setting (C4): AboveNormal while it is on, Normal
		/// while it is off; at start, on every profile switch or reload and when the setting is edited. Never another process
		/// </summary>
		public void ApplyEveOPriority()
		{
			try
			{
				this._platform.ProcessControl.SetCurrentProcessPriority(this._configuration.EveOPriorityHigh);
			}
			catch (Exception)
			{
				// Windows security policy or user permissions can deny a process priority change
			}
		}

		private void ApplyCoreAffinity(IThumbnailView view)
		{
			IntPtr clientHandle = view.Id;
			string clientTitle = view.Title;

			if (this.IsOtherProgramWindow(view))
			{
				return;
			}

			// A character's own mask applies whenever it is set (C3); a character with none keeps the cores it has
			if (!this._configuration.PerClientCoreAffinity.Any(x => x.Key == view.Title))
			{
				return;
			}
			var coreAffinity = this._configuration.PerClientCoreAffinity[view.Title];

			if (!CoreAffinityMask.IsValidAndNonZero(coreAffinity, ProcessorCount))
			{
				if (this._invalidAffinityLogged.Add(view.Title))
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"invalid or zero core affinity mask '{coreAffinity}' for client '{view.Title}', no mask applied"));
				}

				// An invalid or zero mask applies nothing (C3): the character keeps the cores it has
				return;
			}

			try
			{
				// An empty mask (the default of a new profile) allows every logical core
				IntPtr affinity = new IntPtr(CoreAffinityMask.Build(coreAffinity, ProcessorCount));
				long expectedStartTime = 0;
				if (this._platform.ProcessStartTimes.TryGetStartTimeUtc(view.ProcessId, out DateTime startTimeUtc))
				{
					expectedStartTime = startTimeUtc.ToFileTimeUtc();
				}
				this._platform.ProcessControl.SetProcessAffinity(view.ProcessId, affinity, expectedStartTime);
			}
			// Invalid mask or process access denied during affinity application: log once per client process and continue
			catch (Exception ex)
			{
				if (this._affinityFailureLogged.Add((view.Title, view.ProcessId)))
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"core affinity failed for client '{view.Title}' (pid {view.ProcessId}): {ex.Message}"));
				}
			}
		}

	}
}
