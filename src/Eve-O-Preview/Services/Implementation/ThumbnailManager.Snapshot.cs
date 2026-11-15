using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Services.Diagnostics;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The state snapshot: a copy of what the manager holds now, for StateSnapshotFile. Read only: no window-manager or platform
	// call, no switch, no refresh, nothing the manager holds is changed (StateSnapshotTests counts the calls). A value the manager
	// doesn't hold is left out rather than fetched
	sealed partial class ThumbnailManager
	{
		// What the last look at each shown preview's place in the stack found wrong (CheckPreviewLayer), "" when all was right
		private readonly Dictionary<IntPtr, string> _layerLooks = new Dictionary<IntPtr, string>();

		// Previews that are gone
		private void PruneLayerLooks()
		{
			foreach (IntPtr id in this._layerLooks.Keys.Where(id => !this._thumbnailViews.ContainsKey(id)).ToList())
			{
				this._layerLooks.Remove(id);
			}
		}

		// On the UI thread, where the manager's state lives. monitors: the display list the caller read (none is read here)
		internal StateSnapshot TakeSnapshot(IEnumerable<SnapshotMonitor> monitors)
		{
			var snapshot = new StateSnapshot
			{
				TakenAt = this._clock.Now,
				Profile = this._configurationStorage.ActiveProfileName ?? "",
				ManagerRunning = true,
				DebugMode = CsvLog.IsDebugModeOn(),
				InFront = this._thumbnailViews.ContainsKey(this._activeClient.Handle) ? this._activeClient.Handle : IntPtr.Zero,
				InFrontTitle = this._activeClient.Title ?? "",
				LastCycleTarget = this._lastCycleTarget,
				LastPicked = this._clientPickLastUse.Count == 0 ? "" : this._clientPickLastUse.OrderByDescending(pick => pick.Value).First().Key,
				AllPreviewsHidden = this._hideAllPreviews,
				ZoomEnabled = this._configuration.ThumbnailZoomEnabled,
				ZoomFactor = this._configuration.ThumbnailZoomFactor,
				HotkeysToggledOff = this._hotkeyHold.IsToggledOff
			};

			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				snapshot.Clients.Add(this.CopyClient(view));
			}

			this.CopyGroups(snapshot);
			this.CopyPrewarm(snapshot.Prewarm);
			this.CopyPendingSwitches(snapshot.PendingSwitches);
			this.CopyHotkeys(snapshot);
			snapshot.Monitors.AddRange(monitors ?? Enumerable.Empty<SnapshotMonitor>());
			return snapshot;
		}

		private SnapshotClient CopyClient(IThumbnailView view)
		{
			bool looked = this._configuration.ShowThumbnailsAlwaysOnTop && view.IsActive;
			return new SnapshotClient
			{
				Handle = view.Id,
				ProcessId = view.ProcessId,
				Title = view.Title ?? "",
				WindowTitle = view.WindowTitle ?? "",
				Label = this._configuration.GetClientLabel(view.Title) ?? "",
				OtherProgram = this.IsOtherProgramWindow(view),
				LoggedOff = view.IsLoggedOff,
				Location = view.ThumbnailLocation,
				Size = view.ThumbnailSize,
				Shown = view.IsActive,
				Placeholder = view.IsPreventPreviews(),
				Zoomed = view.Id == this._hoveredThumbnail,
				ZoomAnchor = view.ClientZoomAnchor.ToString(),
				ExcludedFromCycle = view.IsExcludedFromCycleGroup,
				LastLayerLook = (looked && this._layerLooks.TryGetValue(view.Id, out string lost)) ? lost : null,
				Hotkey = this._registeredClientHotkeys.TryGetValue(view.Id, out var key) ? (this._configuration.KeyToString(key) ?? key.ToString()) : ""
			};
		}

		private void CopyGroups(StateSnapshot snapshot)
		{
			foreach (CycleGroupConfiguration group in this._configuration.CycleGroups ?? new List<CycleGroupConfiguration>())
			{
				var copy = new SnapshotGroup { Name = group.Name ?? "", KeepPlace = group.KeepPlace };
				Dictionary<string, int> order = group.ClientsOrder ?? new Dictionary<string, int>();
				copy.Members.AddRange(order.OrderBy(member => member.Value).Select(member => $"{member.Value}: {member.Key}"));
				copy.ForwardKeys.AddRange(group.ForwardHotkeys ?? new List<string>());
				copy.BackwardKeys.AddRange(group.BackwardHotkeys ?? new List<string>());
				if (this._cycleGroupPlaces.TryGetValue(order, out (IntPtr Handle, string Title) place))
				{
					copy.Place = place.Title ?? "";
				}
				if ((this._activeClient.Handle != IntPtr.Zero) && (this._activeClient.Title != null) && order.TryGetValue(this._activeClient.Title, out int position))
				{
					copy.InFront = $"{position}: {this._activeClient.Title}";
				}
				snapshot.Groups.Add(copy);
			}
		}

		private void CopyPrewarm(SnapshotPrewarm prewarm)
		{
			DateTime now = this._clock.UtcNow;
			prewarm.Setting = this._configuration.UnminimizeNextInCycle;
			prewarm.Acting = this.PrewarmEnabled;
			prewarm.Declined = this._prewarmDeclined.Count;
			prewarm.PostedMinimizes = this._prewarmReminimizes.Count;
			prewarm.AfterFrontMinimize = this._prewarmAfterFrontMinimize;
			prewarm.AfterMinimizeAll = this._prewarmAfterMinimizeAll;
			foreach (PrewarmEpisode episode in this._prewarm.Prewarmed)
			{
				prewarm.Clients.Add($"{episode.Title}: {episode.How} {ThumbnailManager.AgeText(now, episode.At)} ago, seen up: {(episode.SeenRestored ? "yes" : "no")}");
			}
			foreach (PrewarmEpisode episode in this._prewarm.Grace)
			{
				prewarm.Clients.Add($"{episode.Title}: grace period, minimized again in {ThumbnailManager.AgeText(episode.GraceDue, now)}");
			}
		}

		private void CopyPendingSwitches(List<string> lines)
		{
			DateTime now = this._clock.UtcNow;
			if (this._activationPending.IsPending)
			{
				lines.Add($"activation of {this.SnapshotTitle(this._activationPending.Handle)} not carried out yet, {ThumbnailManager.AgeText(now, this._activationPending.At)} since the switch");
			}
			if (this._prewarmSwitchStart.Handle != IntPtr.Zero)
			{
				lines.Add($"switch to {this.SnapshotTitle(this._prewarmSwitchStart.Handle)} started by {this._prewarmSwitchStart.Via}, {ThumbnailManager.AgeText(now, this._prewarmSwitchStart.At)} ago");
			}
			if (this._cycleWaitingForMouseRelease)
			{
				lines.Add($"cycle key waiting for the mouse release, to {(this._waitTarget.Length > 0 ? this._waitTarget : "no client")}");
			}
			if (this._pickWaiting != null)
			{
				lines.Add($"pick of {this._pickWaiting.Title} waiting for the mouse release" + (this._pickWaiting.Cancelled ? " (cancelled)" : ""));
			}
		}

		private void CopyHotkeys(StateSnapshot snapshot)
		{
			foreach (HotkeyHandler handler in this._cycleClientHotkeyHandlers)
			{
				snapshot.Hotkeys.Add(new SnapshotHotkey
				{
					Key = this._configuration.KeyToString(handler.KeyCode) ?? handler.KeyCode.ToString(),
					For = handler.Name ?? "",
					Registered = handler.IsRegistered
				});
			}
			foreach (KeyValuePair<IntPtr, System.Windows.Forms.Keys> client in this._registeredClientHotkeys)
			{
				snapshot.Hotkeys.Add(new SnapshotHotkey
				{
					Key = this._configuration.KeyToString(client.Value) ?? client.Value.ToString(),
					For = "client " + this.SnapshotTitle(client.Key),
					Registered = true
				});
			}
			snapshot.HotkeyFailures.AddRange(this._hotkeyFailures.Values);
		}

		// A window's name as the manager holds it, or its handle when it holds no preview for it
		private string SnapshotTitle(IntPtr handle)
		{
			return this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "window " + StateSnapshotText.Handle(handle);
		}

		// "120 ms": how long from then to now, 0 when then is later
		private static string AgeText(DateTime now, DateTime then)
		{
			return $"{Math.Max(0, (long)(now - then).TotalMilliseconds)} ms";
		}
	}
}
