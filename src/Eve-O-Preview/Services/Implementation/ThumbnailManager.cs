using EveOPreview.Configuration;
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

namespace EveOPreview.Services
{
	sealed class ThumbnailManager : IThumbnailManager
	{
		#region Private constants
		private const int WINDOW_POSITION_THRESHOLD_LOW = -10_000;
		private const int WINDOW_POSITION_THRESHOLD_HIGH = 31_000;
		private const int WINDOW_SIZE_THRESHOLD = 10;
		private const int FORCED_REFRESH_CYCLE_THRESHOLD = 2;
		private const int DEFAULT_LOCATION_CHANGE_NOTIFICATION_DELAY = 2;
		private int ProcessorCount = Environment.ProcessorCount;

        private const string DEFAULT_CLIENT_TITLE = "EVE";
        #endregion

        #region Private fields
        private readonly IMediator _mediator;
        private readonly IProcessMonitor _processMonitor;
        private readonly IWindowManager _windowManager;
        private readonly IThumbnailConfiguration _configuration;
        private readonly DispatcherTimer _thumbnailUpdateTimer;
        private readonly IThumbnailViewFactory _thumbnailViewFactory;
        private readonly Dictionary<IntPtr, IThumbnailView> _thumbnailViews;

        private (IntPtr Handle, string Title) _activeClient;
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

		private int _refreshCycleCount;
		private int _hideThumbnailsDelay;

        private List<HotkeyHandler> _cycleClientHotkeyHandlers = new List<HotkeyHandler>();

        // Cycle key waits for the user's own mouse release (see MouseReleaseGate)
        private readonly MouseReleaseGate _mouseReleaseGate = new MouseReleaseGate();
        private bool _isWaitingForMouseRelease;
        private (DateTime KeyTime, bool DownAtKey, long SinceReleaseAtKey) _waitPress;
        private int _waitPresses;
        private bool _waitCancelled;

        // Priority boost for the client in front and the one the cycle key will switch to next (see PriorityBooster)
        private readonly PriorityBooster _priorityBooster = new PriorityBooster();
        // Per-window "no minimize / restore animation" on the clients for NoAnimationEve
        private readonly ClientTransitions _clientTransitions = new ClientTransitions();
        // Every registered cycle key (a group's forward or backward hotkeys, by the group's client order) and when each
        // was last used, and when each client was last picked by its own hotkey or thumbnail, for the clients the keys
        // would switch to next (see PredictNextClients)
        private readonly List<(Dictionary<string, int> Order, bool IsForwards)> _cycleKeys = new List<(Dictionary<string, int> Order, bool IsForwards)>();
        private readonly Dictionary<(Dictionary<string, int> Order, bool IsForwards), long> _cycleKeyLastUse = new Dictionary<(Dictionary<string, int> Order, bool IsForwards), long>();
        private readonly Dictionary<string, long> _clientPickLastUse = new Dictionary<string, long>();
        private long _keyUses;

        // Client stack kept in cycle order (see KeepStackOrder)
        private const int STACK_TIMER_MS = 25;
        private const int STACK_REPEAT_MS = 250;
        private readonly DispatcherTimer _stackTimer;
        // At most this many clients are prepared under the window on top of a stack (see KeepStackOrder): room for a
        // group's forward and backward client and two fleet commanders' clients
        private const int STACK_MAX_DEPTH = 4;
        private readonly List<IntPtr> _stackPendingSinks = new List<IntPtr>();
        private readonly Dictionary<IntPtr, (IntPtr Under, DateTime At)> _stackLastPrestack = new Dictionary<IntPtr, (IntPtr Under, DateTime At)>();
        private string _lastStackMove = "";

        // Unminimize next in cycle (see UpdatePrewarm): with MinimizeInactiveClients, the client the cycle key will most
        // likely switch to next is restored without activation under the client in front, PREWARM_SETTLE_MS after a
        // switch, so it takes EVE's first-frame-after-restore stall in the background. One client at a time; one that
        // stops being the prediction is minimized again after PREWARM_GRACE_MS
        private const int PREWARM_SETTLE_MS = 400;
        private const int PREWARM_GRACE_MS = 1500;
        private const int PREWARM_CHECK_MS = 100;
        // A restore or minimize by the prewarm under a style that animates: the window's transitions stay off until this
        // long after it changed state (or PREWARM_TRANSITION_TIMEOUT_MS if it never does)
        private const int PREWARM_TRANSITION_HOLD_MS = 1000;
        private const int PREWARM_TRANSITION_TIMEOUT_MS = 15_000;
        private IntPtr _prewarmed;
        private string _prewarmedTitle;
        private DateTime _prewarmedAt;
        private bool _prewarmedSeenRestored;
        // The client that stopped being the prediction, until it is minimized again; IntPtr.Zero if none
        private (IntPtr Handle, string Title, DateTime Due) _prewarmGrace;
        private DateTime _prewarmSwitchAt;
        private DateTime _prewarmNotBefore;
        private DateTime _prewarmNextCheck;
        private bool _prewarmAfterMinimizeAll;
        private bool _prewarmRefreshRunning;
        // Minimized by the user or another program while prewarmed: not prewarmed again until the next switch
        private IntPtr _prewarmDeclined;
        // Skips already logged since the last switch (client and reason)
        private readonly HashSet<string> _prewarmSkipsLogged = new HashSet<string>();
        private readonly Dictionary<IntPtr, (bool Minimize, DateTime Since, DateTime? Reached)> _prewarmTransitionHolds = new Dictionary<IntPtr, (bool Minimize, DateTime Since, DateTime? Reached)>();
        private static readonly Lazy<CsvLog> PrewarmLog = new Lazy<CsvLog>(() => new CsvLog("EVE-O-Preview-prewarm.csv", "time,client,action,reason,detail", "PrewarmLog"));

        // Hot-reload support (issue #94)
        private readonly IConfigurationStorage _configurationStorage;
        private readonly Dispatcher _dispatcher;

		private readonly PipeServer _pipeServer;
		#endregion

		public ThumbnailManager(IMediator mediator, IThumbnailConfiguration configuration, IProcessMonitor processMonitor, IWindowManager windowManager, IThumbnailViewFactory factory, IConfigurationStorage configurationStorage)
        {
            this._mediator = mediator;
            this._processMonitor = processMonitor;
            this._windowManager = windowManager;
            this._configuration = configuration;
            this._thumbnailViewFactory = factory;

            // Hot-reload support (issue #94): capture the UI dispatcher now (ctor runs on the UI
            // thread) and react to external config edits by re-applying hotkeys.
            this._configurationStorage = configurationStorage;
            this._dispatcher = Dispatcher.CurrentDispatcher;
            this._configurationStorage.ConfigurationReloaded += this.OnConfigurationReloaded;

            this._activeClient = (IntPtr.Zero, ThumbnailManager.DEFAULT_CLIENT_TITLE);

            if (this._configuration.EveOPriorityHigh)
            {
                try
                {
                    System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.High;
                }
                catch (Exception)
                {
                    // Not critical
                }
            }

            this.EnableViewEvents();
            this._hoveredThumbnail = IntPtr.Zero;

            this._refreshCycleCount = 0;
            this._locationChangeNotificationSyncRoot = new object();
            this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);

            this._thumbnailViews = new Dictionary<IntPtr, IThumbnailView>();

            //  DispatcherTimer setup
            this._thumbnailUpdateTimer = new DispatcherTimer();
            this._thumbnailUpdateTimer.Tick += ThumbnailUpdateTimerTick;
            this._thumbnailUpdateTimer.Interval = new TimeSpan(0, 0, 0, 0, configuration.ThumbnailRefreshPeriod);

            this._stackTimer = new DispatcherTimer();
            this._stackTimer.Tick += (sender, e) =>
            {
                this.KeepStackOrder();
                this.UpdatePrewarm();
            };
            this._stackTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.STACK_TIMER_MS);

            this._hideThumbnailsDelay = this._configuration.HideThumbnailsDelay;

			// Set up before the hotkeys are registered, so they are held back from the start if they are off
			this._hotkeyHold = new HotkeyHold(processId => this._thumbnailViews.Values.FirstOrDefault(view => view.ProcessId == processId)?.Title);
			this.ConfigureHotkeyHold();

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			this.RegisterToggleHotkeysHotkey();

			this.RegisterConfiguredCycleHotkeys();
			this._pipeServer = new PipeServer();
            this._pipeServer.MessageReceived += this.PipeMessageReceived;
			this._pipeServer.Start();
		}

        private void PipeMessageReceived(object sender, PipeEnvelope e)
		{
            try
            {
                this._mediator.Publish(new ThumbnailPipeMessage(e.Type, e.Payload));
            }
            catch (Exception ex) { 
            }
		}

		public IThumbnailView GetClientByTitle(string title)
		{
			return _thumbnailViews.FirstOrDefault(x => x.Value.Title == title).Value;
		}

		public IThumbnailView GetClientByClientName(string clientName)
		{
			return _thumbnailViews.FirstOrDefault(x => x.Value.ClientName == clientName).Value;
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
			this.SwitchActiveClient(newClient.Key, newClient.Value.Title);
#if !LINUX
			this.QueueSinksAfterSwitch(uncovered);
#endif

            newClient.Value.SetHighlight();
            newClient.Value.Refresh(true);
        }

#if !LINUX
		// At the key (a cycle key, a client's own hotkey or its thumbnail): the new client comes up without activation and
		// every client window over it sinks away right now, each moved by its own thread, so a click just after the key
		// lands on the new client even while that client is still busy. Usually KeepStackOrder has put it directly under
		// the window on top of its stack (the client being left, or the last client shown on another monitor), so only
		// that window and the clients prepared in between for other keys move; a client that wasn't prepared is uncovered
		// the same way, however deep it lies. A window of another application over it: nothing extra is moved and the
		// switch works as before.
		private (IntPtr[] Above, bool Sunk) UncoverAtKey(IntPtr target)
		{
			IntPtr leaving = this._activeClient.Handle;
			if (!this._configuration.CycleKeepStackOrder || (target == leaving))
			{
				return (new IntPtr[0], false);
			}

			IntPtr[] above = this._windowManager.GetWindowsAbove(target);
			this._windowManager.RaiseNoActivate(target);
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
			this.PrewarmBeforeMinimizeAll();
			foreach (var x in _thumbnailViews.Reverse())
			{
				this._windowManager.MinimizeWindow(x.Value.Id, this._configuration.EffectiveWindowsAnimationStyle, false);
			}
		}
		public void ToggleHideAllPreviews()
		{
			_hideAllPreviews = !_hideAllPreviews;
			_refreshCycleCount = ThumbnailManager.FORCED_REFRESH_CYCLE_THRESHOLD + 1;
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

                var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) && _windowManager.IsWindowMinimized(o.Value.Id)).ToList();
				foreach (var entry in views)
				{
					IThumbnailView view = entry.Value;
					if (view.Id != foregroundWindowHandle && !view.IsPreventPreviews() )
					{
						this._windowManager.ShowWindowNoActivate(view.Id);
					}
				}
				//Thread.Sleep(35);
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
			foreach (var x in _thumbnailViews.Reverse())
			{
#if LINUX
			this._windowManager.ActivateWindow(x.Value.Id, x.Value.Title, true);
#else
				this._windowManager.ActivateWindow(x.Value.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
			}
		}

		public void CycleNextClient(bool isForwards, Dictionary<string, int> cycleOrder)
		{
			// Remembered so the clients the cycle keys would switch to next can be prepared (see PredictNextClients)
			this._cycleKeyLastUse[(cycleOrder, isForwards)] = ++this._keyUses;

			var next = this.FindNextClient(cycleOrder, isForwards, this._activeClient);
			if (next == null)
			{
				// unable to select anything !
				return;
			}

			this.SetActive(next.Value.Client);
			if (next.Value.FromStart)
			{
				this._activeClient = (next.Value.Client.Key, next.Value.Client.Value.Title);
			}
		}

        // Registers forward/back hotkeys for every configured cycle group, plus minimize-all.
        private void RegisterConfiguredCycleHotkeys()
        {
            if (this._configuration.CycleGroups != null)
            {
                foreach (CycleGroupConfiguration group in this._configuration.CycleGroups)
                {
                    RegisterCycleClientHotkey(group.ForwardHotkeys?.Select(x => this._configuration.StringToKey(x)), true, group.ClientsOrder);
                    RegisterCycleClientHotkey(group.BackwardHotkeys?.Select(x => this._configuration.StringToKey(x)), false, group.ClientsOrder);
                }
            }

            RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
        }

        public void RegisterCycleClientHotkey(IEnumerable<Keys> keys, bool isForwards, Dictionary<string, int> cycleOrder)
        {
            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    return;
                }

                var newHandler = new HotkeyHandler(default(IntPtr), hotkey);
                newHandler.Pressed += (object s, HandledEventArgs e) =>
                {
                    this.CycleAfterMouseRelease(isForwards, cycleOrder);
                    e.Handled = true;
                };

                newHandler.Register();
                this._cycleClientHotkeyHandlers.Add(newHandler);

                // A key in use: the client it would switch to is prepared too (see PredictNextClients)
                if ((cycleOrder != null) && !this._cycleKeys.Contains((cycleOrder, isForwards)))
                {
                    this._cycleKeys.Add((cycleOrder, isForwards));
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
            if (!this._configuration.CycleWaitForMouseRelease)
            {
                this.CycleNextClient(isForwards, cycleOrder);
                return;
            }

            var press = (KeyTime: DateTime.Now, DownAtKey: MouseReleaseGate.IsPrimaryButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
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

                DateTime switchTime = DateTime.Now;
                string from = this._activeClient.Title;

                this._windowManager.LastForegroundRefused = false;
                this._lastStackMove = "";
                this.CycleNextClient(isForwards, cycleOrder);

                // Logged only: Windows could refuse a late SetForegroundWindow (foreground lock); not seen in 2,779 switches
                bool refused = this._windowManager.LastForegroundRefused;

                ThumbnailManager.WriteCycleLog(press, switchTime, timedOut ? "1" : "0", this._waitPresses,
                    from, this._activeClient.Title, refused ? "1" : "0", this._lastStackMove, "switched");
            }
            catch (Exception ex)
            {
                CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(ex.Message));
            }
            finally
            {
                this._isWaitingForMouseRelease = false;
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
            ThumbnailManager.WriteCycleLog(this._waitPress, DateTime.Now, "", this._waitPresses, this._activeClient.Title, pickedClient, "", "", "cancelled");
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
            foreach (var hotkey in keys)
            {
                if (hotkey == Keys.None)
                {
                    return;
                }

                var newHandler = new HotkeyHandler(default(IntPtr), hotkey);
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
			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					return;
				}

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey);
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
			foreach (var hotkey in keys)
			{
				if (hotkey == Keys.None)
				{
					return;
				}

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey);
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

				var newHandler = new HotkeyHandler(default(IntPtr), hotkey) { Toggles = HotkeyDisableMode.GlobalDisable };
				newHandler.Pressed += (object s, HandledEventArgs e) =>
				{
					this._hotkeyHold.ToggleGlobal();
					e.Handled = true;
				};

				newHandler.Register();
				this._cycleClientHotkeyHandlers.Add(newHandler);
			}
		}

		// Hot-reload reaction (issue #94). Fires on a background thread, so marshal to the UI
		// thread before touching the WinForms message pump used by hotkey (un)registration.
		private void OnConfigurationReloaded()
        {
            this._dispatcher.BeginInvoke(new Action(() =>
            {
                this.RefreshHotkeys();
                this.UpdatePriorityBoost();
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

			this.ConfigureHotkeyHold();

			this.RegisterToggleHotkeysHotkey();

			// Re-register cycle / minimize-all hotkeys; while hotkeys are off they are held back (see HotkeyHold)
			this.RegisterConfiguredCycleHotkeys();

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));

			// Re-apply per-client hotkeys to existing thumbnails.
			foreach (IThumbnailView view in this._thumbnailViews.Values)
			{
				try
				{
					view.UnregisterHotkey();
				}
				catch { }
				view.RegisterHotkey(this._configuration.GetClientHotkey(view.Title));
			}
		}

		public void Start()
        {
            this._thumbnailUpdateTimer.Start();
            this._stackTimer.Start();
            this._hotkeyHold.Start();

            this.RefreshThumbnails();
        }

        public void Stop()
        {
            this._thumbnailUpdateTimer.Stop();
            this._stackTimer.Stop();
            this._hotkeyHold.Stop();
        }

        private void ThumbnailUpdateTimerTick(object sender, EventArgs e)
        {
            this.UpdateThumbnailsList();
            this.UpdateClientTransitions();
            this.RefreshThumbnails();
            if (_configuration.UseLazyMinimize) this.MinimizeRequiredClients();
            this.EndPrewarmRefresh();
        }

        private void MinimizeRequiredClients()
        {
			IntPtr foregroundWindowHandle = this._windowManager.GetForegroundWindowHandle();
			var views = this._thumbnailViews.Where(o => o.Value.Id != foregroundWindowHandle && !_configuration.IsPriorityClient(o.Value.Title) );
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
				this._windowManager.MinimizeWindowNoActivate(view.Id, this._configuration.EffectiveWindowsAnimationStyle);
                view.SetToMinimize(false);
			}
		}

private async void UpdateThumbnailsList()
        {
            this._processMonitor.GetUpdatedProcesses(out ICollection<IProcessInfo> addedProcesses, out ICollection<IProcessInfo> updatedProcesses, out ICollection<IProcessInfo> removedProcesses);

            List<string> viewsAdded = new List<string>();
            List<string> viewsRemoved = new List<string>();

            foreach (IProcessInfo process in addedProcesses)
            {
                Size initialSize = this._configuration.ThumbnailSize;
                if (this._configuration.PerClientThumbnailSize.Any(x => x.Key == process.Title))
                {
                    initialSize = this._configuration.PerClientThumbnailSize[process.Title];
                }

                IThumbnailView view = this._thumbnailViewFactory.Create(process.Handle, process.Title, this._configuration.ThumbnailSize, process.Id);
                view.IsOverlayEnabled = this._configuration.ShowThumbnailOverlays;
                view.IsExcludedFromCycleGroup = false;
                view.SetFrames(this._configuration.ShowThumbnailFrames);
                // Max/Min size limitations should be set AFTER the frames are disabled
                // Otherwise thumbnail window will be unnecessary resized
                view.SetSizeLimitations(this._configuration.ThumbnailMinimumSize, this._configuration.ThumbnailMaximumSize);
                view.SetTopMost(this._configuration.ShowThumbnailsAlwaysOnTop);

                view.ThumbnailLocation = this.IsManageableThumbnail(view)
                                            ? this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation)
                                            : this._configuration.LoginThumbnailLocation;

                this._thumbnailViews.Add(view.Id, view);

                view.ThumbnailResized = this.ThumbnailViewResized;
                view.ThumbnailMoved = this.ThumbnailViewMoved;
                view.ThumbnailFocused = this.ThumbnailViewFocused;
                view.ThumbnailLostFocus = this.ThumbnailViewLostFocus;
                view.ThumbnailActivated = this.ThumbnailActivated;
                view.ThumbnailDeactivated = this.ThumbnailDeactivated;

                view.ThumbnailToggleCycleGroup = this.ThumbnailToggleCycleGroup;

                view.RegisterHotkey(this._configuration.GetClientHotkey(view.Title));

				this.ApplyClientLayout(view);
				this.ApplyCaptionBar(view);
				this.ApplyCoreAffinity(view);

                // TODO Add extension filter here later
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsAdded.Add(view.Title);
                }
            }

            foreach (IProcessInfo process in updatedProcesses)
            {
                this._thumbnailViews.TryGetValue(process.Handle, out IThumbnailView view);

                if (view == null)
                {
                    // Something went terribly wrong
                    continue;
                }

                if (process.Title != view.Title) // update thumbnail title
                {
                    viewsRemoved.Add(view.Title);
                    view.Title = process.Title;
                    viewsAdded.Add(view.Title);

                    view.RegisterHotkey(this._configuration.GetClientHotkey(process.Title));

                    // A client that just logged in goes from the login spot to its own place now, not only on the next
                    // refresh with no thumbnail hovered (the hovered one itself stays under the pointer until it leaves)
                    if (this.IsManageableThumbnail(view) && (view.Id != this._hoveredThumbnail))
                    {
                        this.DisableViewEvents();
                        view.ThumbnailLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
                        view.ThumbnailSize = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
                        this.EnableViewEvents();
                    }

					this.ApplyClientLayout(view);
					this.ApplyCaptionBar(view);
					this.ApplyCoreAffinity(view);
				}
			}

            foreach (IProcessInfo process in removedProcesses)
            {
                IThumbnailView view = this._thumbnailViews[process.Handle];

                this._thumbnailViews.Remove(view.Id);
                if (view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    viewsRemoved.Add(view.Title);
                }

                view.UnregisterHotkey();

                view.ThumbnailResized = null;
                view.ThumbnailMoved = null;
                view.ThumbnailFocused = null;
                view.ThumbnailLostFocus = null;
                view.ThumbnailActivated = null;
                view.ThumbnailToggleCycleGroup = null;

                view.Close();
            }

            // Clients logged in, renamed or closed: the next client in the cycle may have changed
            if ((addedProcesses.Count > 0) || (updatedProcesses.Count > 0) || (removedProcesses.Count > 0))
            {
                this.UpdatePriorityBoost();
            }

            if ((viewsAdded.Count > 0) || (viewsRemoved.Count > 0))
            {
                await this._mediator.Publish(new ThumbnailListUpdated(viewsAdded, viewsRemoved));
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
            else if (!isClientWindow)
            {
                this._externalApplication = foregroundWindowHandle;
            }

            // No need to minimize EVE clients when switching out to non-EVE window (like thumbnail)
            if (!string.IsNullOrEmpty(foregroundWindowTitle))
            {
                this.SwitchActiveClient(foregroundWindowHandle, foregroundWindowTitle);
            }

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

            bool forceRefresh;
            if (this._refreshCycleCount++ >= ThumbnailManager.FORCED_REFRESH_CYCLE_THRESHOLD)
            {
                this._refreshCycleCount = 0;
                forceRefresh = true;
            }
            else
            {
                forceRefresh = false;
            }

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

                if (hideAllThumbnails || this._configuration.IsThumbnailDisabled(view.Title))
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

                if (this._configuration.HideLoginClientThumbnail && (view.Title == DEFAULT_CLIENT_TITLE))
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
                        view.ThumbnailLocation = this._configuration.GetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
                        view.ThumbnailSize = this._configuration.GetThumbnailSize(view.Title, this._activeClient.Title, view.ThumbnailSize);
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
					view.Refresh(forceRefresh);
				}

			}

            this.EnableViewEvents();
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

            foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
            {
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
            }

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

		private void SwitchActiveClient(IntPtr foregroundClientHandle, string foregroundClientTitle)
		{
			// Check if any actions are needed
			if (this._activeClient.Handle == foregroundClientHandle)
			{
				return;
			}
			System.Diagnostics.Debug.WriteLine($"SwitchActiveClient {foregroundClientTitle}");

#if LINUX
   			    this._windowManager.ActivateWindow(foregroundClientHandle, foregroundClientTitle, true);
#else
			this._windowManager.ActivateWindow(foregroundClientHandle, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif

            // The client being left is the next one in the cycle from the new client: kept restored (see UpdatePrewarm)
            (IntPtr Handle, string Title) left = this._activeClient;
            bool keepLeft = this.PrewarmKeepsLeftClient((foregroundClientHandle, foregroundClientTitle));

            // Minimize the currently active client if needed
            if (this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(this._activeClient.Title) && !keepLeft)
            {
                // System.Diagnostics.Debug.WriteLine($"Calling MinimizeWindow {this._activeClient.Title}");
                //					this._windowManager.MinimizeWindow(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle, false);
                var view = GetClientByPointer(this._activeClient.Handle);
                if (_configuration.UseLazyMinimize)
                {
                    view?.SetToMinimize(true);
                } else
                {
					System.Threading.Thread.Sleep(20);
					this._windowManager.MinimizeWindow(this._activeClient.Handle, this._configuration.EffectiveWindowsAnimationStyle, false);
				}
			}
			// The client just left sinks to the bottom of the client stack once the switch has completed (KeepStackOrder)
			this._stackPendingSinks.Remove(this._activeClient.Handle);
			this._stackPendingSinks.Add(this._activeClient.Handle);
			this._activeClient = (foregroundClientHandle, foregroundClientTitle);

			this.PrewarmAfterSwitch(left, keepLeft);
			this.UpdatePriorityBoost();
        }

        // Keeps the stacked clients in cycle order, by window z-order only (no activation, no input):
        // - once a switch has completed, the client just left sinks to the bottom of the run of clients below it, never
        //   past a non-EVE window, so over a cycle the stack becomes: current, next, the one after, ...
        // - the clients the keys would switch to next (every group's forward and backward key and every client's own
        //   hotkey, such as a fleet commander's; see PredictNextClients) are placed directly under the window on top of
        //   their stack, the most likely first, at most STACK_MAX_DEPTH deep. A stack is the pile of clients on one spot
        //   (usually one monitor), so a client on another monitor goes under the last client shown there. This repairs
        //   the order at once after any detour (FC hotkey, another group's key, backward key, alt-tab)
        // SetActive can then uncover the next client at the key press even while it is busy. Moves happen only while the
        // active client really is in front, and only under a client window that is on top, so they stay hidden. Runs on
        // the UI thread every STACK_TIMER_MS.
        private void KeepStackOrder()
        {
#if !LINUX
            if (!this._configuration.CycleKeepStackOrder)
            {
                return;
            }

            IntPtr active = this._activeClient.Handle;
            if ((active == IntPtr.Zero) || !this._thumbnailViews.ContainsKey(active) || (this._windowManager.GetForegroundWindowHandle() != active))
            {
                return;
            }

            // Only within the new client's stack: a client left for one on another monitor stays on top of its own
            // monitor, and steps aside when a key brings up the client prepared under it
            foreach (IntPtr left in this._stackPendingSinks.ToList())
            {
                this._stackPendingSinks.Remove(left);
                if ((left != active) && this._thumbnailViews.ContainsKey(left) && this._windowManager.Overlaps(left, active))
                {
                    this.SinkClient(left);
                }
            }

            // Window on top of a stack -> that window and the clients placed under it so far, top first
            var piles = new Dictionary<IntPtr, List<IntPtr>>();
            foreach (IThumbnailView next in this.PredictNextClients().Select(p => p.View).Distinct())
            {
                if ((next.Id == active) || this._windowManager.IsWindowMinimized(next.Id))
                {
                    continue;
                }

                IntPtr[] above = this._windowManager.GetWindowsAbove(next.Id);
                if ((above.Length == 0) || !this._thumbnailViews.ContainsKey(above[0]))
                {
                    // Already on top of its stack, or another application's window is on top: left alone
                    continue;
                }

                IntPtr top = above[0];
                if (!piles.TryGetValue(top, out List<IntPtr> pile))
                {
                    pile = new List<IntPtr> { top };
                    piles[top] = pile;
                }
                if (pile.Count > ThumbnailManager.STACK_MAX_DEPTH)
                {
                    continue;
                }

                // In place when exactly the pile so far lies over it, seen from the client itself (overlap is not
                // transitive: a window can overlap the one on top without overlapping the clients in between)
                bool inPlace = above.SequenceEqual(pile);
                IntPtr under = pile[pile.Count - 1];
                pile.Add(next.Id);
                if (inPlace)
                {
                    continue;
                }

                // The move is carried out by the client's own thread; don't queue repeats while that client is busy
                if (this._stackLastPrestack.TryGetValue(next.Id, out var last) && (last.Under == under)
                    && ((DateTime.UtcNow - last.At).TotalMilliseconds < ThumbnailManager.STACK_REPEAT_MS))
                {
                    continue;
                }

                this._windowManager.PlaceBelowNoActivate(next.Id, under);
                if (this._stackLastPrestack.Count > 64)
                {
                    this._stackLastPrestack.Clear();
                }
                this._stackLastPrestack[next.Id] = (under, DateTime.UtcNow);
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
        }

        // NoAnimationEve switches the minimize / restore animation off on every client window itself; the other styles
        // leave the windows alone (NoAnimationGlobal only uses the system-wide switch, like upstream)
        private void UpdateClientTransitions()
        {
            bool disable = this._configuration.EffectiveWindowsAnimationStyle == AnimationStyle.NoAnimationEve;
            this._clientTransitions.Update(this._thumbnailViews.Values.Select(v => (v.Id, v.Title)), disable);
        }

        // The refresh-minimized / minimize-all hotkeys minimize and restore clients in the background too; the first use
        // may switch the default style to NoAnimationEve (see EffectiveWindowsAnimationStyle), before any window moves
        private void MarkBackgroundMinimizeUsed()
        {
            if (!this._configuration.BackgroundMinimizeUsed)
            {
                this._configuration.BackgroundMinimizeUsed = true;
                this.UpdateClientTransitions();
            }
        }

        private bool PrewarmEnabled =>
#if LINUX
            false;
#else
            this._configuration.UnminimizeNextInCycle && this._configuration.MinimizeInactiveClients;
#endif

        // Unminimize next in cycle (UnminimizeNextInCycle, with MinimizeInactiveClients), on the stack timer. A switch to a
        // minimized client pays EVE's first frame after the restore (about half a second, with the client's message queue
        // blocked), and the stack order (KeepStackOrder, UncoverAtKey) can't help a minimized client. So once a switch has
        // settled (PREWARM_SETTLE_MS, with the new client in front), the one client the cycle key will most likely switch
        // to next (the first cycle-key prediction of PredictNextClients) is restored without activation, directly under
        // the client in front, if it lands on that client's stack. It takes the stall in the background; at the key it is
        // only raised, as without minimizing. Minimize inactive clients and lazy minimize leave it alone. A client that
        // stops being the prediction is minimized again after PREWARM_GRACE_MS, unless it is in front or the prediction
        // again by then. Nothing while the hotkeys are toggled off, after Minimize all (until the next switch) or while
        // the refresh-minimized hotkey's clients are up. Window state and z-order only (ShowWindowAsync, SetWindowPos,
        // the compositor's transitions flag): no activation, no input, nothing inside any client. Every step is logged
        // to EVE-O-Preview-prewarm.csv.
        private void UpdatePrewarm()
        {
            this.UpdatePrewarmTransitionHolds();

            if (!this.PrewarmEnabled)
            {
                if ((this._prewarmed != IntPtr.Zero) || (this._prewarmGrace.Handle != IntPtr.Zero))
                {
                    this.DropPrewarm("setting off", this._configuration.MinimizeInactiveClients);
                }
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (now < this._prewarmNextCheck)
            {
                return;
            }
            this._prewarmNextCheck = now.AddMilliseconds(ThumbnailManager.PREWARM_CHECK_MS);

            this.CheckPrewarmedWindow(now);

            IntPtr foreground = this._windowManager.GetForegroundWindowHandle();
            IntPtr active = this._activeClient.Handle;
            IThumbnailView next = this.PredictNextCycleClient(this._activeClient);
            string blocked = this._hotkeyHold.IsToggledOff ? "hotkeys off"
                : this._prewarmAfterMinimizeAll ? "minimize all"
                : this._prewarmRefreshRunning ? "refresh"
                : null;

            // A client in its grace period is the prediction again: prewarmed again as it is (if it got minimized meanwhile,
            // it is restored like any other, below)
            if ((next != null) && (next.Id == this._prewarmGrace.Handle) && (blocked == null) && !this._windowManager.IsWindowMinimized(next.Id)
                && (this.PrewarmBlockReason(next, active) == null))
            {
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
                if (this._prewarmed != IntPtr.Zero)
                {
                    this.ReleasePrewarm("prediction moved", next.Title, now);
                }
                this.SetPrewarmed(next, "prediction again", "front=" + this._activeClient.Title, now);
            }

            // The prewarmed client is no longer the prediction, or may no longer be prewarmed: into the grace period. Not
            // while it is in front: a switch to it (alt-tab) is noticed by the next thumbnail refresh
            if ((this._prewarmed != IntPtr.Zero) && (foreground != this._prewarmed))
            {
                string reason = (next == null) ? "no prediction"
                    : (next.Id != this._prewarmed) ? "prediction moved"
                    : this._hotkeyHold.IsToggledOff ? "hotkeys off"
                    : this.PrewarmBlockReason(next, active);
                if (reason != null)
                {
                    this.ReleasePrewarm(reason, next?.Title, now);
                }
            }

            // Grace period over: minimized again (not while it is in front, see above)
            if ((this._prewarmGrace.Handle != IntPtr.Zero) && (now >= this._prewarmGrace.Due) && (foreground != this._prewarmGrace.Handle))
            {
                var grace = this._prewarmGrace;
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
                this.ReminimizePrewarm(grace.Handle, grace.Title, "grace over", now);
            }

            // Prewarm, once the switch has settled with the new client in front
            if ((this._prewarmed != IntPtr.Zero) || (next == null) || (now < this._prewarmNotBefore) || this._isWaitingForMouseRelease
                || (active == IntPtr.Zero) || (foreground != active) || this._windowManager.IsWindowMinimized(active))
            {
                return;
            }

            string skip = blocked ?? this.PrewarmBlockReason(next, active);
            if (skip != null)
            {
                if (this._prewarmSkipsLogged.Add(next.Id.ToString("X") + "|" + skip))
                {
                    this.WritePrewarmLog(next.Title, "skip", skip, "front=" + this._activeClient.Title);
                }
                return;
            }

            string detail = "since_switch_ms=" + (int)(now - this._prewarmSwitchAt).TotalMilliseconds + " settle_ms=" + ThumbnailManager.PREWARM_SETTLE_MS
                + " front=" + this._activeClient.Title;
            if (this._windowManager.IsWindowMinimized(next.Id))
            {
                // Lands directly under the client in front; KeepStackOrder keeps it there, as the most likely next client
                this.HoldPrewarmTransitions(next.Id, next.Title, false, now);
                this._windowManager.ShowWindowNoActivate(next.Id);
                this._windowManager.PlaceBelowNoActivate(next.Id, active);
                this.SetPrewarmed(next, "restored", detail, now);
            }
            else
            {
                // Not minimized (yet): only kept from being minimized
                this.SetPrewarmed(next, "kept restored", detail, now);
            }
        }

        // The client the cycle key will most likely switch to next from the given client (the priority boost's "next")
        private IThumbnailView PredictNextCycleClient((IntPtr Handle, string Title) active)
        {
            return this.PredictNextClients(active).Where(p => p.Order != null).Select(p => p.View).FirstOrDefault();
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
            if (view.Id == this._prewarmDeclined)
            {
                return "declined";
            }
            // Only on the stack of the client in front, where it is covered: its restored rectangle has to overlap that
            // client by the stack rule (WindowManager.Overlaps)
            if (!this._windowManager.OverlapsWhenRestored(view.Id, front))
            {
                return "other stack";
            }
            return null;
        }

        private void SetPrewarmed(IThumbnailView view, string reason, string detail, DateTime now)
        {
            if (this._prewarmGrace.Handle == view.Id)
            {
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
            }
            this._prewarmed = view.Id;
            this._prewarmedTitle = view.Title;
            this._prewarmedAt = now;
            this._prewarmedSeenRestored = !this._windowManager.IsWindowMinimized(view.Id);
            view.SetToMinimize(false);
            this.WritePrewarmLog(view.Title, "prewarm", reason, detail);
        }

        // The prewarmed client closed, or got minimized by someone else (Ctrl+click on its thumbnail, Windows, another
        // program): no longer prewarmed, and not prewarmed again until the next switch
        private void CheckPrewarmedWindow(DateTime now)
        {
            if (this._prewarmed == IntPtr.Zero)
            {
                return;
            }

            if (!this._thumbnailViews.ContainsKey(this._prewarmed))
            {
                this._prewarmed = IntPtr.Zero;
                this.WritePrewarmLog(this._prewarmedTitle, "wasted", "closed", "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds);
                return;
            }

            if (!this._windowManager.IsWindowMinimized(this._prewarmed))
            {
                this._prewarmedSeenRestored = true;
                return;
            }

            // Minimized while the restore is still on its way is expected, for a while
            if (this._prewarmedSeenRestored || ((now - this._prewarmedAt).TotalMilliseconds >= ThumbnailManager.PREWARM_TRANSITION_TIMEOUT_MS))
            {
                this._prewarmDeclined = this._prewarmed;
                this._prewarmed = IntPtr.Zero;
                this.WritePrewarmLog(this._prewarmedTitle, "wasted", this._prewarmedSeenRestored ? "minimized" : "not restored",
                    "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds);
            }
        }

        // The prewarmed client is not needed any more: minimized again once its grace period is over. Only one client is
        // in its grace period at a time: one there already is minimized now
        private void ReleasePrewarm(string reason, string nextTitle, DateTime now)
        {
            IntPtr handle = this._prewarmed;
            string title = this._prewarmedTitle;
            this._prewarmed = IntPtr.Zero;

            if (this._prewarmGrace.Handle != IntPtr.Zero)
            {
                var grace = this._prewarmGrace;
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
                this.ReminimizePrewarm(grace.Handle, grace.Title, "replaced", now);
            }

            this._prewarmGrace = (handle, title, now.AddMilliseconds(ThumbnailManager.PREWARM_GRACE_MS));
            this.WritePrewarmLog(title, "wasted", reason, "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds
                + " grace_ms=" + ThumbnailManager.PREWARM_GRACE_MS + " next=" + (nextTitle ?? ""));
        }

        // Minimizes a client the prewarm restored or kept restored, without activation; not the client in front, and only
        // while minimize inactive clients is on (never a priority client)
        private void ReminimizePrewarm(IntPtr handle, string title, string reason, DateTime now)
        {
            if (!this._thumbnailViews.TryGetValue(handle, out IThumbnailView view) || (handle == this._prewarmed)
                || (handle == this._activeClient.Handle) || (handle == this._windowManager.GetForegroundWindowHandle())
                || !this._configuration.MinimizeInactiveClients || this._configuration.IsPriorityClient(view.Title))
            {
                return;
            }

            bool wasMinimized = this._windowManager.IsWindowMinimized(handle);
            this.HoldPrewarmTransitions(handle, view.Title, true, now);
            // ShowWindowAsync(SW_SHOWMINNOACTIVE) only: the window's own transitions flag covers it (the style's, or the
            // hold above), and the system-wide animation setting is left alone
            this._windowManager.MinimizeWindowNoActivate(handle, AnimationStyle.NoAnimationEve);
            this.WritePrewarmLog(view.Title, "reminimize", reason, "grace_ms=" + ThumbnailManager.PREWARM_GRACE_MS + " was_minimized=" + (wasMinimized ? "1" : "0"));
        }

        // The setting went off: the prewarmed client and the one in its grace period are minimized again now (or only
        // forgotten, when minimize inactive clients went off)
        private void DropPrewarm(string reason, bool reminimize)
        {
            DateTime now = DateTime.UtcNow;
            if (this._prewarmed != IntPtr.Zero)
            {
                IntPtr handle = this._prewarmed;
                this._prewarmed = IntPtr.Zero;
                this.WritePrewarmLog(this._prewarmedTitle, "wasted", reason, "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds);
                if (reminimize)
                {
                    this.ReminimizePrewarm(handle, this._prewarmedTitle, reason, now);
                }
            }

            if (this._prewarmGrace.Handle != IntPtr.Zero)
            {
                var grace = this._prewarmGrace;
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
                if (reminimize)
                {
                    this.ReminimizePrewarm(grace.Handle, grace.Title, reason, now);
                }
            }
        }

        // Is the client prewarmed, or in its grace period (minimize inactive clients and lazy minimize leave it alone)
        private bool IsKeptByPrewarm(IntPtr handle)
        {
            return (handle != IntPtr.Zero) && ((handle == this._prewarmed) || (handle == this._prewarmGrace.Handle));
        }

        // At a switch, before the client being left is minimized: is it the client the cycle key will most likely switch
        // to from the new one, and may it be prewarmed? Then it is kept restored instead of being minimized and restored
        // again (a group of two clients, or back and forth)
        private bool PrewarmKeepsLeftClient((IntPtr Handle, string Title) newClient)
        {
            if (!this.PrewarmEnabled)
            {
                return false;
            }

            IntPtr left = this._activeClient.Handle;
            if ((left == IntPtr.Zero) || (left == newClient.Handle) || !this._thumbnailViews.TryGetValue(left, out IThumbnailView view)
                || this._hotkeyHold.IsToggledOff || this._prewarmRefreshRunning || this._windowManager.IsWindowMinimized(left))
            {
                return false;
            }

            IThumbnailView next = this.PredictNextCycleClient(newClient);
            return (next != null) && (next.Id == left) && (this.PrewarmBlockReason(view, newClient.Handle) == null);
        }

        // A switch has happened (the active client is the new one): landed on the prewarmed client, or on the one in its
        // grace period; the client left is kept restored if PrewarmKeepsLeftClient said so. The next prewarm waits for
        // the switch to settle
        private void PrewarmAfterSwitch((IntPtr Handle, string Title) left, bool keepLeft)
        {
            DateTime now = DateTime.UtcNow;
            this._prewarmSwitchAt = now;
            this._prewarmNotBefore = now.AddMilliseconds(ThumbnailManager.PREWARM_SETTLE_MS);
            this._prewarmAfterMinimizeAll = false;
            this._prewarmDeclined = IntPtr.Zero;
            this._prewarmSkipsLogged.Clear();

            IntPtr active = this._activeClient.Handle;
            if ((this._prewarmed != IntPtr.Zero) && (this._prewarmed == active))
            {
                // restored_seen: the prewarm's restore had been carried out before the switch (0: the key came first)
                bool seenRestored = this._prewarmedSeenRestored || !this._windowManager.IsWindowMinimized(active);
                this._prewarmed = IntPtr.Zero;
                this.WritePrewarmLog(this._prewarmedTitle, "kept", "prewarmed", "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds
                    + " restored_seen=" + (seenRestored ? "1" : "0"));
            }

            if ((this._prewarmGrace.Handle != IntPtr.Zero) && (this._prewarmGrace.Handle == active))
            {
                string title = this._prewarmGrace.Title;
                this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));
                this.WritePrewarmLog(title, "kept", "grace", "");
            }

            if (keepLeft && this._thumbnailViews.TryGetValue(left.Handle, out IThumbnailView view))
            {
                if (this._prewarmed != IntPtr.Zero)
                {
                    this.ReleasePrewarm("prediction moved", view.Title, now);
                }
                this.SetPrewarmed(view, "kept restored", "since_switch_ms=0 left=1 front=" + this._activeClient.Title, now);
            }
        }

        // Minimize all: minimizes the prewarmed client too, and nothing is prewarmed until the next switch
        private void PrewarmBeforeMinimizeAll()
        {
            this._prewarmAfterMinimizeAll = true;

            DateTime now = DateTime.UtcNow;
            if (this._prewarmed != IntPtr.Zero)
            {
                this._prewarmed = IntPtr.Zero;
                this.WritePrewarmLog(this._prewarmedTitle, "wasted", "minimize all", "since_prewarm_ms=" + (int)(now - this._prewarmedAt).TotalMilliseconds);
            }
            this._prewarmGrace = (IntPtr.Zero, null, default(DateTime));

            // A transitions hold waiting for a restore now waits for the minimize instead
            foreach (IntPtr handle in this._prewarmTransitionHolds.Keys.ToList())
            {
                this._prewarmTransitionHolds[handle] = (true, now, null);
            }
        }

        // The thumbnail refresh after the refresh-minimized hotkey has minimized its clients again (lazy minimize): the
        // prewarm may go on, once settled
        private void EndPrewarmRefresh()
        {
            if (!this._prewarmRefreshRunning)
            {
                return;
            }

            this._prewarmRefreshRunning = false;
            DateTime notBefore = DateTime.UtcNow.AddMilliseconds(ThumbnailManager.PREWARM_SETTLE_MS);
            if (notBefore > this._prewarmNotBefore)
            {
                this._prewarmNotBefore = notBefore;
            }
        }

        // No minimize / restore animation from the prewarm under any style: NoAnimationEve has the flag on every client
        // already; under the other styles the window gets it for this one restore or minimize (see ClientTransitions),
        // and it is put back once the window has changed state (UpdatePrewarmTransitionHolds). The system-wide setting
        // (NoAnimationGlobal) is not used here: a restore or minimize posted to a client is carried out by the client's
        // own thread, later than a temporary system-wide switch would last.
        private void HoldPrewarmTransitions(IntPtr handle, string title, bool minimize, DateTime now)
        {
            if (this._clientTransitions.HoldOff(handle, title))
            {
                this._prewarmTransitionHolds[handle] = (minimize, now, null);
            }
        }

        private void UpdatePrewarmTransitionHolds()
        {
            if (this._prewarmTransitionHolds.Count == 0)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            foreach (var entry in this._prewarmTransitionHolds.ToList())
            {
                var hold = entry.Value;
                bool done = !this._thumbnailViews.ContainsKey(entry.Key);
                if (!done)
                {
                    if (!hold.Reached.HasValue && (this._windowManager.IsWindowMinimized(entry.Key) == hold.Minimize))
                    {
                        hold.Reached = now;
                        this._prewarmTransitionHolds[entry.Key] = hold;
                    }
                    done = (hold.Reached.HasValue && ((now - hold.Reached.Value).TotalMilliseconds >= ThumbnailManager.PREWARM_TRANSITION_HOLD_MS))
                        || ((now - hold.Since).TotalMilliseconds >= ThumbnailManager.PREWARM_TRANSITION_TIMEOUT_MS);
                }

                if (done)
                {
                    this._prewarmTransitionHolds.Remove(entry.Key);
                    this._clientTransitions.EndHold(entry.Key);
                }
            }
        }

        // One line per prewarm step; detail starts with prewarm_restored, the number of clients restored or kept restored
        // by the prewarm after this step (the prewarmed one and the one in its grace period)
        private void WritePrewarmLog(string client, string action, string reason, string detail)
        {
            int restored = ((this._prewarmed != IntPtr.Zero) ? 1 : 0) + ((this._prewarmGrace.Handle != IntPtr.Zero) ? 1 : 0);
            PrewarmLog.Value.Write(string.Join(",", DateTime.Now.ToString("HH:mm:ss.fff"), CsvLog.Quote(client), action, reason,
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

            this._priorityBooster.Update(wanted, enabled && this._configuration.PriorityBoostFrontGpu);
        }

        // The client each key would switch to from the active client, the most likely key first:
        // 1. the cycle keys of the groups the active client is in: the most recently used first, then forward before
        //    backward, then profile order
        // 2. every other key, the most recently used first: the other groups' cycle keys and the clients' own hotkeys
        //    (such as each fleet's FC) once used; picking the client by its thumbnail counts as a use. Cycle keys never
        //    used: forward before backward, then profile order
        // A cycle key's client is worked out by FindNextClient like the key itself, so a prediction is exactly where that
        // key goes. A client's own hotkey has Order null.
        private List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients()
        {
            return this.PredictNextClients(this._activeClient);
        }

        // The same, from the given client instead of the active one
        private List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View)> PredictNextClients((IntPtr Handle, string Title) active)
        {
            var candidates = new List<(Dictionary<string, int> Order, bool IsForwards, IThumbnailView View, int Tier, long Used, int Kind, int Index)>();
            int index = 0;
            foreach (var key in this._cycleKeys)
            {
                var next = this.FindNextClient(key.Order, key.IsForwards, active);
                if ((next != null) && (next.Value.Client.Key != active.Handle))
                {
                    candidates.Add((key.Order, key.IsForwards, next.Value.Client.Value,
                        this.CycleKeyContains(key.Order, active) ? 0 : 1,
                        this._cycleKeyLastUse.TryGetValue(key, out long used) ? used : 0, 0, index));
                }
                index++;
            }

            // Clients with their own hotkey, once it has been used: the most recently picked ones, no more than a stack can
            // prepare (a player with a key on every client doesn't get unused ones prepared, or every client checked)
            var picks = this._thumbnailViews.Values
                .Where(view => (view.Id != active.Handle) && this._clientPickLastUse.ContainsKey(view.Title)
                    && (this._configuration.GetClientHotkey(view.Title) != Keys.None))
                .Select(view => (View: view, Used: this._clientPickLastUse[view.Title], Index: index++))
                .OrderByDescending(x => x.Used)
                .ThenBy(x => x.Index)
                .Take(ThumbnailManager.STACK_MAX_DEPTH)
                .ToList();
            foreach (var pick in picks)
            {
                candidates.Add((null, true, pick.View, 1, pick.Used, 1, pick.Index));
            }

            return candidates
                .OrderBy(x => x.Tier)
                .ThenByDescending(x => x.Used)
                .ThenBy(x => x.Kind)
                .ThenBy(x => x.IsForwards ? 0 : 1)
                .ThenBy(x => x.Index)
                .Select(x => (x.Order, x.IsForwards, x.View))
                .ToList();
        }

        // Where the cycle key with this client order and direction goes from the given client: the next member after it,
        // or the first member when the client is not a member or is the last one. An empty order means every client, in
        // the order EVE-O found them. null = nothing to switch to. The cycle key and PredictNextClients both use this, so
        // a prediction always matches the switch. (The former body of CycleNextClient, with the group entries resolved
        // through EntryWindows / EntryMatches.)
        private (KeyValuePair<IntPtr, IThumbnailView> Client, bool FromStart)? FindNextClient(Dictionary<string, int> cycleOrder, bool isForwards, (IntPtr Handle, string Title) active)
        {
            if (cycleOrder == null)
            {
                return null;
            }

            Dictionary<string, int> order = cycleOrder;
            if (order.Count == 0)
            {
                order = new Dictionary<string, int>();
                int index = 0;
                foreach (var x in this._thumbnailViews)
                {
                    if (!order.ContainsKey(x.Value.Title))
                    {
                        order.Add(x.Value.Title, index++);
                    }
                }
            }

            IOrderedEnumerable<KeyValuePair<string, int>> clientOrder = isForwards ? order.OrderBy(x => x.Value) : order.OrderByDescending(x => x.Value);

            bool setNextClient = false;
            foreach (var t in clientOrder)
            {
                bool isActive = this.EntryMatches(t.Key, active);
                if (isActive && (t.Key != DEFAULT_CLIENT_TITLE))
                {
                    setNextClient = true;
                    continue;
                }

                // cycle through login screens ?
                if (isActive && (t.Key == DEFAULT_CLIENT_TITLE))
                {
                    IThumbnailView lastClient = this._thumbnailViews.FirstOrDefault(x => x.Value.Title == t.Key && x.Value.Id == active.Handle).Value;
                    if (lastClient == null)
                    {
                        setNextClient = true;
                        continue;
                    }

                    foreach (var pc in this.EntryWindows(t.Key, isForwards))
                    {
                        if (pc.Value.Id.Equals(lastClient.Id))
                        {
                            setNextClient = true;
                            continue;
                        }

                        if (!setNextClient)
                        {
                            continue;
                        }

                        // this is the next client (at login screen)
                        return (pc, false);
                    }

                    // rolled off top of list - back to first (if any there!)
                    continue;
                }

                if (!setNextClient)
                {
                    continue;
                }

                List<KeyValuePair<IntPtr, IThumbnailView>> windows = this.EntryWindows(t.Key, isForwards);
                if (windows.Count > 0)
                {
                    return (windows[0], false);
                }
            }

            // we didn't get a next one. just get the first one from the start.
            foreach (var t in clientOrder)
            {
                List<KeyValuePair<IntPtr, IThumbnailView>> windows = this.EntryWindows(t.Key, isForwards);
                if (windows.Count > 0)
                {
                    return (windows[0], true);
                }
            }

            // unable to select anything !
            return null;
        }

        // The windows a cycle-group entry stands for, in cycle order: the client with that title; for the nameless entry
        // "EVE", every nameless window (a login screen, or a character that logged off), by window handle. Clients
        // excluded from the cycle are left out. Together with EntryMatches the one place that ties group entries to
        // windows, so a remembered identity per window (last character, or its account) can be added here later.
        private List<KeyValuePair<IntPtr, IThumbnailView>> EntryWindows(string entry, bool isForwards)
        {
            if (entry == DEFAULT_CLIENT_TITLE)
            {
                return (isForwards ? this._thumbnailViews.OrderBy(x => x.Value.Id.ToInt64()) : this._thumbnailViews.OrderByDescending(x => x.Value.Id.ToInt64()))
                    .Where(x => x.Value.Title == entry && !x.Value.IsExcludedFromCycleGroup)
                    .ToList();
            }

            var client = this._thumbnailViews.FirstOrDefault(x => x.Value.Title == entry && !x.Value.IsExcludedFromCycleGroup);
            return (client.Value == null) ? new List<KeyValuePair<IntPtr, IThumbnailView>>() : new List<KeyValuePair<IntPtr, IThumbnailView>> { client };
        }

        // Does a cycle-group entry stand for this window (by title today; see EntryWindows)
        private bool EntryMatches(string entry, (IntPtr Handle, string Title) client)
        {
            return entry == client.Title;
        }

        // Is the window a member of the cycle key's group; an empty order stands for every client
        private bool CycleKeyContains(Dictionary<string, int> order, (IntPtr Handle, string Title) client)
        {
            if (order == null)
            {
                return false;
            }

            return (order.Count == 0) ? this._thumbnailViews.ContainsKey(client.Handle) : order.Keys.Any(entry => this.EntryMatches(entry, client));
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

        private void ThumbnailActivated(IntPtr id)
        {
            IThumbnailView view = this._thumbnailViews[id];

			System.Diagnostics.Debug.WriteLine($"ThumbnailActivated {view.Title}");

			this.CancelWaitingCycle(view.Title);

			// Picked by its own hotkey or thumbnail: remembered for PredictNextClients, and uncovered at once like the
			// client of a cycle key (see UncoverAtKey)
#if !LINUX
			(IntPtr[] Above, bool Sunk) uncovered = (new IntPtr[0], false);
#endif
			if (view.Id != this._activeClient.Handle)
			{
				this._clientPickLastUse[view.Title] = ++this._keyUses;
#if !LINUX
				var press = (KeyTime: DateTime.Now, DownAtKey: MouseReleaseGate.IsPrimaryButtonDown(), SinceReleaseAtKey: this._mouseReleaseGate.MsSinceRelease());
				string from = this._activeClient.Title;
				this._lastStackMove = "";
				uncovered = this.UncoverAtKey(view.Id);
				ThumbnailManager.WriteCycleLog(press, press.KeyTime, "", 1, from, view.Title, "", this._lastStackMove, "picked");
#endif
			}

			Task.Run(() =>
				{
#if LINUX
					this._windowManager.ActivateWindow(view.Id, view.Title, true);
#else
					this._windowManager.ActivateWindow(view.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
#endif
            })
                .ContinueWith((task) =>
                {
                    // This code should be executed on UI thread
                    this.SwitchActiveClient(view.Id, view.Title);
#if !LINUX
                    this.QueueSinksAfterSwitch(uncovered);
#endif
                    this.UpdateClientLayouts();
                    this.RefreshThumbnails();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

		private void ThumbnailDeactivated(IntPtr id, bool switchOut)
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

                this._windowManager.MinimizeWindow(view.Id, this._configuration.EffectiveWindowsAnimationStyle, true);
                this.RefreshThumbnails();
            }
        }

        private void ThumbnailToggleCycleGroup(IntPtr id)
        {
            var view = GetClientByPointer(id);
            if (view != null)
            {
                view.IsExcludedFromCycleGroup = !view.IsExcludedFromCycleGroup;
                view.SetCycleGroupIndicator(view.IsExcludedFromCycleGroup, _configuration.CycleGroupIndicatorAnchor);

            }
			_refreshCycleCount = ThumbnailManager.FORCED_REFRESH_CYCLE_THRESHOLD + 1;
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

            int width = this._configuration.ThumbnailSize.Width;
            int height = this._configuration.ThumbnailSize.Height;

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

                if (view.Id == testView.Id)
                {
                    continue;
                }

                int testX = testView.ThumbnailLocation.X;
                int testY = testView.ThumbnailLocation.Y;

                Point[] testPoints = { new Point(testX, testY), new Point(testX + width, testY), new Point(testX, testY + height), new Point(testX + width, testY + height) };

                var delta = ThumbnailManager.TestViewPoints(viewPoints, testPoints, thresholdX, thresholdY);

                if ((delta.X == 0) && (delta.Y == 0))
                {
                    continue;
                }

                view.ThumbnailLocation = new Point(view.ThumbnailLocation.X + delta.X, view.ThumbnailLocation.Y + delta.Y);
                this._configuration.SetThumbnailLocation(view.Title, this._activeClient.Title, view.ThumbnailLocation);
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
        private void ApplyCaptionBar(IThumbnailView view)

		{
			if (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE) return;
			if (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.DoNothing) return;

			bool enable = (this._configuration.CaptionOnClientsStyle == CaptionBarStyle.ForceNoCaptionBar ? true : false) ;
			bool changed = false;
			changed = changed | SetWindowStyle(view, InteropConstants.WS_CAPTION, enable);
			changed = changed | SetWindowStyle(view, InteropConstants.WS_THICKFRAME, enable);
		}
		private void ApplyCoreAffinity(IThumbnailView view)
		{
			IntPtr clientHandle = view.Id;
			string clientTitle = view.Title;

			if (!this._configuration.CoreAffinity)
			{
				return;
			}

			var coreAffinity = this._configuration.DefaultCoreAffinity;
			if (this._configuration.PerClientCoreAffinity.Any(x => x.Key == view.Title))
			{
				coreAffinity = this._configuration.PerClientCoreAffinity[view.Title];
			}

			var affinityBits = "";
			for (int i = 0; i < ProcessorCount; i++)
			{
				var bit = '1';
				if (i > coreAffinity.Length - 1)
				{
					bit = '0';
				}
				else
				{
					bit = coreAffinity.Substring(i, 1)[0];
				}

				if (i < ProcessorCount)
				{
					affinityBits = bit + affinityBits;
				}
			}
			IntPtr affinity = new IntPtr(Convert.ToInt64(affinityBits.ToString(), 2));
			var actualProcess = System.Diagnostics.Process.GetProcessById(view.ProcessId);
			if (actualProcess.ProcessorAffinity != affinity)
			{
				actualProcess.ProcessorAffinity = affinity;
			}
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

            ClientLayout clientLayout = this._configuration.GetClientLayout(clientTitle);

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
		public void ApplyAllClientLayouts()
		{
			this.DisableViewEvents();
			this.Stop();
			//this._processMonitor.ClearAllProcesses();

			var activeClient = this.GetActiveClient();

			this.ShowAllClients();
			foreach (KeyValuePair<IntPtr, IThumbnailView> entry in this._thumbnailViews)
			{
//				entry.Value.Close();
				//this.ThumbnailActivated(entry.Value.Id);
				//this.SwitchActiveClient(entry.Value.Id, entry.Value.Title);
				this.ApplyClientLayout(entry.Value);
			}
			//			this._thumbnailViews.Clear();

			this.EnableViewEvents();
			if (activeClient != null)
			{
				this.ThumbnailActivated(activeClient.Id);
				this.SwitchActiveClient(activeClient.Id, activeClient.Title);
			}

			this.Start();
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

                // No need to save layout for not yet logged-in clients
                if (view.Title == ThumbnailManager.DEFAULT_CLIENT_TITLE)
                {
                    continue;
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

        private void EnqueueLocationChange(IThumbnailView view)
        {
            string activeClientTitle = this._activeClient.Title;
            // TODO ??
            this._configuration.SetThumbnailLocation(view.Title, activeClientTitle, view.ThumbnailLocation);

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

        // We shouldn't manage some thumbnails (like thumbnail of the EVE client sitting on the login screen)
        // TODO Move to a service (?)
        private bool IsManageableThumbnail(IThumbnailView view)
        {
            return view.Title != ThumbnailManager.DEFAULT_CLIENT_TITLE;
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