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
	sealed partial class ThumbnailManager : IThumbnailManager
	{
		#region Private constants
		private const int WINDOW_POSITION_THRESHOLD_LOW = -10_000;
		private const int WINDOW_POSITION_THRESHOLD_HIGH = 31_000;
		private const int WINDOW_SIZE_THRESHOLD = 10;
		private const int DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY = 2;
		private int ProcessorCount = Environment.ProcessorCount;

        private const string DEFAULT_CLIENT_TITLE = "EVE";
        #endregion

        #region Private fields
        private readonly IMediator _mediator;
        private readonly IProcessMonitor _processMonitor;
        private readonly IWindowManager _windowManager;
        private readonly IThumbnailConfiguration _configuration;
        private readonly IUiTimer _thumbnailUpdateTimer;
        private readonly IThumbnailViewFactory _thumbnailViewFactory;
        private readonly Dictionary<IntPtr, IThumbnailView> _thumbnailViews;
        private readonly Dictionary<string, Point> _clampedThumbnailLocations = new Dictionary<string, Point>();

        private (IntPtr Handle, string Title) _activeClient;
        // Clients whose layout a profile switch couldn't apply without activating them (ApplyAllClientLayouts): tracking
        // doesn't record them until their window matches the layout, or the layout is applied when EVE-O has one in front
        private readonly HashSet<string> _layoutsPending = new HashSet<string>(StringComparer.Ordinal);
        // How often a pending layout was shown on the client in front (ShowPlaced); given up after LAYOUT_SHOW_TRIES
        private readonly Dictionary<string, int> _layoutShowTries = new Dictionary<string, int>(StringComparer.Ordinal);
        private const int LAYOUT_SHOW_TRIES = 2;
        // The place a client was at when a profile switch posted it the move to its layout (ApplyClientLayoutInPlace): its
        // own thread carries the move out, so a busy client stays there for a while, and that place isn't recorded over
        // the layout. Once the window is anywhere else (the move landed, in part or not, or the player moved it) it is
        // recorded as usual; a window that never leaves it is not recorded, which keeps the layout as it is
        private readonly Dictionary<string, (int Left, int Top, int Right, int Bottom)> _layoutMoveFrom
            = new Dictionary<string, (int Left, int Top, int Right, int Bottom)>(StringComparer.Ordinal);
        // The client a pending layout may be shown on in this UpdateClientLayouts: the one just picked, and only when it
        // was up at the pick (no restore of it queued, so its thread carries the placement out within a frame, while it is
        // surely still in front)
        private IntPtr _layoutShowTarget = IntPtr.Zero;
        private IntPtr _externalApplication;

        private readonly object _locationChangeNotificationSyncRoot;
        private (IntPtr Handle, string Title, string ActiveClient, Point Location, int Delay) _enqueuedLocationChangeNotification;

        private bool _ignoreViewEvents;
        // The thumbnail with the hover effect (zoom, full opacity), IntPtr.Zero if none. While one has it, thumbnails are
        // not moved or resized, except the one of a client that just logged in
        private IntPtr _hoveredThumbnail;
		private bool _hideAllPreviews = false;

		// Turns the hotkeys off while GlobalDisable, CaretDisable or ContextualDisable is in force (see HotkeyHold)
		private readonly HotkeyHold _hotkeyHold;

		// When the refresh is forced: the previews take new DWM thumbnails (see ForcedRefreshSchedule)
		private readonly ForcedRefreshSchedule _forcedRefresh;
		// Each previewed window's look at the last refresh: one that came up from minimized or changed its size has its own
		// preview refreshed by force at the next one (see ClientLook)
		private readonly Dictionary<IntPtr, ClientLook> _clientLooks = new Dictionary<IntPtr, ClientLook>();
		private readonly HashSet<IntPtr> _refreshForcedFor = new HashSet<IntPtr>();
		private int _hideThumbnailsDelay;

        private List<HotkeyHandler> _cycleClientHotkeyHandlers = new List<HotkeyHandler>();

        // Cycle key waits for the user's own mouse release (see MouseReleaseGate)
        private readonly MouseReleaseGate _mouseReleaseGate;
        private bool _isWaitingForMouseRelease;
        private (DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) _waitPress;
        private int _waitPresses;
        private bool _waitCancelled;

        // The switch being made is for a mouse hotkey's press (HotkeyHandler.PressedByMouse when it began), and how Windows took
        // its SetForegroundWindow, as the cycle log's foreground_refused column writes it (see SwitchActiveClient): empty when
        // not refused, REFUSED_* otherwise
        private bool _mouseSwitch;
        private string _foregroundRefusal = "";
        private const string REFUSED = "1";
        private const string REFUSED_RESTORE = "refused_restore";
        private const string REFUSED_FALLBACK = "refused_fallback";
        private const string REFUSED_FALLBACK_FAILED = "refused_fallback_failed";
        private const string REFUSED_FALLBACK_LATE = "refused_fallback_late";
        // A mouse hotkey's cycle key is being acted on (CycleNextClientFor): SetActive's switch is its switch
        private bool _mousePress;
        // A switch that went on after a refusal (GoOnAfterRefusal): the client in front then (it keeps the foreground until the
        // restore posted for the client switched to is carried out), the client switched to, and when. Until that client is seen
        // in front, or REFUSED_FOLLOW_MS pass, the foreground on the client left isn't a switch the user made
        private IntPtr _refusedFront;
        private IntPtr _refusedTarget;
        private DateTime _refusedAt;
        private const int REFUSED_FOLLOW_MS = 500;
        // The clients that didn't carry out a minimize EVE-O waited for (in a refused mouse hotkey's switch, or one noted as a
        // late minimize that a switch has found), and when: a refused mouse hotkey's switch doesn't try a minimize on them for
        // HUNG_MS (each try holds the UI thread up to the minimize timeout)
        private readonly Dictionary<IntPtr, DateTime> _seenHung = new Dictionary<IntPtr, DateTime>();
        private const int HUNG_MS = 5000;
        // The client of the last switch whose activation the client hasn't carried out yet (a busy or hung client): the
        // foreground on another window meanwhile is not followed as a switch (see ActivationPending)
        private readonly ActivationPending _activationPending = new ActivationPending();

        // Priority boost for the client in front and the one the cycle key will switch to next (see PriorityBooster)
        private readonly IPriorityBooster _priorityBooster;
        // Per-window "no minimize / restore animation" on the clients for NoAnimationEve
        private readonly ClientTransitions _clientTransitions = new ClientTransitions();
        // Every registered cycle key (a group's forward or backward hotkeys, by the group's client order) and when each
        // was last used, and when each client was last picked by its own hotkey or thumbnail, for the clients the keys
        // would switch to next (see PredictNextClients)
        private readonly List<(Dictionary<string, int> Order, bool IsForwards)> _cycleKeys = new List<(Dictionary<string, int> Order, bool IsForwards)>();
        private readonly Dictionary<(Dictionary<string, int> Order, bool IsForwards), long> _cycleKeyLastUse = new Dictionary<(Dictionary<string, int> Order, bool IsForwards), long>();
        private readonly Dictionary<string, long> _clientPickLastUse = new Dictionary<string, long>();
        private long _keyUses;
        private readonly Dictionary<(IntPtr Handle, string Title), List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>> _predictionsCache = new Dictionary<(IntPtr Handle, string Title), List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>>();

        public int PredictionsComputationCount { get; private set; }

        internal void InvalidatePredictionsCache()
        {
            this._predictionsCache.Clear();
            this._stackSettled = null;
        }
        // Each cycle group by its client order, which is how its keys know it; and for the groups with KeepPlace on, the
        // member that was last in front of each (runtime only, see FindNextClient and NoteCycleGroupPlaces)
        private readonly Dictionary<Dictionary<string, int>, CycleGroupConfiguration> _cycleGroupsByOrder = new Dictionary<Dictionary<string, int>, CycleGroupConfiguration>();
        private readonly Dictionary<Dictionary<string, int>, (IntPtr Handle, string Title)> _cycleGroupPlaces = new Dictionary<Dictionary<string, int>, (IntPtr Handle, string Title)>();

        // Client stack kept in cycle order (see KeepStackOrder)
        private const int STACK_TIMER_MS = 25;
        private const int STACK_REPEAT_MS = 250;
        private readonly IUiTimer _stackTimer;
        // At most this many clients are prepared under the window on top of a stack (see KeepStackOrder): room for a
        // group's forward and backward client and two fleet commanders' clients
        private const int STACK_MAX_DEPTH = 4;
        private readonly List<IntPtr> _stackPendingSinks = new List<IntPtr>();
        private readonly Dictionary<IntPtr, (IntPtr Under, DateTime At)> _stackLastPrestack = new Dictionary<IntPtr, (IntPtr Under, DateTime At)>();
        private string _lastStackMove = "";
        // The predictions and the z-order look of the last KeepStackOrder tick that had nothing to move (see there)
        private (object Predictions, StackSnapshot Snapshot)? _stackSettled;
        // The previewed windows that are not EVE clients (another program's window in ExecutablesToPreview, such as a
        // browser), by their process name when found. The stack order moves nothing around them (see KeepStackOrder), and
        // EVE-O leaves the windows themselves as they are: no caption bar style, core affinity or window position (see
        // IsOtherProgramWindow)
        private readonly HashSet<IntPtr> _otherProgramWindows = new HashSet<IntPtr>();

        // The window-identity layer (see WindowIdentity): the name each window goes by, and which window holds which entry.
        // An EVE client goes by its title, as before. Another program's window goes by its entry, its program's name, its
        // title ("main window only (as before)") or gets no preview (see ResolveOtherWindow)
        private readonly WindowIdentity _identity = new WindowIdentity();
        // "Clients keep their character after logging off" as the windows' names were worked out with it (the profile's
        // setting is looked at once per refresh, see SyncKeepCharacters), and whether the restart record has been read
        private bool _keepCharacters;
        private bool _recordHandled;
        // Every window of another program that ProcessMonitor reports, with or without a preview (one without may match an
        // entry later), with what its name was worked out from
        private sealed class OtherWindow
        {
            public string Program;
            public string Title;
            public int ProcessId;
            // The window's AppUserModelID, and how often it was read while none was found (see ResolveOtherWindow)
            public string AppId;
            public int AppIdReads;
            public WindowName Name;
        }
        private readonly Dictionary<IntPtr, OtherWindow> _otherWindows = new Dictionary<IntPtr, OtherWindow>();
        // How often a window's AppUserModelID is read while none is found (it may be set a moment after the window appears)
        private const int APP_ID_READS = 5;
        // A name several windows share (a program's windows without an entry): the window that holds its own hotkey. One
        // key can be held by one window only, so it isn't asked for twice (see RegisterClientHotkey)
        private readonly Dictionary<string, IntPtr> _sharedHotkeyHolders = new Dictionary<string, IntPtr>(StringComparer.Ordinal);

        // Unminimize next in cycle (see UpdatePrewarm): with MinimizeInactiveClients, the client the cycle key will most
        // likely switch to next is restored without activation under the client in front, PREWARM_AFTER_HIT_MS after a
        // switch that landed on a client up and past its first frame, or PrewarmTiming.FIRST_FRAME_MS + PREWARM_SETTLE_MS
        // after a switch that had to restore the new client, so it takes EVE's first-frame-after-restore stall in the
        // background. One client ahead, or up to UnminimizeNextInCycleDepth along the cycle key's chain, one restore at a
        // time; one that stops being wanted ahead is minimized again after PREWARM_GRACE_MS
        private const int PREWARM_SETTLE_MS = PrewarmTiming.SETTLE_MS;
        private const int PREWARM_AFTER_HIT_MS = PrewarmTiming.AFTER_HIT_MS;
        private const int PREWARM_GRACE_MS = 1500;
        private const int PREWARM_CHECK_MS = 100;
        // A restore by the prewarm not seen carried out this long after it was posted: minimized again (see
        // CheckPrewarmedWindows); a minimize posted by the prewarm uses the same timeout for its transitions hold
        private const int PREWARM_TRANSITION_TIMEOUT_MS = PrewarmTransitionHold.TIMEOUT_MS;
        // Ctrl+click on the client in front: how long its minimize waits for the prewarm's clients to be minimized first
        private const int PREWARM_FRONT_MINIMIZE_WAIT_MS = 1000;
        private const int PREWARM_FRONT_MINIMIZE_POLL_MS = 20;
        // A switch noted at its start (key or thumbnail) is matched to the switch itself for this long
        private const int PREWARM_SWITCH_START_MS = 2000;
        // The prewarmed clients and the ones in their grace period (see PrewarmLedger)
        private readonly PrewarmLedger _prewarm;
        private DateTime _prewarmSwitchAt;
        private DateTime _prewarmNotBefore;
        private bool _prewarmFrontWasMinimized;
        // A hit on a client restored ahead still in its first frame: how much later than PREWARM_AFTER_HIT_MS the next
        // prewarm may start (see PrewarmTiming.EarliestPrewarm)
        private int _prewarmFrontStallMs;
        // The settle time the next prewarm waits (after the first-frame allowance, if any), for the log
        private int _prewarmSettleMs = PrewarmTiming.SETTLE_MS;
        private DateTime _prewarmNextCheck;
        private bool _prewarmAfterMinimizeAll;
        // Ctrl+click minimized the client in front: nothing is prewarmed until the next switch
        private bool _prewarmAfterFrontMinimize;
        private bool _prewarmRefreshRunning;
        // The last lazy minimize round waited for a switch's foreground handover (see MinimizeRequiredClients)
        private bool _prewarmLazyMinimizeDeferred;
        // A lazy minimize round that waited runs again shortly, on a one-shot timer of its own (see LazyMinimizeRetry)
        private readonly LazyMinimizeRetry _lazyMinimizeRetry = new LazyMinimizeRetry();
        private readonly IUiTimer _lazyMinimizeRetryTimer;
        // Minimized by the user or another program while prewarmed: not prewarmed again until the next switch
        private readonly HashSet<IntPtr> _prewarmDeclined = new HashSet<IntPtr>();
        // Skips already logged since the last switch (client and reason)
        private readonly HashSet<string> _prewarmSkipsLogged = new HashSet<string>();
        private readonly Dictionary<IntPtr, PrewarmTransitionHold> _prewarmTransitionHolds = new Dictionary<IntPtr, PrewarmTransitionHold>();
        // Minimizes posted by the prewarm, until seen carried out (see ResolvePendingReminimize)
        private readonly PrewarmReminimizes _prewarmReminimizes = new PrewarmReminimizes();
        // Switches and activations since a Ctrl+click on the client in front (see ThumbnailDeactivated)
        private readonly PrewarmFrontMinimize _prewarmFrontMinimize = new PrewarmFrontMinimize();
        // The client in front minimized and restored again without a switch (see ObservePrewarmFrontRestore)
        private PrewarmFrontRestore _prewarmFrontRestore;
        // After a Ctrl+click minimized the client in front: the foreground followed or handed on (see PrewarmFrontHandover),
        // and before it the foreground at UpdatePrewarm's looks (PrewarmFrontHandover.Seen)
        private readonly PrewarmFrontHandover _prewarmFrontHandover = new PrewarmFrontHandover();
        // A switch EVE-O is starting (key or thumbnail), noted before the new client is restored; Handle IntPtr.Zero if none
        private (IntPtr Handle, bool WasMinimized, string Via, DateTime At) _prewarmSwitchStart;
        // The foreground handover of the last switch (see PrewarmHandover)
        private readonly PrewarmHandover _prewarmHandover = new PrewarmHandover();
        // The foreground on a client the prewarm restored, without a switch to it (see PrewarmStealGuard)
        private readonly PrewarmStealGuard _prewarmSteal = new PrewarmStealGuard();
        // Minimizes EVE-O stopped waiting for, which a client may still carry out (see MinimizeWaiting, LateMinimizes)
        private readonly LateMinimizes _lateMinimizes = new LateMinimizes();
        // Minimizes EVE-O posted to a client without waiting (the lazy minimize's round, a superseded pick's), until seen
        // carried out: a busy client carries one out late (see RestoreBehindPendingMinimize)
        private readonly LateMinimizes _postedMinimizes = new LateMinimizes(LateMinimizes.POSTED_PENDING_MS);
        // After a hit, the next prewarm on a one-shot timer of its own, on the UI thread like the stack timer (see
        // PrewarmAfterHit)
        private readonly PrewarmAfterHit _prewarmAfterHit = new PrewarmAfterHit();
        private readonly IUiTimer _prewarmAfterHitTimer;
        // Bounded 25 ms re-check of prewarm restores in flight (see PrewarmRestoreTimerTick)
        private const int PREWARM_RESTORE_POLL_MS = 25;
        private readonly IUiTimer _prewarmRestoreTimer;
        // With more than one client ahead: one restore of the prewarm in flight at a time (see PrewarmStagger)
        private readonly PrewarmStagger _prewarmStagger = new PrewarmStagger();
        private static readonly Lazy<CsvLog> PrewarmLog = new Lazy<CsvLog>(() => new CsvLog("EVE-O-Preview-prewarm.csv", "time,client,action,reason,detail", "PrewarmLog"));

        // Hot-reload support (issue #94)
        private readonly IConfigurationStorage _configurationStorage;
        private readonly IPlatform _platform;
        private readonly IClock _clock;
        private readonly HashSet<string> _invalidAffinityLogged = new HashSet<string>();
		#endregion

		public ThumbnailManager(IMediator mediator, IThumbnailConfiguration configuration, IProcessMonitor processMonitor, IWindowManager windowManager, IThumbnailViewFactory factory, IConfigurationStorage configurationStorage, IPlatform platform)
        {
            this._mediator = mediator;
            this._processMonitor = processMonitor;
            this._windowManager = windowManager;
            this._configuration = configuration;
            this._thumbnailViewFactory = factory;

            // Hot-reload support (issue #94): capture the UI dispatcher now (ctor runs on the UI
            // thread) and react to external config edits by re-applying hotkeys.
            this._configurationStorage = configurationStorage;
            this._platform = platform;
            this._clock = platform.Clock;
            this._mouseReleaseGate = platform.MouseReleaseGate;
            this._priorityBooster = platform.PriorityBooster;
            this._configurationStorage.ConfigurationReloaded += this.OnConfigurationReloaded;

            try
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += this.OnDisplaySettingsChanged;
                // The framework's own hidden window gets WM_POWERBROADCAST and WM_WTSSESSION_CHANGE; nothing is registered here
                Microsoft.Win32.SystemEvents.PowerModeChanged += this.OnPowerModeChanged;
                Microsoft.Win32.SystemEvents.SessionSwitch += this.OnSessionSwitch;
            }
            catch (Exception)
            {
            }

            this._activeClient = (IntPtr.Zero, ThumbnailManager.DEFAULT_CLIENT_TITLE);
            this._prewarm = new PrewarmLedger(this.WritePrewarmLog);

            if (this._configuration.EveOPriorityHigh)
            {
                try
                {
                    this._platform.ProcessControl.SetCurrentProcessHighPriority();
                }
                catch (Exception)
                {
                    // Not critical
                }
            }

            this.EnableViewEvents();
            this._hoveredThumbnail = IntPtr.Zero;

            this._forcedRefresh = new ForcedRefreshSchedule(this._clock.Milliseconds);
            this._locationChangeNotificationSyncRoot = new object();
            this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);

            this._thumbnailViews = new Dictionary<IntPtr, IThumbnailView>();

            //  UI timer setup
            this._thumbnailUpdateTimer = this._platform.CreateTimer();
            this._thumbnailUpdateTimer.Tick += ThumbnailUpdateTimerTick;
            this._thumbnailUpdateTimer.Interval = new TimeSpan(0, 0, 0, 0, configuration.ThumbnailRefreshPeriod);

            this._stackTimer = this._platform.CreateTimer();
            this._stackTimer.Tick += (sender, e) =>
            {
                this.ObserveActivationPending();
                this.KeepStackOrder();
                this.UpdatePrewarm();
            };
            this._stackTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.STACK_TIMER_MS);

            this._prewarmAfterHitTimer = this._platform.CreateTimer();
            this._prewarmAfterHitTimer.Tick += (sender, e) => this.PrewarmAfterHitTick();

            this._prewarmRestoreTimer = this._platform.CreateTimer();
            this._prewarmRestoreTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.PREWARM_RESTORE_POLL_MS);
            this._prewarmRestoreTimer.Tick += (sender, e) => this.PrewarmRestoreTimerTick();

            this._hideThumbnailsDelay = this._configuration.HideThumbnailsDelay;

			// Set up before the hotkeys are registered, so they are held back from the start if they are off
			this._hotkeyHold = new HotkeyHold(processId => this._thumbnailViews.Values.FirstOrDefault(view => view.ProcessId == processId)?.Title, this._platform);
			this.ConfigureHotkeyHold();

			this._lazyMinimizeRetryTimer = this._platform.CreateTimer();
			this._lazyMinimizeRetryTimer.Tick += (sender, e) => this.LazyMinimizeRetryTick();

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			this.RegisterToggleHotkeysHotkey();

			this.RegisterConfiguredCycleHotkeys();
			this._platform.StartPipe(this.PipeMessageReceived);
		}

        // Raised on a pool thread by the pipe server. The handling looks up views, which the UI thread adds and removes, so it is posted there
        private void PipeMessageReceived(object sender, PipeEnvelope e)
		{
            this._platform.Post(() =>
            {
                try
                {
                    this._mediator.Publish(new ThumbnailPipeMessage(e.Type, e.Payload));
                }
                catch (Exception ex)
                {
                    CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"pipe message {e.Type}: {ex.Message}"));
                }
            });
		}

		public IThumbnailView GetClientByTitle(string title)
		{
			return _thumbnailViews.FirstOrDefault(x => x.Value.Title == title).Value;
		}

		public IThumbnailView GetClientByClientName(string clientName)
		{
			// By the window's own title, so a logged-off window that goes by its character gets no alerts meant for it
			return _thumbnailViews.FirstOrDefault(x => this.PipeNameOf(x.Value) == clientName).Value;
		}

		// The name an alert from EVE's pipe finds a window by: an EVE client's own title without "EVE - " (as ClientName is
		// worked out), another program's window's name
		private string PipeNameOf(IThumbnailView view)
		{
			return this.IsOtherProgramWindow(view) ? view.ClientName
				: (view.WindowTitle ?? "").Replace("EVE - ", "").Replace("EVE Frontier - ", "*");
		}

		public IThumbnailView GetClientByPointer(IntPtr ptr)
        {
            return _thumbnailViews.FirstOrDefault(x => x.Key == ptr).Value;
        }

		public IThumbnailView GetActiveClient()
		{
			return GetClientByPointer(this._activeClient.Handle);
		}
		public void SetActive(KeyValuePair<IntPtr, IThumbnailView> newClient)
		{
			System.Diagnostics.Debug.WriteLine($"SetActive {newClient.Value.Title}");

			this.GetActiveClient()?.ClearBorder();
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(newClient.Key, this._clock.UtcNow);
			this.NotePrewarmSwitchStart(newClient.Key, "key");

#if !LINUX
			var uncovered = this.UncoverAtKey(newClient.Key);
#endif

/*
#if LINUX
			this._windowManager.ActivateWindow(newClient.Key, newClient.Value.Title, true);
#else
			this._windowManager.ActivateWindow(newClient.Key, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
*/
			// Only this switch is the mouse hotkey's, not the follow of the client in front before it (see CycleNextClient)
			this._mouseSwitch = this._mousePress;
			try
			{
				this.SwitchActiveClient(newClient.Key, newClient.Value.Title);
			}
			finally
			{
				this._mouseSwitch = false;
			}
#if !LINUX
			if (!this._windowManager.LastForegroundRefused)
			{
				this.QueueSinksAfterSwitch(uncovered);
			}
#endif

            if (!this._windowManager.LastForegroundRefused)
            {
                newClient.Value.SetHighlight();
                newClient.Value.Refresh(true);
            }
            else
            {
                this.GetActiveClient()?.SetHighlight();
                this.GetActiveClient()?.Refresh(true);
            }
        }

#if !LINUX
		// At the key (a cycle key, a client's own hotkey or its thumbnail): the new client comes up without activation and
		// every client window over it sinks away right now, each moved by its own thread, so a click just after the key
		// lands on the new client even while that client is still busy. Usually KeepStackOrder has put it directly under
		// the window on top of its stack (the client being left, or the last client shown on another monitor), so only
		// that window and the clients prepared in between for other keys move; a client that wasn't prepared is uncovered
		// the same way, however deep it lies. A window of another application over it: nothing extra is moved and the
		// switch works as before. The new window is another program's (previewed, not an EVE client): it is raised, and
		// nothing over it sinks, now or once the switch has completed (see KeepStackOrder).
		// Sunk: nothing left over the new window to sink once the switch has completed
		private (IntPtr[] Above, bool Sunk) UncoverAtKey(IntPtr target)
		{
			IntPtr leaving = this._activeClient.Handle;
			if (!this._configuration.CycleKeepStackOrder || (target == leaving))
			{
				return (new IntPtr[0], false);
			}

			IntPtr[] above = this._windowManager.GetWindowsAbove(target);
			this._windowManager.RaiseNoActivate(target);
			if ((above.Length > 0) && this._otherProgramWindows.Contains(target) && above.All(w => this._thumbnailViews.ContainsKey(w)))
			{
				this._lastStackMove = "other";
				return (above, true);
			}
			bool sunk = false;
			if ((above.Length > 0) && above.All(w => this._thumbnailViews.ContainsKey(w))
				&& ((above[0] != leaving) || (this._windowManager.GetForegroundWindowHandle() == leaving)))
			{
				// The lowest first, the window on top last
				for (int i = above.Length - 1; i >= 0; i--)
				{
					this.SinkClient(above[i]);
				}
				sunk = true;
			}
			this._lastStackMove = sunk ? ((above.Length == 1) ? "sink" : "sink" + above.Length) : ((above.Length == 0) ? "top" : "skip");
			return (above, sunk);
		}

		// Clients still over the new one sink once the switch has completed (KeepStackOrder); the ones sunk already don't
		private void QueueSinksAfterSwitch((IntPtr[] Above, bool Sunk) uncovered)
		{
			foreach (IntPtr w in uncovered.Above.Where(w => this._thumbnailViews.ContainsKey(w)))
			{
				this._stackPendingSinks.Remove(w);
				if (!uncovered.Sunk)
				{
					this._stackPendingSinks.Add(w);
				}
			}
		}
#endif

		public void MinimizeAllClients()
		{
			this.MarkBackgroundMinimizeUsed();
			// The prewarm's clients first, so the client in front, once minimized, doesn't hand focus to one of them
			List<IntPtr> prewarmed = this.PrewarmBeforeMinimizeAll();
#if !LINUX
			// A restore of the prewarm to come: the others wait while it may still be queued, or until that client, seen up,
			// is minimized again
			List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome = this.PrewarmRestoresToCome();
			if (restoresToCome.Count > 0)
			{
				this.MinimizeAllAfterPrewarmRestores(prewarmed, restoresToCome);
				return;
			}
#endif
			var budget = new MinimizeBudget();
			foreach (IntPtr handle in prewarmed)
			{
				this.MinimizeWaiting(handle, false, "minimize_all", budget);
			}
			// The client in front goes first of the rest, and with the message's own bound, not what is left of the budget: a
			// minimize posted instead is carried out later, and the focus would not be handed on at this point. The prewarm's
			// clients stay before it (above): its minimize hands the focus on to the client below, and that must not be one of them
			IntPtr front = this._windowManager.GetForegroundWindowHandle();
			foreach (var x in _thumbnailViews.Reverse().OrderBy(v => (v.Key == front) ? 0 : 1).ToList())
			{
				// Another program's window (a browser) is left as it is (the prewarm's own clients are minimized again above)
				if (prewarmed.Contains(x.Key) || this._otherProgramWindows.Contains(x.Key))
				{
					continue;
				}
				// heavy's PR #26: a client minimized already is skipped (its minimize would wait for a busy client for nothing)
				if (this._windowManager.IsWindowMinimized(x.Value.Id))
				{
					continue;
				}
				this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front);
			}
			this.PrewarmAfterMinimizeAll();
		}
		public void ToggleHideAllPreviews()
		{
			_hideAllPreviews = !_hideAllPreviews;
			this._forcedRefresh.Request();
			RefreshThumbnails();
		}
		public void RefreshMinimizedClients()
		{
			// refresh then minimize all clients if not priority clients and it minimize all setting set
			if (this._configuration.MinimizeInactiveClients)
			{
				this.MarkBackgroundMinimizeUsed();
				IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();

				// The foreground window can be NULL in certain circumstances, such as when a window is losing activation.
				// It is safer to just skip this refresh round than to do something while the system state is undefined
				if (foregroundWindowHandle == IntPtr.Zero)
				{
					return;
				}

				// Nothing is prewarmed until the clients restored here are minimized again (see EndPrewarmRefresh); a client
				// prewarmed already is not minimized, so the refresh leaves it alone
				this._prewarmRefreshRunning = true;

				string foregroundWindowTitle = null;

				// Check if the foreground window handle is one of the known handles for client windows or their thumbnails
				bool isClientWindow = this.IsClientWindowActive(foregroundWindowHandle);
				bool isMainWindowActive = this.IsMainWindowActive(foregroundWindowHandle);

				if (foregroundWindowHandle == this._activeClient.Handle)
				{
					foregroundWindowTitle = this._activeClient.Title;
				}
				else if (this._thumbnailViews.TryGetValue(foregroundWindowHandle, out IThumbnailView foregroundView))
				{
					// This code will work only on Alt+Tab switch between clients
					foregroundWindowTitle = foregroundView.Title;
				}

                // Not another program's window (a browser): left as it is
                var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) && !this._otherProgramWindows.Contains(o.Key)
                    && _windowManager.IsWindowMinimized(o.Value.Id)).ToList();
				// A client still its thread's active window would take the foreground when restored (see PrewarmStealGuard): left
				// minimized, with the prewarm off too
				views = views.Where(entry => !this.PrewarmRefreshSkips(entry.Value)).ToList();
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					if (view.Id != foregroundWindowHandle && !view.IsPreventPreviews() )
					{
						this._windowManager.ShowWindowNoActivate(view.Id);
					}
				}
				//this._clock.Sleep(35);
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					if (view.Id != foregroundWindowHandle && !view.IsPreventPreviews())
					{
                        view.SetToMinimize(true);
					}
				}
			}

		}
		public void ShowAllClients()
		{
			this._prewarmSteal.Activated();
			foreach (var x in _thumbnailViews.Reverse())
			{
#if LINUX
			this._windowManager.ActivateWindow(x.Value.Id, x.Value.WindowTitle, true);
#else
				this._windowManager.ActivateWindow(x.Value.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
			}
		}

		// The title of the client the key went on from (after FollowForegroundAtKey)
		public string CycleNextClient(bool isForwards, Dictionary<string, int> cycleOrder)
		{
			// Remembered so the clients the cycle keys would switch to next can be prepared (see PredictNextClients)
			this._cycleKeyLastUse[(cycleOrder, isForwards)] = ++this._keyUses;
			this.InvalidatePredictionsCache();

			// A client the user brought to the front since EVE-O's last look: the key goes on from it
			this.FollowForegroundAtKey("key");
			string from = this._activeClient.Title;

			var next = this.FindNextClient(cycleOrder, isForwards, this._activeClient);
			if ((next == null) || (next.Value.Client.Key == this._activeClient.Handle))
			{
				this.WriteNoCycleTargetNote(cycleOrder, isForwards);
			}
			else
			{
				this._cycleExclusionNotice.Evaluate(this.GroupNameOf(cycleOrder), true, null);
			}

			if (next == null)
			{
				// unable to select anything !
				return from;
			}

			this.SetActive(next.Value.Client);
			if (next.Value.FromStart && !this._windowManager.LastForegroundRefused)
			{
				this._activeClient = (next.Value.Client.Key, next.Value.Client.Value.Title);
				this.NoteCycleGroupPlaces(this._activeClient);
				this.InvalidatePredictionsCache();
			}
			return from;
		}

        // A cycle key with nowhere to go (no client of its group is there but the one in front, or none at all) stays on
        // the client in front, which the cycle log's row shows as a "switched" with the same client as from and to and no
        // stack move: nothing sets it apart from a key that did not work. This note goes before that row (time,note,text: a row of the
        // kind the log has for errors, so the readers of the columns skip it) and counts the clients the key had to choose
        // from, with those left out of the cycle (Shift+click, kept in the profile) and those logged off apart
        private string GroupNameOf(Dictionary<string, int> cycleOrder)
        {
            return (cycleOrder != null) && this._cycleGroupsByOrder.TryGetValue(cycleOrder, out CycleGroupConfiguration configured) ? configured.Name : "";
        }

        private readonly CycleExclusionNotice _cycleExclusionNotice = new CycleExclusionNotice();

        private void WriteNoCycleTargetNote(Dictionary<string, int> cycleOrder, bool isForwards)
        {
            try
            {
                string group = this.GroupNameOf(cycleOrder);
                IntPtr front = this._activeClient.Handle;
                List<IThumbnailView> members = (cycleOrder == null) ? new List<IThumbnailView>()
                    : this._thumbnailViews.Values.Where(view => this.CycleKeyContains(cycleOrder, (view.Id, view.Title))).ToList();
                int others = members.Count(view => view.Id != front);
                int othersLeftOut = members.Count(view => (view.Id != front) && view.IsExcludedFromCycleGroup);
                int othersLoggedOff = members.Count(view => (view.Id != front) && !view.IsExcludedFromCycleGroup && view.IsLoggedOff);
                IThumbnailView frontView = this.GetActiveClient();
                string text = $"no other client to go to: group {group} {(isForwards ? "forward" : "backward")}, in front {this._activeClient.Title}"
                    + $" (member {(members.Any(view => view.Id == front) ? "yes" : "no")}, left out {((frontView?.IsExcludedFromCycleGroup ?? false) ? "yes" : "no")}),"
                    + $" clients {this._thumbnailViews.Count}, other members {others}, of them left out {othersLeftOut}, logged off {othersLoggedOff},"
                    + $" vanished {this._vanishedViews.Count}, keep place {(this._cycleGroupsByOrder.TryGetValue(cycleOrder ?? new Dictionary<string, int>(), out CycleGroupConfiguration keep) && keep.KeepPlace ? "on" : "off")}";
                CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",note," + CycleLog.Quote(text));

                // Open members left out of the cycle and nothing else to go to: the user is told once (see CycleExclusionNotice)
                if (this._cycleExclusionNotice.Evaluate(group, false, members.Where(view => view.IsExcludedFromCycleGroup).Select(view => view.Title)))
                {
                    _ = this._mediator.Publish(new CycleGroupAllExcluded(group));
                }
            }
            catch (Exception ex)
            {
                CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
            }
        }

        // KeepPlace: each group with it on remembers this client when it is one of its members; groups with it off
        // remember nothing (see FindNextClient). Called whenever the client in front changes: for the client left (so a
        // group whose setting was turned on while its member was in front has that place too), then the new one.
        private void NoteCycleGroupPlaces((IntPtr Handle, string Title) client)
        {
            this.InvalidatePredictionsCache();
            // By the window's title now (see FindNextClient): it may have logged in since it came to the front
            if (this._thumbnailViews.TryGetValue(client.Handle, out IThumbnailView current))
            {
                client = (client.Handle, current.Title);
            }

            foreach (var group in this._cycleGroupsByOrder)
            {
                if (!group.Value.KeepPlace)
                {
                    this._cycleGroupPlaces.Remove(group.Key);
                }
                else if (this.CycleKeyContains(group.Key, client))
                {
                    this._cycleGroupPlaces[group.Key] = client;
                }
            }
        }

        // Registers forward/back hotkeys for every configured cycle group, plus minimize-all.
        private void RegisterConfiguredCycleHotkeys()
        {
            this._cycleGroupsByOrder.Clear();
            this.InvalidatePredictionsCache();
            if (this._configuration.CycleGroups != null)
            {
                foreach (CycleGroupConfiguration group in this._configuration.CycleGroups)
                {
                    if ((group.ClientsOrder != null) && !this._cycleGroupsByOrder.ContainsKey(group.ClientsOrder))
                    {
                        this._cycleGroupsByOrder.Add(group.ClientsOrder, group);
                    }

                    RegisterCycleClientHotkey(group.ForwardHotkeys?.Select(x => this._configuration.StringToKey(x)), true, group.ClientsOrder, group.Name);
                    RegisterCycleClientHotkey(group.BackwardHotkeys?.Select(x => this._configuration.StringToKey(x)), false, group.ClientsOrder, group.Name);
                }
            }

            // Places of groups that are gone (a profile switch, a removed group) or have KeepPlace off are forgotten
            foreach (Dictionary<string, int> order in this._cycleGroupPlaces.Keys.ToList())
            {
                if (!this._cycleGroupsByOrder.TryGetValue(order, out CycleGroupConfiguration group) || !group.KeepPlace)
                {
                    this._cycleGroupPlaces.Remove(order);
                }
            }

            RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
        }

        public void RegisterCycleClientHotkey(IEnumerable<Keys> keys, bool isForwards, Dictionary<string, int> cycleOrder, string groupName = null)
        {
            if (keys == null)
            {
                return;
            }

            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    continue;
                }

                var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Name = $"cycle group {groupName ?? "default"} {(isForwards ? "forward" : "backward")}" };
                newHandler.Pressed += (object s, HandledEventArgs e) =>
                {
                    this.CycleAfterMouseRelease(isForwards, cycleOrder);
                    e.Handled = true;
                };

                bool registered = newHandler.Register();
                if (registered)
                {
                    this._cycleClientHotkeyHandlers.Add(newHandler);

                    // A key in use: the client it would switch to is prepared too (see PredictNextClients)
                    if ((cycleOrder != null) && !this._cycleKeys.Contains((cycleOrder, isForwards)))
                    {
                        this._cycleKeys.Add((cycleOrder, isForwards));
                    }
                }
                else
                {
                    string keyName = this._configuration?.KeyToString(hotkey) ?? hotkey.ToString();
                    CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register cycle hotkey {keyName} for group {groupName}"));
                    newHandler.Dispose();
                }
            }
        }

        // Cycle key: switch right away, unless a mouse click on the current client is still in progress
        // (button down, or released less than the settle time ago). Then the switch waits for the user's
        // own release, so the click lands before the client loses focus. One switch per wait: further cycle
        // presses during the wait are dropped (a "did it register?" re-press would otherwise skip a client),
        // and a client picked by its own hotkey or thumbnail cancels the waiting switch (see ThumbnailActivated).
        // Everything runs on the UI thread.
        private async void CycleAfterMouseRelease(bool isForwards, Dictionary<string, int> cycleOrder)
        {
            // Read before the first await: a mouse hotkey's press is acted on in this call, and the switch comes later
            bool byMouse = HotkeyHandler.PressedByMouse;

            // A new key: the prewarm after the last hit waits for this key's switch, which arms it again if it is a hit
            this.CancelPrewarmAfterHit();

            if (!this._configuration.CycleWaitForMouseRelease)
            {
                this.CycleNextClientFor(byMouse, isForwards, cycleOrder);
                return;
            }

            var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
            if (this._isWaitingForMouseRelease)
            {
                this._waitPresses++;
                ThumbnailManager.WriteCycleLog(press, null, "", this._waitPresses, this._activeClient.Title, "", "", "", "dropped");
                return;
            }

            this._isWaitingForMouseRelease = true;
            this._waitPress = press;
            this._waitPresses = 1;
            this._waitCancelled = false;
            try
            {
                bool timedOut = await this._mouseReleaseGate.WaitUntilSafeAsync(this._configuration.CycleMouseReleaseSettleMs, this._configuration.CycleMouseReleaseMaxWaitMs);
                if (this._waitCancelled)
                {
                    return;
                }

                DateTime switchTime = this._clock.Now;

                this._windowManager.LastForegroundRefused = false;
                this._lastStackMove = "";
                string from = this.CycleNextClientFor(byMouse, isForwards, cycleOrder);

                // Logged only: Windows could refuse a late SetForegroundWindow (foreground lock); not seen in 2,779 switches
                // with keys, and a mouse hotkey's press gets no foreground right (see SwitchActiveClient)
                bool refused = this._windowManager.LastForegroundRefused;
                string foreground = (this._foregroundRefusal.Length > 0) ? this._foregroundRefusal : (refused ? ThumbnailManager.REFUSED : "0");

                ThumbnailManager.WriteCycleLog(press, switchTime, timedOut ? "1" : "0", this._waitPresses,
                    from, this._activeClient.Title, foreground, this._lastStackMove, "switched");
            }
            catch (Exception ex)
            {
                CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
            }
            finally
            {
                this._isWaitingForMouseRelease = false;
            }
        }

        // CycleNextClient for a key's press, or for a mouse hotkey's (byMouse, see SwitchActiveClient)
        private string CycleNextClientFor(bool byMouse, bool isForwards, Dictionary<string, int> cycleOrder)
        {
            this._foregroundRefusal = "";
            this._mousePress = byMouse;
            try
            {
                return this.CycleNextClient(isForwards, cycleOrder);
            }
            finally
            {
                this._mousePress = false;
            }
        }

        // A client picked by its own hotkey or thumbnail wins over a cycle press still waiting for the mouse release
        private void CancelWaitingCycle(string pickedClient)
        {
            if (!this._isWaitingForMouseRelease || this._waitCancelled)
            {
                return;
            }

            this._waitCancelled = true;
            ThumbnailManager.WriteCycleLog(this._waitPress, this._clock.Now, "", this._waitPresses, this._activeClient.Title, pickedClient, "", "", "cancelled");
        }

        // One line per cycle press. outcome: switched; dropped (a press was already waiting); cancelled (switch_time is
        // when a client was picked by hotkey or thumbnail, to is that client). Also one line per client picked by its own
        // hotkey or thumbnail: outcome picked (see ThumbnailActivated)
        private static void WriteCycleLog((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) press, DateTime? switchTime, string timedOut,
            int presses, string from, string to, string refused, string stack, string outcome)
        {
            CycleLog.Write(string.Join(",",
                press.KeyTime.ToString("HH:mm:ss.fff"), switchTime?.ToString("HH:mm:ss.fff") ?? "",
                press.DownAtKey ? "1" : "0", Math.Min(press.SinceReleaseAtKey, 99_999).ToString(),
                switchTime.HasValue ? ((int)(switchTime.Value - press.KeyTime).TotalMilliseconds).ToString() : "", timedOut, presses.ToString(),
                CycleLog.Quote(from), CycleLog.Quote(to), refused, stack, outcome));
        }

        public void RegisterMinimizeAllClientsHotkey(IEnumerable<Keys> keys)
        {
            if (keys == null)
            {
                return;
            }

            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    continue;
                }

                var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Name = "minimize all" };
                newHandler.Pressed += (object s, HandledEventArgs e) =>
                {
                    this.MinimizeAllClients();
                    e.Handled = true;
                };

                newHandler.Register();
                this._cycleClientHotkeyHandlers.Add(newHandler);
            }
        }

		public void RegisterRefreshMinimizedClientsHotkey(IEnumerable<Keys> keys)
		{
			if (keys == null)
			{
				return;
			}

			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Name = "refresh minimized" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this.RefreshMinimizedClients();
					e.Handled = true;
				};

				newHandler.Register();
				this._cycleClientHotkeyHandlers.Add(newHandler);
			}
		}
		public void RegisterToggleHideAllPreviewsHotkey(IEnumerable<Keys> keys)
		{
			if (keys == null)
			{
				return;
			}

			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Name = "hide all previews" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this.ToggleHideAllPreviews();
					e.Handled = true;
				};

				newHandler.Register();
				this._cycleClientHotkeyHandlers.Add(newHandler);
			}
		}

		// Applies the profile to the hotkey hold: the CaretDisable and ContextualDisable settings, and whether a
		// toggle-hotkeys hotkey exists
		private void ConfigureHotkeyHold()
		{
			bool hasGlobalToggle = (this._configuration.ToggleHotkeysHotkeys ?? new List<string>()).Any(x => this._configuration.StringToKey(x) != Keys.None);
			this._hotkeyHold.Configure(this._configuration.CaretDisable, this._configuration.ContextualDisable, hasGlobalToggle);
		}

		// The toggle-hotkeys hotkey: turns GlobalDisable on and off (see HotkeyHold)
		private void RegisterToggleHotkeysHotkey()
		{
			foreach (Keys hotkey in (this._configuration.ToggleHotkeysHotkeys ?? new List<string>()).Select(x => this._configuration.StringToKey(x)))
			{
				if (hotkey == Keys.None)
				{
					continue;
				}

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Toggles = HotkeyDisableMode.GlobalDisable, Name = "toggle hotkeys" };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this._hotkeyHold.ToggleGlobal();
					e.Handled = true;
				};

				newHandler.Register();
				this._cycleClientHotkeyHandlers.Add(newHandler);
			}
		}

		// Hot-reload reaction (issue #94). Fires on the UI thread as the storage applies the
		// reload; the hotkeys are registered anew after it.
		private void OnConfigurationReloaded()
        {
            this._platform.Post(new Action(() =>
            {
                this.CancelPrewarmAfterHit();
                this.CancelLazyMinimizeRetry();
                this.RefreshOtherPrograms();
                this.RefreshHotkeys();
                this.UpdatePriorityBoost();
                this.ReclampAllThumbnailLocations();
            }));
        }

		// Re-applies all hotkeys from the current (possibly reloaded) configuration.
		public void RefreshHotkeys()
		{
			// Tear down existing cycle / minimize-all hotkeys.
			foreach (HotkeyHandler handler in this._cycleClientHotkeyHandlers)
			{
				try
				{
					handler.Unregister();
					handler.Dispose();
				}
				catch { }
			}
			this._cycleClientHotkeyHandlers.Clear();
			this._cycleKeys.Clear();
			this.InvalidatePredictionsCache();

			// Every client's own hotkey is let go too, before any hotkey is registered again. A key that moves between
			// clients, or from a client to a cycle group, would otherwise still be held by its old owner when the new one
			// asks for it, and Windows refuses it. Registered one client at a time, a switch back from a profile that gave
			// F14 to T3 left T1's F14 refused while T3 still held it, and T3 then let it go: dead until the next reload
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				try
				{
					view.UnregisterHotkey();
				}
				catch { }
			}

			this.ConfigureHotkeyHold();

			this.RegisterToggleHotkeysHotkey();

			// Re-register cycle / minimize-all hotkeys; while hotkeys are off they are held back (see HotkeyHold)
			this.RegisterConfiguredCycleHotkeys();

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));

			// Re-apply per-client hotkeys to existing thumbnails (all let go above); a name several windows share on one of
			// them (see RegisterClientHotkey)
			this._sharedHotkeyHolders.Clear();
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				this.RegisterClientHotkey(view);
			}
		}

		public void Start()
        {
            this._thumbnailUpdateTimer.Start();
            this._stackTimer.Start();
            this._hotkeyHold.Start();
            this.WriteExclusionStart();

            this.RefreshThumbnails();
        }

        public void Stop()
        {
            this._thumbnailUpdateTimer.Stop();
            this._stackTimer.Stop();
            this.CancelPrewarmAfterHit();
            this.CancelLazyMinimizeRetry();
            this._prewarmRestoreTimer.Stop();
            this._prewarmFrontHandover.Clear();
            this._hotkeyHold.Stop();
            this.EndLaunchRoute();

            try
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= this.OnDisplaySettingsChanged;
                Microsoft.Win32.SystemEvents.PowerModeChanged -= this.OnPowerModeChanged;
                Microsoft.Win32.SystemEvents.SessionSwitch -= this.OnSessionSwitch;
            }
            catch (Exception)
            {
            }

            if (!this._prewarm.IsEmpty)
            {
                this.DropPrewarm("stopped", this._configuration.MinimizeInactiveClients);
            }
        }

        private void ThumbnailUpdateTimerTick(object sender, EventArgs e)
        {
            this.UpdateThumbnailsList();
            this.UpdateClientTransitions();
            this.RefreshThumbnails();
            // The marked clients, whatever UseLazyMinimize says: with it off only the refresh-minimized hotkey marks clients
            // (a switch minimizes the client it leaves at once), and they are minimized again here as with it on
            this.MinimizeRequiredClients();
            this.EndPrewarmRefresh();
        }

        // retry: the round the lazy minimize's retry runs (see LazyMinimizeRetry), not a thumbnail refresh's
        private void MinimizeRequiredClients(bool retry = false)
        {
			IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();
			// Unminimize next in cycle: not while the last switch's foreground handover is going on (see PrewarmHandover).
			// Nor while no window is in front: the last switch's foreground is still on its way (a busy client takes its
			// activation late), and a client minimized now can be activated by Windows for a moment as it goes (r028: the
			// client just left, 0.3 ms before its own minimize). The clients stay marked and are minimized on a later round:
			// with Use Lazy Minimize on, a retry shortly after (see LazyMinimizeRetry), else the next refresh
			this._prewarmLazyMinimizeDeferred = (this.PrewarmEnabled && this._prewarmHandover.InProgress(foregroundWindowHandle, this._activeClient.Handle, this._clock.UtcNow))
				|| (foregroundWindowHandle == IntPtr.Zero);
			if (this._prewarmLazyMinimizeDeferred)
			{
				this.RetryLazyMinimize(retry);
				return;
			}
			this.CancelLazyMinimizeRetry();
			var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) && !this._otherProgramWindows.Contains(o.Key));
			foreach (var entry in views)
			{
				IThumbnailView view = entry.Value;
                if (view == null) continue;
                if (!view.IsMinimizeIfRequired()) continue;
                if (this.IsKeptByPrewarm(view.Id))
                {
                    // Prewarmed, or in its grace period: minimized again by the prewarm itself, if at all
                    view.SetToMinimize(false);
                    continue;
                }
				bool wasMinimized = this._windowManager.IsWindowMinimized(view.Id);
				this._windowManager.MinimizeWindowNoActivate(view.Id, this._configuration.EffectiveWindowsAnimationStyle);
                this._postedMinimizes.Sent(view.Id, this._clock.UtcNow, wasMinimized);
                view.SetToMinimize(false);
                if (retry)
                {
                    DateTime now = this._clock.UtcNow;
                    this.WritePrewarmLog(view.Title, "minimize", "lazy retry",
                        "since_wait_ms=" + this._lazyMinimizeRetry.SinceFirstWaitMs(now) + " tries=" + this._lazyMinimizeRetry.Tries);
                }
			}
		}

        // A lazy minimize round waited (retry: the retry's own round): run again RETRY_MS later while a client is marked,
        // with Use Lazy Minimize on (see LazyMinimizeRetry). With it off, the next refresh as before
        private void RetryLazyMinimize(bool retry)
        {
            if (!this._configuration.UseLazyMinimize || !this._thumbnailViews.Values.Any(view => (view != null) && view.IsMinimizeIfRequired()))
            {
                this.CancelLazyMinimizeRetry();
                return;
            }

            if (this._lazyMinimizeRetry.Waited(this._clock.UtcNow, retry).HasValue)
            {
                this.StartLazyMinimizeRetryTimer();
            }
        }

        private void StartLazyMinimizeRetryTimer()
        {
            this._lazyMinimizeRetryTimer.Stop();
            int waitMs = this._lazyMinimizeRetry.WaitMs(this._clock.UtcNow);
            if (waitMs > 0)
            {
                this._lazyMinimizeRetryTimer.Interval = TimeSpan.FromMilliseconds(waitMs);
                this._lazyMinimizeRetryTimer.Start();
            }
        }

        // No retry: a round ran, a profile switch, EVE-O stopping
        private void CancelLazyMinimizeRetry()
        {
            if (this._lazyMinimizeRetry.Armed || this._lazyMinimizeRetryTimer.IsEnabled)
            {
                this._lazyMinimizeRetry.Cancel();
                this._lazyMinimizeRetryTimer.Stop();
            }
        }

        // The retry's one-shot timer: the lazy minimize's round, run now (on the UI thread, as the refresh's), and the end
        // of a refresh-minimized round once its clients are minimized again (see EndPrewarmRefresh)
        private void LazyMinimizeRetryTick()
        {
            this._lazyMinimizeRetryTimer.Stop();
            switch (this._lazyMinimizeRetry.Fire(this._clock.UtcNow))
            {
                case LazyMinimizeRetry.Tick.Early:
                    // The system timer fired before the due time: never earlier than that
                    this.StartLazyMinimizeRetryTimer();
                    break;
                case LazyMinimizeRetry.Tick.Due:
                    this.MinimizeRequiredClients(true);
                    this.EndPrewarmRefresh();
                    break;
            }
        }

        // The minimize EVE-O waits for (Ctrl+click, Minimize all, the switch's with lazy minimize off): the minimize message,
        // waited for WindowManager.MINIMIZE_TIMEOUT_MS at most, so a busy or hung client no longer blocks EVE-O (and, with
        // NoAnimationGlobal, Windows' animation setting) for as long as it doesn't respond. false: not carried out by then;
        // the client may carry it out once it reads its queue: logged (via: ctrl_click, switch, minimize_all), and a switch
        // back to it queues a restore behind it (see LateMinimizes). The clients of one Minimize all share a budget
        // (MinimizeBudget): each wait is bounded by what is left of it, and once it is spent the rest get the posted minimize
        // (ShowWindowAsync, no wait) and are recorded as late the same way (budget=1), so four hung clients hold EVE-O up for
        // about 1 s, not 4
        // ownBound: the client in front of a Minimize all, always sent the message with the normal bound
        // (MINIMIZE_TIMEOUT_MS) and never posted instead: its wait still counts against the budget, so the rest of the
        // clients are posted sooner after it
        private bool MinimizeWaiting(IntPtr handle, bool enableAnimation, string via, MinimizeBudget budget = null, bool ownBound = false)
        {
            DateTime start = this._clock.UtcNow;
            bool posted = (budget != null) && !ownBound && budget.IsSpent;
            if (posted)
            {
                this._windowManager.MinimizeWindowNoActivate(handle, this._configuration.EffectiveWindowsAnimationStyle);
            }
            else
            {
                bool carriedOut = ((budget == null) || ownBound)
                    ? this._windowManager.MinimizeWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, enableAnimation)
                    : this._windowManager.MinimizeWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, enableAnimation, (uint)budget.RemainingMs);
                if (budget != null)
                {
                    budget.Spend((int)(this._clock.UtcNow - start).TotalMilliseconds);
                }
                if (carriedOut)
                {
                    return true;
                }
            }

            DateTime now = this._clock.UtcNow;
            this._lateMinimizes.Sent(handle, now);
            this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "", "minimize", "late",
                "via=" + via + " waited_ms=" + (int)(now - start).TotalMilliseconds + (posted ? " budget=1" : ""));
            return false;
        }

        // Before EVE-O activates a client (or follows a switch to it): a minimize of it EVE-O stopped waiting for (see
        // LateMinimizes), or posted without waiting (the lazy minimize's, see _postedMinimizes), may still be queued: a busy
        // client carries it out when it next reads its queue. While the client is up, the activation would post no restore,
        // and that minimize, carried out later, would leave it minimized in front: a restore is queued behind it (the one a
        // switch posts, as for a minimize of the prewarm not seen carried out). Minimized already, the activation's own
        // restore covers it
        private void RestoreBehindPendingMinimize(IntPtr handle, string via)
        {
            DateTime now = this._clock.UtcNow;
            bool late = (this._lateMinimizes.Count > 0) && this._lateMinimizes.TakePending(handle, now);
            if (late)
            {
                // A client that doesn't read its queue: a refused mouse hotkey's switch doesn't wait on a minimize for it
                if (this._seenHung.Count > 64)
                {
                    this._seenHung.Clear();
                }
                this._seenHung[handle] = now;
            }
            bool posted = (this._postedMinimizes.Count > 0) && this._postedMinimizes.TakePending(handle, now);
            if (!(late || posted) || this._windowManager.IsWindowMinimized(handle))
            {
                return;
            }

            this._windowManager.RestoreWindowAsync(handle);
            this.WritePrewarmLog(this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.Title : "", "restore", late ? "minimize late" : "minimize pending", "via=" + via);
        }

private async void UpdateThumbnailsList()
        {
            this._processMonitor.GetUpdatedProcesses(out ICollection<IProcessInfo> addedProcesses, out ICollection<IProcessInfo> updatedProcesses, out ICollection<IProcessInfo> removedProcesses);

            List<string> viewsAdded = new List<string>();
            List<string> viewsRemoved = new List<string>();
            // The names with a row in the settings window now: the rows change by the net change (see PublishRowChanges)
            HashSet<string> listedBefore = this.ListedNames();
            // Programs whose entry a window let go of this round (closed, or no longer matching): their other windows may
            // take it now
            HashSet<string> freedPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            this.SyncKeepCharacters(viewsAdded, viewsRemoved);
            this.SyncLaunchRoute(viewsAdded, viewsRemoved);
            bool firstPass = !this._recordHandled;
            this.HandleRestartRecord();
            // Vanished windows whose grace is over count as closed, before a window with the same handle is looked at
            this.ExpireVanished(viewsRemoved);

            // The windows that closed in this pass: a new window of the same process replaces one (see AddEveClient)
            HashSet<IntPtr> closedHandles = new HashSet<IntPtr>(removedProcesses.Select(closed => closed.Handle));

            foreach (IProcessInfo process in addedProcesses)
            {
                if (!process.IsEveClient)
                {
                    this.AddOtherProgramWindow(process, viewsAdded, viewsRemoved);
                    continue;
                }

                // A window that vanished a moment ago (see VanishGrace) and is back goes on as it was
                if (this.TryResumeVanished(process, viewsAdded, viewsRemoved))
                {
                    continue;
                }

                // An EVE client goes by its title, or by its last character after a log-off (see WindowIdentity.ResolveEve)
                this.AddEveClient(process, closedHandles, viewsAdded, viewsRemoved);
            }

            // A vanished window whose process exited is closed now, not after its grace
            this.FreeVanishedWithoutProcess(viewsRemoved);

            if (firstPass)
            {
                // The windows EVE-O started with are all found now: what the restart record holds of others is dropped
                this._identity.EndRecordOffer();
            }

            foreach (IProcessInfo process in updatedProcesses)
            {
                bool knownAsOther = this._otherWindows.TryGetValue(process.Handle, out OtherWindow other);
                // The same window: known as an EVE client and still one, or known as another program's window of this very
                // process
                bool sameWindow = knownAsOther ? (!process.IsEveClient && (other.ProcessId == process.Id)) : process.IsEveClient;
                if (sameWindow && !knownAsOther && (process.Id != 0)
                    && this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView known) && (known.ProcessId != 0) && (known.ProcessId != process.Id))
                {
                    // Windows gave the handle of a client that closed to a client of another process within one refresh (the
                    // title may be the same, e.g. two login screens): a new window, that keeps nothing of the old one
                    sameWindow = false;
                }

                if (knownAsOther && sameWindow)
                {
                    other.Title = process.Title;
                    this.UpdateOtherProgramWindow(process.Handle, other, viewsAdded, viewsRemoved, freedPrograms);
                    continue;
                }

                if (!sameWindow)
                {
                    // Windows gave the handle of a window that closed to a new window of the other kind, or of another
                    // program, within one refresh: the old one is gone, and the new one comes as new, so an EVE client never
                    // takes another program's path, nor the other way round, and a window never takes another program's
                    // entries
                    if (knownAsOther)
                    {
                        this._otherWindows.Remove(process.Handle);
                        string freed = this._identity.Forget(process.Handle.ToInt64());
                        if (freed != null)
                        {
                            freedPrograms.Add(freed);
                        }
                    }

                    if (this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView previous))
                    {
                        this.RemoveClientView(previous, viewsRemoved);
                    }

                    if (process.IsEveClient)
                    {
                        this.AddEveClient(process, closedHandles, viewsAdded, viewsRemoved);
                    }
                    else
                    {
                        this.AddOtherProgramWindow(process, viewsAdded, viewsRemoved);
                    }
                    continue;
                }

                this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view);

                if (view == null)
                {
                    // Something went terribly wrong
                    continue;
                }

                if (process.Title != view.WindowTitle) // update thumbnail title
                {
                    // A log-in or a rename is a new name for the window; a log-off keeps its character's (WindowIdentity.ResolveEve)
                    WindowName name = this._identity.ResolveEve(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
                    if (process.Id != 0)
                    {
                        // The registry knows this process now (it takes a window of another process as a new one)
                        view.ProcessId = process.Id;
                    }

                    this.OnEveTitle(process.Handle, process.Title);

                    this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
                    this.ApplyEveName(view, name, process.Title, viewsAdded, viewsRemoved);
                }
			}

            foreach (IProcessInfo process in removedProcesses)
            {
                // An EVE client window whose process still runs waits for a moment instead (see VanishGrace)
                if (this.TryEnterVanishGrace(process))
                {
                    continue;
                }

                if (this._otherWindows.Remove(process.Handle))
                {
                    string freed = this._identity.Forget(process.Handle.ToInt64());
                    if (freed != null)
                    {
                        freedPrograms.Add(freed);
                    }

                    if (!this._thumbnailViews.ContainsKey(process.Handle))
                    {
                        // It had no preview (no entry matched it)
                        continue;
                    }
                }

                if (!this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view))
                {
                    // Gone already: a new window of its process took its place in this pass (see AddEveClient)
                    continue;
                }

                this.RemoveClientView(view, viewsRemoved);
            }

            // An entry let go: the next matching window of its program, not bound yet, takes it
            foreach (string program in freedPrograms)
            {
                this.UpdateOtherProgramWindows(program, true, viewsAdded, viewsRemoved);
            }

            // Clients logged in, renamed or closed: the next client in the cycle may have changed
            if ((addedProcesses.Count > 0) || (updatedProcesses.Count > 0) || (removedProcesses.Count > 0))
            {
                this.UpdatePriorityBoost();
            }

            // The launch lines of the clients that wait for theirs are looked for (the setting "Tell login screens apart by the
            // EVE launcher's log"; nothing happens with it off)
            this.TickLaunchRoute(viewsAdded, viewsRemoved);

            // A window's character changed, or a window that had one closed: the restart record is written (not for a log-off)
            if (this._identity.TakeRecordChanged() && !this._configurationStorage.SaveClientRecord(this._identity.Record()))
            {
                // Not written (a locked or read-only folder): it is still to be written, at the next refresh
                this._identity.KeepRecordChanged();
            }

            await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
        }

        // The profile's "Clients keep their character after logging off", looked at once per refresh. A change names every
        // EVE client again: on, each goes by the character its title shows (a window at the login screen has none yet and
        // goes by "EVE"); off, every binding goes and each window goes by its title, as before
        private void SyncKeepCharacters(List<string> viewsAdded, List<string> viewsRemoved)
        {
            bool keep = this._configuration.KeepCharacterAfterLogOff;
            if (keep == this._keepCharacters)
            {
                return;
            }

            this._keepCharacters = keep;
            this.InvalidatePredictionsCache();
            // The vanished windows were kept as the setting had them
            this.FreeAllVanished("a setting changed", viewsRemoved);
            if (!keep)
            {
                this._identity.ForgetAllEve();
            }

            foreach (IThumbnailView view in this._thumbnailViews.Values.Where(view => !this.IsOtherProgramWindow(view)).ToList())
            {
                WindowName name = this._identity.ResolveEve(view.Id.ToInt64(), view.ProcessId, view.WindowTitle, keep, out IReadOnlyList<long> released, this.StartTicksFor(view.ProcessId));
                this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
                this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
            }
        }

        // At EVE-O's start the restart record is offered to the windows found in the first pass (rule R8); with the setting
        // off it is not used, and a record left from an earlier session is emptied, so it can't come back stale later
        private void HandleRestartRecord()
        {
            if (this._recordHandled)
            {
                return;
            }

            this._recordHandled = true;
            IReadOnlyList<ClientRecordEntry> record = this._configurationStorage.LoadClientRecord();
            if (this._keepCharacters)
            {
                this._identity.OfferRecord(record);
            }
            else if ((record != null) && (record.Count > 0))
            {
                this._configurationStorage.SaveClientRecord(new List<ClientRecordEntry>());
            }
        }

        // A new EVE client window, named as WindowIdentity.ResolveEve says
        // The windows that gave the character up (rule R4) go by "EVE" again, and a window of the same process that closed in
        // this very pass (EVE replaced its main window, rule R6) loses its preview, before the new window takes its name: a
        // hotkey is held by one preview at a time, and the old holder would refuse it to the new one
        private void AddEveClient(IProcessInfo process, ICollection<IntPtr> closedHandles, List<string> viewsAdded, List<string> viewsRemoved)
        {
            WindowName name = this._identity.ResolveEve(process.Handle.ToInt64(), process.Id, process.Title, this._keepCharacters, out IReadOnlyList<long> released, this.StartTicksFor(process.Id));
            this.OnEveTitle(process.Handle, process.Title);
            this.RenameReleasedClients(released, viewsAdded, viewsRemoved);
            if (process.Id != 0)
            {
                List<IThumbnailView> replaced = this._thumbnailViews.Values
                    .Where(view => (view.Id != process.Handle) && (view.ProcessId == process.Id) && closedHandles.Contains(view.Id) && !this.IsOtherProgramWindow(view))
                    .ToList();
                foreach (IThumbnailView view in replaced)
                {
                    this.RemoveClientView(view, viewsRemoved);
                }

                // A vanished window of this process (see VanishGrace) is replaced the same way, though it did not close in
                // this pass
                foreach (VanishedWindow gone in this._vanishGrace.TakeOfProcess(process.Id, process.Handle.ToInt64()))
                {
                    this.FreeVanished(gone, "the process has a new main window", viewsRemoved);
                }
            }

            this.AddClientView(process, name.Key, null, viewsAdded, true, name);
        }

        // An EVE client's name (key) and live title now: the label and the key follow. Only a new key goes through the re-key
        // path (hotkey, row, place, layout, caption, affinity), as a log-in always did; a log-off with the character kept
        // changes nothing but the window's title
        private void ApplyEveName(IThumbnailView view, WindowName name, string liveTitle, List<string> viewsAdded, List<string> viewsRemoved)
        {
            // A log-off changes which windows the "EVE" entry stands for (a window shows the login screen now), though the key
            // stays: the cycle predictions are worked out again
            bool loggedOff = (name.Kind == WindowNameKind.Remembered) || (name.Kind == WindowNameKind.Launched);
            bool standIn = (name.Kind == WindowNameKind.Launched) && name.ByAccount;
            if ((view.WindowTitle != liveTitle) || (view.IsLoggedOff != loggedOff) || (view.IsAccountStandIn != standIn))
            {
                this.InvalidatePredictionsCache();
            }

            view.WindowTitle = liveTitle;
            view.IsAccountStandIn = standIn;
            view.IsLoggedOff = loggedOff;
            if (name.Key == view.Title)
            {
                return;
            }

            this.RenameClientView(view, name.Key, viewsAdded, viewsRemoved);

            // Another program's window (a browser shows another tab, a page changes its title) is left as it is: its
            // window isn't moved or maximized for the new title, nor its caption or affinity touched
            if (!this.IsOtherProgramWindow(view))
            {
                this.ApplyClientLayout(view);
                this.ApplyCaptionBar(view);
                this.ApplyCoreAffinity(view);
            }
        }

        // Windows that remembered a character another window logged in as (rule R4) go by "EVE" again: no swap or other
        // guess follows. One of them in front keeps no character's title as the client in front. They move off the
        // character's place, where the character's preview now stands
        private void RenameReleasedClients(IReadOnlyList<long> released, List<string> viewsAdded, List<string> viewsRemoved)
        {
            foreach (long handle in released)
            {
                if (!this._thumbnailViews.TryGetValue(new IntPtr(handle), out IThumbnailView view))
                {
                    continue;
                }

                string oldKey = view.Title;
                WindowName name = this._identity.ResolveEve(handle, view.ProcessId, view.WindowTitle, this._keepCharacters, out IReadOnlyList<long> none, this.StartTicksFor(view.ProcessId));
                this.ApplyEveName(view, name, view.WindowTitle, viewsAdded, viewsRemoved);
                if ((view.Title != oldKey) && (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) && (view.Id != this._hoveredThumbnail))
                {
                    // The character's preview is now the other window's, at the character's place: this one goes to the
                    // login screens' place, as any window at the login screen starts
                    this.DisableViewEvents();
                    view.ThumbnailLocation = this.GetClampedThumbnailLocation(view, this._configuration.LoginThumbnailLocation, view.ThumbnailSize);
                    this.EnableViewEvents();
                }
                if (view.Id == this._activeClient.Handle)
                {
                    this._activeClient = (view.Id, view.Title);
                }
            }
        }

        // The names with a row in the settings window (Active Clients, the Hotkeys tab): every preview's name but the login
        // title's, which keeps its own handling (see ClientRowChanges)
        private HashSet<string> ListedNames()
        {
            // A vanished window keeps its row for its grace (see VanishGrace)
            return new HashSet<string>(this._thumbnailViews.Values.Concat(this._vanishedViews.Values).Select(view => view.Title).Where(title => title != ThumbnailManager.DEFAULT_CLIENT_TITLE), StringComparer.Ordinal);
        }

        // The settings window's rows change by the net change of the listed names: a name held before and after keeps its
        // row, even when one window let it go and another took it in this update (an entry handed on at a close)
        private async Task PublishRowChanges(HashSet<string> listedBefore, List<string> viewsAdded, List<string> viewsRemoved)
        {
            (List<string> added, List<string> removed) = ClientRowChanges.Net(listedBefore, this.ListedNames(), viewsAdded, viewsRemoved, ThumbnailManager.DEFAULT_CLIENT_TITLE);
            if ((added.Count > 0) || (removed.Count > 0))
            {
                await this._mediator.Publish(new ThumbnailListUpdated(added, removed));
            }
        }

        // A new window's preview, under its name (key): an EVE client's title, or the name another program's window goes by
        // (other: that window, see AddOtherProgramWindow). firstFound: the window was just found, which is when a window
        // layout is applied (an EVE client's, or an entry's "Restore this window's position"); never when a window gets a
        // preview at a title change or a settings change
        private IThumbnailView AddClientView(IProcessInfo process, string key, OtherWindow other, List<string> viewsAdded, bool firstFound, WindowName? eveName = null)
        {
                Size initialSize = this._configuration.ThumbnailSize;
                if (this._configuration.PerClientThumbnailSize.Any(x => x.Key == key))
                {
                    initialSize = this._configuration.PerClientThumbnailSize[key];
                }

                IThumbnailView view = this._thumbnailViewFactory.Create(process.Handle, key, this._configuration.ThumbnailSize, process.Id);
                view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;
                this.ApplyExclusion(view, key, "from the profile", opened: true);
                // The factory set the title, which draws the marker, before the exclusion was known: draw it now (a preview
                // left out by the profile showed no marker after a restart of EVE-O; 8.0.2.68)
                view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, this._configuration.CycleGroupIndicatorAnchor);
                view.SetFrames(this._configuration.ShowThumbnailFrames);
                // Max/Min size limitations should be set AFTER the frames are disabled
                // Otherwise thumbnail window will be unnecessary resized
                view.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
                view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);

                // A program's windows without an entry (a shared name) start where Windows puts a new window, one apart
                // from the other, and are neither placed nor saved from then on, like the login screens (IsManageableThumbnail)
                if ((other == null) || !other.Name.IsShared)
                {
                    Point savedLocation = this.IsManageableThumbnail(view)
                                                ? this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation)
                                                : this._configuration.LoginThumbnailLocation;
                    Point clamped = this.GetClampedThumbnailLocation(view, savedLocation, initialSize);
                    this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
                    view.ThumbnailLocation = clamped;
                }

                this._thumbnailViews.Add(view.Id, view);
                this.InvalidatePredictionsCache();
                if (!process.IsEveClient)
                {
                    this._otherProgramWindows.Add(view.Id);
                }
                if (other != null)
                {
                    view.WindowTitle = other.Title;
                    view.LabelsWindowTitle = other.Name.IsShared;
                }
                else if (process.IsEveClient)
                {
                    // The title the window shows; the key is its character's while the window is logged off
                    view.WindowTitle = process.Title ?? key;
                    view.IsLoggedOff = (eveName?.Kind == WindowNameKind.Remembered) || (eveName?.Kind == WindowNameKind.Launched);
                    view.IsAccountStandIn = (eveName?.Kind == WindowNameKind.Launched) && eveName.Value.ByAccount;
                }

                this.AttachViewEvents(view);

                this.RegisterClientHotkey(view);

				// For another program's window only its entry's "Restore this window's position" applies, and only when the
				// window is first found (see RestoresPosition); caption and affinity never
				if (firstFound)
				{
					this.ApplyClientLayout(view);
				}
				this.ApplyCaptionBar(view);
				this.ApplyCoreAffinity(view);

                // TODO Add extension filter here later
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsAdded.Add(view.Title);
                }

                return view;
        }

        // A preview's name changes (an EVE client's log-in, log-off or rename; another program's window taking or leaving
        // an entry): its settings rows, own hotkey and place follow the new name
        private void RenameClientView(IThumbnailView view, string key, List<string> viewsAdded, List<string> viewsRemoved)
        {
                    string oldKey = view.Title;
                    viewsRemoved.Add(view.Title);
                    view.Title = key;
                    viewsAdded.Add(view.Title);
                    this.InvalidatePredictionsCache();

                    // The window in front changed its title to a name (a login "EVE" to "EVE - Name", a rename, a browser's
                    // tab): the client in front goes by the new title from now on. It kept the old one until the next
                    // switch: a priority client that logged in while in front was minimized once when the player switched
                    // away, and per-client thumbnail places were looked up and saved under the old title (e.g. "EVE").
                    // A log-off (back to "EVE") keeps the character's title, as before: a priority character that logs off
                    // while in front stays up when the player switches away, and "Unique layout for each EVE client" keeps
                    // its layout rather than switching to the login screens' one
                    if ((view.Id == this._activeClient.Handle) && (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE))
                    {
                        this._activeClient = (view.Id, view.Title);
                    }

                    this.RegisterClientHotkey(view, oldKey);
                    this.ApplyExclusion(view, view.Title, "title change");
                    view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, this._configuration.CycleGroupIndicatorAnchor);

                    // A client that just logged in goes from the login spot to its own place now, not only on the next
                    // refresh with no thumbnail hovered (the hovered one itself stays under the pointer until it leaves)
                    if (this.IsManageableThumbnail(view) && (view.Id != this._hoveredThumbnail))
                    {
                        this.DisableViewEvents();
                        Size size = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
                        Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
                        Point clamped = this.GetClampedThumbnailLocation(view, savedLocation, size);
                        this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
                        view.ThumbnailLocation = clamped;
                        view.ThumbnailSize = size;
                        this.EnableViewEvents();
                    }
        }

        // A window is gone (or, another program's, gets no preview any more): its preview goes
        private void RemoveClientView(IThumbnailView view, List<string> viewsRemoved)
        {
                if (view.Id == this._activeClient.Handle)
                {
                    // The client a hit landed on is gone: no prewarm from it
                    this.CancelPrewarmAfterHit();
                }
                this._thumbnailViews.Remove(view.Id);
                this.InvalidatePredictionsCache();
                this._otherProgramWindows.Remove(view.Id);
                // A layout kept pending for it goes too, unless another window has the title (a new one is placed anyway)
                if (!this._thumbnailViews.Values.Any(other => other.Title == view.Title))
                {
                    this._layoutsPending.Remove(view.Title);
                    this._layoutShowTries.Remove(view.Title);
                    this._layoutMoveFrom.Remove(view.Title);
                }
                // The window's binding goes with it: its character is free (rule R6)
                foreach (long affected in this._identity.ForgetEve(view.Id.ToInt64()))
                {
                    // A window whose launch names the character this one held: named again at the end of the refresh
                    this._launchRenamePending.Add(affected);
                }
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsRemoved.Add(view.Title);
                }

                view.UnregisterHotkey();
                this.HandOnSharedHotkey(view);

                this.DetachViewEvents(view);

                view.Close();
        }

        // Another program's window, just found: its name, and a preview unless it gets none (only windows with an entry,
        // none matched). Kept either way, so a later title can bind it
        private void AddOtherProgramWindow(IProcessInfo process, List<string> viewsAdded, List<string> viewsRemoved)
        {
            if (this._otherWindows.TryGetValue(process.Handle, out OtherWindow known) && this._thumbnailViews.ContainsKey(process.Handle))
            {
                // Known already, with its preview (not expected: see ProcessMonitor.Forget): named again, as at a title change
                known.Title = process.Title ?? "";
                this.UpdateOtherProgramWindow(process.Handle, known, viewsAdded, viewsRemoved, null);
                return;
            }

            OtherWindow other = new OtherWindow { Program = process.ProgramName ?? "", Title = process.Title ?? "", ProcessId = process.Id };
            this._otherWindows[process.Handle] = other;
            other.Name = this.ResolveOtherWindow(process.Handle, other);
            if (!other.Name.IsNone)
            {
                this.AddClientView(process, other.Name.Key, other, viewsAdded, true);
            }
        }

        // Another program's window's name, again: its title changed, or the other programs' settings did. The thrash fix:
        // a window whose name stays (bound to its entry whatever tab it shows, or one of the program's windows without an
        // entry) only gets its new title for its label; no settings rows, hotkey, place, layout, caption or affinity. A new
        // name goes through the re-key path as an EVE client's log-in does (without re-applying its window layout, caption
        // or affinity); no name any more (no entry, only windows with an entry): its preview goes
        private void UpdateOtherProgramWindow(IntPtr handle, OtherWindow other, List<string> viewsAdded, List<string> viewsRemoved, HashSet<string> freedPrograms)
        {
            WindowName before = other.Name;
            other.Name = this.ResolveOtherWindow(handle, other);
            if ((before.Kind == WindowNameKind.Entry) && (other.Name.Entry != before.Entry))
            {
                freedPrograms?.Add(other.Program);
            }

            bool hasView = this._thumbnailViews.TryGetValue(handle, out IThumbnailView view);
            if (other.Name.IsNone)
            {
                if (hasView)
                {
                    this.RemoveClientView(view, viewsRemoved);
                }
                return;
            }

            if (!hasView)
            {
                if (other.Name.Kind == WindowNameKind.Title)
                {
                    // Its program went back to "main window only (as before)", which shows one window per process, and
                    // this may not be it: ProcessMonitor reports it again as new if it is (no preview flashes up for the
                    // others until the next refresh drops them)
                    this._otherWindows.Remove(handle);
                    this._identity.Forget(handle.ToInt64());
                    this._processMonitor.Forget(handle);
                    return;
                }

                // A preview at a title or settings change: no window layout (see AddClientView)
                this.AddClientView(new Implementation.ProcessInfo(handle, other.Title, other.ProcessId, false, other.Program), other.Name.Key, other, viewsAdded, false);
                return;
            }

            view.WindowTitle = other.Title;
            if (other.Name.Key != view.Title)
            {
                this.RenameClientView(view, other.Name.Key, viewsAdded, viewsRemoved);
            }
            view.LabelsWindowTitle = other.Name.IsShared;
        }

        // Every window of a program (or of all programs: null) again; onlyUnbound: those not holding an entry (an entry
        // was freed). Returns nothing; the settings window's rows are in viewsAdded / viewsRemoved
        private void UpdateOtherProgramWindows(string program, bool onlyUnbound, List<string> viewsAdded, List<string> viewsRemoved)
        {
            HashSet<string> freedPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<IntPtr, OtherWindow> window in this._otherWindows.ToList())
            {
                // A program taken off the list: its windows go at the next refresh, as they are
                if (((program != null) && !string.Equals(window.Value.Program, program, StringComparison.OrdinalIgnoreCase))
                    || (onlyUnbound && (window.Value.Name.Kind == WindowNameKind.Entry))
                    || !this._configuration.IsExecutableToPreview(window.Value.Program))
                {
                    continue;
                }

                this.UpdateOtherProgramWindow(window.Key, window.Value, viewsAdded, viewsRemoved, freedPrograms);
            }

            // An entry that moved from one window to another in this pass: once more for the windows left without one
            if (!onlyUnbound)
            {
                foreach (string freed in freedPrograms)
                {
                    this.UpdateOtherProgramWindows(freed, true, viewsAdded, viewsRemoved);
                }
            }
        }

        // The name another program's window goes by now (see WindowIdentity.Resolve; an entry whose preview is hidden keeps
        // its window). Its AppUserModelID is read only when one of its program's entries matches by it: while none has been
        // read, at most APP_ID_READS times (at its discovery, title changes and settings changes), only while the handle
        // still belongs to the window's process, and never for an EVE client's window
        private WindowName ResolveOtherWindow(IntPtr handle, OtherWindow other)
        {
            List<OtherProgramConfiguration> programs = this._configuration.OtherPrograms;
            if ((other.AppId == null) && (other.AppIdReads < ThumbnailManager.APP_ID_READS) && !Implementation.ProcessMonitor.IsEveProcessName(other.Program)
                && WindowIdentity.UsableEntries(programs).Any(usable => string.Equals(usable.Program, other.Program, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(usable.Entry.AppWindow)))
            {
                other.AppId = Shell32NativeMethods.GetAppUserModelId(handle, other.ProcessId);
                other.AppIdReads++;
            }

            return this._identity.Resolve(handle.ToInt64(), false, other.Program, other.Title, other.AppId, programs,
                entry => this._configuration.IsThumbnailDisabled(entry));
        }

        // The other programs' settings changed (the Other programs tab, a profile switch, a reset, an edit of the file):
        // every window of theirs is named again. The program list itself (which windows are found) follows at the next
        // refresh (ProcessMonitor reads it every time)
        public async void RefreshOtherPrograms()
        {
            List<string> viewsAdded = new List<string>();
            List<string> viewsRemoved = new List<string>();
            HashSet<string> listedBefore = this.ListedNames();
            this.UpdateOtherProgramWindows(null, false, viewsAdded, viewsRemoved);

            if ((viewsAdded.Count > 0) || (viewsRemoved.Count > 0))
            {
                this.UpdatePriorityBoost();
                await this.PublishRowChanges(listedBefore, viewsAdded, viewsRemoved);
            }
        }

        // A name that stands for several windows at once (a program's windows without an entry)
        private bool IsSharedName(string key)
        {
            return this._otherWindows.Values.Any(other => other.Name.IsShared && (other.Name.Key == key));
        }

        // A client's own hotkey, by its name. A name several windows share has it on one of them only: the first to come,
        // then the next when that one goes or changes its name (previousKey: the name it had, when it changes)
        private void RegisterClientHotkey(IThumbnailView view, string previousKey = null)
        {
            if ((previousKey != null) && this._sharedHotkeyHolders.TryGetValue(previousKey, out IntPtr previousHolder) && (previousHolder == view.Id))
            {
                this._sharedHotkeyHolders.Remove(previousKey);
                view.UnregisterHotkey();
                this.HandOnSharedHotkey(previousKey);
            }

            if (this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared)
            {
                if (this._sharedHotkeyHolders.TryGetValue(view.Title, out IntPtr holder) && (holder != view.Id)
                    && this._thumbnailViews.TryGetValue(holder, out IThumbnailView holderView) && (holderView.Title == view.Title))
                {
                    view.UnregisterHotkey();
                    return;
                }

                this._sharedHotkeyHolders[view.Title] = view.Id;
            }

            view.RegisterHotkey(this._configuration.GetClientHotkey(view.Title));
        }

        // The window leaving held its shared name's hotkey: another window of that name takes it
        private void HandOnSharedHotkey(IThumbnailView leaving)
        {
            if (this._sharedHotkeyHolders.TryGetValue(leaving.Title, out IntPtr holder) && (holder == leaving.Id))
            {
                this._sharedHotkeyHolders.Remove(leaving.Title);
                this.HandOnSharedHotkey(leaving.Title);
            }
        }

        private void HandOnSharedHotkey(string key)
        {
            IThumbnailView next = this._thumbnailViews.Values.FirstOrDefault(view => (view.Title == key)
                && this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared);
            if (next != null)
            {
                this._sharedHotkeyHolders[key] = next.Id;
                next.RegisterHotkey(this._configuration.GetClientHotkey(key));
            }
        }

        private void RefreshThumbnails()
        {
            // The hovered thumbnail was hidden or closed: its mouse-leave may never arrive, and until the hover effect
            // ends no thumbnail is moved or resized
            if ((this._hoveredThumbnail != IntPtr.Zero) && !(this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView hoveredView) && hoveredView.IsActive))
            {
                this.EndHoverEffect();
            }

            // TODO Split this method
            IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();

            // The foreground window can be NULL in certain circumstances, such as when a window is losing activation.
            // It is safer to just skip this refresh round than to do something while the system state is undefined
            if (foregroundWindowHandle == IntPtr.Zero)
            {
                return;
            }

            // Check if the foreground window handle is one of the known handles for client windows or their thumbnails
            bool isClientWindow = this.IsClientWindowActive(foregroundWindowHandle);
            bool isMainWindowActive = this.IsMainWindowActive(foregroundWindowHandle);

            if ((foregroundWindowHandle != this._activeClient.Handle) && !this._thumbnailViews.ContainsKey(foregroundWindowHandle) && !isClientWindow)
            {
                this._externalApplication = foregroundWindowHandle;
            }

            this.FollowForeground(foregroundWindowHandle);

            bool hideAllThumbnails = (this._configuration.HideThumbnailsOnLostFocus && !(isClientWindow || isMainWindowActive)) || _hideAllPreviews;

            // Wait for some time before hiding all previews
            if (hideAllThumbnails)
            {
                this._hideThumbnailsDelay--;
                if (this._hideThumbnailsDelay > 0)
                {
                    hideAllThumbnails = false; // Postpone the 'hide all' operation
                }
                else
                {
                    this._hideThumbnailsDelay = 0; // Stop the counter
                }
            }
            else
            {
                this._hideThumbnailsDelay = this._configuration.HideThumbnailsDelay; // Reset the counter
            }

            this.RequestRefreshForChangedClients();
            bool forceRefresh = this._forcedRefresh.IsDue(this._clock.Milliseconds);


			this.DisableViewEvents();

            // Snap thumbnail
            // No need to update Thumbnails while one of them is highlighted
            if ((this._hoveredThumbnail == IntPtr.Zero) && this.TryDequeueLocationChange(out var locationChange))
            {
                if ((locationChange.ActiveClient == this._activeClient.Title) && this._thumbnailViews.TryGetValue(locationChange.Handle, out var view))
                {
                    this.SnapThumbnailView(view);

                    this.RaiseThumbnailLocationUpdatedNotification(view.Title);
                }
                else
                {
                    this.RaiseThumbnailLocationUpdatedNotification(locationChange.Title);
                }
            }

            // Hide, show, resize and move - update ZoomAnchor setting
            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                IThumbnailView view = entry.Value;
                // update ZoomAnchor regardless
                view.ClientZoomAnchor = this._configuration.GetZoomAnchor(view.Title, this._configuration.ThumbnailZoomAnchor);

                bool isDisabled = this._configuration.IsThumbnailDisabled(view.Title);

                // Another program's window bound to an entry while another tab is in front: the entry's choice (a
                // placeholder by default, the window, or no preview). An entry whose preview is hidden stays hidden,
                // never a placeholder (see WindowIdentity.PreviewOf)
                EntryPreview entryPreview = EntryPreview.Live;
                if (this._otherWindows.TryGetValue(view.Id, out OtherWindow other))
                {
                    entryPreview = WindowIdentity.PreviewOf(isDisabled, other.Name.OtherTabInFront, other.Name.Background);
                    view.SetPlaceholder(entryPreview == EntryPreview.Placeholder);
                }

                if (hideAllThumbnails || isDisabled || (entryPreview == EntryPreview.Hidden))
                {
                    if (view.IsActive)
                    {
                        view.Hide();
                    }
                    continue;
                }

                if (this._configuration.HideActiveClientThumbnail && (view.Id == this._activeClient.Handle))
                {
                    if (view.IsActive)
                    {
                        view.Hide();
                    }
                    continue;
                }

                // By the window's own title, so a logged-off window that goes by its character is hidden too, and its place in
                // the cycle stays
                if (this._configuration.HideLoginClientThumbnail && this.ShowsLoginTitle(view))
                {
                    if (view.IsActive)
                    {
                        view.Hide();
                    }
                    continue;
                }

                // No need to update Thumbnails while one of them is highlighted
                if (this._hoveredThumbnail == IntPtr.Zero)
                {
                    // Do not even move thumbnails with default caption
                    if (this.IsManageableThumbnail(view))
                    {
                        Size size = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
                        string locationKey = this.GetLocationKey(view.Title, this._activeClient.Title);
                        if (!this._clampedThumbnailLocations.TryGetValue(locationKey, out Point clamped))
                        {
                            Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
                            clamped = this.GetClampedThumbnailLocation(view, savedLocation, size);
                            this._clampedThumbnailLocations[locationKey] = clamped;
                        }
                        view.ThumbnailLocation = clamped;
                        view.ThumbnailSize = size;
                    }

                    view.SetOpacity(this._configuration.ThumbnailOpacity);
                    view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);
                }

                view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;

                view.SetHighlight(
                    this._configuration.EnableActiveClientHighlight && (view.Id == this._activeClient.Handle),
                    this._configuration.ActiveClientHighlightThickness,
                    this._configuration.ActiveClientHighlightDashStyle);

                if (!view.IsActive)
                {
                    view.Show();
                }
                else
                {
					view.Refresh(forceRefresh || this._refreshForcedFor.Contains(entry.Key));
				}

			}

            this._refreshForcedFor.Clear();
            this.EnableViewEvents();
        }

        // A window that came up from minimized, or whose size changed, may show a new picture the preview's DWM thumbnail
        // doesn't follow: its own preview is refreshed by force at this refresh, not left to the regular forced one (see
        // ClientLook). Only its own: the other previews' thumbnails are of other windows, and a forced refresh of all of them
        // holds the UI thread for tens of ms, on most refreshes while clients are cycled through minimized, which also pushed
        // the lazy minimize's round (the refresh timer's, after the refresh) later. Reads each window's state and rect, as the
        // rest of EVE-O does
        private void RequestRefreshForChangedClients()
        {
            if (this._clientLooks.Count > this._thumbnailViews.Count)
            {
                foreach (IntPtr gone in this._clientLooks.Keys.Where(h => !this._thumbnailViews.ContainsKey(h)).ToList())
                {
                    this._clientLooks.Remove(gone);
                }
            }

            foreach (IntPtr handle in this._thumbnailViews.Keys)
            {
                bool minimized = this._windowManager.IsWindowMinimized(handle);
                var position = this._windowManager.GetWindowPosition(handle);
                var look = new ClientLook(minimized, position.Right - position.Left, position.Bottom - position.Top);

                ClientLook? previous = this._clientLooks.TryGetValue(handle, out ClientLook known) ? known : (ClientLook?)null;
                if (look.ChangedSince(previous))
                {
                    this._refreshForcedFor.Add(handle);
                }

                this._clientLooks[handle] = look;
            }
        }

        // The thumbnail refresh's look at the foreground (not NULL): a client in front that EVE-O doesn't have in front, a
        // switch EVE-O didn't start (a click into it, Alt+Tab, Windows handing the focus on), is followed as a switch. No
        // need to minimize EVE clients when switching out to a non-EVE window (like a thumbnail). A client the prewarm
        // restored that took the foreground without a switch, or a switch's late restore, is not one either (see
        // PrewarmForegroundStolen, which also judges the client in front)
        private void FollowForeground(IntPtr foreground)
        {
#if !LINUX
            if (this.RefusedSwitchInFlight(foreground))
            {
                return;
            }
#endif
            if (this.ActivationHoldsForeground(foreground, "refresh"))
            {
                return;
            }

            string title = null;
            if (foreground == this._activeClient.Handle)
            {
                title = this._activeClient.Title;
            }
            else if (this._thumbnailViews.TryGetValue(foreground, out IThumbnailView foregroundView))
            {
                // This code will work only on Alt+Tab switch between clients
                title = foregroundView.Title;
            }

            if (!string.IsNullOrEmpty(title) && !this.PrewarmForegroundStolen(foreground))
            {
                this.SwitchActiveClient(foreground, title);
            }
        }

        // A key (a cycle key, or a client's own hotkey or thumbnail: via), before EVE-O works out where it goes: the
        // foreground on another client than the one EVE-O has in front, from a switch EVE-O didn't start, is followed
        // first, as the thumbnail refresh would at its next round (ThumbnailRefreshPeriod, 500 ms by default). Before, a
        // key within that time went on from the client EVE-O had in front before (SW-08: 5 to 6, Alt+Tab to 5, the key went
        // to 7), and with Minimize inactive EVE clients the client the user had brought to the front stayed up behind the
        // new one. Not followed (see ForegroundFollow.AtKeyRejected): no foreground window (a switch's activation on its
        // way: fast keys chain as before), a minimized client, the client of a pick EVE-O activated and hasn't switched to
        // yet (this key supersedes it, see PickSuperseded), a client the steal guard has armed (a late activation or
        // restore of an earlier switch's client, a client restored ahead: left to the guard's next look). A Ctrl+click
        // handover waiting for its look takes its own follow step. The same window calls as the refresh's follow
        // (SwitchActiveClient)
        private void FollowForegroundAtKey(string via)
        {
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
#if !LINUX
            // The client a refused mouse hotkey's switch left, still in front until the restore of the client switched to is
            // carried out: the key goes on from that client
            if (this.RefusedSwitchInFlight(foreground))
            {
                return;
            }
#endif
            // The same for the client of a switch whose activation is still on its way: the key goes on from that client
            if (this.ActivationHoldsForeground(foreground, via))
            {
                return;
            }

            bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view) && !string.IsNullOrEmpty(view.Title);
            string rejected = ForegroundFollow.AtKeyRejected(foreground, this._activeClient.Handle, isClient, isClient && this._windowManager.IsWindowMinimized(foreground),
                this.PrewarmSwitchPending(this._clock.UtcNow), this._prewarmSteal.IsArmedFor(foreground));
            if (rejected != null)
            {
                return;
            }

            string from = this._activeClient.Title;
            if (this._prewarmFrontHandover.Pending && this.PrewarmFrontHandoverLook(foreground))
            {
                return;
            }
            // Its highlight goes now, not at the next refresh (the key's own switch clears the followed client's)
            IThumbnailView left = this.GetActiveClient();
            this.SwitchActiveClient(foreground, view.Title);
            left?.ClearBorder();
            this.WritePrewarmLog(view.Title, "followed", "at key", "via=" + via + " from=" + from);
        }

        public void UpdateThumbnailsSize()
        {
            this.SetThumbnailsSize(this._configuration.ThumbnailSize);
        }
        public void UpdateCycleGroupIndicator()
        {
            this.SetCycleGroupIndicator(this._configuration.CycleGroupIndicatorAnchor);
        }

        private void SetCycleGroupIndicator(ZoomAnchor anchor)
        {
            this.DisableViewEvents();
            this.InvalidatePredictionsCache();

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                this.ApplyExclusion(entry.Value, entry.Value.Title, "settings changed");
                entry.Value.SetCycleGroupIndicator(entry.Value.IsExcludedFromCycleGroup, anchor);
                entry.Value.Refresh(false);
            }

            this.EnableViewEvents();
        }

        private void SetThumbnailsSize(Size size)
        {
            this.DisableViewEvents();

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                entry.Value.ThumbnailSize = size;
                entry.Value.Refresh(false);
            }

            this.EnableViewEvents();
        }

        public void UpdateThumbnailFrames()
        {
            this.DisableViewEvents();

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                entry.Value.SetFrames(this._configuration.ShowThumbnailFrames);
                ApplyCaptionBar(entry.Value);
                entry.Value.SetPreventPreviews();
                // The aliases may have changed too (a profile switch, a reload of the profile file)
                entry.Value.SetOverlayLabel();
            }

            this.GetActiveClient()?.SetHighlight(true);

            // The GPU boost setting may have changed: the client in front gets, or loses, its GPU class at once
            this.UpdatePriorityBoost();

            this.EnableViewEvents();
        }

        private void EnableViewEvents()
        {
            this._ignoreViewEvents = false;
        }

        private void DisableViewEvents()
        {
            this._ignoreViewEvents = true;
        }

		// restorePosted: an ActivateWindow for this switch on another thread (the thumbnail path) posted a restore already.
		// keepLeftUp: the client being left is not minimized (a steal EVE-O follows, see AcceptPrewarmSteal)
		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle, bool restorePosted = false, bool keepLeftUp = false)
		{
			// Check if any actions are needed
			this._foregroundRefusal = "";
			if ((this._activeClient.Handle == foregroundClientHandle)
				&& (this._windowManager.GetForegroundWindowHandle() == foregroundClientHandle))
			{
				return;
			}
			System.Diagnostics.Debug.WriteLine($"SwitchActiveClient {foregroundClientTitle}");

			// The cycle groups' places first (KeepPlace): the prewarm's decisions below (PrewarmKeepsLeftClient) follow them
			this.NoteCycleGroupPlaces(this._activeClient);

            // Before the new client is restored: was it minimized, and did EVE-O start this switch (see PrewarmAfterSwitch)
            var prewarmSwitch = this.TakePrewarmSwitchStart(foregroundClientHandle, foregroundClientTitle);
            bool reminimizePending = this.IsPrewarmReminimizePending(foregroundClientHandle);
#if !LINUX
            // Before the pending minimize below is dealt with: a client that didn't carry out a minimize lately is hung or busy
            bool seenHung = this._mouseSwitch && this.SeenHungRecently(foregroundClientHandle);
#endif
            // A switch EVE-O didn't start (EVE-O's own ones did this at their activation, see NotePrewarmActivation)
            this.RestoreBehindPendingMinimize(foregroundClientHandle, "switch");

            this._windowManager.LastForegroundRefused = false;
#if LINUX
   			    this._windowManager.ActivateWindow(foregroundClientHandle, this.WindowTitleOf(foregroundClientHandle, foregroundClientTitle), true);
#else
			this._windowManager.ActivateWindow(foregroundClientHandle, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif

#if LINUX
            if (this._windowManager.LastForegroundRefused)
#else
            if (this._windowManager.LastForegroundRefused && !this.GoOnAfterRefusal(foregroundClientHandle, foregroundClientTitle, seenHung, ref restorePosted, ref prewarmSwitch))
#endif
            {
                this.InvalidatePredictionsCache();
                return;
            }

            this.NoteCycleGroupPlaces((foregroundClientHandle, foregroundClientTitle));

#if !LINUX
            if (reminimizePending)
            {
                this.ResolvePendingReminimize(foregroundClientHandle, foregroundClientTitle, restorePosted || this._windowManager.LastActivateRestored, prewarmSwitch.Via);
                // Either way the client goes through that minimize and a restore: a new first frame
                prewarmSwitch.WasMinimized = true;
            }
#endif

            // The client being left is the next one in the cycle from the new client: kept restored (see UpdatePrewarm)
            (IntPtr Handle, string Title) left = this._activeClient;
            bool keepLeft = this.PrewarmKeepsLeftClient((foregroundClientHandle, foregroundClientTitle));

            // Minimize the currently active client if needed; not another program's window (a browser), which is left as it is
            if (this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(this._activeClient.Title) && !keepLeft && !keepLeftUp
                && !this._otherProgramWindows.Contains(this._activeClient.Handle)
                && (this._activeClient.Handle != foregroundClientHandle))
            {
                // System.Diagnostics.Debug.WriteLine($"Calling MinimizeWindow {this._activeClient.Title}");
                //					this._windowManager.MinimizeWindow(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle, false);
                var view = GetClientByPointer(this._activeClient.Handle);
                if (this._prewarmSteal.AwaitsRestore(this._activeClient.Handle))
                {
                    // Its restore from its own switch is still to come (or its activation, up at its switch, and no look
                    // since), and this switch supersedes it: minimized once seen up and not in the foreground (see
                    // PrewarmStealGuard)
                    this._prewarmSteal.MinimizeWhenUp(this._activeClient.Handle, this._clock.UtcNow);
                }
                else if (_configuration.UseLazyMinimize)
                {
                    view?.SetToMinimize(true);
                    if ((this._activeClient.Handle != IntPtr.Zero) && (foregroundClientHandle != IntPtr.Zero)
                        && this._windowManager.Overlaps(this._activeClient.Handle, foregroundClientHandle))
                    {
                        this._windowManager.PlaceBelowNoActivate(this._activeClient.Handle, foregroundClientHandle);
                    }
                } else
                {
					this._clock.Sleep(20);
					this.MinimizeWaiting(this._activeClient.Handle, false, "switch");
				}
			}
			// The client just left sinks to the bottom of the client stack once the switch has completed (KeepStackOrder)
			if (this._activeClient.Handle != foregroundClientHandle)
			{
				this._stackPendingSinks.Remove(this._activeClient.Handle);
				this._stackPendingSinks.Add(this._activeClient.Handle);
			}
			this._activeClient = (foregroundClientHandle, foregroundClientTitle);
			this.InvalidatePredictionsCache();
			// The client in front now is never one to minimize lazily: a flag left from a switch away from it (switched back
			// before the lazy minimize's round) would minimize it under the next window that comes to the front. Not cleared
			// on "is the foreground" in MinimizeRequiredClients: the client just left can still be the foreground while this
			// switch's activation is on its way
			this.GetClientByPointer(foregroundClientHandle)?.SetToMinimize(false);
			this.NoteActivationPending(foregroundClientHandle);

			this.PrewarmAfterSwitch(left, keepLeft, prewarmSwitch);
			this.UpdatePriorityBoost();

			this.SaveForegroundClientLayout(foregroundClientHandle, foregroundClientTitle);
        }

#if !LINUX
        // Windows refused the SetForegroundWindow of a switch (the foreground lock): true if the switch goes on all the same.
        // Windows gives the foreground to the process that got the last input, and a button the mouse hook swallowed isn't input
        // that EVE-O got: a mouse hotkey's press after the user's own input to a client (a click, a modifier key) is refused,
        // where a key registered with RegisterHotKey is not. A refusal leaves the client only active in its own thread, and a
        // window that is minimized is restored by the restore ActivateWindow posts, which brings it to the front (the lab,
        // r068: mouse-release-wait). So for a mouse hotkey's switch:
        // - a client that was minimized is restored already: the switch goes on as one that restored it
        // - a client that is up, shown and not cloaked is minimized by the minimize message EVE-O sends for its other minimizes,
        //   and then restored through ActivateWindow, as above; the client comes back with a new first frame (it is flagged so,
        //   see PrewarmAfterSwitch). Not a priority client, never minimized by EVE-O, nor another program's window, nor one
        //   that didn't carry out a minimize lately (the wait for the message holds the UI thread up)
        // - a client that doesn't carry out the minimize message in time keeps it queued, and would be left minimized by it
        //   once it reads its queue: a restore is posted behind it and the switch goes on, so the client ends restored
        // The client left keeps the foreground until the restore is carried out: that is noted (_refusedFront), so the follow of
        // the foreground doesn't take it for the user's switch back, and the steal guard looks after the restore as for any
        // switch's. A key's press is as before: dropped, logged (foreground_refused 1). The outcome is in _foregroundRefusal
        // for the cycle log and, for a mouse hotkey, in the mouse hotkey log
        private bool GoOnAfterRefusal(IntPtr handle, string title, bool seenHung, ref bool restorePosted, ref (bool WasMinimized, string Via, bool LeftMinimized) prewarmSwitch)
        {
            this._foregroundRefusal = ThumbnailManager.REFUSED;
            if (!this._mouseSwitch)
            {
                return false;
            }

            DateTime now = this._clock.UtcNow;
            IntPtr front = this._windowManager.GetForegroundWindowHandle();
            string how;
            bool goOn = false;
            IThumbnailView view = this.GetClientByPointer(handle);
            if (restorePosted || this._windowManager.LastActivateRestored)
            {
                this._foregroundRefusal = ThumbnailManager.REFUSED_RESTORE;
                how = "it was minimized, restored";
                goOn = true;
            }
            else if ((view == null) || this.IsOtherProgramWindow(view) || this._configuration.IsPriorityClient(title))
            {
                how = "dropped (a priority client or another program's window isn't minimized to come back)";
            }
            else if (!this._windowManager.IsShownAndNotCloaked(handle))
            {
                how = "dropped (the window is hidden or cloaked)";
            }
            else if (seenHung)
            {
                how = "dropped (the client didn't carry out a minimize lately)";
            }
            else if (!this.MinimizeWaiting(handle, false, "refused"))
            {
                // Its minimize stays queued and would be carried out later, with the switch dropped: a restore behind it, so the
                // client ends restored, the switch going on (the restore, carried out then, brings it to the front). The note of
                // the late minimize is forgotten: the restore covers it
                DateTime late = this._clock.UtcNow;
                this._seenHung[handle] = late;
                this._windowManager.RestoreWindowAsync(handle);
                this._lateMinimizes.TakePending(handle, late);
                restorePosted = true;
                this._foregroundRefusal = ThumbnailManager.REFUSED_FALLBACK_LATE;
                how = "minimize not carried out in time, restore queued behind it";
                prewarmSwitch.WasMinimized = true;
                goOn = true;
            }
            else
            {
                // Minimized now: this activation posts the restore (the foreground it asks for is refused again, as before)
                this._windowManager.LastForegroundRefused = false;
                this._windowManager.ActivateWindow(handle, this._configuration.EffectiveWindowsAnimationStyle, true);
                goOn = this._windowManager.LastActivateRestored || !this._windowManager.LastForegroundRefused;
                this._foregroundRefusal = goOn ? ThumbnailManager.REFUSED_FALLBACK : ThumbnailManager.REFUSED_FALLBACK_FAILED;
                how = goOn ? "minimized and restored" : "dropped (not restored after the minimize)";
                if (goOn)
                {
                    // It goes through a minimize and a restore: a new first frame
                    prewarmSwitch.WasMinimized = true;
                }
            }

            if (goOn)
            {
                // From now: the waits above (the minimize message) are over
                now = this._clock.UtcNow;
                this._windowManager.LastForegroundRefused = false;
                // Its restore is still to be carried out: the steal guard looks after it, and the client in front now isn't
                // followed back to until it has been
                this._prewarmSteal.RestorePosted(handle, now);
                if ((front != IntPtr.Zero) && (front != handle))
                {
                    this._refusedFront = front;
                    this._refusedTarget = handle;
                    this._refusedAt = now;
                }
            }

            MouseHotkeyHook.Note("foreground refused", title + ": " + how);
            return goOn;
        }

        // After a switch's activation (SwitchActiveClient): the client has not taken the foreground yet (it is busy or hung, so
        // the foreground is none or another window until it reads its queue): noted, so the foreground that Windows hands to
        // another client meanwhile, as the client left is minimized, is not followed as a switch the user made (see
        // ActivationPending). Not for a switch Windows refused: GoOnAfterRefusal has its own note. The user's input is
        // watched from now, as it ends the hold
        private void NoteActivationPending(IntPtr handle)
        {
            if ((handle == IntPtr.Zero) || (this._foregroundRefusal.Length > 0) || (this._windowManager.GetForegroundWindowHandle() == handle))
            {
                this._activationPending.Clear();
                return;
            }

            this._activationPending.Started(handle, this._clock.UtcNow);
            this._mouseReleaseGate.WatchActivationInput = true;
        }

        // Every stack timer tick: the client of a pending activation has the foreground, or is gone, or too long has passed
        private void ObserveActivationPending()
        {
            if (this._activationPending.IsPending)
            {
                IntPtr handle = this._activationPending.Handle;
                this._activationPending.Observe(this._windowManager.GetForegroundWindowHandle(), this._thumbnailViews.ContainsKey(handle), this._clock.UtcNow);
            }
        }

        // Is this foreground (not NULL) the fallout of an activation EVE-O started and the client hasn't carried out, rather
        // than a switch to follow? Then true, and logged once. The client in front instead is left up for now, and minimized
        // like the client a later switch superseded (MinimizeWhenUp) once the client of the activation is in front: it was in
        // front and is no longer
        private bool ActivationHoldsForeground(IntPtr foreground, string via)
        {
            if (!this._activationPending.IsPending)
            {
                return false;
            }

            IntPtr pending = this._activationPending.Handle;
            if (!this._activationPending.Holds(foreground, this._thumbnailViews.ContainsKey(pending), this._clock.UtcNow, this._mouseReleaseGate.ActivationInput.LastPress))
            {
                return false;
            }

            bool isClient = this._thumbnailViews.TryGetValue(foreground, out IThumbnailView held);
            if (isClient)
            {
                this._prewarmSteal.MinimizeWhenUp(foreground, this._clock.UtcNow);
            }
            if (this._activationPending.TakeFirstHold())
            {
                this.WritePrewarmLog(isClient ? held.Title : "", "skip", "activation pending", "via=" + via + " front=" + this._activeClient.Title);
            }
            return true;
        }

        // A client that didn't carry out a minimize EVE-O waited for lately (_seenHung)
        private bool SeenHungRecently(IntPtr handle)
        {
            return this._seenHung.TryGetValue(handle, out DateTime at) && ((this._clock.UtcNow - at).TotalMilliseconds < ThumbnailManager.HUNG_MS);
        }

        // The foreground is on the client a refused switch left, before the restore posted for the client switched to has been
        // carried out (see GoOnAfterRefusal): not a switch back to it
        private bool RefusedSwitchInFlight(IntPtr foreground)
        {
            if (this._refusedTarget == IntPtr.Zero)
            {
                return false;
            }

            if ((foreground == this._refusedTarget) || !this._thumbnailViews.ContainsKey(this._refusedTarget)
                || ((this._clock.UtcNow - this._refusedAt).TotalMilliseconds >= ThumbnailManager.REFUSED_FOLLOW_MS))
            {
                this._refusedTarget = IntPtr.Zero;
                this._refusedFront = IntPtr.Zero;
                return false;
            }

            return foreground == this._refusedFront;
        }
#endif

        // Keeps the stacked clients in cycle order, by window z-order only (no activation, no input):
        // - once a switch has completed, the client just left sinks to the bottom of the run of clients below it, never
        //   past a non-EVE window, so over a cycle the stack becomes: current, next, the one after, ...
        // - the clients the keys would switch to next (every group's forward and backward key and every client's own
        //   hotkey, such as a fleet commander's; see PredictNextClients) are placed directly under the window on top of
        //   their stack, the most likely first, at most STACK_MAX_DEPTH deep. A stack is the pile of clients on one spot
        //   (usually one monitor), so a client on another monitor goes under the last client shown there. This repairs
        //   the order at once after any detour (FC hotkey, another group's key, backward key, alt-tab)
        // SetActive can then uncover the next client at the key press even while it is busy. Moves happen only while the
        // active client really is in front, and only under an EVE client's window that is on top, so they stay hidden.
        // Another program's window previewed through ExecutablesToPreview (such as a browser) may cover the clients only
        // in part, so with one in front nothing sinks, and a stack with one on top is left alone. Runs on the UI thread
        // every STACK_TIMER_MS.
        private void KeepStackOrder()
        {
#if !LINUX
            if (!this._configuration.CycleKeepStackOrder)
            {
                this._stackSettled = null;
                return;
            }

            IntPtr active = this._activeClient.Handle;
            if ((active == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(active) || (this._windowManager.GetForegroundWindowHandle() != active))
            {
                this._stackSettled = null;
                return;
            }

            // Another program's window in front: the clients left sink no further, since they would show where it doesn't
            // cover them
            if (this._otherProgramWindows.Contains(active))
            {
                this._stackPendingSinks.Clear();
            }

            // Only within the new client's stack: a client left for one on another monitor stays on top of its own
            // monitor, and steps aside when a key brings up the client prepared under it
            foreach (IntPtr left in this._stackPendingSinks.ToList())
            {
                this._stackSettled = null;
                this._stackPendingSinks.Remove(left);
                if ((left != active) && this._thumbnailViews.ContainsKey(left) && this._windowManager.Overlaps(left, active))
                {
                    this.SinkClient(left);
                }
            }

            var predictions = this.PredictNextClients();
            var targets = new List<IThumbnailView>();
            foreach (IThumbnailView next in predictions.Select(p => p.View).Distinct())
            {
                if ((next.Id != active) && !this._windowManager.IsWindowMinimized(next.Id))
                {
                    targets.Add(next);
                }
            }

            if (targets.Count == 0)
            {
                this._stackSettled = null;
                return;
            }

            // One look at the z-order for all of them. A tick that moved nothing, with the predictions and the look as they
            // were then, would find the same and move nothing again
            StackSnapshot snapshot = this._windowManager.CaptureStackSnapshot(targets.Select(t => t.Id).ToList());
            var settled = this._stackSettled;
            if (settled.HasValue && ReferenceEquals(settled.Value.Predictions, predictions) && snapshot.IsSameAs(settled.Value.Snapshot))
            {
                return;
            }

            bool moved = false;

            // Window on top of a stack -> that window and the clients placed under it so far, top first (see ClientStacks.Pile)
            var piles = new Dictionary<IntPtr, List<IntPtr>>();
            foreach (IThumbnailView next in targets)
            {
                // Left alone when already on top of its stack, or another application's window is on top (also a previewed
                // one), or its pile is full; nothing to move when the pile so far lies over it already
                IntPtr[] above = snapshot.GetWindowsAbove(next.Id);
                var spot = ClientStacks.Pile(piles, next.Id, above,
                    w => this._thumbnailViews.ContainsKey(w) && !this._otherProgramWindows.Contains(w), ThumbnailManager.STACK_MAX_DEPTH);
                if ((spot == null) || spot.Value.InPlace)
                {
                    continue;
                }

                IntPtr under = spot.Value.Under;

                // The move is carried out by the client's own thread; don't queue repeats while that client is busy
                if (this._stackLastPrestack.TryGetValue(next.Id, out var last) && (last.Under == under)
                    && ((this._clock.UtcNow - last.At).TotalMilliseconds < ThumbnailManager.STACK_REPEAT_MS))
                {
                    moved = true;
                    continue;
                }

                moved = true;
                this._windowManager.PlaceBelowNoActivate(next.Id, under);
                if (this._stackLastPrestack.Count > 64)
                {
                    this._stackLastPrestack.Clear();
                }
                this._stackLastPrestack[next.Id] = (under, this._clock.UtcNow);
            }

            // A move still waiting to be carried out (or to be repeated) is looked at again next tick
            if (moved)
            {
                this._stackSettled = null;
            }
            else
            {
                this._stackSettled = (predictions, snapshot);
            }
#endif
        }

        private void SinkClient(IntPtr handle)
        {
            IntPtr lowest = this._windowManager.GetLowestClientInRunBelow(handle, h => this._thumbnailViews.ContainsKey(h));
            if (lowest != IntPtr.Zero)
            {
                this._windowManager.PlaceBelowNoActivate(handle, lowest);
            }
            else
            {
                IntPtr active = this._activeClient.Handle;
                if ((active != IntPtr.Zero) && (active != handle) && !this._windowManager.IsWindowMinimized(active) && this._windowManager.Overlaps(handle, active))
                {
                    this._windowManager.PlaceBelowNoActivate(handle, active);
                }
            }
        }

        // NoAnimationEve switches the minimize / restore animation off on every client window itself; the other styles
        // leave the windows alone (NoAnimationGlobal only uses the system-wide switch, like upstream)
        private void UpdateClientTransitions()
        {
            bool disable = this._configuration.EffectiveWindowsAnimationStyle == AnimationStyle.NoAnimationEve;
            this._clientTransitions.Update(this._thumbnailViews.Values.Where(v => !this.IsOtherProgramWindow(v)).Select(v => (v.Id, v.Title)), disable);
        }

        // The refresh-minimized / minimize-all hotkeys minimize and restore clients in the background too; the first use
        // may switch the default style to NoAnimationEve (see EffectiveWindowsAnimationStyle), before any window moves
        private void MarkBackgroundMinimizeUsed()
        {
            if (!this._configuration.BackgroundMinimizeUsed)
            {
                this._configuration.BackgroundMinimizeUsed = true;
                this.UpdateClientTransitions();
                // The main window shows the style in effect
                this._mediator.Publish(new WindowsAnimationStyleUpdated());
            }
        }

        private bool PrewarmEnabled =>
#if LINUX
            false;
#else
            this._configuration.UnminimizeNextInCycle && this._configuration.MinimizeInactiveClients;
#endif

        // The prewarm is on, or still has something to finish (a client up because of it, a minimize it posted)
        private bool PrewarmActive => this.PrewarmEnabled || !this._prewarm.IsEmpty || (this._prewarmReminimizes.Count > 0);

        // Unminimize next in cycle (UnminimizeNextInCycle, with MinimizeInactiveClients), on the stack timer. A switch to a
        // minimized client pays EVE's first frame after the restore (about half a second, with the client's message queue
        // blocked), and the stack order (KeepStackOrder, UncoverAtKey) can't help a minimized client. So once a switch has
        // settled with the new client in front (PREWARM_AFTER_HIT_MS after a switch that landed on a client up and past its
        // first frame; after a switch that had to restore the new client, PrewarmTiming.FIRST_FRAME_MS for that client's
        // own first frame, then PREWARM_SETTLE_MS), the client the cycle key will most likely switch to next (the first
        // cycle-key prediction of PredictNextClients) is restored without activation, directly under the client in front,
        // if it lands on that client's stack. With UnminimizeNextInCycleDepth above 1 the clients that key reaches after 2
        // and 3 presses too (PrewarmChain), one restore at a time (PrewarmStagger). They take the stall in the background;
        // at the key the client is only raised, as without minimizing. Minimize inactive clients and lazy minimize leave
        // them alone. A client no longer wanted ahead is minimized again after PREWARM_GRACE_MS, unless it is in front or wanted
        // again by then. Nothing while the hotkeys are toggled off, after Minimize all or a Ctrl+click on the client in
        // front (until the next switch) or while the refresh-minimized hotkey's clients are up. Window state and z-order
        // only (ShowWindowAsync, SetWindowPos, the compositor's transitions flag): no activation, no input, nothing inside
        // any client. Every step is logged to EVE-O-Preview-prewarm.csv.
        // The check runs every PREWARM_CHECK_MS; afterHit: run now by the one-shot timer after a hit (see
        // PrewarmAfterHitTick), the same check with the same gates
        private bool UpdatePrewarm(bool afterHit = false)
        {
            this.UpdatePrewarmTransitionHolds();
            this.ObservePrewarmReminimizes();
            if (this._lateMinimizes.Count > 0)
            {
                this._lateMinimizes.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow);
            }

            if (this._postedMinimizes.Count > 0)
            {
                this._postedMinimizes.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow);
            }

            if (!this.PrewarmEnabled)
            {
                if (!this._prewarm.IsEmpty)
                {
                    this.DropPrewarm("setting off", this._configuration.MinimizeInactiveClients);
                }
                this._prewarmSteal.ClearPrewarm();
                this._prewarmStagger.Clear();
                this._prewarmFrontHandover.Clear();
                this.CancelPrewarmAfterHit();
                this._prewarmRestoreTimer.Stop();
                // A switch's restore superseded by a later switch is looked after with the setting off too (see
                // PrewarmStealGuard), and the input watched only while one is armed
                this.LookAfterSupersededRestores();
                this._mouseReleaseGate.WatchActivationInput = this._prewarmSteal.IsArmed || this._activationPending.IsPending;
                return false;
            }

            this.ObservePrewarmFrontRestore();

            // Every tick: the foreground handover of the last switch, the restore in flight (more than one client ahead
            // only), and a client restored ahead that took the foreground without a switch (handled here, then nothing
            // else this tick)
            DateTime now = this._clock.UtcNow;
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            IntPtr active = this._activeClient.Handle;
            this._prewarmFrontHandover.Seen(foreground);
            this._prewarmHandover.Observe(foreground, active, now);
            this._mouseReleaseGate.WatchActivationInput = true;
            this._prewarmSteal.Observe(foreground, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now);
            this.MinimizeSupersededUp(foreground, now);
            if (this._prewarmStagger.InFlight)
            {
                this._prewarmStagger.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), now);
            }
            if (this.PrewarmForegroundStolen(foreground) || this.PrewarmFrontHandoverLook(foreground))
            {
                return false;
            }

            if (!afterHit && (now < this._prewarmNextCheck))
            {
                return false;
            }
            this._prewarmNextCheck = now.AddMilliseconds(ThumbnailManager.PREWARM_CHECK_MS);

            this.CheckPrewarmedWindows(now);

            // The clients wanted ahead: the most likely cycle key's chain, up to the depth (with depth 1: the one client the
            // cycle key will most likely switch to next)
            int depth = this.PrewarmDepth;
            List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient, depth);
            IThumbnailView next = wanted.FirstOrDefault();
            string blocked = this._hotkeyHold.IsToggledOff ? "hotkeys off"
                : this._prewarmAfterMinimizeAll ? "minimize all"
                : this._prewarmAfterFrontMinimize ? "front minimized"
                : this._prewarmRefreshRunning ? "refresh"
                : null;

            // A client in its grace period wanted ahead again: prewarmed again as it is (if it got minimized meanwhile, it is
            // restored like any other, below)
            bool resumed = false;
            foreach (PrewarmEpisode grace in this._prewarm.Grace)
            {
                IThumbnailView view = wanted.FirstOrDefault(v => v.Id == grace.Handle);
                if ((view != null) && (blocked == null) && !this._windowManager.IsWindowMinimized(view.Id) && (this.PrewarmBlockReason(view, active) == null))
                {
                    this._prewarm.Resume(grace, "front=" + this._activeClient.Title, now);
                    view.SetToMinimize(false);
                    resumed = true;
                }
            }

            // Prewarmed clients no longer wanted ahead, or that may no longer be prewarmed: into the grace period. Not while
            // one is in front: a switch to it (alt-tab) is noticed by the next thumbnail refresh. Right after a resume, the
            // clients it replaces go into the grace period in any case, as the client prewarmed meanwhile always did
            this.ReleaseUnwantedPrewarm(wanted, resumed ? IntPtr.Zero : foreground, now);

            // Grace period over: minimized again (not while it is in front, see above, nor during a switch's foreground
            // handover, see PrewarmHandover)
            bool handover = this._prewarmHandover.InProgress(foreground, active, now);
            foreach (PrewarmEpisode grace in this._prewarm.Grace)
            {
                if ((now >= grace.GraceDue) && (foreground != grace.Handle) && !handover)
                {
                    this.ReminimizePrewarm(grace, "grace over", now);
                }
            }
            // More clients up than the depth allows (a client kept up at a switch, or clients released during a handover):
            // the oldest in their grace period minimized again now, not during a handover. Never with depth 1
            if (!handover)
            {
                this.EnforcePrewarmCaps(depth, now);
            }

            // Prewarm, once the switch has settled with the new client in front (true: not settled yet, see PrewarmAfterHit)
            if (next == null)
            {
                return false;
            }
            if ((now < this._prewarmNotBefore) || this._isWaitingForMouseRelease
                || (active == IntPtr.Zero) || (foreground != active) || this._windowManager.IsWindowMinimized(active))
            {
                return true;
            }

            // The nearest client ahead first
            for (int i = 0; i < wanted.Count; i++)
            {
                IThumbnailView view = wanted[i];
                if (this._prewarm.IsPrewarmed(view.Id))
                {
                    continue;
                }

                // A minimize the prewarm posted to it and not seen carried out yet counts as minimized: it is restored once
                // that minimize is done, not kept restored now and then minimized under the prewarm. A minimized client
                // that is still its thread's active window would take the foreground when restored (see
                // PrewarmStealGuard): not restored ahead until a switch to it has cleared that
                string skip = blocked ?? this.PrewarmBlockReason(view, active)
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
                        // Nothing is prewarmed now: logged for the nearest client only
                        return false;
                    }
                    continue;
                }

                // Still in its grace period here means it got minimized meanwhile (by the user or another program)
                PrewarmEpisode minimizedGrace = this._prewarm.Find(view.Id);
                if (minimizedGrace != null)
                {
                    this._prewarm.End(minimizedGrace, false, "minimized", "reminimized=0", now);
                }

                bool minimized = this._windowManager.IsWindowMinimized(view.Id);
                if (!minimized && this._otherProgramWindows.Contains(view.Id))
                {
                    // Another program's window (a browser) that is up: EVE-O doesn't minimize it (see SwitchActiveClient),
                    // so there is nothing to keep it from, and it isn't minimized again later as a client kept up is
                    continue;
                }
                if (minimized && (depth > 1) && this._prewarmStagger.Blocks)
                {
                    // One restore in flight at a time, the nearer clients first: nothing further this check
                    this._prewarmStagger.Held(view.Id, now);
                    return false;
                }
                if (!this.MakeRoomForPrewarm(depth, handover, now))
                {
                    return false;
                }

                string detail = "since_switch_ms=" + (int)(now - this._prewarmSwitchAt).TotalMilliseconds
                    + " settle_ms=" + this._prewarmSettleMs
                    + " front_was_minimized=" + (this._prewarmFrontWasMinimized ? "1" : "0")
                    + " first_frame_ms=" + PrewarmTiming.FirstFrameAllowanceMs(this._prewarmFrontWasMinimized)
                    + " front_stall_ms=" + this._prewarmFrontStallMs
                    + this.PrewarmAfterHitDetail(now, afterHit)
                    + this.PrewarmAheadDetail(i + 1, depth)
                    + ((minimized && (depth > 1)) ? " stagger_ms=" + this._prewarmStagger.TakeHeldMs(view.Id, now) : "")
                    + " front=" + this._activeClient.Title;
                if (minimized)
                {
                    // Lands directly under the nearest client ahead of it that is up, or under the client in front;
                    // KeepStackOrder keeps the most likely next client directly under the client in front
                    IntPtr under = active;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        if (this._prewarm.IsPrewarmed(wanted[j].Id) && !this._windowManager.IsWindowMinimized(wanted[j].Id))
                        {
                            under = wanted[j].Id;
                            break;
                        }
                    }
                    this.HoldPrewarmTransitions(view.Id, view.Title, false, now);
                    this._windowManager.ShowWindowNoActivate(view.Id);
                    this._windowManager.PlaceBelowNoActivate(view.Id, under);
                    this._prewarmSteal.ArmRestore(view.Id, now);
                    if (depth > 1)
                    {
                        this._prewarmStagger.Posted(view.Id, now);
                    }
                    this.SetPrewarmed(view, true, detail, now);
                }
                else
                {
                    // Not minimized (yet): only kept from being minimized
                    this.SetPrewarmed(view, false, detail, now);
                }
            }
            return false;
        }

        // Clients kept ahead at most (UnminimizeNextInCycleDepth, 1-3)
        private int PrewarmDepth => PrewarmPace.ClampDepth(this._configuration.UnminimizeNextInCycleDepth);

        // The clients to keep ahead of the given client, count at most: the one the cycle key will most likely switch to
        // next (the priority boost's "next"), then where that same key goes from there, and so on (see PrewarmChain)
        private List<IThumbnailView> PredictPrewarmChain((IntPtr Handle, string Title) front, int count)
        {
            var key = this.PredictNextClients(front).FirstOrDefault(p => p.Order != null);
            if (key.View == null)
            {
                return new List<IThumbnailView>();
            }

            this._thumbnailViews.TryGetValue(front.Handle, out IThumbnailView frontView);
            return PrewarmChain.Build(key.View, view => this.FindNextClient(key.Order, key.IsForwards, (view.Id, view.Title))?.Client.Value, frontView, count);
        }

        // For the prewarm lines: which client ahead this is (1: the next one), and the depth
        private string PrewarmAheadDetail(int ahead, int depth)
        {
            return " ahead=" + ahead + " depth=" + depth;
        }

        // For the prewarm lines after a hit: the time from the hit's switch to this prewarm, whether the one-shot timer ran
        // this check (timer) or a regular check did (check), and how many checks the timer has run since the hit (1: only
        // the first, at the earliest prewarm). Nothing after any other switch
        private string PrewarmAfterHitDetail(DateTime now, bool afterHit)
        {
            int? sinceHit = this._prewarmAfterHit.SinceHitMs(now);
            return sinceHit.HasValue
                ? " since_hit_ms=" + sinceHit.Value + " after_hit=" + (afterHit ? "timer" : "check") + " after_hit_tries=" + this._prewarmAfterHit.Tries
                : "";
        }

        // After a hit: the one-shot timer set for the earliest prewarm (see PrewarmAfterHit)
        private void StartPrewarmAfterHitTimer()
        {
            this._prewarmAfterHitTimer.Stop();
            int waitMs = this._prewarmAfterHit.WaitMs(this._clock.UtcNow);
            if (waitMs > 0)
            {
                this._prewarmAfterHitTimer.Interval = TimeSpan.FromMilliseconds(waitMs);
                this._prewarmAfterHitTimer.Start();
            }
        }

        // No prewarm on the one-shot timer: a new key, the setting off, a profile switch, the client in front closed,
        // EVE-O closing. The regular checks go on
        private void CancelPrewarmAfterHit()
        {
            if (this._prewarmAfterHit.Armed || this._prewarmAfterHitTimer.IsEnabled)
            {
                this._prewarmAfterHit.Cancel();
                this._prewarmAfterHitTimer.Stop();
            }
        }

        // The one-shot timer after a hit: the regular check, run now (on the UI thread, as the stack timer's). Stopped at
        // the gates of a switch not settled yet: run again shortly (see PrewarmAfterHit)
        private void PrewarmAfterHitTick()
        {
            this._prewarmAfterHitTimer.Stop();
            switch (this._prewarmAfterHit.Fire(this._clock.UtcNow))
            {
                case PrewarmAfterHit.Tick.Early:
                    // The system timer fired before the due time: never earlier than that
                    this.StartPrewarmAfterHitTimer();
                    break;
                case PrewarmAfterHit.Tick.Due:
                    if (this.UpdatePrewarm(true) && this._prewarmAfterHit.NotSettled(this._clock.UtcNow).HasValue)
                    {
                        this.StartPrewarmAfterHitTimer();
                    }
                    break;
            }
        }

        // Why this client may not be prewarmed under the client in front; null if it may
        private string PrewarmBlockReason(IThumbnailView view, IntPtr front)
        {
            if (this._configuration.IsPriorityClient(view.Title))
            {
                return "priority";
            }
            if (view.IsExcludedFromCycleGroup)
            {
                return "excluded";
            }
            if (view.IsPreventPreviews() || this._configuration.IsThumbnailDisabled(view.Title))
            {
                return "not previewed";
            }
            if (!this._windowManager.IsShownAndNotCloaked(view.Id))
            {
                return "hidden";
            }
            if (this._prewarmDeclined.Contains(view.Id))
            {
                return "declined";
            }
            // Only on the stack of the client in front: its restored rectangle has to overlap that client by the stack
            // rule (WindowManager.Overlaps: 16 px each way and 10% of the smaller window), so a client that overlaps it only
            // in part is restored too, and shows where it sticks out
            if (!this._windowManager.OverlapsWhenRestored(view.Id, front))
            {
                return "other stack";
            }
            return null;
        }

        // restored: the prewarm posted the restore; otherwise the client was not minimized and is only kept restored
        private void SetPrewarmed(IThumbnailView view, bool restored, string detail, DateTime now)
        {
            PrewarmEpisode episode = this._prewarm.Begin(view.Id, view.Title, restored, !this._windowManager.IsWindowMinimized(view.Id), detail, now);
            view.SetToMinimize(false);
            if (restored && !episode.SeenRestored)
            {
                this.StartPrewarmRestoreTimer();
            }
        }

        private void StartPrewarmRestoreTimer()
        {
            if (!this._prewarmRestoreTimer.IsEnabled)
            {
                this._prewarmRestoreTimer.Start();
            }
        }

        // After a prewarm restore is posted: re-checks that client every 25 ms with IsWindowMinimized until it is seen up,
        // calling SeenUp at once so the first-frame allowance is counted from when the restore actually happened rather
        // than when the next regular check runs. Bounded by RESTORE_BOUND_MS or when the episode ends.
        private void PrewarmRestoreTimerTick()
        {
            DateTime now = this._clock.UtcNow;
            bool pending = false;

            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                if ((episode.How != "restored") || episode.SeenRestored)
                {
                    continue;
                }

                if ((now - episode.At).TotalMilliseconds >= PrewarmReminimizes.RESTORE_BOUND_MS)
                {
                    continue;
                }

                if (!this._thumbnailViews.ContainsKey(episode.Handle))
                {
                    continue;
                }

                if (!this._windowManager.IsWindowMinimized(episode.Handle))
                {
                    episode.SeenUp(now);
                }
                else
                {
                    pending = true;
                }
            }

            if (this._prewarmStagger.InFlight)
            {
                this._prewarmStagger.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), now);
            }

            if (!pending)
            {
                this._prewarmRestoreTimer.Stop();
            }
        }

        // A prewarmed client closed, got minimized by someone else (Ctrl+click on its thumbnail, Windows, another program)
        // or its restore was never seen carried out: no longer prewarmed, and not prewarmed again until the next switch
        private void CheckPrewarmedWindows(DateTime now)
        {
            // The ones in their grace period too, for the transitions hold of their minimize (see PostPrewarmMinimize)
            foreach (PrewarmEpisode grace in this._prewarm.Grace)
            {
                if (!this._thumbnailViews.ContainsKey(grace.Handle))
                {
                    this._prewarm.End(grace, false, "closed", "reminimized=0", now);
                    continue;
                }

                if (!this._windowManager.IsWindowMinimized(grace.Handle))
                {
                    grace.SeenUp(now);
                }
            }

            foreach (PrewarmEpisode prewarmed in this._prewarm.Prewarmed)
            {
                if (!this._thumbnailViews.TryGetValue(prewarmed.Handle, out IThumbnailView view))
                {
                    this._prewarm.End(prewarmed, false, "closed", "reminimized=0", now);
                    continue;
                }

                if (!this._windowManager.IsWindowMinimized(prewarmed.Handle))
                {
                    prewarmed.SeenUp(now);
                    continue;
                }

                if (prewarmed.SeenRestored)
                {
                    this.DeclinePrewarm(prewarmed.Handle);
                    this._prewarm.End(prewarmed, false, "minimized", "reminimized=0", now);
                    continue;
                }

                // Minimized while the restore is still on its way is expected, for a while. After that the client may be
                // hung with the restore still queued: a minimize is queued behind it, so it doesn't come up untracked later
                if ((now - prewarmed.At).TotalMilliseconds >= ThumbnailManager.PREWARM_TRANSITION_TIMEOUT_MS)
                {
                    this.DeclinePrewarm(prewarmed.Handle);
                    bool posted = this.PostPrewarmMinimize(view, true, now, out bool wasMinimized, restorePostedAt: prewarmed.At);
                    this._prewarm.End(prewarmed, false, "not restored", ThumbnailManager.ReminimizeDetail(posted, wasMinimized), now);
                }
            }
        }

        // Not prewarmed again until the next switch. With depth 1 only the last such client, as before the depth existed
        private void DeclinePrewarm(IntPtr handle)
        {
            if (this.PrewarmDepth <= 1)
            {
                this._prewarmDeclined.Clear();
            }
            this._prewarmDeclined.Add(handle);
        }

        // The prewarmed clients not in wanted (the clients wanted ahead now: the chain up to the depth), or that may no
        // longer be prewarmed, go into their grace period. Not the one that has the foreground (skipForeground;
        // IntPtr.Zero: none skipped)
        private void ReleaseUnwantedPrewarm(List<IThumbnailView> wanted, IntPtr skipForeground, DateTime now)
        {
            IThumbnailView next = wanted.FirstOrDefault();
            foreach (PrewarmEpisode prewarmed in this._prewarm.Prewarmed)
            {
                if ((skipForeground != IntPtr.Zero) && (prewarmed.Handle == skipForeground))
                {
                    continue;
                }

                IThumbnailView view = wanted.FirstOrDefault(v => v.Id == prewarmed.Handle);
                string reason = (next == null) ? "no prediction"
                    : (view == null) ? "prediction moved"
                    : this._hotkeyHold.IsToggledOff ? "hotkeys off"
                    : this.PrewarmBlockReason(view, this._activeClient.Handle);
                if (reason != null)
                {
                    this.ReleasePrewarm(prewarmed, reason, next?.Title, now);
                }
            }
        }

        // A prewarmed client is not needed any more: minimized again once its grace period is over. With depth 1 only one
        // client is in its grace period at a time: one there already is minimized now. With more, at most depth of them:
        // the oldest over that is minimized now, or once a switch's foreground handover is over (EnforcePrewarmCaps)
        private void ReleasePrewarm(PrewarmEpisode episode, string reason, string nextTitle, DateTime now)
        {
            int depth = this.PrewarmDepth;
            int graceCap = PrewarmCaps.Grace(depth);
            while (this._prewarm.GraceCount >= graceCap)
            {
                if ((depth > 1) && this.PrewarmHandoverInProgress(now))
                {
                    break;
                }
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }

            this._prewarm.Release(episode, reason, "grace_ms=" + ThumbnailManager.PREWARM_GRACE_MS + " next=" + (nextTitle ?? ""),
                now.AddMilliseconds(ThumbnailManager.PREWARM_GRACE_MS), now, (depth > 1) ? int.MaxValue : graceCap);
        }

        // Clients up because of the prewarm over what the depth allows (PrewarmCaps): the oldest in their grace period are
        // minimized again (replaced). Not called during a switch's foreground handover
        private void EnforcePrewarmCaps(int depth, DateTime now)
        {
            while ((this._prewarm.GraceCount > 0)
                && ((this._prewarm.GraceCount > PrewarmCaps.Grace(depth)) || (this._prewarm.Restored > PrewarmCaps.Total(depth))))
            {
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }
        }

        // Room for one more client up because of the prewarm (PrewarmCaps): the oldest in their grace period are minimized
        // again to make it, but not during a switch's foreground handover. false: no room now
        private bool MakeRoomForPrewarm(int depth, bool handover, DateTime now)
        {
            while (this._prewarm.Restored + 1 > PrewarmCaps.Total(depth))
            {
                if ((this._prewarm.GraceCount == 0) || handover)
                {
                    return false;
                }
                this.ReminimizePrewarm(this._prewarm.Grace[0], "replaced", now);
            }
            return true;
        }

        private bool PrewarmHandoverInProgress(DateTime now)
        {
            return this._prewarmHandover.InProgress(this._windowManager.GetForegroundWindowHandle(), this._activeClient.Handle, now);
        }

        // Minimizes a client the prewarm restored or kept restored, and ends its episode (wasted, for this reason). true
        // if a minimize was posted
        private bool ReminimizePrewarm(PrewarmEpisode episode, string reason, DateTime now)
        {
            if (!this._thumbnailViews.TryGetValue(episode.Handle, out IThumbnailView view))
            {
                this._prewarm.End(episode, false, "closed", "reminimized=0", now);
                return false;
            }

            bool posted = this.PostPrewarmMinimize(view, !episode.SeenRestored, now, out bool wasMinimized, restorePostedAt: episode.At);
            this._prewarm.End(episode, false, reason, ThumbnailManager.ReminimizeDetail(posted, wasMinimized), now);
            return posted;
        }

        // Posts a minimize without activation to a client the prewarm restored or kept restored; not to the client in
        // front, and only while minimize inactive clients is on (never a priority client). restorePending: the prewarm's
        // restore of it has not been seen carried out; restorePostedAt: when that restore was posted (the episode's
        // prewarm). evenInForeground: also when it has the foreground (after Minimize all, see HandlePrewarmSteal). true if
        // posted
        private bool PostPrewarmMinimize(IThumbnailView view, bool restorePending, DateTime now, out bool wasMinimized, bool evenInForeground = false, DateTime? restorePostedAt = null)
        {
            wasMinimized = false;
            IntPtr handle = view.Id;
            if ((handle == this._activeClient.Handle) || (!evenInForeground && (handle == this._windowManager.GetForegroundWindowHandle()))
                || !this._configuration.MinimizeInactiveClients || this._configuration.IsPriorityClient(view.Title))
            {
                return false;
            }

            wasMinimized = this._windowManager.IsWindowMinimized(handle);
            this.HoldPrewarmTransitions(handle, view.Title, true, now, restorePending);
            // ShowWindowAsync(SW_SHOWMINNOACTIVE) only: the window's own transitions flag covers it (the style's, or the
            // hold above), and the system-wide animation setting is left alone
            this._windowManager.MinimizeWindowNoActivate(handle, AnimationStyle.NoAnimationEve);
            // Still minimized with the prewarm's restore to come: carried out after that restore (see PrewarmReminimizes)
            this._prewarmReminimizes.Posted(handle, now, wasMinimized && restorePending, restorePostedAt);
            return true;
        }

        private static string ReminimizeDetail(bool posted, bool wasMinimized)
        {
            return "reminimized=" + (posted ? "1" : "0") + (posted ? " was_minimized=" + (wasMinimized ? "1" : "0") : "");
        }

        // The setting went off: the prewarmed clients and the ones in their grace period are minimized again now (or only
        // forgotten, when minimize inactive clients went off)
        private void DropPrewarm(string reason, bool reminimize)
        {
            DateTime now = this._clock.UtcNow;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                if (reminimize)
                {
                    this.ReminimizePrewarm(episode, reason, now);
                }
                else
                {
                    this._prewarm.End(episode, false, reason, "reminimized=0", now);
                }
            }
        }

        // Is the client prewarmed, or in its grace period (minimize inactive clients and lazy minimize leave it alone)
        private bool IsKeptByPrewarm(IntPtr handle)
        {
            return this._prewarm.Find(handle) != null;
        }

        // At a switch, before the client being left is minimized: is it one of the clients wanted ahead of the new one (with
        // depth 1: the client the cycle key will most likely switch to from the new one), and may it be prewarmed? Then it
        // is kept restored instead of being minimized and restored again (a group of two clients, or back and forth; with a
        // larger depth, a group no larger than the depth + 1)
        private bool PrewarmKeepsLeftClient((IntPtr Handle, string Title) newClient)
        {
            if (!this.PrewarmEnabled)
            {
                return false;
            }

            // Not another program's window (a browser): it isn't minimized when left (see SwitchActiveClient), so there is
            // nothing to keep it from
            IntPtr left = this._activeClient.Handle;
            if ((left == IntPtr.Zero) || (left == newClient.Handle) || !this._thumbnailViews.TryGetValue(left, out IThumbnailView view)
                || this._hotkeyHold.IsToggledOff || this._prewarmRefreshRunning || this._windowManager.IsWindowMinimized(left)
                || this._prewarmReminimizes.IsPending(left, this._clock.UtcNow) || this._otherProgramWindows.Contains(left))
            {
                return false;
            }

            return this.PredictPrewarmChain(newClient, this.PrewarmDepth).Any(v => v.Id == left) && (this.PrewarmBlockReason(view, newClient.Handle) == null);
        }

        // EVE-O starts an activation of this client (a cycle key, its thumbnail or own hotkey, a handover), before anything
        // activates it: for the steal guard, which also arms the client of the activation before, if that one's restore is
        // still to come, or its activation (up at its switch: late activation, SW-10) (see PrewarmStealGuard). With the
        // prewarm off too; the input is then watched while it is armed
        private void NotePrewarmActivation(IntPtr handle, DateTime now)
        {
            this.RestoreBehindPendingMinimize(handle, "activation");

            IntPtr superseded = this._prewarmSteal.Activating(handle, this._windowManager.IsWindowMinimized(handle), this._windowManager.GetForegroundWindowHandle(),
                h => this._windowManager.IsWindowMinimized(h), now);
            if ((superseded == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(superseded, out IThumbnailView view))
            {
                return;
            }

            this._mouseReleaseGate.WatchActivationInput = true;
            // Minimized: armed for its restore; up: for its activation (see PrewarmStealGuard.LateActivationPending)
            this.WritePrewarmLog(view.Title, "armed", this._windowManager.IsWindowMinimized(superseded) ? "superseded restore" : "superseded activation",
                "by=" + (this._thumbnailViews.TryGetValue(handle, out IThumbnailView by) ? by.Title : ""));
        }

        // A switch EVE-O starts (a cycle key, or a client's thumbnail or own hotkey): noted before anything restores the
        // new client, for TakePrewarmSwitchStart. With the prewarm off too, for the steal guard's superseded restores (see
        // PrewarmSwitchPending); TakePrewarmSwitchStart uses it only with the prewarm on
        private void NotePrewarmSwitchStart(IntPtr handle, string via)
        {
            if ((handle == IntPtr.Zero) || (handle == this._activeClient.Handle))
            {
                return;
            }

            this._prewarmSwitchStart = (handle, this._windowManager.IsWindowMinimized(handle), via, this._clock.UtcNow);
        }

        // The client of a switch EVE-O started (NotePrewarmSwitchStart) whose SwitchActiveClient hasn't run yet: the
        // thumbnail path activates on a pool thread first. IntPtr.Zero if none
        private IntPtr PrewarmSwitchPending(DateTime now)
        {
            var start = this._prewarmSwitchStart;
            return ((start.Handle != IntPtr.Zero) && ((now - start.At).TotalMilliseconds < ThumbnailManager.PREWARM_SWITCH_START_MS)) ? start.Handle : IntPtr.Zero;
        }

        // At a switch, before ActivateWindow: was the new client minimized when the switch began, and how did it start
        // (key, thumbnail, other). A switch EVE-O didn't start (a click in the window, alt-tab, Windows handing focus
        // over) is found only after Windows has brought the client up, so it counts as having restored it, unless the
        // prewarm kept it up or it is a priority client (never minimized by EVE-O). LeftMinimized: such a switch with the
        // client being left minimized, i.e. the user minimized the client in front and Windows handed focus to the next
        // window down
        private (bool WasMinimized, string Via, bool LeftMinimized) TakePrewarmSwitchStart(IntPtr handle, string title)
        {
            var start = this._prewarmSwitchStart;
            this._prewarmSwitchStart = (IntPtr.Zero, false, null, default(DateTime));
            if (!this.PrewarmActive)
            {
                return (false, "", false);
            }

            DateTime now = this._clock.UtcNow;
            if ((start.Handle == handle) && ((now - start.At).TotalMilliseconds < ThumbnailManager.PREWARM_SWITCH_START_MS))
            {
                return (start.WasMinimized, start.Via, false);
            }

            bool wasMinimized;
            if (this._windowManager.IsWindowMinimized(handle))
            {
                wasMinimized = true;
            }
            else
            {
                var view = this.GetClientByPointer(handle);
                bool pendingLazyMinimize = (view != null) && view.IsMinimizeIfRequired();
                if (pendingLazyMinimize || (this._activeClient.Handle == IntPtr.Zero) || this._otherProgramWindows.Contains(handle))
                {
                    wasMinimized = false;
                }
                else
                {
                    wasMinimized = !this.IsKeptByPrewarm(handle) && !this._configuration.IsPriorityClient(title);
                }
            }
            IntPtr left = this._activeClient.Handle;
            bool leftMinimized = (left != IntPtr.Zero) && (left != handle) && this._thumbnailViews.ContainsKey(left) && this._windowManager.IsWindowMinimized(left);
            return (wasMinimized, "other", leftMinimized);
        }

        // A minimize the prewarm posted to this client, not seen carried out yet
        private bool IsPrewarmReminimizePending(IntPtr handle)
        {
            return (this._prewarmReminimizes.Count > 0) && this._prewarmReminimizes.IsPending(handle, this._clock.UtcNow);
        }

        // A switch to a client with a minimize from the prewarm not seen carried out. A restore an ActivateWindow of this
        // switch posted (it found the window minimized) is queued after that minimize and covers it. Otherwise
        // ActivateWindow found it not minimized and posted no restore, and the minimize would then land on the client in
        // front: a restore is queued after it. Not when a restore was posted already: the minimize may have been carried
        // out and that restore too, and a second SW_RESTORE would take a maximized client out of maximized
        private void ResolvePendingReminimize(IntPtr handle, string title, bool restorePosted, string via)
        {
            this._prewarmReminimizes.Forget(handle);
            if (restorePosted)
            {
                return;
            }

            this._windowManager.RestoreWindowAsync(handle);
            this.WritePrewarmLog(title, "restore", "reminimize pending", "via=" + via);
        }

        private void ObservePrewarmReminimizes()
        {
            if (this._prewarmReminimizes.Count == 0)
            {
                return;
            }

            this._prewarmReminimizes.Observe(handle => !this._thumbnailViews.ContainsKey(handle), handle => this._windowManager.IsWindowMinimized(handle), this._clock.UtcNow);
        }

        // The client in front minimized and restored again without a switch: the next prewarm waits for its first frame
        // after that restore, as after a switch that restored it (see PrewarmFrontRestore). Every stack timer tick, so a
        // quick minimize and restore is seen too
        private void ObservePrewarmFrontRestore()
        {
            IntPtr active = this._activeClient.Handle;
            if ((active == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(active) || !this._prewarmFrontRestore.Observe(this._windowManager.IsWindowMinimized(active)))
            {
                return;
            }

            DateTime notBefore = PrewarmTiming.EarliestPrewarm(this._clock.UtcNow, true);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmFrontWasMinimized = true;
                this._prewarmFrontStallMs = 0;
                this._prewarmSettleMs = PrewarmTiming.SettleMs(true);
            }
        }

        // A switch has happened (the active client is the new one): landed on a prewarmed client, or on one in its grace
        // period; the client left is kept restored if PrewarmKeepsLeftClient said so. The next prewarm waits for the switch
        // to settle: after a hit PREWARM_AFTER_HIT_MS (and the rest of the new client's first frame, if the prewarm's
        // restore of it was seen carried out less than that ago), after a switch that had to restore the new client its
        // first frame and PREWARM_SETTLE_MS
        private void PrewarmAfterSwitch((IntPtr Handle, string Title) left, bool keepLeft, (bool WasMinimized, string Via, bool LeftMinimized) sw)
        {
            DateTime now = this._clock.UtcNow;
            this._prewarmFrontMinimize.Switched();
            this._prewarmFrontRestore.Switched();
            this._prewarmFrontHandover.Switched();
            this._prewarmHandover.Switched(now);
            this._prewarmSteal.Switched();
            this._prewarmStagger.Switched();

            PrewarmEpisode landed = this._prewarm.Find(this._activeClient.Handle);
            DateTime? frontFirstFrameDue = sw.WasMinimized ? null : landed?.FirstFrameDue;
            this._prewarmSwitchAt = now;
            this._prewarmFrontWasMinimized = sw.WasMinimized;
            this._prewarmNotBefore = PrewarmTiming.EarliestPrewarm(now, sw.WasMinimized, frontFirstFrameDue);
            this._prewarmSettleMs = PrewarmTiming.SettleMs(sw.WasMinimized);
            this._prewarmFrontStallMs = sw.WasMinimized ? 0
                : Math.Max(0, (int)(this._prewarmNotBefore - now).TotalMilliseconds - ThumbnailManager.PREWARM_AFTER_HIT_MS);
            // After a hit the prewarm may start sooner than the next regular check
            if (this._prewarmNotBefore < this._prewarmNextCheck)
            {
                this._prewarmNextCheck = this._prewarmNotBefore;
            }
            // A cycle key that landed on a client the prewarm had up: the next prewarm on the one-shot timer, right at the
            // earliest prewarm, since a regular check may have run meanwhile and put the next one up to PREWARM_CHECK_MS
            // later (see PrewarmAfterHit). Any other switch cancels it
            bool hit = this.PrewarmEnabled && (sw.Via == "key") && !sw.WasMinimized && !sw.LeftMinimized && (landed != null);
            if (this._prewarmAfterHit.Switched(hit, now, this._prewarmNotBefore).HasValue)
            {
                this.StartPrewarmAfterHitTimer();
            }
            else
            {
                this._prewarmAfterHitTimer.Stop();
            }
            this._prewarmAfterMinimizeAll = false;
            this._prewarmAfterFrontMinimize = false;
            this._prewarmDeclined.Clear();
            this._prewarmSkipsLogged.Clear();

            if (landed != null)
            {
                if (sw.LeftMinimized)
                {
                    // Not picked: the user minimized the client in front, and Windows gave focus to the window below
                    this._prewarm.End(landed, false, "front minimized", "via=" + sw.Via, now);
                }
                else
                {
                    // restored_seen: the prewarm's restore had been carried out before the switch (0: the key came first)
                    bool seenRestored = landed.SeenRestored || !sw.WasMinimized;
                    this._prewarm.End(landed, true, this._prewarm.IsGrace(landed) ? "grace" : "prewarmed",
                        "via=" + sw.Via + " restored_seen=" + (seenRestored ? "1" : "0"), now);
                }
            }

            if (keepLeft && this._thumbnailViews.TryGetValue(left.Handle, out IThumbnailView view))
            {
                // The prewarmed clients no longer wanted ahead go into their grace period now (with depth 1: the one
                // prewarmed, which the client left replaces)
                int depth = this.PrewarmDepth;
                List<IThumbnailView> wanted = this.PredictPrewarmChain(this._activeClient, depth);
                this.ReleaseUnwantedPrewarm(wanted, IntPtr.Zero, now);
                int ahead = wanted.FindIndex(v => v.Id == left.Handle) + 1;
                this.SetPrewarmed(view, false, "since_switch_ms=0 left=1" + this.PrewarmAheadDetail(ahead, depth) + " front=" + this._activeClient.Title, now);
            }
        }

        // Minimize all: nothing is prewarmed until the next switch. The prewarm's clients (still in the ledger, see
        // PrewarmAfterMinimizeAll) are minimized first; their handles
        private List<IntPtr> PrewarmBeforeMinimizeAll()
        {
            this._prewarmAfterMinimizeAll = true;

            // A transitions hold waiting for a restore now waits for the minimize (after the restore, if that is still to
            // come)
            DateTime now = this._clock.UtcNow;
            foreach (IntPtr handle in this._prewarmTransitionHolds.Keys.ToList())
            {
                this._prewarmTransitionHolds[handle] = PrewarmTransitionHold.Next(this._prewarmTransitionHolds[handle], true, this._windowManager.IsWindowMinimized(handle), now);
            }

            return this._prewarm.All
                .Where(e => this._thumbnailViews.ContainsKey(e.Handle))
                .Select(e => e.Handle)
                .ToList();
        }

        // After Minimize all's own minimizes: a restore posted by the prewarm and not carried out yet is carried out after
        // them (a no-op on a window still minimized), and the client would come up again untracked. A minimize queued
        // behind it covers that; the prewarm's episodes end here
        private void PrewarmAfterMinimizeAll()
        {
            DateTime now = this._clock.UtcNow;
            // Until the next switch, the foreground on one of the prewarm's clients is not a switch (see PrewarmStealGuard)
            if (this.PrewarmActive)
            {
                this._prewarmSteal.ArmMinimizeAll(this._prewarm.All.Select(e => e.Handle).Concat(this._prewarmReminimizes.Pending(now)), now);
            }
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                this.ReminimizePrewarm(episode, "minimize all", now);
            }
        }

        // Ctrl+click on the thumbnail of the client in front: the prewarm's clients are minimized again first, so Windows
        // doesn't hand focus to one of them, and nothing is prewarmed until the next switch. The handles for the caller
        // to wait on: every minimize of the prewarm not seen carried out, so the ones just posted, the ones posted
        // shortly before (grace over, replaced) and those an earlier Ctrl+click is still waiting on (a double click,
        // which finds the ledger empty)
        private List<IntPtr> PrewarmBeforeFrontMinimize(IntPtr handle)
        {
            if ((this._prewarm.IsEmpty && (this._prewarmReminimizes.Count == 0))
                || ((handle != this._activeClient.Handle) && (handle != this._windowManager.GetForegroundWindowHandle())))
            {
                return new List<IntPtr>();
            }

            DateTime now = this._clock.UtcNow;
            bool hadEpisodes = !this._prewarm.IsEmpty;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                this.ReminimizePrewarm(episode, "front minimized", now);
            }

            List<IntPtr> waitFor = this._prewarmReminimizes.Pending(now).Where(h => h != handle).ToList();
            if (hadEpisodes || (waitFor.Count > 0))
            {
                // Also while waiting: a client prewarmed meanwhile would be the one Windows hands focus to
                this._prewarmAfterFrontMinimize = true;
            }
            return waitFor;
        }

        // Until these clients are minimized (or gone), PREWARM_FRONT_MINIMIZE_WAIT_MS at most; a client in its first-frame
        // stall carries out a minimize only once that is over. One still minimized with the prewarm's restore to come
        // (see PrewarmReminimizes) doesn't hold it up: Windows doesn't hand focus to a minimized window, and that restore
        // doesn't activate
        private async Task WaitUntilMinimized(List<IntPtr> handles)
        {
            DateTime until = this._clock.UtcNow.AddMilliseconds(ThumbnailManager.PREWARM_FRONT_MINIMIZE_WAIT_MS);
            while (handles.Any(h => this._thumbnailViews.ContainsKey(h) && !this._windowManager.IsWindowMinimized(h)) && (this._clock.UtcNow < until))
            {
                await this._clock.Delay(ThumbnailManager.PREWARM_FRONT_MINIMIZE_POLL_MS);
            }
        }

        // Minimize all: the clients with a restore of the prewarm to come (minimized, the restore not seen carried out),
        // with when it was posted: the prewarmed client or the one in its grace period, and those whose minimize from the
        // prewarm waits for such a restore (PrewarmReminimizes). None unless the prewarm is on or still has something to
        // finish. Minimize all waits only for the ones whose restore may still be queued (PrewarmMinimizeAllWait); a
        // minimize from the prewarm that can't be pending any more (lab, r016: a restore and the minimize queued behind it
        // at an earlier Minimize all, carried out between two looks, and then kept pending for 15 s) is dropped before
        // (PrewarmReminimizes.Observe)
        private List<(IntPtr Handle, DateTime RestorePostedAt)> PrewarmRestoresToCome()
        {
            var clients = new List<(IntPtr Handle, DateTime RestorePostedAt)>();
            if (!this.PrewarmActive)
            {
                return clients;
            }

            DateTime now = this._clock.UtcNow;
            foreach (PrewarmEpisode episode in this._prewarm.All)
            {
                if ((episode.How == "restored") && !episode.SeenRestored && this._thumbnailViews.ContainsKey(episode.Handle)
                    && this._windowManager.IsWindowMinimized(episode.Handle))
                {
                    clients.Add((episode.Handle, episode.At));
                }
            }
            foreach (var pending in this._prewarmReminimizes.PendingRestoreFirst(now))
            {
                if (!clients.Any(c => c.Handle == pending.Handle) && this._thumbnailViews.ContainsKey(pending.Handle)
                    && this._windowManager.IsWindowMinimized(pending.Handle))
                {
                    clients.Add(pending);
                }
            }
            return clients;
        }

        // Minimize all while a restore of the prewarm may still be queued (a busy client carries it out up to a few hundred
        // ms after it was posted, then its first frame blocks it): Minimize all's own minimize is a no-op on the window
        // still minimized, the restore lands later, and the minimize queued behind it only after the first frame.
        // Minimizing the client in front meanwhile hands the focus to that client, the one still up, and EVE-O then
        // followed it as a switch (lab, r015 and local-021: 8 of 44 cases). So: the prewarm's clients that are up are
        // minimized now, the others get their minimize queued behind the restore (PrewarmAfterMinimizeAll), and every
        // other client waits while one of those has been seen up and not minimized again yet, or has not been seen up
        // with its restore maybe still queued (see PrewarmMinimizeAllWait: RESTORE_BOUND_MS after the restore's post;
        // PrewarmMinimizeAllWait.MAX_MS at most). What the user does meanwhile wins, as for the Ctrl+click
        // (PrewarmFrontMinimize): after a switch or an activation EVE-O started, the rest is not minimized. Nothing is
        // prewarmed until the next switch; a foreground on one of these clients meanwhile or later is not a switch
        // (PrewarmStealGuard)
        private async void MinimizeAllAfterPrewarmRestores(List<IntPtr> prewarmed, List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome)
        {
            List<IntPtr> toCome = restoresToCome.Select(c => c.Handle).ToList();
            var budget = new MinimizeBudget();
            foreach (IntPtr handle in prewarmed.Where(h => !toCome.Contains(h)))
            {
                this.MinimizeWaiting(handle, false, "minimize_all", budget);
            }
            this.PrewarmAfterMinimizeAll();

            var press = this._prewarmFrontMinimize.Note(false);
            DateTime pressAt = this._clock.UtcNow;
            var wait = new PrewarmMinimizeAllWait(restoresToCome, pressAt);
            await this.WaitUntilRestoredAndMinimized(wait);
            DateTime now = this._clock.UtcNow;
            int waitedMs = (int)(now - pressAt).TotalMilliseconds;

            string undone = this._prewarmFrontMinimize.Undone(press, false);
            if (undone != null)
            {
                this.WritePrewarmLog(this._activeClient.Title, "skip", "minimize all undone", "by=" + undone + " waited_ms=" + waitedMs);
                return;
            }

            foreach (IntPtr handle in toCome)
            {
                if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view))
                {
                    var result = wait.Result(handle);
                    this.WritePrewarmLog(view.Title, "waited", "minimize all", "waited_ms=" + waitedMs
                        + " done=" + ((result.Outcome == PrewarmMinimizeAllWait.Outcome.Done) ? "1" : "0")
                        + " end=" + PrewarmMinimizeAllWait.Name(result.Outcome)
                        + " seen_up=" + (result.SeenUp ? "1" : "0")
                        + " restore_posted_ms=" + result.RestorePostedMs
                        + " bound_ms=" + PrewarmReminimizes.RESTORE_BOUND_MS);
                }
            }

            // The rest as before; the prewarm's clients have their minimize already (one still to come is queued). A client
            // minimized already is skipped, as heavy's Minimize all does (PR #26): MinimizeWindow waits for each client to
            // take the minimize (SendMessage, or SetWindowPlacement), and for busy clients minimized already that held the
            // client in front back by about 550 ms in the lab (3-12 ms with the skip, r022). Before a client that is up is
            // minimized (it may hand the focus on), one more look: one of the prewarm's clients up now (its restore carried
            // out only after the wait, a client slower than the bound) waits for its minimize, queued behind that restore,
            // as above, until PrewarmMinimizeAllWait.MAX_MS after the press at most
            // The client in front first, as in MinimizeAllClients
            IntPtr front = this._windowManager.GetForegroundWindowHandle();
            foreach (var x in this._thumbnailViews.Reverse().OrderBy(v => (v.Key == front) ? 0 : 1).ToList())
            {
                // Another program's window (a browser) is left as it is, as in MinimizeAllClients
                if (prewarmed.Contains(x.Key) || toCome.Contains(x.Key) || this._otherProgramWindows.Contains(x.Key) || this._windowManager.IsWindowMinimized(x.Key))
                {
                    continue;
                }
                if (!await this.WaitForPrewarmClientsUpLate(restoresToCome, pressAt, press))
                {
                    return;
                }
                // Minimized during that wait: skipped too
                if (this._windowManager.IsWindowMinimized(x.Key))
                {
                    continue;
                }
                this.MinimizeWaiting(x.Value.Id, false, "minimize_all", budget, x.Key == front);
            }
        }

        // Minimize all, before a client that is up is minimized: the clients with the prewarm's restore to come that are up
        // now wait until they are minimized again (PrewarmMinimizeAllWait.MAX_MS after the press at most), logged as waited,
        // minimize all late. false if the user switched or EVE-O started an activation meanwhile: then the rest is not
        // minimized (skip, minimize all undone)
        private async Task<bool> WaitForPrewarmClientsUpLate(List<(IntPtr Handle, DateTime RestorePostedAt)> restoresToCome, DateTime pressAt, (int Switches, int Activations, bool WasForeground) press)
        {
            var up = restoresToCome.Where(c => this._thumbnailViews.ContainsKey(c.Handle) && !this._windowManager.IsWindowMinimized(c.Handle)).ToList();
            if (up.Count == 0)
            {
                return true;
            }

            DateTime from = this._clock.UtcNow;
            var wait = new PrewarmMinimizeAllWait(up, pressAt);
            await this.WaitUntilRestoredAndMinimized(wait);
            DateTime now = this._clock.UtcNow;
            string undone = this._prewarmFrontMinimize.Undone(press, false);
            if (undone != null)
            {
                this.WritePrewarmLog(this._activeClient.Title, "skip", "minimize all undone", "by=" + undone + " waited_ms=" + (int)(now - pressAt).TotalMilliseconds);
                return false;
            }

            foreach (var client in up)
            {
                if (this._thumbnailViews.TryGetValue(client.Handle, out IThumbnailView view))
                {
                    var result = wait.Result(client.Handle);
                    this.WritePrewarmLog(view.Title, "waited", "minimize all late", "waited_ms=" + (int)(now - from).TotalMilliseconds
                        + " done=" + ((result.Outcome == PrewarmMinimizeAllWait.Outcome.Done) ? "1" : "0")
                        + " end=" + PrewarmMinimizeAllWait.Name(result.Outcome)
                        + " since_press_ms=" + (int)(now - pressAt).TotalMilliseconds
                        + " restore_posted_ms=" + result.RestorePostedMs);
                }
            }
            return true;
        }

        // Looks at the clients every PrewarmMinimizeAllWait.POLL_MS until the wait is over (see PrewarmMinimizeAllWait)
        private async Task WaitUntilRestoredAndMinimized(PrewarmMinimizeAllWait wait)
        {
            while (wait.Observe(h => !this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h), this._clock.UtcNow))
            {
                await this._clock.Delay(PrewarmMinimizeAllWait.POLL_MS);
            }
        }

        // The refresh-minimized hotkey, with the prewarm on or off: true for a client left minimized because it is still its
        // thread's active window (see PrewarmStealGuard); logged as a skip
        private bool PrewarmRefreshSkips(IThumbnailView view)
        {
            if (view.IsPreventPreviews() || !this._windowManager.IsActiveInOwnThread(view.Id))
            {
                return false;
            }

            this.WritePrewarmLog(view.Title, "skip", "active in its thread", "refresh=1 front=" + this._activeClient.Title);
            return true;
        }

        // Is the foreground on this client a steal and not a switch (see PrewarmStealGuard)? Then it is handled here, and the
        // caller doesn't treat it as a switch: true. Every stack timer tick (UpdatePrewarm) and thumbnail refresh; only while
        // the guard is armed (the prewarm restored a client, Minimize all with the prewarm's clients, or a switch's restore
        // superseded by a later switch)
        private bool PrewarmForegroundStolen(IntPtr foreground)
        {
#if LINUX
            return false;
#else
            if (!this._prewarmSteal.IsArmed)
            {
                return false;
            }

            DateTime now = this._clock.UtcNow;
            var input = this._mouseReleaseGate.ActivationInput;
            PrewarmStealGuard.Judgement judgement = this._prewarmSteal.Judge(foreground, this._activeClient.Handle, input.LastDown, now, input.LastPress, this.PrewarmSwitchPending(now));
            switch (judgement.Verdict)
            {
                case PrewarmStealGuard.Verdict.Held:
                    return true;
                case PrewarmStealGuard.Verdict.Steal:
                    return this.HandlePrewarmSteal(foreground, judgement, now);
                case PrewarmStealGuard.Verdict.HandBackNotTaken:
                    this._prewarmSteal.Disarm(foreground);
                    if (this._thumbnailViews.TryGetValue(foreground, out IThumbnailView view))
                    {
                        this.WritePrewarmLog(view.Title, "stolen", "hand-back not taken", ThumbnailManager.StolenDetail(judgement, now) + " front=" + this._activeClient.Title);
                        this.AcceptPrewarmSteal(foreground, view.Title);
                    }
                    return true;
                default:
                    return false;
            }
#endif
        }

        // With the prewarm off, the steal guard's look at each stack timer tick, only while it has something to look after
        // (a switch's restore superseded by a later switch, see PrewarmStealGuard): as UpdatePrewarm's with it on
        private void LookAfterSupersededRestores()
        {
            if (!this._prewarmSteal.IsWatching)
            {
                return;
            }

            DateTime now = this._clock.UtcNow;
            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            this._prewarmSteal.Observe(foreground, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now);
            this.MinimizeSupersededUp(foreground, now);
            this.PrewarmForegroundStolen(foreground);
        }

        // The clients whose minimize waited for their superseded restore (PrewarmStealGuard.MinimizeWhenUp), up now and not
        // in the foreground: minimized as the client left by a switch is, by the lazy minimize, or else at once (without
        // activation, as the lazy minimize does)
        private void MinimizeSupersededUp(IntPtr foreground, DateTime now)
        {
            foreach (IntPtr handle in this._prewarmSteal.TakeMinimizeDue(foreground, this._activeClient.Handle, h => this._windowManager.IsWindowMinimized(h), h => !this._thumbnailViews.ContainsKey(h), now))
            {
                if (!this._configuration.MinimizeInactiveClients || this.IsKeptByPrewarm(handle) || !this._thumbnailViews.TryGetValue(handle, out IThumbnailView view)
                    || this._configuration.IsPriorityClient(view.Title) || this.IsOtherProgramWindow(view))
                {
                    continue;
                }

                if (this._configuration.UseLazyMinimize)
                {
                    view.SetToMinimize(true);
                }
                else
                {
                    bool wasMinimized = this._windowManager.IsWindowMinimized(handle);
                    this._windowManager.MinimizeWindowNoActivate(handle, this._configuration.EffectiveWindowsAnimationStyle);
                    this._postedMinimizes.Sent(handle, this._clock.UtcNow, wasMinimized);
                }
            }
        }

#if !LINUX
        // A steal, just seen:
        // - after Minimize all (until the next switch): not a switch, so the client is neither restored nor kept up; its
        //   minimize from the prewarm is queued already, or one is posted now
        // - otherwise, from the client in front while it is up (the foreground was on it, or on none, before): the
        //   foreground goes back to it through the switch's own activation (ActivateWindow), and the stolen client back
        //   under it, still restored ahead. Windows may refuse that (foreground lock, LastForegroundRefused): then EVE-O
        //   follows Windows (AcceptPrewarmSteal), so the keys go on from the window that has the keyboard, but the client
        //   that was in front is not minimized
        // - the same with an activation EVE-O started for another client (judgement.ActivatedFor: another group's key, a
        //   thumbnail, a client's own hotkey; while that client is still in front or being switched to): back to that
        //   client while it is up, whichever client had the foreground before
        // - a switch's restore superseded by a later switch (Kind.Superseded, the prewarm on or off): as the two above, the
        //   later switch's client being the one EVE-O activated; the stolen client is minimized once up, with Minimize
        //   inactive clients (MinimizeSupersededUp)
        // - anything else (the client in front minimized, or the foreground on another application before; see
        //   PrewarmStealGuard.HandBackTo): not handled here; as a switch EVE-O didn't start, as before
        // After a hand-back the stolen client goes back under the window on top of its own stack (see PlaceStolenBack)
        private bool HandlePrewarmSteal(IntPtr stolen, PrewarmStealGuard.Judgement judgement, DateTime now)
        {
            if (!this._thumbnailViews.TryGetValue(stolen, out IThumbnailView view))
            {
                this._prewarmSteal.Disarm(stolen);
                return false;
            }

            if ((judgement.Kind == PrewarmStealGuard.Kind.MinimizeAll) || ((judgement.Kind == PrewarmStealGuard.Kind.Restore) && this._prewarmAfterMinimizeAll))
            {
                bool posted = false;
                if (!this._windowManager.IsWindowMinimized(stolen) && !this._prewarmReminimizes.IsPending(stolen, now))
                {
                    posted = this.PostPrewarmMinimize(view, false, now, out bool _, true);
                }
                this.WritePrewarmLog(view.Title, "stolen", "minimize all", ThumbnailManager.StolenDetail(judgement, now) + " reminimized=" + (posted ? "1" : "0"));
                return true;
            }

            IntPtr front = PrewarmStealGuard.HandBackTo(judgement, stolen, this._activeClient.Handle, h => this._thumbnailViews.ContainsKey(h), h => this._windowManager.IsWindowMinimized(h));
            if ((front == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(front, out IThumbnailView frontView))
            {
                this._prewarmSteal.Disarm(stolen);
                return false;
            }

            this._windowManager.LastForegroundRefused = false;
            this._windowManager.ActivateWindow(front, this._configuration.EffectiveWindowsAnimationStyle, true);
            bool refused = this._windowManager.LastForegroundRefused;
            this._prewarmSteal.HandedBack(stolen, !refused);
            if (!refused)
            {
                string placed = this.PlaceStolenBack(stolen, front);
                this.WritePrewarmLog(view.Title, "stolen", (judgement.Kind != PrewarmStealGuard.Kind.Superseded) ? "handed back" : judgement.WasUp ? "superseded activation" : "superseded restore",
                    ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=0 placed=" + placed + " front=" + frontView.Title);
                return true;
            }

            this.WritePrewarmLog(view.Title, "stolen", "not handed back", ThumbnailManager.StolenDetail(judgement, now) + " foreground_refused=1 front=" + frontView.Title);
            this.AcceptPrewarmSteal(stolen, view.Title);
            return true;
        }

        // After a hand-back: the stolen client back under the window on top of its own stack, as KeepStackOrder anchors.
        // Returned for the log:
        // - front: the window handed back to is on its stack (the client in front, as before): under that window
        // - stack: that window is on another stack (another group's client on another monitor), and the stolen client is
        //   on top of its own: under the client window next down under it, the one it covers since the steal (placed
        //   under the window handed back to, it would stay above every window of its own monitor)
        // - none: left where it is (under a window already; or the window next down under it is another application's, or
        //   one of the prewarm's clients, which would then be on top instead)
        private string PlaceStolenBack(IntPtr stolen, IntPtr front)
        {
            if (this._windowManager.Overlaps(stolen, front))
            {
                this._windowManager.PlaceBelowNoActivate(stolen, front);
                return "front";
            }

            if (this._windowManager.GetWindowsAbove(stolen).Length > 0)
            {
                return "none";
            }
            IntPtr top = this._windowManager.GetFirstVisibleWindowBelow(stolen);
            if ((top == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(top) || this.IsKeptByPrewarm(top) || this._prewarmReminimizes.IsPending(top, this._clock.UtcNow))
            {
                return "none";
            }
            this._windowManager.PlaceBelowNoActivate(stolen, top);
            return "stack";
        }

        // Windows keeps the foreground on the stolen client: a switch to it (kept, via=stolen), with the client that was in
        // front left up (not minimized)
        private void AcceptPrewarmSteal(IntPtr stolen, string title)
        {
            this._prewarmSwitchStart = (stolen, true, "stolen", this._clock.UtcNow);
            this.SwitchActiveClient(stolen, title, false, true);
        }

        private static string StolenDetail(PrewarmStealGuard.Judgement judgement, DateTime now)
        {
            return "armed=" + ((judgement.Kind == PrewarmStealGuard.Kind.Restore) ? "restore" : (judgement.Kind == PrewarmStealGuard.Kind.Superseded) ? "superseded" : "minimize_all")
                + " since_armed_ms=" + (int)(now - judgement.ArmedAt).TotalMilliseconds
                + " since_restored_ms=" + (judgement.RestoredSeenAt.HasValue ? ((int)(now - judgement.RestoredSeenAt.Value).TotalMilliseconds).ToString() : "-1")
                + " before=" + ((judgement.Before == IntPtr.Zero) ? "none" : "0x" + judgement.Before.ToString("X"));
        }
#endif

        // The thumbnail refresh after the refresh-minimized hotkey has minimized its clients again (lazy minimize): the
        // prewarm may go on, once settled
        private void EndPrewarmRefresh()
        {
            // Not while the lazy minimize waits (the refreshed clients are still up), with UseLazyMinimize on or off
            if (!this._prewarmRefreshRunning || this._prewarmLazyMinimizeDeferred)
            {
                return;
            }

            this._prewarmRefreshRunning = false;
            DateTime notBefore = this._clock.UtcNow.AddMilliseconds(ThumbnailManager.PREWARM_SETTLE_MS);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
                this._prewarmSettleMs = ThumbnailManager.PREWARM_SETTLE_MS;
            }
        }

        // No minimize / restore animation from the prewarm under any style: NoAnimationEve has the flag on every client
        // already; under the other styles the window gets it for this one restore or minimize (see ClientTransitions),
        // and it is put back once the window has changed state (UpdatePrewarmTransitionHolds, PrewarmTransitionHold). The
        // system-wide setting (NoAnimationGlobal) is not used here: a restore or minimize posted to a client is carried
        // out by the client's own thread, later than a temporary system-wide switch would last, and the per-window flag
        // leaves every other window alone.
        private void HoldPrewarmTransitions(IntPtr handle, string title, bool minimize, DateTime now, bool restorePending = false)
        {
            bool isMinimized = this._windowManager.IsWindowMinimized(handle);
            if (this._clientTransitions.HoldOff(handle, title))
            {
                PrewarmTransitionHold? current = this._prewarmTransitionHolds.TryGetValue(handle, out PrewarmTransitionHold hold) ? hold : (PrewarmTransitionHold?)null;
                this._prewarmTransitionHolds[handle] = PrewarmTransitionHold.Next(current, minimize, isMinimized, now, restorePending);
            }
        }

        private void UpdatePrewarmTransitionHolds()
        {
            if (this._prewarmTransitionHolds.Count == 0)
            {
                return;
            }

            DateTime now = this._clock.UtcNow;
            foreach (var entry in this._prewarmTransitionHolds.ToList())
            {
                PrewarmTransitionHold hold = entry.Value;
                bool done = !this._thumbnailViews.ContainsKey(entry.Key) || hold.Step(this._windowManager.IsWindowMinimized(entry.Key), now);
                if (done)
                {
                    this._prewarmTransitionHolds.Remove(entry.Key);
                    this._clientTransitions.EndHold(entry.Key);
                }
                else
                {
                    this._prewarmTransitionHolds[entry.Key] = hold;
                }
            }
        }

        // One line per prewarm step; detail starts with prewarm_restored, the number of clients restored or kept restored
        // by the prewarm after this step (the prewarmed ones and the ones in their grace period)
        private void WritePrewarmLog(string client, string action, string reason, string detail)
        {
            int restored = this._prewarm.Restored;
            PrewarmLog.Value.Write(string.Join(",", this._clock.Now.ToString("HH:mm:ss.fff"), CsvLog.Quote(client), action, reason,
                CsvLog.Quote("prewarm_restored=" + restored + ((detail.Length > 0) ? " " + detail : ""))));
        }

        // Posts the wanted priority of every shown client: the active client gets the front boost; the clients the most
        // likely cycle key and the last-used cycle key would switch to get the CPU boost (two different clients after a
        // jump to a client of another group), and so do clients in PriorityBoostAlwaysCpu.
        private void UpdatePriorityBoost()
        {
            bool enabled = this._configuration.PriorityBoostEnabled;
            var next = new List<IThumbnailView>(2);
            if (enabled && this._configuration.PriorityBoostNextInCycle)
            {
                // Cycle keys only; a client's own hotkey is prepared in the stack but not boosted
                var predictions = this.PredictNextClients().Where(p => p.Order != null).ToList();
                if (predictions.Count > 0)
                {
                    next.Add(predictions[0].View);
                    IThumbnailView lastUsed = predictions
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

        // The client each key would switch to from the active client, the most likely key first:
        // 1. the cycle keys of the groups the active client is in: the most recently used first, then forward before
        //    backward, then profile order
        // 2. every other key, the most recently used first: the other groups' cycle keys and the clients' own hotkeys
        //    (such as each fleet's FC) once used; picking the client by its thumbnail counts as a use. Cycle keys never
        //    used: forward before backward, then profile order
        // A cycle key's client is worked out by FindNextClient like the key itself, so a prediction is exactly where that
        // key goes. A client's own hotkey has Order null. The ranking is KeyRanking's; this hands it the keys.
        internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients()
        {
            return this.PredictNextClients(this._activeClient);
        }

        // The same, from the given client instead of the active one; cached until inputs change
        internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients((IntPtr Handle, string Title) active)
        {
            if (this._predictionsCache.TryGetValue(active, out var cached))
            {
                return cached;
            }

            this.PredictionsComputationCount++;
            var result = this.ComputePredictions(active);
            this._predictionsCache[active] = result;
            return result;
        }

        internal List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> ComputePredictions((IntPtr Handle, string Title) active)
        {
            var candidates = new List<KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>>();
            int index = 0;
            foreach (var key in this._cycleKeys)
            {
                var next = this.FindNextClient(key.Order, key.IsForwards, active);
                if ((next != null) && (next.Value.Client.Key != active.Handle))
                {
                    candidates.Add(new KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>(
                        (key.Order, key.IsForwards, next.Value.Client.Value),
                        inGroupOfFront: this.CycleKeyContains(key.Order, active),
                        lastUse: this._cycleKeyLastUse.TryGetValue(key, out long used) ? used : 0,
                        isClientHotkey: false, isForwards: key.IsForwards, index: index));
                }
                index++;
            }

            // Clients with their own hotkey, once it has been used: the most recently picked ones, no more than a stack can
            // prepare (see KeyRanking.RecentPicks)
            var picks = KeyRanking.RecentPicks(this._thumbnailViews.Values
                .Where(view => (view.Id != active.Handle) && this._clientPickLastUse.ContainsKey(view.Title)
                    && (this._configuration.GetClientHotkey(view.Title) != Keys.None))
                .Select(view => (Item: view, LastUse: this._clientPickLastUse[view.Title], Index: index++)),
                ThumbnailManager.STACK_MAX_DEPTH);
            foreach (var pick in picks)
            {
                candidates.Add(new KeyCandidate<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)>(
                    (null, true, pick.Item),
                    inGroupOfFront: false, lastUse: pick.LastUse, isClientHotkey: true, isForwards: true, index: pick.Index));
            }

            return KeyRanking.Rank(candidates);
        }

        // Where the cycle key with this client order and direction goes from the given client: the next member after it,
        // or the first member when the client is not a member or is the last one; with the group's KeepPlace on and the
        // client not a member, the next member after the one last in front of the group instead, while that one is still
        // there. An empty order means every client, in the order EVE-O found them. null = nothing to switch to. The cycle
        // key and PredictNextClients both use this, so a prediction always matches the switch. The rule is
        // CycleKeyTarget's (with CycleGroupResume); this hands it the clients and the group's settings.
        private (KeyValuePair<IntPtr, IThumbnailView> Client, bool FromStart)? FindNextClient(Dictionary<string, int> cycleOrder, bool isForwards, (IntPtr Handle, string Title) active)
        {
            if (cycleOrder == null)
            {
                return null;
            }

            // With "Clients keep their character after logging off" the rules follow each window's key and whether it shows the
            // login screen now (see CycleIdentity); off, they go by title as before
            bool byIdentity = this._keepCharacters;
            List<CycleClient<KeyValuePair<IntPtr, IThumbnailView>>> clients = this._thumbnailViews
                .Select(x => new CycleClient<KeyValuePair<IntPtr, IThumbnailView>>(x.Key, x.Value.Title, x.Value.IsExcludedFromCycleGroup, x,
                    byIdentity && this.IsNamelessClient(x.Value), byIdentity ? this._identity.SeenOf(x.Key.ToInt64()) : 0))
                .ToList();
            bool keepPlace = this._cycleGroupsByOrder.TryGetValue(cycleOrder, out CycleGroupConfiguration group) && group.KeepPlace;
            (IntPtr Handle, string Title)? remembered = this._cycleGroupPlaces.TryGetValue(cycleOrder, out var place) ? place : ((IntPtr Handle, string Title)?)null;
            return CycleKeyTarget.Find(cycleOrder, isForwards, active, clients, this.IsSharedEntry, keepPlace, remembered,
                byIdentity ? new CycleIdentity(this.ReferenceOrders()) : null);
        }

        // The cycle groups' client orders for the login order: the group whose keys were used last first, then the groups
        // never used, in the profile's order (see CycleIdentity). A group of every client has no order to give
        private List<Dictionary<string, int>> ReferenceOrders()
        {
            return this._cycleGroupsByOrder.Keys
                .Where(order => order.Count > 0)
                .Select(order => (Order: order, LastUse: Math.Max(
                    this._cycleKeyLastUse.TryGetValue((order, true), out long forwards) ? forwards : 0,
                    this._cycleKeyLastUse.TryGetValue((order, false), out long backwards) ? backwards : 0)))
                .OrderByDescending(group => group.LastUse)
                .Select(group => group.Order)
                .ToList();
        }

        // An EVE client that shows the login screen's title now (or none yet), whatever character it goes by
        private bool IsNamelessClient(IThumbnailView view)
        {
            return !this.IsOtherProgramWindow(view) && WindowIdentity.IsNameless(view.WindowTitle);
        }

        // The window's own title is the login screen's "EVE" now, as against the key it goes by
        private bool ShowsLoginTitle(IThumbnailView view)
        {
            return !this.IsOtherProgramWindow(view) && (view.WindowTitle == DEFAULT_CLIENT_TITLE);
        }

        // A group entry that stands for several windows, by window handle: the nameless "EVE", and a program's name while
        // its windows without an entry go by it (every window mode)
        private bool IsSharedEntry(string entry)
        {
            return (entry == DEFAULT_CLIENT_TITLE) || this.IsSharedName(entry);
        }

        // Is the window a member of the cycle key's group; an empty order stands for every client (see CycleKeyTarget)
        private bool CycleKeyContains(Dictionary<string, int> order, (IntPtr Handle, string Title) client)
        {
            return CycleKeyTarget.IsMember(order, client, this._thumbnailViews.ContainsKey,
                this._keepCharacters ? (Func<IntPtr, bool>)(handle => this._thumbnailViews.TryGetValue(handle, out IThumbnailView view)
                    ? this.IsNamelessClient(view) : (client.Title == DEFAULT_CLIENT_TITLE)) : null);
        }

        private void ThumbnailViewFocused(IntPtr id)
        {
            if ((id == this._hoveredThumbnail) || !this._thumbnailViews.TryGetValue(id, out IThumbnailView view) || !view.IsActive)
            {
                return;
            }

            // The pointer is over this thumbnail now, even if another one still has the hover effect: e.g. this one was
            // shown on top of it under a resting pointer, and the other one's mouse-leave comes later or never
            this.EndHoverEffect();

            this._hoveredThumbnail = id;

            view.SetTopMost(true);
            view.SetOpacity(1.0);

            if (this._configuration.ThumbnailZoomEnabled && !view.IsPreventPreviews())
            {
                this.ThumbnailZoomIn(view);
            }
        }

        private void ThumbnailViewLostFocus(IntPtr id)
        {
            // A late mouse-leave from a thumbnail the hover effect has already moved away from is ignored
            if (id != this._hoveredThumbnail)
            {
                return;
            }

            this.EndHoverEffect();
        }

        // Ends the hover effect, if a thumbnail has it
        private void EndHoverEffect()
        {
            if (this._thumbnailViews.TryGetValue(this._hoveredThumbnail, out IThumbnailView view))
            {
                if (this._configuration.ThumbnailZoomEnabled)
                {
                    this.ThumbnailZoomOut(view);
                }

                view.SetOpacity(this._configuration.ThumbnailOpacity);
            }

            this._hoveredThumbnail = IntPtr.Zero;
        }

        private void ThumbnailActivated(IntPtr id, string via = "thumbnail")
        {
            IThumbnailView view = this._thumbnailViews[id];

			System.Diagnostics.Debug.WriteLine($"ThumbnailActivated {view.Title}");

			// A client's own hotkey on a mouse button (the switch comes later, see GoOnAfterRefusal)
			bool byMouse = (via == "hotkey") && HotkeyHandler.PressedByMouse;
			this.CancelWaitingCycle(view.Title);
			// A client the user brought to the front since EVE-O's last look is the one this pick leaves (with a thumbnail
			// click EVE-O's thumbnail has the foreground: nothing to follow)
			this.FollowForegroundAtKey(via);
			this._prewarmFrontMinimize.Activated();
			this._prewarmFrontHandover.Activated();
			this.NotePrewarmActivation(view.Id, this._clock.UtcNow);
			int activation = this._prewarmSteal.Activations;

			// Picked by its own hotkey or thumbnail: remembered for PredictNextClients, and uncovered at once like the
			// client of a cycle key (see UncoverAtKey)
#if !LINUX
			(IntPtr[] Above, bool Sunk) uncovered = (new IntPtr[0], false);
			// The row written for this pick, for the line that follows it when Windows refuses the switch
			((DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) Press, string From, string Stack)? picked = null;
#endif
			if (view.Id != this._activeClient.Handle)
			{
				if (this._configuration.GetClientHotkey(view.Title) != Keys.None)
				{
					this._clientPickLastUse[view.Title] = ++this._keyUses;
					this.InvalidatePredictionsCache();
				}
				this.NotePrewarmSwitchStart(view.Id, via);
#if !LINUX
				var press = (KeyTime: this._clock.Now, DownAtKey: MouseReleaseGate.IsClickButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
				string from = this._activeClient.Title;
				this._lastStackMove = "";
				uncovered = this.UncoverAtKey(view.Id);
				ThumbnailManager.WriteCycleLog(press, press.KeyTime, "", 1, from, view.Title, "", this._lastStackMove, "picked");
				picked = (press, from, this._lastStackMove);
#endif
			}

			// Did the ActivateWindow below post a restore (see SwitchActiveClient); read on its own thread
			bool restorePosted = false;
			IntPtr upAtPick = this._windowManager.IsWindowMinimized(view.Id) ? IntPtr.Zero : view.Id;
			this._platform.Run(() =>
				{
#if LINUX
					this._windowManager.ActivateWindow(view.Id, view.WindowTitle, true);
#else
					this._windowManager.ActivateWindow(view.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
					restorePosted = this._windowManager.LastActivateRestored;
            })
                .ContinueWith((task) =>
                {
                    // This code should be executed on UI thread
                    // Another client's activation EVE-O started meanwhile (another key right after this one) came first:
                    // its switch stands, and this client isn't switched to or activated again (see PickSuperseded)
                    if (this._prewarmSteal.SupersededSince(activation, view.Id))
                    {
                        this.PickSuperseded(view, restorePosted);
                        return;
                    }
                    this._mouseSwitch = byMouse;
                    try
                    {
                        this.SwitchActiveClient(view.Id, view.Title, restorePosted);
                    }
                    finally
                    {
                        this._mouseSwitch = false;
                    }
#if !LINUX
                    // The pick's row was written at the key, before Windows took the activation: a refusal gets a line of its own
                    if ((picked != null) && (this._foregroundRefusal.Length > 0))
                    {
                        DateTime now = this._clock.Now;
                        ThumbnailManager.WriteCycleLog(picked.Value.Press, now, "", 1, picked.Value.From, view.Title, this._foregroundRefusal, picked.Value.Stack, "picked");
                    }
                    if (!this._windowManager.LastForegroundRefused)
                    {
                        this.QueueSinksAfterSwitch(uncovered);
                    }
#endif
                    if (!this._windowManager.LastForegroundRefused)
                    {
                        this._layoutShowTarget = upAtPick;
                        try
                        {
                            this.UpdateClientLayouts();
                        }
                        finally
                        {
                            this._layoutShowTarget = IntPtr.Zero;
                        }
                    }
                    this.RefreshThumbnails();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // A client picked by its thumbnail or own hotkey whose switch an activation EVE-O started for another client (a key
        // right after it) superseded: that key's switch ran first, while this one waited for the activation on the pool
        // thread. Seen on the lab PC (r029): run then, this switch activated the client a second time, and it took the
        // foreground from the later key's client once its thread got to it. Now the client ends as when the keys come far
        // enough apart for its switch to run first: not activated again, its group's place noted (KeepPlace, then the
        // client in front's again), and with Minimize inactive clients minimized as the client that later switch left, once
        // up (its restore from the pool thread may still be queued; should it take the foreground, the steal guard armed at
        // that later activation hands it back, see PrewarmStealGuard)
        private void PickSuperseded(IThumbnailView view, bool restorePosted)
        {
            // Not switched to: no longer a switch EVE-O started (PrewarmSwitchPending), so the foreground on it later is
            // followed at a key as any other (see FollowForegroundAtKey)
            if (this._prewarmSwitchStart.Handle == view.Id)
            {
                this._prewarmSwitchStart = (IntPtr.Zero, false, null, default(DateTime));
            }

            if (!this._thumbnailViews.ContainsKey(view.Id) || (view.Id == this._activeClient.Handle))
            {
                return;
            }

            this.NoteCycleGroupPlaces((view.Id, view.Title));
            this.NoteCycleGroupPlaces(this._activeClient);
            bool minimize = this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(view.Title) && !this.IsKeptByPrewarm(view.Id)
                && !this.IsOtherProgramWindow(view);
            if (minimize)
            {
                this._prewarmSteal.MinimizeWhenUp(view.Id, this._clock.UtcNow);
            }
            this.WritePrewarmLog(view.Title, "skip", "superseded switch", "restore_posted=" + (restorePosted ? "1" : "0") + " minimize=" + (minimize ? "1" : "0") + " front=" + this._activeClient.Title);
            this.RefreshThumbnails();
        }

		private async void ThumbnailDeactivated(IntPtr id, bool switchOut)
		{
			System.Diagnostics.Debug.WriteLine($"ThumbnailDeactivated");

			if (switchOut)
			{
#if LINUX
				this._windowManager.ActivateWindow(this._externalApplication, null, true);
#else
				this._windowManager.ActivateWindow(this._externalApplication, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
            }
            else
            {
                if (!this._thumbnailViews.TryGetValue(id, out IThumbnailView view))
                {
                    return;
                }

                // The client in front had the foreground until this click, which gave it to the thumbnail (see
                // PrewarmFrontHandover; a look during the click's own change of the foreground doesn't count, see Seen)
                var atClick = this._prewarmFrontHandover.AtClick(view.Id, this._windowManager.GetForegroundWindowHandle());
                bool frontHadForeground = this.PrewarmEnabled && (view.Id == this._activeClient.Handle) && atClick.Had;

                // The client in front: Windows would activate the next window down once it is minimized, which is the
                // prewarmed client. The prewarm's clients are minimized first (see PrewarmBeforeFrontMinimize)
                List<IntPtr> reminimized = this.PrewarmBeforeFrontMinimize(view.Id);
                if (reminimized.Count > 0)
                {
                    // Undone meanwhile (a switch, or an activation such as a plain click on the same thumbnail): not
                    // minimized, as the later action would have won when the minimize came at the click
                    var click = this._prewarmFrontMinimize.Note(this._windowManager.GetForegroundWindowHandle() == view.Id);
                    DateTime clickAt = this._clock.UtcNow;
                    await this.WaitUntilMinimized(reminimized);
                    if (!this._thumbnailViews.ContainsKey(view.Id))
                    {
                        return;
                    }

                    string undone = this._prewarmFrontMinimize.Undone(click, this._windowManager.GetForegroundWindowHandle() == view.Id);
                    if (undone != null)
                    {
                        this.WritePrewarmLog(view.Title, "skip", "front minimize undone", "by=" + undone + " waited_ms=" + (int)(this._clock.UtcNow - clickAt).TotalMilliseconds);
                        return;
                    }
                }

                var next = (frontHadForeground && !this._windowManager.IsWindowMinimized(view.Id)) ? this.PrewarmHandoverTarget(view.Id) : (IntPtr.Zero, null);
                bool minimized = this.MinimizeWaiting(view.Id, true, "ctrl_click");
                if (this.PrewarmEnabled && (view.Id == this._activeClient.Handle))
                {
                    // A restore of it without a switch is followed by its first frame (see ObservePrewarmFrontRestore)
                    if (minimized)
                    {
                        this._prewarmFrontRestore.Minimized();
                    }
                    if (!minimized)
                    {
                        // Not carried out within the timeout (the client busy or hung): the handover assumes the client
                        // minimized when the call returns, so none is armed; the client may still minimize later
                        this.WritePrewarmLog(view.Title, "handover", "none", "since_minimize_ms=0 why=minimize_late front=" + view.Title);
                    }
                    else if (frontHadForeground)
                    {
                        this._prewarmFrontHandover.Minimized(view.Id, next.Target, this._clock.UtcNow, next.Rejected, atClick.SawNone);
                    }
                    else
                    {
                        // Another window had the foreground before the click: nothing to follow or hand over (logged, so every
                        // Ctrl+click on the client in front has its handover line)
                        this.WritePrewarmLog(view.Title, "handover", "none", "since_minimize_ms=0 why=not_foreground front=" + view.Title);
                    }
                }
                if (!this.PrewarmFrontHandoverLook(this._windowManager.GetForegroundWindowHandle()))
                {
                    this.RefreshThumbnails();
                }
            }
        }

        // The client next down under the client in front (the window Windows activates when the client in front is
        // minimized while it has the foreground), if it is one EVE-O keeps up (PrewarmFrontHandover.TargetRejected: with
        // Minimize inactive clients on, a priority client); IntPtr.Zero otherwise, with why (null: no client next down)
        private (IntPtr Target, string Rejected) PrewarmHandoverTarget(IntPtr front)
        {
            IntPtr below = this._windowManager.GetFirstVisibleWindowBelow(front);
            if ((below == IntPtr.Zero) || !this._thumbnailViews.TryGetValue(below, out IThumbnailView view))
            {
                return (IntPtr.Zero, null);
            }

            string rejected = PrewarmFrontHandover.TargetRejected(this._configuration.MinimizeInactiveClients, this._configuration.IsPriorityClient(view.Title),
                this.IsKeptByPrewarm(below), this._prewarmReminimizes.IsPending(below, this._clock.UtcNow), view.IsMinimizeIfRequired());
            return (rejected == null) ? (below, null) : (IntPtr.Zero, rejected);
        }

        // After a Ctrl+click minimized the client in front, one look at the foreground (see PrewarmFrontHandover): a client
        // Windows handed it to is followed at once; with EVE-O's own window still in front, the client next down gets
        // it. true if EVE-O switched
        private bool PrewarmFrontHandoverLook(IntPtr foreground)
        {
            if (!this._prewarmFrontHandover.Pending)
            {
                return false;
            }

            PrewarmFrontHandover.Foreground kind = (foreground == IntPtr.Zero) ? PrewarmFrontHandover.Foreground.None
                : this._thumbnailViews.ContainsKey(foreground) ? PrewarmFrontHandover.Foreground.Client
                : (this.IsClientWindowActive(foreground) || this.IsMainWindowActive(foreground)) ? PrewarmFrontHandover.Foreground.Own
                : PrewarmFrontHandover.Foreground.Other;
            DateTime now = this._clock.UtcNow;
            // look_saw_none: the last look before the click saw no foreground window (see PrewarmFrontHandover.Seen)
            string since = "since_minimize_ms=" + this._prewarmFrontHandover.SinceMs(now) + (this._prewarmFrontHandover.LookSawNone ? " look_saw_none=1" : "");
            string front = " front=" + this._activeClient.Title;
            IntPtr target = this._prewarmFrontHandover.Target;
            switch (this._prewarmFrontHandover.Look(kind, foreground, now))
            {
                case PrewarmFrontHandover.Step.Follow:
                    this.WritePrewarmLog(this._thumbnailViews[foreground].Title, "handover", "followed", since + front);
                    this.RefreshThumbnails();
                    return this._activeClient.Handle == foreground;
                case PrewarmFrontHandover.Step.HandOver:
                    if (!this._thumbnailViews.TryGetValue(target, out IThumbnailView view) || this._windowManager.IsWindowMinimized(target))
                    {
                        this.WritePrewarmLog(this._activeClient.Title, "handover", "none", since + " why=next_gone" + front);
                        return false;
                    }
                    this.NotePrewarmActivation(target, now);
                    this.NotePrewarmSwitchStart(target, "handover");
                    this._windowManager.LastForegroundRefused = false;
                    this.SwitchActiveClient(target, view.Title);
                    bool refused = this._windowManager.LastForegroundRefused;
                    this.WritePrewarmLog(view.Title, "handover", "handed over", since + " foreground_refused=" + (refused ? "1" : "0") + front);
                    this.RefreshThumbnails();
                    return true;
                case PrewarmFrontHandover.Step.Done:
                    this.WritePrewarmLog(this._activeClient.Title, "handover", "none", since + " why=" + this._prewarmFrontHandover.Why + front);
                    return false;
                default:
                    return false;
            }
        }

        private async void ThumbnailToggleCycleGroup(IntPtr id)
        {
            var view = GetClientByPointer(id);
            if (view != null)
            {
                view.IsExcludedFromCycleGroup = !view.IsExcludedFromCycleGroup;
                this.InvalidatePredictionsCache();
                view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, _configuration.CycleGroupIndicatorAnchor);

                bool isLoginScreen = (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE);
                if (isLoginScreen)
                {
                    if (this._configuration.ExcludeLoginScreensTogether)
                    {
                        if (this._configuration.CycleGroupExclusions == null)
                        {
                            this._configuration.CycleGroupExclusions = new Dictionary<string, bool>();
                        }
                        this._configuration.CycleGroupExclusions[view.Title] = view.IsExcludedFromCycleGroup;

                        foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
                        {
                            if (entry.Value.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
                            {
                                entry.Value.IsExcludedFromCycleGroup = view.IsExcludedFromCycleGroup;
                                entry.Value.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, this._configuration.CycleGroupIndicatorAnchor);
                            }
                        }

                        this.WriteExclusionToggled(view, "every login screen, kept in the profile");
                        await this._mediator.Send(new SaveConfiguration());
                    }
                    else
                    {
                        this.WriteExclusionToggled(view, "this login screen only, not kept (Exclude login screens together is off)");
                    }
                }
                else if (!this.IsSharedView(view))
                {
                    if (this._configuration.CycleGroupExclusions == null)
                    {
                        this._configuration.CycleGroupExclusions = new Dictionary<string, bool>();
                    }
                    this._configuration.CycleGroupExclusions[view.Title] = view.IsExcludedFromCycleGroup;
                    this.WriteExclusionToggled(view, "kept in the profile");
                    await this._mediator.Send(new SaveConfiguration());
                }
                else
                {
                    this.WriteExclusionToggled(view, "a shared name, not kept");
                }
            }
			this._forcedRefresh.Request();
			RefreshThumbnails();
        }


        private async void ThumbnailViewResized(IntPtr id)
        {
            if (this._ignoreViewEvents)
            {
                return;
            }

            IThumbnailView view = this._thumbnailViews[id];

            this.SetThumbnailsSize(view.ThumbnailSize);

            view.Refresh(false);

            await this._mediator.Publish(new ThumbnailActiveSizeUpdated(view.ThumbnailSize));
        }

        private async void ThumbnailViewResizeEnded(IntPtr id)
        {
            if (this._ignoreViewEvents)
            {
                return;
            }

            if (this._thumbnailViews.TryGetValue(id, out IThumbnailView view))
            {
                await this._mediator.Publish(new ThumbnailActiveSizeCommitted(view.ThumbnailSize));
            }
        }

        private void ThumbnailViewMoved(IntPtr id)
        {
            if (this._ignoreViewEvents)
            {
                return;
            }

            IThumbnailView view = this._thumbnailViews[id];
            view.Refresh(false);
            this.EnqueueLocationChange(view);
        }

        // Checks whether currently active window belongs to an EVE client or its thumbnail
        private bool IsClientWindowActive(IntPtr windowHandle)
        {
            if (windowHandle == IntPtr.Zero)
            {
                return false;
            }

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                IThumbnailView view = entry.Value;

                if (view.IsKnownHandle(windowHandle))
                {
                    return true;
                }
            }

            return false;
        }

        // Check whether the currently active window belongs to EVE-O-Preview itself
        private bool IsMainWindowActive(IntPtr windowHandle)
        {
            return (this._processMonitor.GetMainProcess().Handle == windowHandle);
        }

        private void ThumbnailZoomIn(IThumbnailView view)
        {
            this.DisableViewEvents();

            view.ZoomIn(ViewZoomAnchorConverter.Convert(view.ClientZoomAnchor), this._configuration.ThumbnailZoomFactor);
            view.Refresh(false);

            this.EnableViewEvents();
        }

        private void ThumbnailZoomOut(IThumbnailView view)
        {
            this.DisableViewEvents();

            view.ZoomOut();
            // A hidden thumbnail is refreshed when it is shown again (a refresh now shows the overlay of a hidden
            // prevent-previews thumbnail)
            if (view.IsActive)
            {
                view.Refresh(false);
            }

            this.EnableViewEvents();
        }

        private void SnapThumbnailView(IThumbnailView view)
        {
            // Check if this feature is enabled
            if (!this._configuration.EnableThumbnailSnap)
            {
                return;
            }

            // Only borderless thumbnails can be docked
            if (this._configuration.ShowThumbnailFrames)
            {
                return;
            }

            // Each preview's own size (a client may have its own)
            int width = view.ThumbnailSize.Width;
            int height = view.ThumbnailSize.Height;

            // TODO Extract method
            int baseX = view.ThumbnailLocation.X;
            int baseY = view.ThumbnailLocation.Y;

            Point[] viewPoints = { new Point(baseX, baseY), new Point(baseX + width, baseY), new Point(baseX, baseY + height), new Point(baseX + width, baseY + height) };

            // TODO Extract constants
            int thresholdX = Math.Max(20, width / 10);
            int thresholdY = Math.Max(20, height / 10);

            foreach (var entry in this._thumbnailViews)
            {
                IThumbnailView testView = entry.Value;

                // A hidden preview is not on the screen to dock to
                if ((view.Id == testView.Id) || !testView.IsActive)
                {
                    continue;
                }

                int testX = testView.ThumbnailLocation.X;
                int testY = testView.ThumbnailLocation.Y;
                int testWidth = testView.ThumbnailSize.Width;
                int testHeight = testView.ThumbnailSize.Height;

                Point[] testPoints = { new Point(testX, testY), new Point(testX + testWidth, testY), new Point(testX, testY + testHeight), new Point(testX + testWidth, testY + testHeight) };

                var delta = ThumbnailManager.TestViewPoints(viewPoints, testPoints, thresholdX, thresholdY);

                if ((delta.X == 0) && (delta.Y == 0))
                {
                    continue;
                }

                view.ThumbnailLocation = new Point(view.ThumbnailLocation.X + delta.X, view.ThumbnailLocation.Y + delta.Y);
                this.SaveThumbnailLocation(view, this._activeClient.Title);
                break;
            }
        }

        private static (int X, int Y) TestViewPoints(Point[] viewPoints, Point[] testPoints, int thresholdX, int thresholdY)
        {
            // Point combinations that we need to check
            // No need to check all 4x4 combinations
            (int ViewOffset, int TestOffset)[] testOffsets =
                                {   ( 0, 3 ), ( 0, 2 ), ( 1, 2 ),
                                    ( 0, 1 ), ( 0, 0 ), ( 1, 0 ),
                                    ( 2, 1 ), ( 2, 0 ), ( 3, 0 )};

            foreach (var testOffset in testOffsets)
            {
                Point viewPoint = viewPoints[testOffset.ViewOffset];
                Point testPoint = testPoints[testOffset.TestOffset];

                int deltaX = testPoint.X - viewPoint.X;
                int deltaY = testPoint.Y - viewPoint.Y;

                if ((Math.Abs(deltaX) <= thresholdX) && (Math.Abs(deltaY) <= thresholdY))
                {
                    return (deltaX, deltaY);
                }
            }

            return (0, 0);
        }
        private bool SetWindowStyle(IThumbnailView view, UInt32 styleToChange, bool remove)
        {
            IntPtr handle = view.Id;
            uint style = User32NativeMethods.GetWindowLong(handle, InteropConstants.GWL_STYLE);
            if (((style & styleToChange) == styleToChange) && remove == true)
            {
                style = style & ~styleToChange;
                User32NativeMethods.SetWindowLong(handle, InteropConstants.GWL_STYLE, style);
                return true;
            }
            if (((style & styleToChange) != styleToChange) && remove == false)
            {
                style = style | styleToChange;
                User32NativeMethods.SetWindowLong(handle, InteropConstants.GWL_STYLE, style);
                return true;
            }
            return false;
        }
        // Another program's window previewed through ExecutablesToPreview (such as a browser), not an EVE client. The
        // client settings that change a window or its process (caption bar style, core affinity, window position) are for
        // EVE clients only: for a browser the affinity would pin the whole browser to EVE's cores
        private bool IsOtherProgramWindow(IThumbnailView view)
        {
            return this._otherProgramWindows.Contains(view.Id);
        }

        // Another program's window bound to an entry with "Restore this window's position" on (off by default): its
        // position is recorded under the entry's name, and applied when the window appears, never at a title change
        private bool RestoresPosition(IThumbnailView view)
        {
            return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && (other.Name.Kind == WindowNameKind.Entry) && other.Name.RestorePosition;
        }

        // The window's own title, for the Linux/Wine activation, which finds a window by its title (wmctrl -a): another
        // program's window goes by a name that isn't its title
        private string WindowTitleOf(IntPtr handle, string fallback)
        {
            return this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) ? view.WindowTitle : fallback;
        }

        private void ApplyCaptionBar(IThumbnailView view)

		{
			if (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) return;
			if (this.IsOtherProgramWindow(view)) return;
			if (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.DoNothing) return;

			bool enable = (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.ForceNoCaptionBar ? true : false) ;
			bool changed = false;
			changed = changed | SetWindowStyle(view, InteropConstants.WS_CAPTION, enable);
			changed = changed | SetWindowStyle(view, InteropConstants.WS_THICKFRAME, enable);

			if (changed)
			{
				User32NativeMethods.SetWindowPos(
					view.Id,
					IntPtr.Zero,
					0,
					0,
					0,
					0,
					User32NativeMethods.SWP_FRAMECHANGED |
					User32NativeMethods.SWP_NOMOVE |
					User32NativeMethods.SWP_NOSIZE |
					User32NativeMethods.SWP_NOZORDER |
					User32NativeMethods.SWP_NOACTIVATE);
			}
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
			catch (Exception ex)
			{
				if (this._invalidAffinityLogged.Add(view.Title))
				{
					CycleLog.Write(this._clock.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
				}
			}
		}

				private string GetLocationKey(string viewTitle, string activeTitle)
		{
			return $"{viewTitle}::{(this._configuration.EnablePerClientThumbnailLayouts ? activeTitle : string.Empty)}";
		}

		public void ReclampAllThumbnailLocations()
		{
			this._clampedThumbnailLocations.Clear();
			this.DisableViewEvents();
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				IThumbnailView view = entry.Value;
				if (this.IsManageableThumbnail(view))
				{
					Size size = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
					Point savedLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
					Point clamped = this.GetClampedThumbnailLocation(view, savedLocation, size);
					this._clampedThumbnailLocations[this.GetLocationKey(view.Title, this._activeClient.Title)] = clamped;
					view.ThumbnailLocation = clamped;
					view.ThumbnailSize = size;
				}
			}
			this.EnableViewEvents();
		}

		private void OnDisplaySettingsChanged(object sender, EventArgs e)
		{
			this._platform.Post(this.ReclampAllThumbnailLocations);
			this._platform.Post(this.RequestFullRefresh);
		}

		// Raised on the thread of the framework's hidden window (WM_POWERBROADCAST: PBT_APMRESUMEAUTOMATIC and
		// PBT_APMRESUMESUSPEND are both Resume): the previews may be blank after a sleep
		private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
		{
			if (e.Mode == Microsoft.Win32.PowerModes.Resume)
			{
				this._platform.Post(this.RequestFullRefresh);
			}
		}

		// Raised on that thread too (WM_WTSSESSION_CHANGE): the previews may be blank after the desktop comes back
		private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
		{
			switch (e.Reason)
			{
				case Microsoft.Win32.SessionSwitchReason.SessionUnlock:
				case Microsoft.Win32.SessionSwitchReason.SessionLogon:
				case Microsoft.Win32.SessionSwitchReason.ConsoleConnect:
				case Microsoft.Win32.SessionSwitchReason.RemoteConnect:
					this._platform.Post(this.RequestFullRefresh);
					break;
			}
		}

		// The next thumbnail refresh takes new DWM thumbnails for every preview, and once more shortly after (see
		// ForcedRefreshSchedule). Also what a preview's window asks for on WM_DWMCOMPOSITIONCHANGED
		public void RequestFullRefresh()
		{
			this._forcedRefresh.RequestRecovery();
		}

		private Point GetClampedThumbnailLocation(IThumbnailView view, Point savedLocation, Size size)
		{
			Rectangle workArea = this._windowManager.GetNearestWorkArea(new Rectangle(savedLocation, size));
			return MonitorClamping.ClampPreview(new Rectangle(savedLocation, size), workArea);
		}

		private ClientLayout GetEffectiveClientLayout(string title)
		{
			ClientLayout layout = this._configuration.GetClientLayout(title);
			if (layout == null)
			{
				return null;
			}

			// A client's visible part is counted over every monitor, so a window that spans several monitors is left as it is
			// (the nearest monitor alone would see only a part of it and shrink it)
			var (_, workArea) = this._windowManager.GetNearestMonitor(new Rectangle(layout.X, layout.Y, layout.Width, layout.Height));
			Rectangle clamped = MonitorClamping.EnsureClientLayoutOnMonitor(
				new Rectangle(layout.X, layout.Y, layout.Width, layout.Height),
				this._windowManager.GetAllMonitorBounds(),
				workArea);

			if (clamped.X == layout.X && clamped.Y == layout.Y && clamped.Width == layout.Width && clamped.Height == layout.Height)
			{
				return layout;
			}

			return new ClientLayout(clamped.X, clamped.Y, clamped.Width, clamped.Height, layout.IsMaximized);
		}

		private void ApplyClientLayout(IThumbnailView view)
		{
			IntPtr clientHandle = view.Id;
			string clientTitle = view.Title;

            if (!this._configuration.EnableClientLayoutTracking)
            {
                return;
            }

            // No need to apply layout for not yet logged-in clients
            if (clientTitle == ThumbnailManager.DEFAULT_CLIENT_TITLE)
            {
                return;
            }

            // Window positions are for EVE clients only (see UpdateClientLayouts), and for another program's window whose
            // entry asks for it (see RestoresPosition), applied only when the window appears
            if (this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
            {
                return;
            }

            ClientLayout clientLayout = this.GetEffectiveClientLayout(clientTitle);

            if (clientLayout == null)
            {
                return;
            }

			if (clientLayout.IsMaximized)
			{
				this._windowManager.MoveWindow(clientHandle, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height);
				this._windowManager.MaximizeWindow(clientHandle);
			}
			else
			{
				this._windowManager.MoveWindow(clientHandle, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height);
			}

			view.Title = clientTitle;
			view.SetHighlight(true); // force set of colour
		}
		public void ApplyAllCoreAffinities()
		{
			var activeClient = this.GetActiveClient();

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				this.ApplyCoreAffinity(entry.Value);
			}
		}
		// After a profile switch or a reset (the only caller): the profile's client layouts, with "Track client locations"
		// on. A switch can come from a profile hotkey mid-fight, so no client is restored, activated or minimized for it.
		// This used to bring every client to the front in turn (ShowAllClients) and then activate the one in front again,
		// even with tracking off, when there is nothing to apply.
		public void ApplyAllClientLayouts()
		{
			// The profile's other programs' settings first: their windows' names (and so their layouts) may change
			this.RefreshOtherPrograms();
			this.ReclampAllThumbnailLocations();

			this._layoutsPending.Clear();
			this._layoutShowTries.Clear();
			this._layoutMoveFrom.Clear();

			// The new profile's highlight width and style on the client in front (a refresh only sets them when it changes)
			this.GetActiveClient()?.SetHighlight(true);

			if (!this._configuration.EnableClientLayoutTracking)
			{
				return;
			}

			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
				this.ApplyClientLayoutInPlace(entry.Value);
			}
		}

		// A client's layout, as it is. A minimized client gets its place for its next restore and stays minimized. A client
		// that is up is moved (not activated). Left pending (_layoutsPending) instead:
		// - a client whose maximized state, or maximized monitor, differs from the layout: maximizing or un-maximizing it
		//   would activate it
		// - the client in front while still minimized: its restore is in flight (a cycle key just before the profile
		//   hotkey), and setting its placement minimized could minimize it again as the restore is carried out
		// - a client the move to its place is posted to: a busy client carries it out late, and until it has, a pick would
		//   record its old place over the layout (issue #364)
		private void ApplyClientLayoutInPlace(IThumbnailView view)
		{
			if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsOtherProgramWindow(view))
			{
				return;
			}

			ClientLayout clientLayout = this.GetEffectiveClientLayout(view.Title);
			if (clientLayout == null)
			{
				return;
			}

			// A client the prewarm restored ahead (or keeps in its grace period) may be busy with its first frame, or have
			// its restore still in flight: pending, like the client in front below
			if (this.IsKeptByPrewarm(view.Id))
			{
				this._layoutsPending.Add(view.Title);
				return;
			}

			if (this._windowManager.IsWindowMinimized(view.Id))
			{
				if (view.Id == this._activeClient.Handle)
				{
					this._layoutsPending.Add(view.Title);
					return;
				}
				this._windowManager.SetRestoredPlacement(view.Id, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height, clientLayout.IsMaximized);
				return;
			}

			if (clientLayout.IsMaximized || this._windowManager.IsWindowMaximized(view.Id))
			{
				if (!this.MatchesLayout(view.Id, clientLayout))
				{
					this._layoutsPending.Add(view.Title);
				}
				return;
			}

			var position = this._windowManager.GetWindowPosition(view.Id);
			if ((position.Left != clientLayout.X) || (position.Top != clientLayout.Y)
				|| (position.Right - position.Left != clientLayout.Width) || (position.Bottom - position.Top != clientLayout.Height))
			{
				this._windowManager.MoveWindowNoActivateAsync(view.Id, clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height);
				this._layoutsPending.Add(view.Title);
				this._layoutMoveFrom[view.Title] = position;
			}
		}

        // A window a move to its layout was posted to (ApplyClientLayoutInPlace) that has left the place it was at then: the
        // move landed, or the window was moved since. What it is at is recorded as usual
        private bool LayoutMoveSettled(IntPtr handle, string title)
        {
            return this._layoutMoveFrom.TryGetValue(title, out var from) && !this._windowManager.IsWindowMinimized(handle)
                && (this._windowManager.GetWindowPosition(handle) != from);
        }

        // A window as the layout has it: maximized on the layout's monitor, or normal at the layout's place
        private bool MatchesLayout(IntPtr handle, ClientLayout clientLayout)
        {
            bool maximized = this._windowManager.IsWindowMaximized(handle);
            if (maximized != clientLayout.IsMaximized)
            {
                return false;
            }

            if (maximized)
            {
                return this._windowManager.IsOnMonitorOf(handle, new System.Drawing.Rectangle(clientLayout.X, clientLayout.Y, clientLayout.Width, clientLayout.Height));
            }

            var position = this._windowManager.GetWindowPosition(handle);
            return (position.Left == clientLayout.X) && (position.Top == clientLayout.Y)
                && (position.Right - position.Left == clientLayout.Width) && (position.Bottom - position.Top == clientLayout.Height);
        }

        public void UpdateClientLayouts()
        {
            if (!this._configuration.EnableClientLayoutTracking)
            {
                return;
            }

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
                IThumbnailView view = entry.Value;

                // No need to save layout for not yet logged-in clients: nor for a logged-off one, which goes by its character
                if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.ShowsLoginTitle(view))
                {
                    continue;
                }

                // Nor for another program's window (such as a browser): its title changes with every tab or page, and each
                // pick recorded it under whatever title it had, keys never read again. Its position isn't applied either
                // (ApplyClientLayout, ApplyClientLayoutInPlace), so it stays where the player puts it. Except a window
                // bound to an entry with "Restore this window's position" on: recorded under the entry's name
                if (this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
                {
                    continue;
                }

                // A layout a profile switch left pending is not recorded over. It is dropped (and the window recorded as
                // usual) once the window matches it, or when there is no layout left to keep. Until then:
                // - minimized and not in front: its place for the next restore is set (SetRestoredPlacement), with no
                //   activation, and it is dropped
                // - minimized and in front: its restore may still be in flight; it waits
                // - up, and just picked while up (_layoutShowTarget): the layout is shown on it (ShowPlaced; activating it
                //   again changes nothing then), at most LAYOUT_SHOW_TRIES times, then given up
                // - up otherwise: it waits (a client picked while minimized may be busy with its first frame, and a
                //   placement posted to it could be carried out after the player has moved on)
                if (this._layoutsPending.Contains(view.Title))
                {
                    ClientLayout pending = this.GetEffectiveClientLayout(view.Title);
                    bool minimized = this._windowManager.IsWindowMinimized(view.Id);
                    bool inFront = view.Id == this._activeClient.Handle;
                    bool showHere = inFront && (view.Id == this._layoutShowTarget);
                    if ((pending != null) && minimized && !inFront && !this.IsKeptByPrewarm(view.Id))
                    {
                        this._windowManager.SetRestoredPlacement(view.Id, pending.X, pending.Y, pending.Width, pending.Height, pending.IsMaximized);
                        this._layoutsPending.Remove(view.Title);
                        this._layoutMoveFrom.Remove(view.Title);
                        continue;
                    }
                    // A posted move is waited for (not shown again: it is on its way) while the window is where it was
                    bool movePosted = this._layoutMoveFrom.ContainsKey(view.Title);
                    if ((pending != null) && !this.LayoutMoveSettled(view.Id, view.Title) && (minimized || !this.MatchesLayout(view.Id, pending)))
                    {
                        if (!minimized && showHere && !movePosted)
                        {
                            this._layoutShowTries.TryGetValue(view.Title, out int tries);
                            if (tries < ThumbnailManager.LAYOUT_SHOW_TRIES)
                            {
                                this._windowManager.ShowPlaced(view.Id, pending.X, pending.Y, pending.Width, pending.Height, pending.IsMaximized);
                                this._layoutShowTries[view.Title] = tries + 1;
                                continue;
                            }
                            // Given up (EVE may keep the window from that size): recorded as it is from now on
                        }
                        else
                        {
                            continue;
                        }
                    }
                    this._layoutsPending.Remove(view.Title);
                    this._layoutShowTries.Remove(view.Title);
                    this._layoutMoveFrom.Remove(view.Title);
                }

                (int Left, int Top, int Right, int Bottom) position = this._windowManager.GetWindowPosition(view.Id);
                int width = Math.Abs(position.Right - position.Left);
                int height = Math.Abs(position.Bottom - position.Top);

                var isMaximized = this._windowManager.IsWindowMaximized(view.Id);

                if (!(isMaximized || this.IsValidWindowPosition(position.Left, position.Top, width, height)))
                {
                    continue;
                }

                this._configuration.SetClientLayout(view.Title, new ClientLayout(position.Left, position.Top, width, height, isMaximized));
            }
        }

        private void SaveForegroundClientLayout(IntPtr handle, string title)
        {
            if (!this._configuration.EnableClientLayoutTracking)
            {
                return;
            }

            if (string.IsNullOrEmpty(title) || (title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || (handle == IntPtr.Zero))
            {
                return;
            }

            if (this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) && this.IsOtherProgramWindow(view) && !this.RestoresPosition(view))
            {
                return;
            }

            // Only while logged in: a logged-off window that goes by its character is at the character selection screen
            if (view != null && this.ShowsLoginTitle(view))
            {
                return;
            }

            if (this._layoutsPending.Contains(title))
            {
                ClientLayout pending = this._configuration.GetClientLayout(title);
                if (pending != null && !this.MatchesLayout(handle, pending) && !this.LayoutMoveSettled(handle, title))
                {
                    return;
                }
                this._layoutsPending.Remove(title);
                this._layoutShowTries.Remove(title);
                this._layoutMoveFrom.Remove(title);
            }

            if (this._windowManager.GetWindowPlacement(handle, out var position, out bool isMaximized))
            {
                int width = Math.Abs(position.Right - position.Left);
                int height = Math.Abs(position.Bottom - position.Top);

                if (isMaximized || this.IsValidWindowPosition(position.Left, position.Top, width, height))
                {
                    this._configuration.SetClientLayout(title, new ClientLayout(position.Left, position.Top, width, height, isMaximized));
                }
            }
        }

        // A thumbnail's place, saved under its client's title. Not for a login screen's thumbnail ("EVE"): a nameless one
        // always goes to LoginThumbnailLocation, so an entry under "EVE" (FlatLayout, or PerClientLayout's for the client
        // in front) was written with the next save of anything and never read
        private void SaveThumbnailLocation(IThumbnailView view, string activeClientTitle)
        {
            // Nor for a preview under a program's shared name: it stays where it is dragged, unsaved, like a login screen's
            if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view))
            {
                return;
            }

            this._configuration.SetThumbnailLocation(view.Title, activeClientTitle, view.ThumbnailLocation);
            this._clampedThumbnailLocations[this.GetLocationKey(view.Title, activeClientTitle)] = view.ThumbnailLocation;
        }

        private void EnqueueLocationChange(IThumbnailView view)
        {
            if ((view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) || this.IsSharedView(view))
            {
                return;
            }

            string activeClientTitle = this._activeClient.Title;
            this.SaveThumbnailLocation(view, activeClientTitle);

            lock (this._locationChangeNotificationSyncRoot)
            {
                if (this._enqueuedLocationChangeNotification.Handle == IntPtr.Zero)
                {
                    this._enqueuedLocationChangeNotification = (view.Id, view.Title, activeClientTitle, view.ThumbnailLocation, ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY);
                    return;
                }

                // Reset the delay and exit
                if ((this._enqueuedLocationChangeNotification.Handle == view.Id) &&
                    (this._enqueuedLocationChangeNotification.ActiveClient == activeClientTitle))
                {
                    this._enqueuedLocationChangeNotification.Delay = ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY;
                    return;
                }

                this.RaiseThumbnailLocationUpdatedNotification(this._enqueuedLocationChangeNotification.Title);
                this._enqueuedLocationChangeNotification = (view.Id, view.Title, activeClientTitle, view.ThumbnailLocation, ThumbnailManager.DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY);
            }
        }

        private bool TryDequeueLocationChange(out (IntPtr Handle, string Title, string ActiveClient, Point Location) change)
        {
            lock (this._locationChangeNotificationSyncRoot)
            {
                change = (IntPtr.Zero, null, null, Point.Empty);

                if (this._enqueuedLocationChangeNotification.Handle == IntPtr.Zero)
                {
                    return false;
                }

                this._enqueuedLocationChangeNotification.Delay--;

                if (this._enqueuedLocationChangeNotification.Delay > 0)
                {
                    return false;
                }

                change = (this._enqueuedLocationChangeNotification.Handle, this._enqueuedLocationChangeNotification.Title, this._enqueuedLocationChangeNotification.ActiveClient, this._enqueuedLocationChangeNotification.Location);
                this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);

                return true;
            }
        }

        private async void RaiseThumbnailLocationUpdatedNotification(string title)
        {
            if (string.IsNullOrEmpty(title) || (title == ThumbnailManager.DEFAULT_CLIENT_TITLE))
            {
                return;
            }

            await this._mediator.Send(new SaveConfiguration());
        }

        private bool IsTitleExcluded(string title)
        {
            if (string.IsNullOrEmpty(title) || this.IsSharedName(title))
            {
                return false;
            }

            if (title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
            {
                if (!this._configuration.ExcludeLoginScreensTogether)
                {
                    return false;
                }
            }

            return this._configuration.CycleGroupExclusions != null
                && this._configuration.CycleGroupExclusions.TryGetValue(title, out bool isExcluded)
                && isExcluded;
        }

        // We shouldn't manage some thumbnails (like thumbnail of the EVE client sitting on the login screen), nor the ones of a
        // program's windows without an entry, which share its name: one saved place would pile them all on one spot
        // TODO Move to a service (?)
        private bool IsManageableThumbnail(IThumbnailView view)
        {
            return (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE) && !this.IsSharedView(view);
        }

        // A preview under a name several windows share (a program's windows without an entry)
        private bool IsSharedView(IThumbnailView view)
        {
            return this._otherWindows.TryGetValue(view.Id, out OtherWindow other) && other.Name.IsShared;
        }

        // Quick sanity check that the window is not minimized
        private bool IsValidWindowPosition(int left, int top, int width, int height)
        {
            return (left > ThumbnailManager.WINDOW_POSITION_THRESHOLD_LOW) && (left < ThumbnailManager.WINDOW_POSITION_THRESHOLD_HIGH)
                    && (top > ThumbnailManager.WINDOW_POSITION_THRESHOLD_LOW) && (top < ThumbnailManager.WINDOW_POSITION_THRESHOLD_HIGH)
                    && (width > ThumbnailManager.WINDOW_SIZE_THRESHOLD) && (height > ThumbnailManager.WINDOW_SIZE_THRESHOLD);
        }


		public void ProcessPipeMessage(string type, JsonElement payload)
        {
            IThumbnailView view;
			switch (type)
				{
				case PipeAlertClient.MessageType:
					PipeAlertClient payloadAlertClient = JsonSerializer.Deserialize<PipeAlertClient>(payload);
                    view = GetClientByClientName(payloadAlertClient.Client);
					if (view is System.Windows.Forms.Control controlAlert)
					{
						controlAlert.BeginInvoke(() =>
						{
							view?.PipeAlertClient(payloadAlertClient);
						});
					}
					break;
				case PipeSystemUpdate.MessageType:
					PipeSystemUpdate payloadSystemUpdate = JsonSerializer.Deserialize<PipeSystemUpdate>(payload);
					view = GetClientByClientName(payloadSystemUpdate.Client);
					if (view is System.Windows.Forms.Control controlSystemUpdate)
					{
						controlSystemUpdate.BeginInvoke(() =>
						{
							view?.PipeSystemUpdate(payloadSystemUpdate.SystemName);
						});
					}
					break;
				case PipeAgression.MessageType:
					PipeAgression payloadAgression = JsonSerializer.Deserialize<PipeAgression>(payload);
					view = GetClientByClientName(payloadAgression.Client);
					if (view is System.Windows.Forms.Control controlAgression)
					{
						controlAgression.BeginInvoke(() =>
						{
							view?.PipeAgression(payloadAgression.Agression);
						});
					}
					break;
			}
		}

	}
}