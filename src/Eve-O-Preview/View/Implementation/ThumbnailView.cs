using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Interop;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
		// The overlay's PaintVersion at its last paint
		private int _overlayPaintedVersion = -1;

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
		// The overwrite's image file this preview holds in OverwriteImages (null: none), and the file whose failure to load the cycle
		// log has for this client, so a file that will not load is logged once and not at every settings change
		private string _overwriteImagePath;
		private Image _overwriteImage;
		private string _overwriteImageFailureLogged;
		// Title has been set: the preview has its client. Before that the key is the designer's "Preview", which a failure's log
		// row would name in place of the client
		private bool _hasClient;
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
				this._hasClient = true;

				this.ClientName = value.Replace("EVE - ", "").Replace("EVE Frontier - ", "*");

				this.SetLabel();
				this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, this.OverlayLabelPlace);
				SetPreventPreviews();
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
				this.SetCycleGroupIndicator(this.IsExcludedFromCycleGroup && _config.CycleGroupIndicatorEnabled);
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
		// Then the character's own label, which is drawn at its own place when it is set and its switch (ClientLabelEnabled) is on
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

			this.ApplyClientLabel();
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
				// The overwrite's image, read only while the overwrite is on and from the time the preview has its client (Title, which a
				// failure's log row names); a placeholder alone keeps its colour
				this.SetOverwriteImage((this._preventPreviews.Value && this._hasClient) ? this.OverwriteImageFile() : null);
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
				this._isSizeChanged = true;
			}
		}

		// The client's own overwrite image (PerClientPreventPreviewImage; its empty text is the colour with no image), or else the
		// global one
		private string OverwriteImageFile()
		{
			if ((this._config.PerClientPreventPreviewImage != null) && this._config.PerClientPreventPreviewImage.TryGetValue(this.Title, out string own))
			{
				return own;
			}

			return this._config.PreventPreviewImage;
		}

		// The overwrite's image of the file (null or empty: none) goes onto the overlay, decoded once and shared with the other
		// previews of the file (OverwriteImages). A file that will not load leaves the colour, and the cycle log says so once for this
		// client. The same file again is not read again; one that failed is tried again at the next settings change, never at a paint
		private void SetOverwriteImage(string path)
		{
			path = string.IsNullOrWhiteSpace(path) ? null : path;
			if (string.Equals(path, this._overwriteImagePath, StringComparison.OrdinalIgnoreCase) && ((path == null) || (this._overwriteImage != null)))
			{
				return;
			}

			Image image = null;
			if (path != null)
			{
				// A path picked or typed while EVE-O runs has not been through the load's check: no other path is opened
				string failure = "the file is not on a fixed drive of this PC";
				image = ThumbnailConfiguration.IsLocalImagePath(path) ? OverwriteImages.Acquire(path, out failure) : null;
				if (image != null)
				{
					this._overwriteImageFailureLogged = null;
				}
				else if (!string.Equals(path, this._overwriteImageFailureLogged, StringComparison.OrdinalIgnoreCase))
				{
					this._overwriteImageFailureLogged = path;
					OverwriteImages.LogFailure(this.Title, path, failure);
				}
			}

			// The overlay lets go of the old image before it may be freed
			this._overlay.SetFakePreviewImage(image);
			if (this._overwriteImage != null)
			{
				OverwriteImages.Release(this._overwriteImagePath);
			}

			this._overwriteImagePath = path;
			this._overwriteImage = image;
		}
		// A hidden preview holds no DWM thumbnail and takes none at a refresh (LiveThumbnailView.RefreshThumbnail); Show() ends that
		// before its own forced refresh, which then registers the one new thumbnail. IsActive is set only after that refresh, so it can't tell
		protected bool IsHidden { get; private set; }

		internal void LeaveHidden()
		{
			this.IsHidden = false;
		}

		public new void Show()
		{
			this.SuppressResizeEvent();
			this.LeaveHidden();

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
			this.ZoomOut();

			this.IsActive = false;
			this.StopFlash();

			this._isOverlayVisible = false;
			this.CloseGlow();
			this.IsHidden = true;
			// The thumbnail goes back to DWM while the preview is hidden; Show() takes a new one
			this.DropThumbnail();
			this._overlay.Hide();
			base.Hide();
		}

		public new virtual void Close()
		{
			this.SuppressResizeEvent();
			this.ZoomOut();
			this.DropThumbnail();

			this.IsActive = false;
			this.StopFlash();
			this.CloseGlow();
			this._overlay.Close();
			base.Close();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				this.StopFlash();
				this.CloseGlow();
				this.DropThumbnail();
				// The shared overwrite image goes once no preview holds it
				this.SetOverwriteImage(null);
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
		public void SetCycleGroupIndicator(bool displayCycleGroup)
		{
			this._overlay.SetCycleGroupIndicator(displayCycleGroup, this.MarkerStyleNow());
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
			this.SetGlowTopMost(enableTopmost);
			this._overlay.IsTopMost = enableTopmost;
			ThumbnailView.SetTopMostAction(this._overlay, enableTopmost);
			this.RaiseGlowOverOverlay();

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
		// (ThumbnailLostFocus) or the pointer has been off it for a tick. Only EVE-O's own windows (the preview, its glow and its overlay), no activation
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
			// The preview first, then the glow and the overlay it owns, as SetTopMost does
			ThumbnailView.SetTopMostAction(this, true);
			this.SetGlowTopMost(true);
			ThumbnailView.SetTopMostAction(this._overlay, true);
			this.RaiseGlowOverOverlay();
		}

		// The suite's preview-topmost-toggle, since r94: with always on top back on, one preview stayed without WS_EX_TOPMOST
		// while the overlay it owns had it, and HWND_TOPMOST again and Hide() and Show() (see PreviewLayerWatch) didn't help.
		// Windows allows a topmost window under an owner that isn't, so both leave the band and come back together: the
		// overlay out first, so the preview goes up with nothing it owns already above it, and up last, to stay above the
		// preview. Once: a preview that still misses it stays with the layer watch. Only EVE-O's own windows (the preview, its glow and its overlay), no activation
		private void RetryTopMost()
		{
			ThumbnailView.SetTopMostAction(this._overlay, false);
			this.SetGlowTopMost(false);
			ThumbnailView.SetTopMostAction(this, false);
			ThumbnailView.SetTopMostAction(this, true);
			this.SetGlowTopMost(true);
			ThumbnailView.SetTopMostAction(this._overlay, true);
			this.RaiseGlowOverOverlay();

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

	// One ImageAnimator registration per animated image, however many overlays show it: ImageAnimator keeps one entry per call to
	// Animate and StopAnimate only looks at the first entry of an image, so overlays stopping out of start order would leave entries
	// behind. The overlays subscribe here, and the animator is started with the first and stopped with the last
	internal static class SharedImageAnimation
	{
		private sealed class Entry
		{
			public EventHandler Frames;
			public EventHandler Registered;
			public int Subscribers;
		}

		private static readonly object Gate = new object();
		private static readonly Dictionary<Image, Entry> ByImage = new Dictionary<Image, Entry>();

		public static void Start(Image image, EventHandler handler)
		{
			lock (SharedImageAnimation.Gate)
			{
				if (!SharedImageAnimation.ByImage.TryGetValue(image, out Entry entry))
				{
					Entry created = new Entry();
					created.Registered = (sender, args) => created.Frames?.Invoke(sender, args);
					ImageAnimator.Animate(image, created.Registered);
					SharedImageAnimation.ByImage[image] = created;
					entry = created;
				}

				entry.Frames += handler;
				entry.Subscribers++;
			}
		}

		public static void Stop(Image image, EventHandler handler)
		{
			lock (SharedImageAnimation.Gate)
			{
				if (!SharedImageAnimation.ByImage.TryGetValue(image, out Entry entry))
				{
					return;
				}

				entry.Frames -= handler;
				if (--entry.Subscribers > 0)
				{
					return;
				}

				SharedImageAnimation.ByImage.Remove(image);
				ImageAnimator.StopAnimate(image, entry.Registered);
			}
		}

		// Test seam: how many overlays are subscribed to the image's frames
		internal static int SubscribersOf(Image image)
		{
			lock (SharedImageAnimation.Gate)
			{
				return SharedImageAnimation.ByImage.TryGetValue(image, out Entry entry) ? entry.Subscribers : 0;
			}
		}
	}

	// The overwrite's images: a file the player picked, read and decoded once, when the first preview asks for it, and shared by every
	// preview that shows it, until the last lets go. Never read per paint: previews repaint often. Any format GDI+ decodes is taken
	// (png, jpg, bmp, gif, tiff, ico and the rest), animated ones too; a file is judged by whether it decodes, not by its name. The
	// file's bytes are kept in memory, as GDI+ reads an image's frames from its stream for as long as the image lives, so the file
	// itself is not held open
	internal static class OverwriteImages
	{
		private sealed class Decoded
		{
			public Image Image;
			public MemoryStream Stream;
			public int Users;
		}

		private static readonly object Gate = new object();
		private static readonly Dictionary<string, Decoded> ByPath = new Dictionary<string, Decoded>(StringComparer.OrdinalIgnoreCase);

		// Test seam: gets each log row's text instead of the cycle log, so a test reads the rows without a log file. Set only by
		// the tests of one class, which run one after another
		internal static Action<string> RowSink { get; set; }

		// The decoded image of the file, held for the caller until it calls Release; or null, with why, when the file is missing,
		// can't be read (locked by another program, no access) or does not decode as an image
		public static Image Acquire(string path, out string failure)
		{
			lock (OverwriteImages.Gate)
			{
				failure = null;
				if (OverwriteImages.ByPath.TryGetValue(path, out Decoded held))
				{
					held.Users++;
					return held.Image;
				}

				byte[] bytes;
				try
				{
					bytes = File.ReadAllBytes(path);
				}
				// The player's file, read once: gone or moved (FileNotFoundException, DirectoryNotFoundException), locked by another
				// program (IOException), not readable by this user (UnauthorizedAccessException), or a path Windows refuses
				// (ArgumentException, NotSupportedException). The preview shows the colour and the view logs why
				catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException) || (ex is ArgumentException) || (ex is NotSupportedException))
				{
					failure = ((ex is FileNotFoundException) || (ex is DirectoryNotFoundException)) ? "the file is missing" : "the file can't be read (" + ex.GetType().Name + ")";
					return null;
				}

				MemoryStream stream = new MemoryStream(bytes, false);
				Image image = null;
				try
				{
					image = Image.FromStream(stream);
					Decoded decoded = OverwriteImages.Decode(image, stream);
					OverwriteImages.ByPath[path] = decoded;
					return decoded.Image;
				}
				// Image.FromStream's answer to data GDI+ does not decode as an image (Microsoft's note on the call: ArgumentException,
				// "The stream does not have a valid image format"), and Decode's for a picture whose header reads but whose pixels or
				// frames don't (a cut-off download: ExternalException, GDI+'s generic error) or that is too large for a bitmap
				// (ArgumentException). Found here, once, and not at a paint
				catch (Exception ex) when ((ex is ArgumentException) || (ex is ExternalException))
				{
					image?.Dispose();
					stream.Dispose();
					failure = "the file does not decode as an image";
					return null;
				}
			}
		}

		// Every pixel decoded now, so a paint only draws: a still image becomes a premultiplied bitmap (GDI+'s quickest to draw, and
		// the file's stream can go); an animated one keeps its stream, and each of its frames is decoded once here, ending on the first
		private static Decoded Decode(Image image, MemoryStream stream)
		{
			if (ImageAnimator.CanAnimate(image))
			{
				for (int frame = image.GetFrameCount(FrameDimension.Time) - 1; frame >= 0; frame--)
				{
					image.SelectActiveFrame(FrameDimension.Time, frame);
				}

				return new Decoded { Image = image, Stream = stream, Users = 1 };
			}

			// Cut to the largest preview's size, once: a photo at its own size takes about 100 MB and is scaled down at every paint
			Size source = image.Size;
			Size kept = OverlayLayout.StillPictureSize(source, ThumbnailLimits.ThumbnailMaximumSizeDefault);
			Bitmap still = new Bitmap(kept.Width, kept.Height, PixelFormat.Format32bppPArgb);
			bool drawn = false;
			try
			{
				using (Graphics graphics = Graphics.FromImage(still))
				{
					if (kept == source)
					{
						graphics.DrawImage(image, new Rectangle(Point.Empty, kept));
					}
					else
					{
						// Mirrored at the edges, so the filter doesn't blend the outer pixels with nothing
						using ImageAttributes edges = new ImageAttributes();
						edges.SetWrapMode(WrapMode.TileFlipXY);
						graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
						graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
						graphics.DrawImage(image, new Rectangle(Point.Empty, kept), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
					}
				}

				drawn = true;
			}
			finally
			{
				if (!drawn)
				{
					still.Dispose();
				}
			}

			image.Dispose();
			stream.Dispose();
			return new Decoded { Image = still, Users = 1 };
		}

		// The caller no longer shows the file's image; the last to let go frees it
		public static void Release(string path)
		{
			lock (OverwriteImages.Gate)
			{
				if (!OverwriteImages.ByPath.TryGetValue(path, out Decoded held) || (--held.Users > 0))
				{
					return;
				}

				OverwriteImages.ByPath.Remove(path);
				held.Image.Dispose();
				held.Stream?.Dispose();
			}
		}

		// One row in the cycle log, in its time,error,"text" form: the client and the file's name, not its folder
		public static void LogFailure(string client, string path, string failure)
		{
			string text = $"overwrite image of '{client}' not shown, its colour instead: {Path.GetFileName(path)}: {failure}";
			Action<string> sink = OverwriteImages.RowSink;
			if (sink != null)
			{
				sink(text);
				return;
			}

			CycleLog.Write(DateTime.Now.ToString("HH:mm:ss.fff") + ",error," + CycleLog.Quote(text));
		}
	}
}
