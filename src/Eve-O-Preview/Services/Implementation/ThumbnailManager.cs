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
#if !LINUX
        private IntPtr _refusedFront;
        private IntPtr _refusedTarget;
        private DateTime _refusedAt;
        private bool _uncoveredMoved;
#endif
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
#if !LINUX
            this._stackSettled = null;
#endif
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
#if !LINUX
        // The predictions and the z-order look of the last KeepStackOrder tick that had nothing to move (see there)
        private (object Predictions, StackSnapshot Snapshot)? _stackSettled;
#endif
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
        // switch that landed on a client up and past its first frame, or PrewarmTiming.FIRST_FRAME_MS + PrewarmTiming.SETTLE_MS
        // after a switch that had to restore the new client, so it takes EVE's first-frame-after-restore stall in the
        // background. One client ahead, or up to UnminimizeNextInCycleDepth along the cycle key's chain, one restore at a
        // time; one that stops being wanted ahead is minimized again after PREWARM_GRACE_MS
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

		// Made once, by StartStopServiceHandler after the profile is loaded: it reads settings here (the priority boost, the
		// refresh period). The hotkeys are registered in Start, not here, so being made early can't lose them, but nothing
		// built before the load (a presenter's constructor, as did) may take it as a dependency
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
                // SystemEvents may throw in non-interactive sessions or when the desktop message window cannot be created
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
                    // Windows security policy or user permissions can deny process priority elevation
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
                this.UpdatePrewarm();
                this.KeepStackOrder();
            };
            this._stackTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.STACK_TIMER_MS);

            this._prewarmAfterHitTimer = this._platform.CreateTimer();
            this._prewarmAfterHitTimer.Tick += (sender, e) => this.PrewarmAfterHitTick();

            this._prewarmRestoreTimer = this._platform.CreateTimer();
            this._prewarmRestoreTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.PREWARM_RESTORE_POLL_MS);
            this._prewarmRestoreTimer.Tick += (sender, e) => this.PrewarmRestoreTimerTick();

            this._hideThumbnailsDelay = this.HideThumbnailsDelayTicks();

			HotkeyHandler.EnsureMessageWindow();

			// Set up before the hotkeys are registered, so they are held back from the start if they are off
			this._hotkeyHold = new HotkeyHold(processId => this._thumbnailViews.Values.FirstOrDefault(view => view.ProcessId == processId)?.Title, this._platform);

			this._lazyMinimizeRetryTimer = this._platform.CreateTimer();
			this._lazyMinimizeRetryTimer.Tick += (sender, e) => this.LazyMinimizeRetryTick();

			this._platform.StartPipe(this.PipeMessageReceived);
		}

		public IThumbnailView GetClientByPointer(IntPtr ptr)
        {
            return _thumbnailViews.FirstOrDefault(x => x.Key == ptr).Value;
        }

		public IThumbnailView GetActiveClient()
		{
			return GetClientByPointer(this._activeClient.Handle);
		}

        // The hide-previews delay in refresh timer ticks, as loaded; a negative one (a hand-edited profile) counts as none
        private int HideThumbnailsDelayTicks()
        {
            return Math.Max(0, this._configuration.HideThumbnailsDelay);
        }

        private void ThumbnailUpdateTimerTick(object sender, EventArgs e)
        {
            this.UpdateThumbnailsList();
            this.UpdateClientTransitions();
            this.RefreshThumbnails(timerTick: true);
            // The marked clients, whatever UseLazyMinimize says: with it off only the refresh-minimized hotkey marks clients
            // (a switch minimizes the client it leaves at once), and they are minimized again here as with it on
            this.MinimizeRequiredClients();
            this.EndPrewarmRefresh();
        }

	}
}
