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

		// A limit EVE-O put on a client, by process: the mask it had before EVE-O's first change, and the mask EVE-O set
		private readonly Dictionary<int, (long StartTime, IntPtr Before, IntPtr Set)> _coreLimits = new Dictionary<int, (long StartTime, IntPtr Before, IntPtr Set)>();

		// The predictions the last boost was posted from
		private object _boostedPredictions;

		// A profile switch, a cycle group edit or a Shift+click changes the next client without a switch: the raise follows at the
		// next refresh
		private void RefreshNextBoost()
		{
			if (this._configuration.PriorityBoostEnabled && this._configuration.PriorityBoostNextInCycle
				&& !ReferenceEquals(this.PredictNextClients(), this._boostedPredictions))
			{
				this.UpdatePriorityBoost();
			}
		}

		// A priority setting was edited: the clients get, or lose, their CPU class at once, not at the next switch
		public void ApplyPriorityBoost()
		{
			this.UpdatePriorityBoost();
		}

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
				this._boostedPredictions = predictions;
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
		/// EVE-O's own process class from the profile's Raise CPU priority for EVE-BridgeView setting (C4): AboveNormal while it is on, Normal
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
			if (this.IsOtherProgramWindow(view))
			{
				return;
			}

			// A character's own mask applies whenever it is set (C3). With none, or a blank one (All cores), the client keeps the
			// cores it has, unless the limit on it is EVE-O's own
			if (!this.HasCoreMask(view.Title, out string coreAffinity))
			{
				this.RestoreCoreAffinity(view);
				return;
			}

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
				IntPtr affinity = new IntPtr(CoreAffinityMask.Build(coreAffinity, ProcessorCount));
				long expectedStartTime = 0;
				if (this._platform.ProcessStartTimes.TryGetStartTimeUtc(view.ProcessId, out DateTime startTimeUtc))
				{
					expectedStartTime = startTimeUtc.ToFileTimeUtc();
				}

				// A mask with every core is no limit: nothing to read before it, and nothing to undo after it
				bool allCores = affinity.ToInt64() == CoreAffinityMask.Build(string.Empty, ProcessorCount);
				long startTime = 0;
				IntPtr before = IntPtr.Zero;
				IntPtr systemMask = IntPtr.Zero;
				bool read = !allCores && ThumbnailManager.TryReadCoreAffinity(view.ProcessId, expectedStartTime, out startTime, out before, out systemMask);

				this._platform.ProcessControl.SetProcessAffinity(view.ProcessId, affinity, expectedStartTime);

				if (allCores)
				{
					this._coreLimits.Remove(view.ProcessId);
				}
				else if (read)
				{
					// What the platform sets: the mask's cores that the client's processor group has
					this.RememberCoreLimit(view.ProcessId, startTime, before, new IntPtr(affinity.ToInt64() & systemMask.ToInt64()));
				}
			}
			// Invalid mask or process access denied during affinity application: log once per client process and continue
			catch (Exception ex)
			{
				this.LogAffinityFailure(view, ex);
			}
		}

		private bool HasCoreMask(string title, out string coreAffinity)
		{
			return this._configuration.PerClientCoreAffinity.TryGetValue(title, out coreAffinity) && !string.IsNullOrWhiteSpace(coreAffinity);
		}

		private void RememberCoreLimit(int processId, long startTime, IntPtr before, IntPtr set)
		{
			// No core of the mask is in the client's group: nothing was set
			if (set == IntPtr.Zero)
			{
				return;
			}

			if (this._coreLimits.TryGetValue(processId, out var known) && (known.StartTime == startTime) && (known.Set == before))
			{
				// Still EVE-O's limit: the mask from before its first change stays
				this._coreLimits[processId] = (startTime, known.Before, set);
			}
			else if (before != set)
			{
				this._coreLimits[processId] = (startTime, before, set);
			}
			else
			{
				// The client had this mask already: EVE-O changed nothing
				this._coreLimits.Remove(processId);
			}
		}

		// Puts back, once, the mask a client had before EVE-O limited it. A login screen is no character logged in, also one
		// that goes by its account's stand-in name
		private void RestoreCoreAffinity(IThumbnailView view)
		{
			if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || view.IsAccountStandIn || !this._coreLimits.Remove(view.ProcessId, out var limit))
			{
				return;
			}

			try
			{
				this.PutBackCoreAffinity(view.ProcessId, limit);
			}
			// Process access denied, or the client gone, while its mask is put back: log once per client process and continue
			catch (Exception ex)
			{
				this.LogAffinityFailure(view, ex);
			}
		}

		// Only while the client still has EVE-O's mask: one changed since by the player or another program stays
		private void PutBackCoreAffinity(int processId, (long StartTime, IntPtr Before, IntPtr Set) limit)
		{
			if (ThumbnailManager.TryReadCoreAffinity(processId, limit.StartTime, out _, out IntPtr current, out _) && (current == limit.Set))
			{
				this._platform.ProcessControl.SetProcessAffinity(processId, limit.Before, limit.StartTime);
			}
		}

		// At the exit: every limit EVE-O still has on a client is taken off, as PriorityBooster takes back its raises
		private void RestoreAllCoreAffinities()
		{
			try
			{
				foreach (var entry in this._coreLimits.ToList())
				{
					this._coreLimits.Remove(entry.Key);
					try
					{
						this.PutBackCoreAffinity(entry.Key, entry.Value);
					}
					// Process access denied, or the client gone: the other clients still get theirs back
					catch (Exception ex)
					{
						CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"core affinity not put back at exit (pid {entry.Key}): {ex.Message}"));
					}
				}
			}
			// A crash on another thread runs the exit while the UI thread may still change the limits (a plain dictionary): a throw
			// here must raise no new crash during the exit
			catch (Exception)
			{
			}
		}

		// All cores ticked for a running client: nothing tells the manager, so the refresh looks, at the clients EVE-O limited only
		private void RestoreReleasedCoreAffinities()
		{
			if (this._coreLimits.Count == 0)
			{
				return;
			}

			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				if (this._coreLimits.ContainsKey(view.ProcessId) && !this.IsOtherProgramWindow(view) && !this.HasCoreMask(view.Title, out _))
				{
					this.RestoreCoreAffinity(view);
				}
			}
		}

		// The client's start time and core masks, through a query-only handle (as SetProcessAffinity reads them); false when the
		// process can't be opened or is not the one that started at expectedStartTime (0: any)
		private static bool TryReadCoreAffinity(int processId, long expectedStartTime, out long startTime, out IntPtr mask, out IntPtr systemMask)
		{
			startTime = 0;
			mask = IntPtr.Zero;
			systemMask = IntPtr.Zero;
			IntPtr handle = Kernel32NativeMethods.OpenProcess(Kernel32NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
			if (handle == IntPtr.Zero)
			{
				return false;
			}

			try
			{
				return Kernel32NativeMethods.GetProcessTimes(handle, out startTime, out _, out _, out _)
					&& ((expectedStartTime == 0) || (startTime == expectedStartTime))
					&& Kernel32NativeMethods.GetProcessAffinityMask(handle, out mask, out systemMask);
			}
			finally
			{
				Kernel32NativeMethods.CloseHandle(handle);
			}
		}

		private void LogAffinityFailure(IThumbnailView view, Exception ex)
		{
			if (this._affinityFailureLogged.Add((view.Title, view.ProcessId)))
			{
				CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"core affinity failed for client '{view.Title}' (pid {view.ProcessId}): {ex.Message}"));
			}
		}
	}
}
