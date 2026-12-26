using System;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View;

namespace EveOPreview.Services
{
	// The launch-line route in the thumbnail manager (client-identity design 2.5 to 2.9, 3.10): while "Tell login screens apart
	// by character IDs found in the launcher log" is on (and "Clients keep their character after logging off" is, too), every refresh hands the
	// EVE client processes to a LaunchLineRoute, which matches each to the launcher's launch line for it. A window whose launch
	// is found goes by the character the line names, or by its account's preset or only character, until its title names it (see
	// WindowIdentity.SetLaunch); a character title on a window with a launch teaches the identity store (see OnEveTitle).
	//
	// With the setting off none of this runs: no route exists, no launcher file is opened, no start time is asked for, no
	// identity log or file is written, and the windows are named exactly as before.
	sealed partial class ThumbnailManager
	{
		// The identity log, only created (and written) while the route is on: what the route did, with names, never an id
		private static readonly Lazy<CsvLog> IdentityLog = new Lazy<CsvLog>(() => new CsvLog(DiagnosticLogs.Identity,"time,event,detail", "IdentityLog"));

		// The route; null while it is off
		private LaunchLineRoute _launchRoute;
		// Windows whose launch names a character that another window let go of (it closed): named again at the next
		// TickLaunchRoute, which has the lists of added and removed previews
		private readonly HashSet<long> _launchRenamePending = new HashSet<long>();
		// The ESI lookup of the names of characters known by id only (allowed while the game log features are, an opt-out); null while the route is off
		private CharacterNameLookupScheduler _nameLookup;
		private int _nameLookupRevision;
		// Says that a character import is asking ESI itself (PauseNameLookupWhile); null until the first import
		private Func<bool> _nameLookupPaused;
		// The one-time read of the launcher's older log files; null when it is done, or while the route is off
		private LauncherBackfillRunner _backfill;
		// The profile's login-screen preset as of the last look (see ReapplyLoginPreset)
		private string _loginPresetSeen = "";
		// The names that key was made of (see LoginPresetUnchanged); null until the first key
		private string[] _loginPresetItems;
		// A save of the identity store that failed is tried again after this time (UTC)
		private DateTime _identitySaveRetryAt = DateTime.MinValue;
		private const string CHARACTER_TITLE_PREFIX = "EVE - ";
		private static readonly TimeSpan IDENTITY_SAVE_RETRY = TimeSpan.FromSeconds(30);

		private void WriteIdentityLog(string eventName, string detail)
		{
			ThumbnailManager.IdentityLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), eventName, CsvLog.Quote(detail)));
		}

		// The route is wanted when both settings are on and the player has not refused the game log features
		// (AppSettings.DisableGameLogFeatures): while they are refused no launcher log is read and no name is asked of ESI, whatever the settings
		// say, and the settings are left as the player set them. A change is taken up here, once per refresh (as SyncKeepCharacters does for its
		// setting)
		private void SyncLaunchRoute(List<string> viewsAdded, List<string> viewsRemoved)
		{
			this.RetryAppSettingsSave();

			AppSettings app = this._configurationStorage.AppSettings;
			bool wanted = this._keepCharacters && app.TellLoginScreensApart && !app.DisableGameLogFeatures;
			if (wanted == (this._launchRoute != null))
			{
				return;
			}

			if (wanted)
			{
				this.StartLaunchRoute();
			}
			else
			{
				this.StopLaunchRoute(viewsAdded, viewsRemoved);
			}
		}

		// A save of the app settings that failed (the player's setting, on or off, or what the route learned) is tried again every
		// 30 s until it succeeds, whether or not the route is on. Nothing is asked of the file while no save is pending
		private void RetryAppSettingsSave()
		{
			if (!this._configurationStorage.AppSettingsSavePending || (this._clock.UtcNow < this._identitySaveRetryAt))
			{
				return;
			}

			this._identitySaveRetryAt = this._clock.UtcNow + ThumbnailManager.IDENTITY_SAVE_RETRY;
			this._configurationStorage.AppSettings.Save(synchronous: false);
		}

		private void StartLaunchRoute()
		{
			LauncherIdentityStore store = this._configurationStorage.AppSettings.LauncherIdentity;
			store.Log = text => this.WriteIdentityLog("learn", text);
			this._configurationStorage.AppSettings.Log = text => this.WriteIdentityLog("save", text);
			this._launchRoute = new LaunchLineRoute(this._platform.LauncherLog, this._platform.ProcessStartTimes, store,
				work => this._platform.Run(work), action => this._platform.Post(action), this.WriteIdentityLog,
				() => this._configuration.LoginScreenCharacters);
			this._loginPresetSeen = this.LoginPresetKey();

			this.WriteIdentityLog("route", "on");
			this._nameLookup = new CharacterNameLookupScheduler(store, this._platform.CharacterNameLookup, () => this._clock.UtcNow, action => this._platform.Post(action),
				this.WriteIdentityLog, () => this._configurationStorage.AppSettings.CharacterNameLookupAllowed);
			this._nameLookupRevision = 0;
			this.StartBackfillIfDue(store);
		}

		// The first time the route is on, the launcher's older log files are read once, off the UI thread (LauncherBackfillRunner)
		private void StartBackfillIfDue(LauncherIdentityStore store)
		{
			if (this._configurationStorage.AppSettings.LauncherBackfillDone || !(this._platform.LauncherLog is ILauncherBackfillSource source))
			{
				return;
			}

			this._backfill = new LauncherBackfillRunner(source, store, work => this._platform.Run(work), action => this._platform.Post(action),
				() => this._clock.UtcNow, this.WriteIdentityLog, this.OnBackfillDone);
			this._backfill.Start();
		}

		private void OnBackfillDone()
		{
			this._backfill = null;
			this._configurationStorage.AppSettings.LauncherBackfillDone = true;
			// The accounts' characters are better known now: the login screens are looked at again
			this._loginPresetSeen = null;
			this._configurationStorage.AppSettings.LauncherIdentity.TakeChanged();
			if (!this._configurationStorage.AppSettings.Save(synchronous: false))
			{
				this._identitySaveRetryAt = this._clock.UtcNow + ThumbnailManager.IDENTITY_SAVE_RETRY;
			}
		}

		// The route went off: the launches name no window any more, and the windows are named again without them
		private void StopLaunchRoute(List<string> viewsAdded, List<string> viewsRemoved)
		{
			this.WriteIdentityLog("route", "off");
			this._backfill?.Stop();
			this._backfill = null;
			this._nameLookup?.Stop();
			this._nameLookup = null;
			this._launchRoute.Store.Log = null;
			this._configurationStorage.AppSettings.Log = null;
			this._launchRoute.Stop();
			this._launchRoute = null;
			this.SaveIdentityStore(this._configurationStorage.AppSettings.LauncherIdentity);

			foreach (long handle in this._identity.ClearAllLaunches())
			{
				this.NameEveWindowAgain(new IntPtr(handle), viewsAdded, viewsRemoved);
			}
		}

		// EVE-O stops: a read still on its way is dropped, and the app settings are written once more if an earlier save failed. The
		// restart record, written off the UI thread like the app settings, is finished here too, route on or off
		private void EndLaunchRoute()
		{
			this.EndClientRecord();
			if (this._configurationStorage.AppSettingsSavePending)
			{
				// One more try (the route's store and the player's setting are in the same file)
				this._configurationStorage.SaveAppSettings();
			}

			if (this._launchRoute == null)
			{
				this._configurationStorage.AppSettings.Flush();
				return;
			}

			this._backfill?.Stop();
			this._nameLookup?.Stop();
			this._launchRoute.Stop();
			this._identitySaveRetryAt = DateTime.MinValue;
			this.SaveIdentityStore(this._launchRoute.Store);
			this._configurationStorage.AppSettings.Flush();
		}

		// A window's name worked out again from what the resolver has now (a launch set or cleared)
		private void NameEveWindowAgain(IntPtr handle, List<string> viewsAdded, List<string> viewsRemoved)
		{
			if (!this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) || this.IsOtherProgramWindow(view))
			{
				return;
			}

			WindowName name = this.ResolveEveWindow(handle.ToInt64(), view.ProcessId, view.WindowTitle, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(view.ProcessId));
			this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
			this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
		}

		// The process's start time (UTC ticks) when the route has asked for it, else 0 (always 0 while the route is off)
		private long StartTicksFor(int processId)
		{
			return (this._launchRoute != null) ? this._launchRoute.StartTicksOf(processId) : 0;
		}

		// Each refresh while the route is on, after the windows were found, renamed and closed: the route looks for the launch
		// lines of the clients that wait for theirs, and the windows whose lines were found are named by them
		private void TickLaunchRoute(List<string> viewsAdded, List<string> viewsRemoved)
		{
			LaunchLineRoute route = this._launchRoute;
			if (route == null)
			{
				return;
			}

			this.ReapplyLoginPreset(route, viewsAdded, viewsRemoved);
			this.TickNameLookup();
			if (this._launchRenamePending.Count > 0)
			{
				foreach (long handle in this._launchRenamePending.ToList())
				{
					this.NameEveWindowAgain(new IntPtr(handle), viewsAdded, viewsRemoved);
				}

				this._launchRenamePending.Clear();
			}

			// With no EVE client process the list is the shared empty one, and the route's Tick returns at once: a refresh with
			// nothing to match allocates nothing here
			IReadOnlyList<RouteWindow> windows = this.RouteWindows();
			IReadOnlyList<RouteMatch> matches = route.Tick(this._clock.UtcNow, windows);
			for (int index = 0; index < windows.Count; index++)
			{
				if (windows[index].Handle != 0)
				{
					this._identity.SetStartTicks(windows[index].Handle, route.StartTicksOf(windows[index].ProcessId));
				}
			}

			for (int index = 0; index < matches.Count; index++)
			{
				this.ApplyLaunchMatch(route, matches[index], viewsAdded, viewsRemoved);
			}

			this.SaveIdentityStore(route.Store);
		}

		// The EVE client processes the route matches: every preview's window that is an EVE client's with a process (a vanished window,
		// see VanishGrace, is a window of the route still: its launch match is kept for its grace), then the EVE processes that have
		// no window yet, so all processes of a burst of launches are known
		private IReadOnlyList<RouteWindow> RouteWindows()
		{
			List<RouteWindow> windows = null;
			this.AddRouteWindows(this._thumbnailViews.Values, ref windows);
			this.AddRouteWindows(this._vanishedViews.Values, ref windows);
			IReadOnlyCollection<int> withoutWindow = this._processMonitor.EveProcessesWithoutWindow;
			if (withoutWindow.Count > 0)
			{
				windows ??= new List<RouteWindow>();
				HashSet<int> withWindow = new HashSet<int>(windows.Select(window => window.ProcessId));
				foreach (int processId in withoutWindow)
				{
					if (!withWindow.Contains(processId))
					{
						windows.Add(new RouteWindow(0, processId));
					}
				}
			}

			return (IReadOnlyList<RouteWindow>)windows ?? Array.Empty<RouteWindow>();
		}

		private void AddRouteWindows(Dictionary<IntPtr, IThumbnailView>.ValueCollection views, ref List<RouteWindow> windows)
		{
			foreach (IThumbnailView view in views)
			{
				if (!this.IsOtherProgramWindow(view) && (view.ProcessId != 0))
				{
					windows ??= new List<RouteWindow>();
					windows.Add(new RouteWindow(view.Id.ToInt64(), view.ProcessId));
				}
			}
		}

		public void PauseNameLookupWhile(Func<bool> paused)
		{
			this._nameLookupPaused = paused;
		}

		public bool NameLookupInFlight => this._nameLookup?.InFlight ?? false;

		// Each refresh: the ESI lookup asks if it is on and due (CharacterNameLookupScheduler); names it took make the login screens
		// look at their account's characters again
		private void TickNameLookup()
		{
			CharacterNameLookupScheduler lookup = this._nameLookup;
			if (lookup == null)
			{
				return;
			}

			if ((this._nameLookupPaused == null) || !this._nameLookupPaused())
			{
				lookup.Tick();
			}

			if (lookup.Revision != this._nameLookupRevision)
			{
				this._nameLookupRevision = lookup.Revision;
				this._loginPresetSeen = null;
			}
		}

		// The active profile's list of login-screen characters, as one text to tell a change by; the list it was made of is kept, so
		// a refresh tells an unchanged list by comparing it (LoginPresetUnchanged) and joins nothing
		private string LoginPresetKey()
		{
			List<string> list = this._configuration.LoginScreenCharacters ?? new List<string>();
			this._loginPresetItems = list.ToArray();
			return string.Join("\n", list);
		}

		// The list holds the same names, in the same order, as when its key was last made, and that key is the one seen
		private bool LoginPresetUnchanged()
		{
			if ((this._loginPresetSeen == null) || (this._loginPresetItems == null))
			{
				return false;
			}

			List<string> list = this._configuration.LoginScreenCharacters;
			if ((list?.Count ?? 0) != this._loginPresetItems.Length)
			{
				return false;
			}

			for (int index = 0; index < this._loginPresetItems.Length; index++)
			{
				if (!string.Equals(list[index], this._loginPresetItems[index], StringComparison.Ordinal))
				{
					return false;
				}
			}

			return true;
		}

		// The active profile's preset changed (a profile switch, a reload of the profile file, the Login screens dialog): the windows
		// that were matched to a launch to the login screen and still show no character are named again by the new list, so each
		// takes the place, hotkey and groups of the character the new preset gives its account, or goes back to plain EVE. A window
		// whose title names a character is not touched (its title wins anyway)
		private void ReapplyLoginPreset(LaunchLineRoute route, List<string> viewsAdded, List<string> viewsRemoved)
		{
			if (this.LoginPresetUnchanged())
			{
				return;
			}

			string key = this.LoginPresetKey();
			if (string.Equals(key, this._loginPresetSeen, StringComparison.Ordinal))
			{
				return;
			}

			this._loginPresetSeen = key;
			bool any = false;
			foreach (KeyValuePair<long, LauncherLaunch> pair in route.LoginLaunches())
			{
				if (!this.TryGetClientView(new IntPtr(pair.Key), out IThumbnailView view) || this.IsOtherProgramWindow(view)
					|| (ThumbnailManager.CharacterOfTitle(view.WindowTitle) != null))
				{
					continue;
				}

				LaunchIdentity identity = route.Lookup(pair.Value);
				IReadOnlyList<long> others = this._identity.SetLaunch(pair.Key, this.LaunchKeyOf(identity), identity.Kind == LaunchIdentityKind.Account);
				this.NameEveWindowAgain(new IntPtr(pair.Key), viewsAdded, viewsRemoved);
				foreach (long other in others)
				{
					this.NameEveWindowAgain(new IntPtr(other), viewsAdded, viewsRemoved);
				}

				any = true;
			}

			this.WriteIdentityLog("preset", "the profile's list or the known characters changed" + (any ? "; login screens named again" : ""));
			if (any)
			{
				this.InvalidatePredictionsCache();
			}
		}

		// A window's launch line was found: it goes by the character the line names (or its account's preset or only one), unless its
		// title or its history names one. A character title it shows already teaches its account
		private void ApplyLaunchMatch(LaunchLineRoute route, RouteMatch match, List<string> viewsAdded, List<string> viewsRemoved)
		{
			IntPtr handle = new IntPtr(match.Handle);
			// A vanished window (see VanishGrace) takes the match too; it is named by it when it returns
			if (!this.TryGetClientView(handle, out IThumbnailView view))
			{
				return;
			}

			LaunchIdentity identity = route.Lookup(match.Launch);
			IReadOnlyList<long> others = this._identity.SetLaunch(match.Handle, this.LaunchKeyOf(identity), identity.Kind == LaunchIdentityKind.Account);

			string name = ThumbnailManager.CharacterOfTitle(view.WindowTitle);
			if ((name != null) && this._configuration.IsLoginSupportOn(view.WindowTitle))
			{
				// Shown already when the line was found: it says whose account this is, but not that it was the first title
				route.Store.LearnTitle(match.Launch.Tenant, match.Launch.UserId, name, this._clock.UtcNow);
			}

			// The window first (it may take the name), then the windows whose launch names the same character: one that held it
			// as an account's stand-in gives it to a character launch, and of two launches of one character the older keeps it
			this.NameEveWindowAgain(handle, viewsAdded, viewsRemoved);
			foreach (long other in others)
			{
				this.NameEveWindowAgain(new IntPtr(other), viewsAdded, viewsRemoved);
			}

			this.InvalidatePredictionsCache();
		}

		// An EVE window was found or its title changed, with the route on (R11): a character title on a window whose launch is
		// known teaches the store. The first character title of a window launched for a character teaches that character's id
		// (the launcher asks the client to select it at start), when the route saw its process from its start; any other title
		// only teaches the account
		private void OnEveTitle(IntPtr handle, string title)
		{
			LaunchLineRoute route = this._launchRoute;
			if (route == null)
			{
				return;
			}

			string name = ThumbnailManager.CharacterOfTitle(title);
			if ((name == null) || !this._configuration.IsLoginSupportOn(title))
			{
				// No title, or a character that opted out of login screen support: the route learns nothing of it
				return;
			}

			// The first character title of a window is the first it has had: no character before it (the resolver knows: a live
			// title, a remembered character, the restart record's or a replaced window's all count). A window that had one, and
			// is logged in as another now, teaches the account only: the launcher's character is not this one
			bool first = !this._identity.TitleHadCharacter(handle.ToInt64());
			if (!route.TryGetLaunch(handle.ToInt64(), out LauncherLaunch launch))
			{
				return;
			}

			// A client started while EVE-O or the route was off may have been logged in as another character since, unseen: its
			// first title seen here need not be the launched character's
			if (first && launch.HasCharacter && route.WatchedFromStart(handle.ToInt64()))
			{
				route.Store.LearnLaunchTitle(launch, name, this._clock.UtcNow);
			}
			else
			{
				route.Store.LearnTitle(launch.Tenant, launch.UserId, name, this._clock.UtcNow);
			}
		}

		// The key a launch line gives its window, or null when it names no one or names a character that opted out of login screen
		// support: that login screen is not told apart, so it goes by "EVE" as one the route knows nothing of does
		private string LaunchKeyOf(LaunchIdentity identity)
		{
			if (identity.Kind == LaunchIdentityKind.Unknown)
			{
				return null;
			}

			return LoginSupportGate.LaunchKey(ThumbnailManager.CHARACTER_TITLE_PREFIX + identity.CharacterName, this._configuration.IsLoginSupportOn);
		}

		// The character of a title "EVE - Name", or null for the login screen's title and any other
		private static string CharacterOfTitle(string title)
		{
			if (string.IsNullOrEmpty(title) || !title.StartsWith(ThumbnailManager.CHARACTER_TITLE_PREFIX, StringComparison.Ordinal))
			{
				return null;
			}

			string name = title.Substring(ThumbnailManager.CHARACTER_TITLE_PREFIX.Length).Trim();
			return (name.Length > 0) ? name : null;
		}

		// What the route learned is written to the app settings file when it changed. A save that fails is tried again later
		private void SaveIdentityStore(LauncherIdentityStore store)
		{
			if (this._configurationStorage.AppSettingsSavePending)
			{
				// A save is to be tried again (RetryAppSettingsSave) and writes everything the store knows: nothing to add
				store.TakeChanged();
				return;
			}

			if (store.TakeChanged() && !this._configurationStorage.AppSettings.Save(synchronous: false))
			{
				this._identitySaveRetryAt = this._clock.UtcNow + ThumbnailManager.IDENTITY_SAVE_RETRY;
			}
		}
	}
}
