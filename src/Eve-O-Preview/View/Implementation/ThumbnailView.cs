using EveOPreview.Configuration;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Net;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView : Form, IThumbnailView
	{

		#region Private fields
		private readonly ThumbnailOverlay _overlay;

		// Part of the logic (namely current size / position management)
		// was moved to the view due to the performance reasons
		private bool _isOverlayVisible;
		private bool _isTopMost = true;
		// The window's own topmost state, for its creation: topmost from the start, as the designer's TopMost = true made it
		private bool _windowTopMost = true;
		private bool _isHighlightEnabled;
		private bool _isHighlightRequested;
		private int _highlightWidth;

		private bool _minimizeView = false;

		private bool _isLocationChanged;
		private bool _isSizeChanged;
		// The overlay's PaintVersion at its last paint, and the refreshes since it last painted a fading mark
		private int _overlayPaintedVersion = -1;
		private int _overlayAnimationRefreshes;
		private const int OVERLAY_ANIMATION_REFRESHES = 3;

		private bool _isCustomMouseModeActive;

		private double _opacity;
		 
		private DateTime _suppressResizeEventsTimestamp;
		private Size _baseZoomSize;
		private Point _baseZoomLocation;
		private Point _baseMousePosition;
		private Size _baseZoomMaximumSize;

		private HotkeyHandler _hotkeyHandler;

		private IThumbnailConfiguration _config;
		private Color _highlightColor;
		private OutlineStyle _highlightDashStyle;

		private Color BorderColor => (this._config.PerClientActiveClientHighlightColor != null && this._config.PerClientActiveClientHighlightColor.TryGetValue(this.Title, out Color color))
			? color : this._config.ActiveClientHighlightColor;

		private Lazy<Color> _preventPreviewColor;
		private Lazy<bool> _preventPreviews;
		private Lazy<string> _coreAffinity;
		private IThumbnailManager _thumbnailManager;

		private string _windowTitle;
		private bool _labelsWindowTitle;
		private bool _isLoggedOff;
		private bool _isAccountStandIn;
		private bool _placeholder;
		#endregion

		protected ThumbnailView(IWindowManager windowManager, IThumbnailConfiguration config, IThumbnailManager thumbnailManager)
		{
			this._config = config;
			this.SuppressResizeEvent();

			this.WindowManager = windowManager;

			this.IsActive = false;

			this.IsOverlayEnabled = false;
			this._isOverlayVisible = false;
			this.IsExcludedFromCycleGroup = false;

			this._isTopMost = true;
			this._isHighlightEnabled = false;
			this._isHighlightRequested = false;

			this._isLocationChanged = true;
			this._isSizeChanged = true;

			this._isCustomMouseModeActive = false;

			this._opacity = 0.1;

			InitializeComponent();

			this._overlay = new ThumbnailOverlay(this,
				this.MouseEnter_Handler,
				this.MouseLeave_Handler,
				this.MouseDown_Handler,
				this.MouseUp_Handler,
				this.MouseMove_Handler
				);
			// Created in the same band as its preview, so it's above it until SetTopMost moves both
			this._overlay.IsTopMost = this._windowTopMost;

			SetDefaultBorderColor();
			SetPreventPreviews();
			this._overlay.EnableFakePreview(this._preventPreviews.Value, false, 0, SystemColors.Control);
			this._thumbnailManager = thumbnailManager;
		}

		public IWindowManager WindowManager { get; }
		public IntPtr Id { get; set; }
		public int ProcessId { get; set; }

		public string ClientName { get; set; }
		public string Title
		{
			get => this.Text;
			set
			{
				this.Text = value;

				this.ClientName = value.Replace("EVE - ", "").Replace("EVE Frontier - ", "*");

				this.SetLabel();
				this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
				SetDefaultBorderColor();
				SetPreventPreviews();
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), false, 0, this._preventPreviewColor.Value);
				this._overlay.SetCycleGroupIndicator(this.IsExcludedFromCycleGroup , _config.CycleGroupIndicatorAnchor);
			}
		}

		// The window's own title; the label follows it only where LabelsWindowTitle says so, and nothing else does (a
		// browser's tab switch changes only this)
		public string WindowTitle
		{
			get => this._windowTitle ?? this.Title;
			set
			{
				if (this._windowTitle == value)
				{
					return;
				}

				this._windowTitle = value;
				if (this._labelsWindowTitle)
				{
					this.SetLabel();
				}
			}
		}

		// The key stands for the account's preset or only character: "EVE (Name's account)"
		public bool IsAccountStandIn
		{
			get => this._isAccountStandIn;
			set
			{
				if (this._isAccountStandIn == value)
				{
					return;
				}

				this._isAccountStandIn = value;
				if (this._isLoggedOff)
				{
					this.SetLabel();
				}
			}
		}

		// The window shows the login screen but goes by its last character (a log-off): "EVE (Name)"
		public bool IsLoggedOff
		{
			get => this._isLoggedOff;
			set
			{
				if (this._isLoggedOff == value)
				{
					return;
				}

				this._isLoggedOff = value;
				this.SetLabel();
			}
		}

		public bool LabelsWindowTitle
		{
			get => this._labelsWindowTitle;
			set
			{
				if (this._labelsWindowTitle == value)
				{
					return;
				}

				this._labelsWindowTitle = value;
				this.SetLabel();
			}
		}

		// The alias of the key, or the key; for a program's windows without an entry their own title; "EVE (Name)" or "EVE
		// (alias)" for a logged-off window that goes by its character
		private void SetLabel()
		{
			string label = this.Title ?? "";
			if (this._isLoggedOff)
			{
				this._config.PerClientAliases.TryGetValue(this.Title ?? "", out string loggedOffAlias);
				this._overlay.SetOverlayLabel(this._isAccountStandIn
					? WindowIdentity.AccountLabel(this.Title, loggedOffAlias)
					: WindowIdentity.LoggedOffLabel(this.Title, loggedOffAlias));
				return;
			}

			if (this._config.PerClientAliases.Any(x => x.Key == this.Title))
			{
				label = this._config.PerClientAliases[Title];
			}
			else if (this._labelsWindowTitle && !string.IsNullOrEmpty(this._windowTitle))
			{
				label = this._windowTitle;
			}

			this._overlay.SetOverlayLabel(label.Replace("EVE - ", "").Replace("EVE Frontier - ", "*"));
		}

		public bool IsActive { get; set; }

		public bool IsOverlayEnabled { get; set; }
		public bool IsExcludedFromCycleGroup { get; set; }
		public ZoomAnchor ClientZoomAnchor { get; set; }

		public Point ThumbnailLocation
		{
			get => this.Location;
			set
			{
				this.StartPosition = FormStartPosition.Manual;
				this.Location = value;
			}
		}

		public Size ThumbnailSize
		{
			get => this.ClientSize;
			set => this.ClientSize = value;
		}

		public Action<IntPtr> ThumbnailResized { get; set; }
		public Action<IntPtr> ThumbnailResizeEnded { get; set; }

		public Action<IntPtr> ThumbnailMoved { get; set; }

		public Action<IntPtr> ThumbnailFocused { get; set; }

		public Action<IntPtr> ThumbnailLostFocus { get; set; }

		public Action<IntPtr, string> ThumbnailActivated { get; set; }

		public Action<IntPtr, bool> ThumbnailDeactivated { get; set; }
		public Action<IntPtr> ThumbnailToggleCycleGroup { get; set; }

		private bool WindowMoved = false;

		public void SetDefaultBorderColor() { }

		// The fake preview: the client's (or the global) "do not display previews", or an entry's placeholder
		public bool IsPreventPreviews() => this._preventPreviews.Value || this._placeholder;

		public void SetPlaceholder(bool placeholder)
		{
			if (this._placeholder == placeholder)
			{
				return;
			}

			this._placeholder = placeholder;
			if (placeholder)
			{
				// The window's picture goes, not only covered by the fill: it shows the unrelated page
				this.DropThumbnail();
			}

			this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._isHighlightEnabled, this._highlightWidth, this._preventPreviewColor.Value);
			// The next refresh shows the overlay (the fill and its label) if needed
			this._isSizeChanged = true;
		}

		// Lets go of the window's picture; the next refresh takes a new one, unless the fake preview is on
		protected abstract void DropThumbnail();
		public void SetPreventPreviews()
		{
			this._preventPreviews = new Lazy<bool>(() =>
			{
				if (this._config.PerClientPreventPreviews != null && this._config.PerClientPreventPreviews.Any(x => x.Key == this.Title))
				{
					return this._config.PerClientPreventPreviews[Title];
				}
				else
				{
					return _config.PreventPreviews;
				}
			});

			this._preventPreviewColor = new Lazy<Color>(() =>
			{
				if (this._config.PerClientPreventPreviewColor != null && this._config.PerClientPreventPreviewColor.Any(x => x.Key == this.Title))
				{
					return this._config.PerClientPreventPreviewColor[Title];
				}
				else
				{
					return _config.PreventPreviewColor;
				}
			});

			if (this.IsPreventPreviews())
			{
				this.DropThumbnail();
			}

			if (this._overlay != null)
			{
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._isHighlightEnabled, this._highlightWidth, this._preventPreviewColor.Value);
				this._isSizeChanged = true;
			}
		}
		public new void Show()
		{
			this.SuppressResizeEvent();

			base.Show();

			this._isLocationChanged = true;
			this._isSizeChanged = true;
			this._isOverlayVisible = false;

			this.Refresh(true);

			// On top of its band, as Show() put it while it activated the window; the overlay stays above it
			User32NativeMethods.SetWindowPos(this.Handle, User32NativeMethods.HWND_TOP, 0, 0, 0, 0,
				User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);

			this.IsActive = true;
		}

		public new void Hide()
		{
			this.SuppressResizeEvent();

			this.IsActive = false;
			this.StopFlash();

			this._isOverlayVisible = false;
			this._overlay.Hide();
			base.Hide();
		}

		public new virtual void Close()
		{
			this.SuppressResizeEvent();

			this.IsActive = false;
			this.StopFlash();
			if (ThumbnailView.ActiveView == this)
			{
				ThumbnailView.ActiveView = null;
			}
			this._overlay.Close();
			base.Close();
		}

		// This method is used to determine if the provided Handle is related to client or its thumbnail
		public bool IsKnownHandle(IntPtr handle)
		{
			return (this.Id == handle) || (this.Handle == handle) || (this._overlay.Handle == handle);
		}

		public void SetSizeLimitations(Size minimumSize, Size maximumSize)
		{
			this.MinimumSize = minimumSize;
			this.MaximumSize = maximumSize;
		}

		public void SetOpacity(double opacity)
		{
			// What is asked is what is shown (a change of 1% too: the settings window offers 20% to 100% in steps of 1%)
			double? next = PreviewOpacity.Next(opacity, this._opacity);
			if (next == null)
			{
				return;
			}
			opacity = next.Value;

			try
			{
				this.Opacity = opacity;

				// Overlay opacity settings
				// Of the thumbnail's opacity is almost full then set the overlay's one to
				// full. Otherwise set it to half of the thumbnail opacity
				// Opacity value is stored even if the overlay is not displayed atm
				this._overlay.Opacity = opacity > 0.8 ? 1.0 : 1.0 - (1.0 - opacity) / 2;

				this._opacity = opacity;
			}
			catch (Win32Exception)
			{
				// Something went wrong in WinForms internals
				// Opacity will be updated in the next cycle
			}
		}

		public void SetFrames(bool enable)
		{
			FormBorderStyle style = enable ? FormBorderStyle.SizableToolWindow : FormBorderStyle.None;

			// No need to change the borders style if it is ALREADY correct
			if (this.FormBorderStyle == style)
			{
				return;
			}

			this.SuppressResizeEvent();

			this.FormBorderStyle = style;
		}
		// The label again, after the aliases changed (a profile switch, a reload of the profile file)
		public void SetOverlayLabel()
		{
			this.SetLabel();
			// The label's place follows its width: the next refresh sets it and paints the overlay again
			this._isLocationChanged = true;
		}
		public void SetCycleGroupIndicator(bool displayCycleGroup, ZoomAnchor anchor)
		{
			this._overlay.SetCycleGroupIndicator(displayCycleGroup, anchor);
		}

		public void SetTopMost(bool enableTopmost)
		{
			if (this._isTopMost == enableTopmost)
			{
				return;
			}

			// Not through Form.TopMost: its setter moves the window without SWP_NOACTIVATE (and again when the handle is
			// created), and Show() focuses a TopMost form whatever ShowWithoutActivation says, so each took the foreground
			// from the client in front (the suite's login-storm, r036: every preview and overlay took it twice at EVE-O's
			// start, and the last one kept it until the first hotkey).
			// The preview window must be set topmost before its owned overlay window; setting the owned overlay first
			// causes Windows 11 to suppress WS_EX_TOPMOST on the preview when switching the setting back on.
			this._windowTopMost = enableTopmost;
			ThumbnailView.SetTopMostAction(this, enableTopmost);
			this._overlay.IsTopMost = enableTopmost;
			ThumbnailView.SetTopMostAction(this._overlay, enableTopmost);

			this._isTopMost = enableTopmost;
		}

		internal bool WindowTopMost => this._windowTopMost;
		internal bool IsTopMostView => this._isTopMost;

		internal static Action<Form, bool> SetTopMostAction = ThumbnailView.SetTopMostWithoutActivation;

		internal static void SetTopMostWithoutActivation(Form form, bool topMost)
		{
			if (form.IsHandleCreated)
			{
				User32NativeMethods.SetWindowPos(form.Handle, topMost ? User32NativeMethods.HWND_TOPMOST : User32NativeMethods.HWND_NOTOPMOST,
					0, 0, 0, 0, User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);
			}
		}

		public void SetHighlight(bool forceSet=false)
		{
			SetHighlight(_config.EnableActiveClientHighlight, _config.ActiveClientHighlightThickness, _config.ActiveClientHighlightDashStyle, forceSet);
			Invalidate();
		}

		public void SetHighlight(bool enabled, int width, OutlineStyle ds, bool forceSet = false)
		{
			Color color = this.BorderColor;
			if (this._isHighlightRequested == enabled && this._highlightWidth == width && this._highlightColor == color && this._highlightDashStyle == ds && !forceSet)
			{
				return;
			}

			this._isHighlightRequested = enabled;
			this._highlightWidth = width;
			this._highlightColor = color;
			this._highlightDashStyle = ds;

			if (enabled)
			{
				ThumbnailView.ActiveView = this;
				this._overlay.SetBorder(true, color, width, ds);
			}
			else
			{
				this.StopFlash();
				if (ThumbnailView.ActiveView == this)
				{
					ThumbnailView.ActiveView = null;
				}
				this._overlay.SetBorder(false, color, width, ds);
			}

			this._overlay.Invalidate();
			this._isSizeChanged = true;
		}

		public void ClearBorder()
		{
			this.StopFlash();
			if (ThumbnailView.ActiveView == this)
			{
				ThumbnailView.ActiveView = null;
			}
			this.SetHighlight(false, 0, OutlineStyle.Solid);
			this.Refresh(false);
		}

		private sealed class UiTimer : IUiTimer
		{
			private readonly Timer _t = new Timer();
			public TimeSpan Interval { get => TimeSpan.FromMilliseconds(this._t.Interval); set => this._t.Interval = (int)Math.Max(1, value.TotalMilliseconds); }
			public bool IsEnabled { get => this._t.Enabled; set => this._t.Enabled = value; }
			public void Start() => this._t.Start();
			public void Stop() => this._t.Stop();
			public event EventHandler Tick { add => this._t.Tick += value; remove => this._t.Tick -= value; }
		}

		private IUiTimer _flashTimer;
		private int _flashPhase;
		public bool IsFlashing => this._flashTimer != null && this._flashTimer.IsEnabled;
		public static Func<IUiTimer> TimerFactory { get; set; }
		public static IThumbnailView ActiveView { get; set; }
		public static void FlashActive() => ActiveView?.FlashBorder();

		public void FlashBorder()
		{
			// No flash when previews are hidden or the setting that shows the frame is off
			if (!this.Visible || !this._config.EnableActiveClientHighlight || !this._isHighlightEnabled) { return; }
			this.StopFlash();
			this._flashPhase = 0;
			this._overlay.SetBorder(false, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			this._overlay.Invalidate();
			this._flashTimer = ThumbnailView.TimerFactory?.Invoke() ?? new UiTimer();
			this._flashTimer.Interval = TimeSpan.FromMilliseconds(150);
			this._flashTimer.Tick += this.FlashTimer_Tick;
			this._flashTimer.Start();
		}

		private void FlashTimer_Tick(object sender, EventArgs e)
		{
			if (++this._flashPhase >= 5)
			{
				this.StopFlash();
				this._overlay.SetBorder(true, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			}
			else
			{
				this._overlay.SetBorder((this._flashPhase % 2) != 0, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			}
			this._overlay.Invalidate();
		}

		private void StopFlash()
		{
			if (this._flashTimer == null) { return; }
			this._flashTimer.Stop();
			this._flashTimer.Tick -= this.FlashTimer_Tick;
			this._flashTimer = null;
		}

		public void ZoomIn(ViewZoomAnchor anchor, int zoomFactor)
		{
			Rectangle workArea = this.WindowManager != null
				? this.WindowManager.GetNearestWorkArea(new Rectangle(this.Location, this.Size))
				: Screen.FromControl(this).WorkingArea;

			var (newLocation, newSize, _) = MonitorClamping.CalculateZoomedPreview(
				new Rectangle(this.Location, this.Size),
				this.ClientSize,
				anchor,
				zoomFactor,
				workArea);

			// First change size, THEN move the window
			// Otherwise there is a chance to fail in a loop
			// Zoom required -> Moved the windows 1st -> Focus is lost -> Window is moved back -> Focus is back on -> Zoom required -> ...
			this.MaximumSize = new Size(0, 0);
			this.Size = newSize;
			this.Location = newLocation;
		}

		public void ZoomOut() => this.RestoreWindowSizeAndLocation();

		public void RegisterHotkey(Keys hotkey)
		{
			if (this._hotkeyHandler != null)
			{
				this.UnregisterHotkey();
			}

			if (hotkey == Keys.None)
			{
				return;
			}

			this._hotkeyHandler = new HotkeyHandler(hotkey) { Name = "client " + this.Title };
			this._hotkeyHandler.Pressed += HotkeyPressed_Handler;
			if (!this._hotkeyHandler.Register())
			{
				string keyName = new KeysConverter().ConvertToInvariantString(hotkey);
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"failed to register hotkey {keyName} for {this._hotkeyHandler.Name}"));
				this._hotkeyHandler.Pressed -= HotkeyPressed_Handler;
				this._hotkeyHandler.Dispose();
				this._hotkeyHandler = null;
			}
		}

		public void UnregisterHotkey()
		{
			if (this._hotkeyHandler == null)
			{
				return;
			}

			this._hotkeyHandler.Unregister();
			this._hotkeyHandler.Pressed -= HotkeyPressed_Handler;
			this._hotkeyHandler.Dispose();
			this._hotkeyHandler = null;
		}

		public void Refresh(bool forceRefresh)
		{
			this.RefreshThumbnail(forceRefresh);
			//this.HighlightThumbnail(forceRefresh || this._isSizeChanged);
			this.HighlightThumbnail(this._isSizeChanged);
			// IsOverlayStale first: it also brings the overlay's settings up to date, forced or not
			bool overlayStale = this.IsOverlayStale();
			this.RefreshOverlay(forceRefresh || this._isSizeChanged || this._isLocationChanged || overlayStale);

			this._isSizeChanged = false;
		}

		// Besides every forced refresh (now one in 10 s or after an announced event, see ForcedRefreshSchedule), the overlay
		// is painted again when something it paints changed (its texts, marks and settings, see ThumbnailOverlay.PaintVersion),
		// and while a mark fades with time, every few refreshes as before. Not on every refresh: the outline alone is
		// (2N+1)^2 text passes
		private bool IsOverlayStale()
		{
			this._overlay.EnableOverlayLabel((this.IsOverlayEnabled || this._placeholder) && this.Visible);
			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, _config.SystemNameLabelAnchor);

			if (this._overlay.PaintVersion != this._overlayPaintedVersion)
			{
				return true;
			}

			return this._overlay.IsAnimated && ((++this._overlayAnimationRefreshes % ThumbnailView.OVERLAY_ANIMATION_REFRESHES) == 0);
		}

		protected abstract void RefreshThumbnail(bool forceRefresh);

		protected abstract void ResizeThumbnail(int baseWidth, int baseHeight, int highlightWidthTop, int highlightWidthRight, int highlightWidthBottom, int highlightWidthLeft);

		private void HighlightThumbnail(bool forceRefresh)
		{
			if (!forceRefresh && (this._isHighlightRequested == this._isHighlightEnabled))
			{
				// Nothing to do here
				return;
			}

			this._isHighlightEnabled = this._isHighlightRequested;

			int baseWidth = this.ClientSize.Width;
			int baseHeight = this.ClientSize.Height;

			if (!this._isHighlightRequested)
			{
				//No highlighting enabled, so no math required
				this.ResizeThumbnail(baseWidth, baseHeight, 0, 0, 0, 0);
				this._overlay.EnableFakePreview(this.IsPreventPreviews(),false, 0, this._preventPreviewColor.Value);
				return;
			}

			double baseAspectRatio = ((double)baseWidth) / baseHeight;

			int actualHeight = baseHeight - 2 * this._highlightWidth;
			double desiredWidth = actualHeight * baseAspectRatio;
			int actualWidth = (int)Math.Round(desiredWidth, MidpointRounding.AwayFromZero);
			int highlightWidthLeft = (baseWidth - actualWidth) / 2;
			int highlightWidthRight = baseWidth - actualWidth - highlightWidthLeft;

			this._overlay.EnableFakePreview(this.IsPreventPreviews(), true, this._highlightWidth, this._preventPreviewColor.Value);
			this.ResizeThumbnail(this.ClientSize.Width, this.ClientSize.Height, this._highlightWidth, highlightWidthRight, this._highlightWidth, highlightWidthLeft);
		}

		private void RefreshOverlay(bool repaint)
		{
			if (this._isOverlayVisible && !repaint)
			{
				// No need to update anything. Everything is already set up
				return;
			}

			// Only show overlay if enabled AND thumbnail is active/visible. A placeholder always has its label: it is the
			// only way to tell which entry it stands for
			this._overlay.EnableOverlayLabel((this.IsOverlayEnabled || this._placeholder) && this.Visible);

			if (!this._isOverlayVisible && ((this.IsOverlayEnabled && this.Visible) || this._preventPreviews.Value || (this._placeholder && this.Visible)) && !_config.IsThumbnailDisabled(this.Title) )
			{
				// One-time action to show the Overlay before it is set up
				// Otherwise its position won't be set
				this._overlay.Show();
				this._isOverlayVisible = true;
			}

			Size overlaySize = this.ClientSize;
			Point overlayLocation = this.Location;

			int borderWidth = (this.Size.Width - this.ClientSize.Width) / 2;
			overlayLocation.X += borderWidth;
			overlayLocation.Y += (this.Size.Height - this.ClientSize.Height) - borderWidth;

			this._isLocationChanged = false;
			this._overlay.Size = overlaySize;

			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, _config.SystemNameLabelAnchor);

			this._overlay.Location = overlayLocation;
			// Before the paint: what the paint itself changes (a mark that ran out) is painted at the next refresh
			this._overlayPaintedVersion = this._overlay.PaintVersion;
			this._overlay.Invalidate();
		}

		private void SuppressResizeEvent()
		{
			// Workaround for WinForms issue with the Resize event being fired with inconsistent ClientSize value
			// Any Resize events fired before this timestamp will be ignored
			this._suppressResizeEventsTimestamp = DateTime.UtcNow.AddMilliseconds(_config.ThumbnailResizeTimeoutPeriod);
		}

		public void PipeAgression(bool agressionIndicator) =>
			this._overlay.SetAggression(agressionIndicator, _config.AgressionColor, _config.AgressionSeconds, _config.AgressionSize, _config.AgressionAnchor);

		public void PipeSystemUpdate(string systemName)
		{
			this._overlay.SetSystemNameLabel(systemName);
			this._isLocationChanged = true;
		}
		public void PipeAlertClient(PipeAlertClient alertClient)
		{
			if (alertClient == null || this._config?.AlertColors == null || alertClient.AlertType < 0 || alertClient.AlertType >= this._config.AlertColors.Length)
			{
				CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote($"PipeAlertClient: invalid alert type {alertClient?.AlertType}"));
				return;
			}

			this._overlay.SetAlertClient(alertClient.AlertJumps, alertClient.AlertType, _config.AlertColors[alertClient.AlertType], _config.AlertThickness, _config.AlertSeconds);
			this._isLocationChanged = true;
		}

		public void SetToMinimize(bool value = false) => this._minimizeView = value;

		public bool IsMinimizeIfRequired() => this._minimizeView;

		#region GUI events
		// Shown without taking the foreground: a preview or its overlay that appears (at EVE-O's start, a login, the end of a
		// hover over the login screens' pile) never takes the keys from the client in front. A click still activates it
		// (the suite's login-storm, r035: the overlay of the last login held the foreground until the next hotkey)
		protected override bool ShowWithoutActivation => true;

		protected override CreateParams CreateParams
		{
			get
			{
				var Params = base.CreateParams;
				Params.ExStyle |= (int)InteropConstants.WS_EX_TOOLWINDOW;
				if (this._windowTopMost)
				{
					Params.ExStyle |= (int)InteropConstants.WS_EX_TOPMOST;
				}
				return Params;
			}
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == InteropConstants.WM_MOUSEACTIVATE)
			{
				m.Result = (IntPtr)InteropConstants.MA_NOACTIVATE;
				return;
			}
			if (m.Msg == InteropConstants.WM_DWMCOMPOSITIONCHANGED)
			{
				// Sent to every top-level window of EVE-O: DWM was restarted or composition changed, so the DWM thumbnails
				// of the previews are new ones next refresh (a call from each window is the same as one)
				this._thumbnailManager?.RequestFullRefresh();
			}
			base.WndProc(ref m);
		}


		private void Move_Handler(object sender, EventArgs e)
		{
			this._isLocationChanged = true;
			this.ThumbnailMoved?.Invoke(this.Id);
		}

		private void Resize_Handler(object sender, EventArgs e)
		{
			if (DateTime.UtcNow < this._suppressResizeEventsTimestamp)
			{
				return;
			}

			this._isSizeChanged = true;

			this.ThumbnailResized?.Invoke(this.Id);
		}

		private void ResizeEnd_Handler(object sender, EventArgs e)
		{
			this.ThumbnailResizeEnded?.Invoke(this.Id);
		}

		private void MouseEnter_Handler(object sender, EventArgs e)
		{
			this.ExitCustomMouseMode();
			this.SaveWindowSizeAndLocation();

			this.ThumbnailFocused?.Invoke(this.Id);
		}

		private void MouseLeave_Handler(object sender, EventArgs e)
		{
			this.ThumbnailLostFocus?.Invoke(this.Id);
		}

		private void MouseDown_Handler(object sender, MouseEventArgs e)
		{
			this.MouseDownEventHandler(e.Button, Control.ModifierKeys);
		}

		private void MouseMove_Handler(object sender, MouseEventArgs e)
		{
			if (this._isCustomMouseModeActive)
			{
				this.ProcessCustomMouseMode(e.Button.HasFlag(MouseButtons.Left), e.Button.HasFlag(MouseButtons.Right));
			}
		}

		private void MouseUp_Handler(object sender, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Right)
			{
				this.ExitCustomMouseMode();

				// Snap to Grid on release of mouse (if moved)
				if (_config.ThumbnailSnapToGrid && this.WindowMoved)
				{
					var x = (int)Math.Round((double)this.Location.X / (double)_config.ThumbnailSnapToGridSizeX) * _config.ThumbnailSnapToGridSizeX;
                    var y = (int)Math.Round((double)this.Location.Y / (double)_config.ThumbnailSnapToGridSizeY) * _config.ThumbnailSnapToGridSizeY;
					this.Location = new Point(x, y);
					this._baseZoomLocation = this.Location;

					this.WindowMoved = false;

                }
			}
		}

		private void HotkeyPressed_Handler(object sender, HandledEventArgs e)
		{
			this.SetHighlight();
			this.ThumbnailActivated?.Invoke(this.Id, "hotkey");

			e.Handled = true;
		}
		#endregion

		#region Custom Mouse mode
		// This pair of methods saves/restores certain window properties
		// Methods are used to remove the 'Zoom' effect (if any) when the
		// custom resize/move mode is activated
		// Methods are kept on this level because moving to the presenter
		// the code that responds to the mouse events like movement
		// seems like a huge overkill
		private void SaveWindowSizeAndLocation()
		{
			this._baseZoomSize = this.Size;
			this._baseZoomLocation = this.Location;
			this._baseZoomMaximumSize = this.MaximumSize;
		}

		private void RestoreWindowSizeAndLocation()
		{
			this.Size = this._baseZoomSize;
			this.MaximumSize = this._baseZoomMaximumSize;
			this.Location = this._baseZoomLocation;
		}

		private void EnterCustomMouseMode()
		{
			this.RestoreWindowSizeAndLocation();

			this._isCustomMouseModeActive = true;
			this._baseMousePosition = Control.MousePosition;
		}

		private void ProcessCustomMouseMode(bool leftButton, bool rightButton)
		{
			Point mousePosition = Control.MousePosition;
			int offsetX = mousePosition.X - this._baseMousePosition.X;
			int offsetY = mousePosition.Y - this._baseMousePosition.Y;
			this._baseMousePosition = mousePosition;

			if (!_config.LockThumbnailLocation)
			{
                // Left + Right buttons trigger thumbnail resize
                // Right button only trigger thumbnail movement
                if (leftButton && rightButton)
                {
                    this.Size = new Size(this.Size.Width + offsetX, this.Size.Height + offsetY);
                    this._baseZoomSize = this.Size;
                }
                else
                {
                    this.Location = new Point(this.Location.X + offsetX, this.Location.Y + offsetY);
                    this._baseZoomLocation = this.Location;
					this.WindowMoved = true;
                }
            }
		}

		private void ExitCustomMouseMode()
		{
			if (this._isCustomMouseModeActive)
			{
				this._isCustomMouseModeActive = false;
				if (this._isSizeChanged)
				{
					this._isSizeChanged = false;
					this.ThumbnailResizeEnded?.Invoke(this.Id);
				}
			}
		}
		#endregion

		#region Custom GUI events
		protected virtual void MouseDownEventHandler(MouseButtons mouseButtons, Keys modifierKeys)
		{
			switch (mouseButtons)
			{
				case MouseButtons.Left when modifierKeys == Keys.Control:
					this.ThumbnailDeactivated?.Invoke(this.Id, false);
					break;
				case MouseButtons.Left when modifierKeys == Keys.Shift:
					this.ThumbnailToggleCycleGroup?.Invoke(this.Id);
					break;
				case MouseButtons.Left when modifierKeys == (Keys.Control | Keys.Shift):
					this.ThumbnailDeactivated?.Invoke(this.Id, true);
					break;
				case MouseButtons.Left:
					var oldWindow = this._thumbnailManager.GetActiveClient();
					this.ThumbnailActivated?.Invoke(this.Id, "thumbnail");
					this.SetHighlight();
					this.Refresh(false);

					// Not the preview that was clicked: it is the client in front already, and its highlight stays
					if ((oldWindow != null) && (oldWindow.Id != this.Id))
					{
						oldWindow.ClearBorder();
					}
					break;
				case MouseButtons.Right:
				case MouseButtons.Left | MouseButtons.Right:
					this.EnterCustomMouseMode();
					break;
			}
		}
		#endregion
	}
}