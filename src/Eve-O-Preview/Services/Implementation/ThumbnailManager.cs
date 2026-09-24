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
        private bool _isHoverEffectActive;
		private bool _hideAllPreviews = false;
		private bool _ignoreHotkeys = false;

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
        // Per-window "no minimize / restore animation" on the clients for the No animation styles
        private readonly ClientTransitions _clientTransitions = new ClientTransitions();
        private Dictionary<string, int> _lastCycleOrder;
        private bool _lastCycleForwards = true;

        // Client stack kept in cycle order (see KeepStackOrder)
        private const int STACK_TIMER_MS = 25;
        private const int STACK_REPEAT_MS = 250;
        private readonly DispatcherTimer _stackTimer;
        private IntPtr _stackPendingSink;
        private (IntPtr Next, IntPtr Under, DateTime At) _stackLastPrestack;
        private string _lastStackMove = "";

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
            this._isHoverEffectActive = false;

            this._refreshCycleCount = 0;
            this._locationChangeNotificationSyncRoot = new object();
            this._enqueuedLocationChangeNotification = (IntPtr.Zero, null, null, Point.Empty, -1);

            this._thumbnailViews = new Dictionary<IntPtr, IThumbnailView>();

            //  DispatcherTimer setup
            this._thumbnailUpdateTimer = new DispatcherTimer();
            this._thumbnailUpdateTimer.Tick += ThumbnailUpdateTimerTick;
            this._thumbnailUpdateTimer.Interval = new TimeSpan(0, 0, 0, 0, configuration.ThumbnailRefreshPeriod);

            this._stackTimer = new DispatcherTimer();
            this._stackTimer.Tick += (sender, e) => this.KeepStackOrder();
            this._stackTimer.Interval = TimeSpan.FromMilliseconds(ThumbnailManager.STACK_TIMER_MS);

            this._hideThumbnailsDelay = this._configuration.HideThumbnailsDelay;

			RegisterMinimizeAllClientsHotkey(this._configuration.MinimizeAllClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterRefreshMinimizedClientsHotkey(this._configuration.RefreshMinimizedClientsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHideAllPreviewsHotkey(this._configuration.ToggleHideAllPreviewsHotkeys?.Select(x => this._configuration.StringToKey(x)));
			RegisterToggleHotkeysHotkey(this._configuration.ToggleHotkeysHotkeys?.Select(x => this._configuration.StringToKey(x)));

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
			// Cycle key: when the next client is directly under the one in front (KeepStackOrder put it there), the client
			// being left sinks away right now, so a click just after the key lands on the next client even while that
			// client is still busy. Otherwise nothing extra is moved and the switch works as before.
			bool sunkAtKey = false;
			IntPtr leaving = this._activeClient.Handle;
			if (this._configuration.CycleKeepStackOrder && (leaving != IntPtr.Zero) && (newClient.Key != leaving) && this._thumbnailViews.ContainsKey(leaving))
			{
				this._windowManager.RaiseNoActivate(newClient.Key);
				if ((this._windowManager.GetForegroundWindowHandle() == leaving) && (this._windowManager.GetFirstVisibleWindowBelow(leaving) == newClient.Key))
				{
					this.SinkClient(leaving);
					sunkAtKey = true;
				}
				this._lastStackMove = sunkAtKey ? "sink" : "skip";
			}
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
			if (sunkAtKey)
			{
				this._stackPendingSink = IntPtr.Zero;
			}
#endif

            newClient.Value.SetHighlight();
            newClient.Value.Refresh(true);
        }

		public void MinimizeAllClients()
		{
			this.MarkBackgroundMinimizeUsed();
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
		public void ToggleHotkeys()
		{
			_ignoreHotkeys= !_ignoreHotkeys;
            RefreshHotkeys();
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
			IOrderedEnumerable<KeyValuePair<string, int>> clientOrder;
			Dictionary<string, int> _cycleOrder = new Dictionary<string, int>(cycleOrder);

			// Remembered so the next client in this group and direction can be boosted ahead of time
			this._lastCycleOrder = cycleOrder;
			this._lastCycleForwards = isForwards;

			if ( _cycleOrder.Count == 0 ) 
			{
				int order = 0;
				foreach( var x in _thumbnailViews )
				{
					if (!_cycleOrder.ContainsKey(x.Value.Title)) {
						_cycleOrder.Add(x.Value.Title, order++);
					}
				}
			}

            if (isForwards)
            {
                clientOrder = _cycleOrder.OrderBy(x => x.Value);
            }
            else
            {
                clientOrder = _cycleOrder.OrderByDescending(x => x.Value);
            }

            bool setNextClient = false;
            IThumbnailView lastClient = null;

            foreach (var t in clientOrder)
            {
                if (t.Key == _activeClient.Title && t.Key != DEFAULT_CLIENT_TITLE)
                {
                    setNextClient = true;
                    lastClient = _thumbnailViews.FirstOrDefault(x => x.Value.Title == t.Key).Value;
                    continue;
                }

                // cycle through login screens ?
                if (t.Key == _activeClient.Title && t.Key == DEFAULT_CLIENT_TITLE)
                {
                    lastClient = _thumbnailViews.FirstOrDefault(x => x.Value.Title == t.Key && x.Value.Id == _activeClient.Handle).Value;
                    if (lastClient == null)
                    {
                        setNextClient = true;
                        continue;
                    }
                    var possibleClients = (isForwards ? _thumbnailViews.OrderBy(x => x.Value.Id.ToInt64()) : _thumbnailViews.OrderByDescending(x => x.Value.Id.ToInt64())).Where(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup);
                    foreach (var pc in possibleClients)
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
                        SetActive(pc);
                        return;
                    }

                    // rolled off top of list - back to first (if any there!)
                    // set next client ?
                    continue;
                }

                if (!setNextClient)
                {
                    continue;
                }

                if (_thumbnailViews.Any(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup))
                {
                    var ptr = t.Key.Equals(DEFAULT_CLIENT_TITLE) ?
                        (isForwards ? _thumbnailViews.OrderBy(x => x.Value.Id.ToInt64()) : _thumbnailViews.OrderByDescending(x => x.Value.Id.ToInt64())).FirstOrDefault(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup)
                        : _thumbnailViews.First(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup);
                    SetActive(ptr);
                    return;
                }
            }

            // we didn't get a next one. just get the first one from the start.
            foreach (var t in clientOrder)
            {
                if (_thumbnailViews.Any(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup))
                {
                    var ptr = t.Key.Equals(DEFAULT_CLIENT_TITLE) ?
                        (isForwards ? _thumbnailViews.OrderBy(x => x.Value.Id.ToInt64()) : _thumbnailViews.OrderByDescending(x => x.Value.Id.ToInt64())).FirstOrDefault(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup)
                        : _thumbnailViews.First(x => x.Value.Title == t.Key && !x.Value.IsExcludedFromCycleGroup);
                    SetActive(ptr);
                    _activeClient = (ptr.Key, t.Key);
                    return;
                }
            }

            // unable to select anything !
            return;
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
        // when a client was picked by hotkey or thumbnail, to is that client)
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
		public void RegisterToggleHotkeysHotkey(IEnumerable<Keys> keys)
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
					this.ToggleHotkeys();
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

			RegisterToggleHotkeysHotkey(this._configuration.ToggleHotkeysHotkeys?.Select(x => this._configuration.StringToKey(x)));

			if (!_ignoreHotkeys)
			{
				// Re-register cycle / minimize-all hotkeys.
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
		}

		public void Start()
        {
            this._thumbnailUpdateTimer.Start();
            this._stackTimer.Start();

            this.RefreshThumbnails();
        }

        public void Stop()
        {
            this._thumbnailUpdateTimer.Stop();
            this._stackTimer.Stop();
        }

        private void ThumbnailUpdateTimerTick(object sender, EventArgs e)
        {
            this.UpdateThumbnailsList();
            this.UpdateClientTransitions();
            this.RefreshThumbnails();
            if (_configuration.UseLazyMinimize) this.MinimizeRequiredClients();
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
            if ((!this._isHoverEffectActive) && this.TryDequeueLocationChange(out var locationChange))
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
                if (!this._isHoverEffectActive)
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

            // Minimize the currently active client if needed
            if (this._configuration.MinimizeInactiveClients && !this._configuration.IsPriorityClient(this._activeClient.Title))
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
			this._stackPendingSink = this._activeClient.Handle;
			this._activeClient = (foregroundClientHandle, foregroundClientTitle);

			this.UpdatePriorityBoost();
        }

        // Keeps the stacked clients in cycle order, by window z-order only (no activation, no input):
        // - once a switch has completed, the client just left sinks to the bottom of the run of clients below it, never
        //   past a non-EVE window, so over a cycle the stack becomes: current, next, the one after, ...
        // - the client the cycle key will switch to next is placed directly under the one in front, which repairs the
        //   order at once after any detour (FC hotkey, backward key, alt-tab)
        // SetActive can then uncover the next client at the key press even while it is busy. Both moves happen only while
        // the active client really is in front, so they are hidden behind it. Runs on the UI thread every STACK_TIMER_MS.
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

            IntPtr left = this._stackPendingSink;
            if (left != IntPtr.Zero)
            {
                this._stackPendingSink = IntPtr.Zero;
                if ((left != active) && this._thumbnailViews.ContainsKey(left))
                {
                    this.SinkClient(left);
                }
            }

            IThumbnailView next = this.PeekNextClient();
            if ((next == null) || (next.Id == active) || this._windowManager.IsWindowMinimized(next.Id) || !this._windowManager.Overlaps(active, next.Id))
            {
                return;
            }

            if (this._windowManager.GetFirstVisibleWindowBelow(active) == next.Id)
            {
                return;
            }

            // The move is carried out by the next client's own thread; don't queue repeats while that client is busy
            if ((this._stackLastPrestack.Next == next.Id) && (this._stackLastPrestack.Under == active)
                && ((DateTime.UtcNow - this._stackLastPrestack.At).TotalMilliseconds < ThumbnailManager.STACK_REPEAT_MS))
            {
                return;
            }

            this._windowManager.PlaceBelowNoActivate(next.Id, active);
            this._stackLastPrestack = (next.Id, active, DateTime.UtcNow);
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

        // Both No animation styles also switch the minimize / restore animation off on every client window itself: the
        // system-wide switch "No animation" makes around each call misses what a client carries out later.
        private void UpdateClientTransitions()
        {
            AnimationStyle style = this._configuration.EffectiveWindowsAnimationStyle;
            bool disable = style == AnimationStyle.NoAnimation || style == AnimationStyle.NoAnimationEveOnly;
            this._clientTransitions.Update(this._thumbnailViews.Values.Select(v => (v.Id, v.Title)), disable);
        }

        // The refresh-minimized / minimize-all hotkeys minimize and restore clients in the background too; the first use
        // may switch the default style to EVE clients only (see EffectiveWindowsAnimationStyle), before any window moves
        private void MarkBackgroundMinimizeUsed()
        {
            if (!this._configuration.BackgroundMinimizeUsed)
            {
                this._configuration.BackgroundMinimizeUsed = true;
                this.UpdateClientTransitions();
            }
        }

        // Posts the wanted priority of every shown client: the active client gets the front boost, the client the
        // last-used cycle key would switch to next gets the CPU boost, and so do clients in PriorityBoostAlwaysCpu.
        private void UpdatePriorityBoost()
        {
            bool enabled = this._configuration.PriorityBoostEnabled;
            IThumbnailView next = enabled && this._configuration.PriorityBoostNextInCycle ? this.PeekNextClient() : null;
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
                    else if (view == next)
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

        // The client the last-used cycle key would switch to from the active client (same order rules as CycleNextClient),
        // or null. Before any cycle key has been used, the first cycle group containing the active client is assumed.
        private IThumbnailView PeekNextClient()
        {
            Dictionary<string, int> order = this._lastCycleOrder;
            bool isForwards = this._lastCycleForwards;
            if (order == null)
            {
                order = this._configuration.CycleGroups?.FirstOrDefault(g => g.ClientsOrder != null && g.ClientsOrder.ContainsKey(this._activeClient.Title))?.ClientsOrder;
                isForwards = true;
            }

            if (order == null || order.Count == 0 || this._activeClient.Title == DEFAULT_CLIENT_TITLE)
            {
                return null;
            }

            List<string> titles = (isForwards ? order.OrderBy(x => x.Value) : order.OrderByDescending(x => x.Value)).Select(x => x.Key).ToList();
            // -1 when the active client is not in the group: the cycle key then starts at the group's first client
            int start = titles.IndexOf(this._activeClient.Title);
            for (int i = 1; i <= titles.Count; i++)
            {
                string title = titles[(start + i) % titles.Count];
                if (title == this._activeClient.Title || title == DEFAULT_CLIENT_TITLE)
                {
                    continue;
                }

                IThumbnailView view = this._thumbnailViews.Values.FirstOrDefault(v => v.Title == title && !v.IsExcludedFromCycleGroup);
                if (view != null)
                {
                    return view;
                }
            }

            return null;
        }

        private void ThumbnailViewFocused(IntPtr id)
        {
            if (this._isHoverEffectActive)
            {
                return;
            }

            this._isHoverEffectActive = true;

            IThumbnailView view = this._thumbnailViews[id];

            view.SetTopMost(true);
            view.SetOpacity(1.0);

            if (this._configuration.ThumbnailZoomEnabled && !view.IsPreventPreviews())
            {
                this.ThumbnailZoomIn(view);
            }
        }

        private void ThumbnailViewLostFocus(IntPtr id)
        {
            if (!this._isHoverEffectActive)
            {
                return;
            }

            IThumbnailView view = this._thumbnailViews[id];

            if (this._configuration.ThumbnailZoomEnabled)
            {
                this.ThumbnailZoomOut(view);
            }

            view.SetOpacity(this._configuration.ThumbnailOpacity);

            this._isHoverEffectActive = false;
        }

        private void ThumbnailActivated(IntPtr id)
        {
            IThumbnailView view = this._thumbnailViews[id];

			System.Diagnostics.Debug.WriteLine($"ThumbnailActivated {view.Title}");

			this.CancelWaitingCycle(view.Title);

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
            view.Refresh(false);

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