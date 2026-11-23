using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView : Form, IThumbnailView, IGameLogPreview
	{
		#region Private constants
		#endregion

		#region Private fields
		private readonly ThumbnailOverlay _overlay;

		// Part of the logic (namely current size / position management)
		// was moved to the view due to the performance reasons
		private bool _isOverlayVisible;
		private bool _isTopMost = true;
		// The window's own topmost state, for its creation: topmost from the start, as the designer's TopMost = true made it
		private bool _windowTopMost = true;
		// The hover has raised this preview to the top of the topmost band, and the pointer has not left it since (RaiseUnderPointer)
		private bool _isRaisedUnderPointer;
		private Action<IntPtr> _lostFocusHandler;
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
		private Size _minimumSize;
		private Size _maximumSize;
		private Color _highlightColor;
		private OutlineStyle _highlightDashStyle;

		private Color BorderColor
		{
			get
			{
				if (this._config.PerClientActiveClientHighlightColor != null &&
					this._config.PerClientActiveClientHighlightColor.TryGetValue(this.Title, out Color color))
				{
					return color;
				}

				return this._config.ActiveClientHighlightColor;
			}
		}

		private Lazy<Color> _preventPreviewColor;
		private Lazy<bool> _preventPreviews;
		private IThumbnailManager _thumbnailManager;

		// The key the preview stands for (a character's title): kept apart from the window's Text, the frame's caption, which
		// shows it only while the character's Show name is on
		private string _title;
		// SetLabel is setting the caption: the text it sets is not a new key
		private bool _isSettingCaption;
		private string _windowTitle;
		private bool _labelsWindowTitle;
		private bool _isLoggedOff;
		private bool _isAccountStandIn;
		// The character has a label (Label column): the overlay is shown for it even when the overlay switch is off
		private bool _hasClientLabel;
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

			SetPreventPreviews();
			this._overlay.EnableFakePreview(this._preventPreviews.Value, SystemColors.Control);
			this._thumbnailManager = thumbnailManager;
		}

		public IWindowManager WindowManager { get; }
		public IntPtr Id { get; set; }
		public int ProcessId { get; set; }

		public string ClientName { get; set; }
		public string Title
		{
			get => this._title;
			set
			{
				// The window's own Text is the frame's caption, which SetLabel sets from what the label shows
				this._title = value;

				this.ClientName = value.Replace("EVE - ", "").Replace("EVE Frontier - ", "*");

				this.SetLabel();
				this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
				SetPreventPreviews();
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
				this._overlay.SetCycleGroupIndicator(this.IsExcludedFromCycleGroup, _config.CycleGroupIndicatorAnchor);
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

		// A Text set from outside (the designer's "Preview", a test) is the key, as when Title was the window's Text; the caption
		// SetLabel sets is not
		protected override void OnTextChanged(EventArgs e)
		{
			if (!this._isSettingCaption)
			{
				this._title = this.Text;
			}

			base.OnTextChanged(e);
		}

		// The name the character label shows: the key, or for a program's windows that share an entry their own title; "EVE
		// (Name)" for a logged-off window that goes by its character; nothing (or "EVE") when the character's Show name is off.
		// Then the character's own label, which is drawn at its own place whenever it is set
		private void SetLabel()
		{
			string title = this.Title ?? "";
			// A placeholder always shows its name (the Show name box does not apply): it is the only way to tell which entry
			// it stands for
			bool showName = this._placeholder || this._config.IsClientNameShown(title);
			string name;
			if (this._isLoggedOff)
			{
				name = this._isAccountStandIn ? WindowIdentity.AccountLabel(this.Title, showName) : WindowIdentity.LoggedOffLabel(this.Title, showName);
			}
			else
			{
				name = WindowIdentity.PreviewName(this.Title, this._windowTitle, this._labelsWindowTitle, showName);
			}

			this._overlay.SetOverlayLabel(name);
			// The frame's caption (with the preview frames on) names the character only while the label does
			this._isSettingCaption = true;
			try
			{
				this.Text = showName ? this._title : name;
			}
			finally
			{
				// Not a catch: the flag is put back even if the window refuses the text
				this._isSettingCaption = false;
			}

			string clientLabel = this._config.GetClientLabel(title);
			this._hasClientLabel = clientLabel.Length > 0;
			this._overlay.SetClientLabel(clientLabel);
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

		// The hover's end also ends the raise under the pointer (RaiseUnderPointer): the next hover on this preview raises it again,
		// even when no refresh tick saw the pointer off it in between (the pointer went straight from this preview to a neighbour)
		public Action<IntPtr> ThumbnailLostFocus
		{
			get => this.OnHoverEnded;
			set => this._lostFocusHandler = value;
		}

		private void OnHoverEnded(IntPtr id)
		{
			this._isRaisedUnderPointer = false;
			this._lostFocusHandler?.Invoke(id);
		}

		public Action<IntPtr, string> ThumbnailActivated { get; set; }

		public Action<IntPtr, bool> ThumbnailDeactivated { get; set; }
		public Action<IntPtr> ThumbnailToggleCycleGroup { get; set; }
		public Action<IntPtr, Point, MoveAllStep> ThumbnailMoveAll { get; set; }

		private bool WindowMoved = false;

		// The fake preview: the client's (or the global) "do not display previews", or an entry's placeholder
		public bool IsPreventPreviews()
		{
			return this._preventPreviews.Value || this._placeholder;
		}

		public void SetPlaceholder(bool placeholder)
		{
			if (this._placeholder == placeholder)
			{
				return;
			}

			this._placeholder = placeholder;
			// Its name shows whatever Show name says (see SetLabel)
			this.SetLabel();
			if (placeholder)
			{
				// The window's picture goes, not only covered by the fill: it shows the unrelated page
				this.DropThumbnail();
			}

			this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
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
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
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
			this.DropThumbnail();
			this.SuppressResizeEvent();

			this.IsActive = false;
			this.StopFlash();
			this._overlay.Close();
			base.Close();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.StopFlash();
				this.DropThumbnail();
			}
			base.Dispose(disposing);
		}

		// This method is used to determine if the provided Handle is related to client or its thumbnail
		public bool IsKnownHandle(IntPtr handle)
		{
			return (this.Id == handle) || (this.Handle == handle) || (this._overlay.Handle == handle);
		}

		public void SetSizeLimitations(Size minimumSize, Size maximumSize)
		{
			this._minimumSize = minimumSize;
			this._maximumSize = maximumSize;
			this.ApplySizeLimitations();
		}

		private void ApplySizeLimitations()
		{
			int extraWidth = 0;
			int extraHeight = 0;

			if (this.FormBorderStyle != FormBorderStyle.None)
			{
				extraWidth = Math.Max(0, this.Size.Width - this.ClientSize.Width);
				extraHeight = Math.Max(0, this.Size.Height - this.ClientSize.Height);
			}

			this.MaximumSize = Size.Empty;

			if (this._minimumSize.Width > 0 && this._minimumSize.Height > 0)
			{
				this.MinimumSize = new Size(this._minimumSize.Width + extraWidth, this._minimumSize.Height + extraHeight);
			}
			else
			{
				this.MinimumSize = Size.Empty;
			}

			if (this._maximumSize.Width > 0 && this._maximumSize.Height > 0)
			{
				this.MaximumSize = new Size(this._maximumSize.Width + extraWidth, this._maximumSize.Height + extraHeight);
			}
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
				// WinForms Form.Opacity calls SetLayeredWindowAttributes which can fail if the handle is invalid or during desktop transition; retried next cycle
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
			this.ApplySizeLimitations();
		}
		// The label again, after the names or labels changed (a profile switch, a reload of the profile file)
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
				if (enableTopmost)
				{
					this.RaiseUnderPointer();
				}

				return;
			}

			this._isRaisedUnderPointer = false;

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

			// Read after both calls, not after the preview's alone: which of the two leaves the preview without the bit isn't known
			if (enableTopmost && !ThumbnailView.ReadTopMostAction(this))
			{
				this.RetryTopMost();
			}

			this._isTopMost = enableTopmost;
		}

		// With always on top on every preview is in the topmost band, so the hover's SetTopMost(true) changes nothing and a hovered
		// preview stayed under the neighbours that cover it. The refresh asks the same SetTopMost(true) of every preview on each
		// tick, but not while a hover is on (ThumbnailManager.RefreshThumbnails): a shown preview with the pointer over it that is
		// asked again is the hovered one. It goes to the top of the band once, and again after the hover on it has ended
		// (ThumbnailLostFocus) or the pointer has been off it for a tick. Only EVE-O's own two windows, no activation
		private void RaiseUnderPointer()
		{
			Point pointer = this.ReadMousePosition();
			// A preview that is not shown (never, or hidden) cannot be hovered
			bool isUnderPointer = this.IsActive
				&& (new Rectangle(this.Location, this.Size).Contains(pointer) || this._overlay.Bounds.Contains(pointer));
			if (!isUnderPointer)
			{
				this._isRaisedUnderPointer = false;
				return;
			}

			if (this._isRaisedUnderPointer)
			{
				return;
			}

			this._isRaisedUnderPointer = true;
			// The preview first, then the overlay it owns, as SetTopMost does
			ThumbnailView.SetTopMostAction(this, true);
			ThumbnailView.SetTopMostAction(this._overlay, true);
		}

		// The suite's preview-topmost-toggle, since r94: with always on top back on, one preview stayed without WS_EX_TOPMOST
		// while the overlay it owns had it, and HWND_TOPMOST again and Hide() and Show() (see PreviewLayerWatch) didn't help.
		// Windows allows a topmost window under an owner that isn't, so both leave the band and come back together: the
		// overlay out first, so the preview goes up with nothing it owns already above it, and up last, to stay above the
		// preview. Once: a preview that still misses it stays with the layer watch. Only EVE-O's own two windows, no activation
		private void RetryTopMost()
		{
			ThumbnailView.SetTopMostAction(this._overlay, false);
			ThumbnailView.SetTopMostAction(this, false);
			ThumbnailView.SetTopMostAction(this, true);
			ThumbnailView.SetTopMostAction(this._overlay, true);

			ThumbnailManager.WriteTopMostRetry(this.Title, ThumbnailView.ReadTopMostAction(this), ThumbnailView.ReadTopMostAction(this._overlay), this.Visible);
		}

		public IntPtr WindowHandle => this.IsHandleCreated ? this.Handle : IntPtr.Zero;
		public IntPtr OverlayHandle => ((this._overlay != null) && this._overlay.IsHandleCreated) ? this._overlay.Handle : IntPtr.Zero;

		internal bool WindowTopMost => this._windowTopMost;
		internal bool IsTopMostView => this._isTopMost;

		// Test seam: used by ThumbnailViewTopMostTests to observe topmost window state changes
		internal static Action<Form, bool> SetTopMostAction = ThumbnailView.SetTopMostWithoutActivation;

		// Test seam: used by ThumbnailViewTopMostTests to fake what Windows reports (the simulated desktop never refuses the bit)
		internal static Func<Form, bool> ReadTopMostAction = ThumbnailView.ReadTopMost;

		internal static void SetTopMostWithoutActivation(Form form, bool topMost)
		{
			if (form.IsHandleCreated)
			{
				User32NativeMethods.SetWindowPos(form.Handle, topMost ? User32NativeMethods.HWND_TOPMOST : User32NativeMethods.HWND_NOTOPMOST,
					0, 0, 0, 0, User32NativeMethods.SWP_NOMOVE | User32NativeMethods.SWP_NOSIZE | User32NativeMethods.SWP_NOACTIVATE);
			}
		}

		// A window not created yet has nothing to miss: CreateParams gives it the bit
		private static bool ReadTopMost(Form form)
		{
			return !form.IsHandleCreated || Services.Implementation.WindowManager.ReadTopMost(form.Handle);
		}

		private void SuppressResizeEvent()
		{
			// Workaround for WinForms issue with the Resize event being fired with inconsistent ClientSize value
			// Any Resize events fired before this timestamp will be ignored
			this._suppressResizeEventsTimestamp = DateTime.UtcNow.AddMilliseconds(_config.ThumbnailResizeTimeoutPeriod);
		}

		public void SetToMinimize(bool value = false)
		{
			this._minimizeView = value;
		}

		public bool IsMinimizeIfRequired()
		{
			return this._minimizeView;
		}


	}
}
