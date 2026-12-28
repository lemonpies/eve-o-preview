using EveOPreview.Configuration;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.Services.Implementation.Intel;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView
	{
		// Where each component stands on the preview: the place the profile holds, else its anchor's (ThumbnailConfiguration.PlaceOf)
		private PartPlace OverlayLabelPlace => ThumbnailConfiguration.PlaceOf(this._config.OverlayLabelPlace, this._config.OverlayLabelAnchor);
		private PartPlace SystemNameLabelPlace => ThumbnailConfiguration.PlaceOf(this._config.SystemNameLabelPlace, this._config.SystemNameLabelAnchor);
		private PartPlace ClientLabelPlace => ThumbnailConfiguration.PlaceOf(this._config.ClientLabelPlace, this._config.ClientLabelAnchor);
		private PartPlace WormholeClassPlace => this._config.WormholeClassPlace ?? ThumbnailLimits.WormholeClassPlaceDefault;
		private PartPlace GameLogIconPlace => ThumbnailConfiguration.PlaceOf(this._config.GameLogIconPlace, this._config.GameLogIconAnchor);

		public void SetHighlight(bool forceSet = false)
		{
			SetHighlight(_config.EnableActiveClientHighlight && _config.IsHighlightShown(this.Title ?? ""), _config.ActiveClientHighlightThickness, _config.ActiveClientHighlightDashStyle, forceSet);
			Invalidate();
		}

		public void SetHighlight(bool enabled, int width, OutlineStyle ds, bool forceSet = false)
		{
			Color color = this.BorderColor;
			if (this._isHighlightRequested == enabled && this._highlightWidth == width && this._highlightColor == color && this._highlightDashStyle == ds && !forceSet)
			{
				this.SyncBorderFocus();
				return;
			}

			this._isHighlightRequested = enabled;
			this._highlightWidth = width;
			this._highlightColor = color;
			this._highlightDashStyle = ds;

			if (!enabled)
			{
				this.StopFlash();
			}

			this.SyncBorderFocus();
			this._overlay.SetBorder(this._isHighlightRequested, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			this._overlay.RepaintAll();
			this._isSizeChanged = true;
			// The border's width moves the destination: the next refresh puts it there
			this._followedClientSize = null;
		}

		// The manager's client in front (a view without a manager is never in front), and only while its window is up and has the foreground:
		// behind another program, one of EVE-O's own windows or the desktop the manager still names the client used last, and nobody looks at it
		private bool IsFrontClient => (this._thumbnailManager?.GetActiveClient()?.Id == this.Id)
			&& (this.WindowManager.GetForegroundWindowHandle() == this.Id) && !this.WindowManager.IsWindowMinimized(this.Id);

		// The Flow border stays on the client used last, and its comets run only while that client is in front (IsFrontClient): asked at each
		// refresh, at each SetHighlight and at the manager's word of a switch (IGameLogPreview.KeepFocusMarkers). A preview without a manager has
		// nobody to ask, and its comets run. Windows is asked only for a preview that has that border
		private void SyncBorderFocus()
		{
			if (this._isHighlightRequested && (this._highlightDashStyle == OutlineStyle.DualComet))
			{
				this._overlay.SetBorderFocused((this._thumbnailManager == null) || this.IsFrontClient);
			}
		}

		public void ClearBorder()
		{
			this.StopFlash();
			this.SetHighlight(false, 0, OutlineStyle.Solid);
			this.Refresh(false);
		}

		// The client size the thumbnail's destination was put on by FollowWindowSize, until the next refresh: that refresh doesn't
		// put it there again
		private Size? _followedClientSize;

		// The destination rectangle follows the window now, not at the next refresh (the size flag stays for the overlay's repaint)
		private void FollowWindowSize()
		{
			this.HighlightThumbnail(true);
			this._followedClientSize = this.ClientSize;
		}

		public void Refresh(bool forceRefresh)
		{
			this.SyncBorderFocus();
			this.KeepFocusMarkers();
			this.RefreshThumbnail(forceRefresh);
			this.HighlightThumbnail(this._isSizeChanged && (this._followedClientSize != this.ClientSize));
			this._followedClientSize = null;
			// IsOverlayStale first: it also brings the overlay's settings up to date, forced or not
			bool overlayStale = this.IsOverlayStale();
			bool repaint = forceRefresh || this._isSizeChanged || overlayStale;
			this.RefreshOverlay(repaint || this._isLocationChanged, repaint);
			// The bleed's glow window and the symbols' window follow the overlay as it now is (ThumbnailView.Glow.cs, ThumbnailView.Symbols.cs)
			this.RefreshGlow();
			this.RefreshSymbols();
			this.RaiseSymbolsOverOverlay();

			this._isSizeChanged = false;
		}

		// The character's own label (the Label column) is drawn only while the Custom label switch is on: set while it is off, it is kept
		// in the profile and not drawn. Asked at every refresh, so the switch takes effect on the open previews without a new title
		private void ApplyClientLabel()
		{
			string clientLabel = (this._config.ClientLabelEnabled && this._config.IsClientLabelShown(this.Title ?? "")) ? this._config.GetClientLabel(this.Title ?? "") : string.Empty;
			this._hasClientLabel = clientLabel.Length > 0;
			this._overlay.SetClientLabel(clientLabel);
		}

		// Besides every forced refresh (now one in 10 s or after an announced event, see ForcedRefreshSchedule), the overlay
		// is painted again when something it paints changed (its texts, marks and settings, see ThumbnailOverlay.PaintVersion),
		// and while a mark fades with time, every few refreshes as before. Not on every refresh: the outline alone is
		// (2N+1)^2 text passes
		private bool IsOverlayStale()
		{
			this.KeepRefusals();
			this.KeepMarkerStyle();
			this.ApplyClientLabel();
			this._overlay.EnableOverlayLabel(this.IsOverlayEnabled && this.Visible);
			this._overlay.ShowStatusEvents(this._config.GameLogEnabled);
			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, this.OverlayLabelPlace);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, this.SystemNameLabelPlace);
			this._overlay.SetPropertiesWormholeClassLabel(_config.WormholeClassFont, this.WormholeClassPlace);
			this._overlay.SetPropertiesClientLabel(_config.ClientLabelFont, _config.ClientLabelColor, _config.ClientLabelOutlineColor, _config.ClientLabelOutlineSize, this.ClientLabelPlace);
			this._overlay.DropEndedMarkers();

			return this._overlay.PaintVersion != this._overlayPaintedVersion;
		}

		// The overlay window exists while any part needs it (each component of the Overlay page by its own switch): the character
		// name, a label, the highlight, the cycle group mark where it applies, a component of the game log that is on
		// (NeedsOverlayForGameLog), and a fake preview. Only while the preview is shown, the fake preview's too: a refresh of a
		// hidden preview (a hidden active client's, at a profile switch) would show its fill over the client, and nothing hid it
		// again. Show refreshes after it shows the preview, so a shown one gets its fill
		private bool NeedsOverlayWindow(bool visible)
		{
			bool parts = this.IsOverlayEnabled || this._hasClientLabel || this.NeedsOverlayForHighlight() || this._overlay.ShowsCycleGroupIndicator || this.NeedsOverlayForGameLog();
			return (parts && visible) || (this._preventPreviews.Value && visible);
		}

		// The game log's components on the Previews page, Status markers, System name and DPS meter: while one of them is on the window
		// is there, as it is with the character name on, so what the game log hands paints on a window that is already up and makes none.
		// A status effect's glow is a window of its own beside it (ThumbnailView.Glow.cs), made only while a bleed is shown,
		// and so are the status symbols (ThumbnailView.Symbols.cs)
		private bool NeedsOverlayForGameLog()
		{
			return this._config.GameLogEnabled || this._config.GameLogSystemName || this._config.GameLogDamageMeterEnabled;
		}

		// The overlay window is taken away again when nothing needs it any more (the overlay, the labels and the highlight all off,
		// "do not display previews" off, or the preview hidden): left up it covered a visible preview with a layered window whose
		// hand cursor (OverlayAreaPictureBox) stayed. A fake preview and a shown preview that still has a label or a border need
		// theirs (NeedsOverlayWindow), so they keep it. Only a window that is up is hidden
		private void HideOverlayWhenUnneeded(bool visible)
		{
			if (this._isOverlayVisible && this._overlay.Visible && !this.NeedsOverlayWindow(visible))
			{
				this._overlay.Hide();
				this._isOverlayVisible = false;
			}
		}

		// "Highlight active client" on gives every preview its overlay window, also with every other component off, so the
		// border can be painted on the client in front. Every preview, not only the one in front: a switch then only paints a
		// border on a window that is already there, as with the switch on, and makes no window (the first switch to each client
		// would otherwise show a new one from the switching path). A preview told to draw its border (the setting just turned
		// off, before the next refresh clears it) has one too
		private bool NeedsOverlayForHighlight()
		{
			return (this._config.EnableActiveClientHighlight && this._config.IsHighlightShown(this.Title ?? "")) || this._isHighlightRequested;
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
				this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
				return;
			}

			double baseAspectRatio = ((double)baseWidth) / baseHeight;

			int actualHeight = baseHeight - 2 * this._highlightWidth;
			double desiredWidth = actualHeight * baseAspectRatio;
			int actualWidth = (int)Math.Round(desiredWidth, MidpointRounding.AwayFromZero);
			int highlightWidthLeft = (baseWidth - actualWidth) / 2;
			int highlightWidthRight = baseWidth - actualWidth - highlightWidthLeft;

			this._overlay.EnableFakePreview(this.IsPreventPreviews(), this._preventPreviewColor.Value);
			this.ResizeThumbnail(this.ClientSize.Width, this.ClientSize.Height, this._highlightWidth, highlightWidthRight, this._highlightWidth, highlightWidthLeft);
		}

		// update: the overlay follows the preview (its size and place); repaint: it is painted again too. A move alone only
		// moves the overlay's window, which keeps its picture: a drag painted every overlay it moved at each step, the outline
		// (2N+1)^2 text passes per label (review bin 3, p06, findings 5 and 7). A new size, or anything else it paints, is a
		// change of its PaintVersion (the label setups hold the overlay's size)
		private void RefreshOverlay(bool update, bool repaint)
		{
			this.HideOverlayWhenUnneeded(this.Visible);

			if (this._isOverlayVisible && !update)
			{
				// No need to update anything. Everything is already set up
				return;
			}

			bool wasVisible = this._isOverlayVisible;

			// Only show overlay if enabled AND thumbnail is active/visible
			this._overlay.EnableOverlayLabel(this.IsOverlayEnabled && this.Visible);
			this._overlay.ShowStatusEvents(this._config.GameLogEnabled);

			if (!this._isOverlayVisible && this.NeedsOverlayWindow(this.Visible) && !_config.IsThumbnailDisabled(this.Title))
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

			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, this.OverlayLabelPlace);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, this.SystemNameLabelPlace);
			this._overlay.SetPropertiesWormholeClassLabel(_config.WormholeClassFont, this.WormholeClassPlace);
			this._overlay.SetPropertiesClientLabel(_config.ClientLabelFont, _config.ClientLabelColor, _config.ClientLabelOutlineColor, _config.ClientLabelOutlineSize, this.ClientLabelPlace);

			this._overlay.Location = overlayLocation;
			if (!repaint && wasVisible && (this._overlay.PaintVersion == this._overlayPaintedVersion))
			{
				return;
			}

			// Before the paint: what the paint itself changes (a mark that ran out) is painted at the next refresh
			this._overlayPaintedVersion = this._overlay.PaintVersion;
			this.OverlayRepaintCount++;
			this._overlay.RepaintAll();
		}

		// Test seam: how often RefreshOverlay asked the overlay to paint again
		internal int OverlayRepaintCount { get; private set; }

		// The until-focus markers (GameLogMarker.UntilFocus) end here and not in the hub, as only the preview asks which client is in
		// front: the hub's list goes through GameLogFocusMarkers on its way to the overlay, and Refresh asks it again (KeepFocusMarkers)
		private GameLogFocusMarkers _focusMarkers;

		private GameLogFocusMarkers FocusMarkers => this._focusMarkers ??= new GameLogFocusMarkers(() => this._overlay.Clock(), () => this.UtcClock());

		// The PC's UTC, which the game log's line times are held against (GameLogFocusMarkers.Look). A test sets its own
		internal Func<DateTime> UtcClock { get; set; } = () => DateTime.UtcNow;

		// The game log markers of this client, most urgent first (the hub's list): their icons, the border of Decloak, and the bleed of
		// the status effects. The game log reaches it through IGameLogPreview, not IThumbnailView: the L1 fake view has no markers. The
		// border's colour and width are the markers' own (MarkerIcon), not settings
		public void SetMarkers(IReadOnlyList<GameLogMarker> markers)
		{
			this._hubMarkers = markers;
			this._hubMarkersAt = this._overlay.Clock();
			this.ShowMarkersOf(markers);
			this.PaintGameLogNews();
		}

		// What the game log hands is painted as it arrives, not at the next refresh up to half a second later
		private void PaintGameLogNews()
		{
			if (!this._isOverlayVisible || this.IsDisposed || this._overlay.IsDisposed || (this._overlay.PaintVersion == this._overlayPaintedVersion))
			{
				return;
			}

			this._overlayPaintedVersion = this._overlay.PaintVersion;
			this.OverlayRepaintCount++;
			this._overlay.RepaintAll();
			this.RefreshGlow();
			this.RefreshSymbols();
		}

		private void ShowMarkersOf(IReadOnlyList<GameLogMarker> markers)
		{
			this.NoteRefusedSymbols(markers);
			MarkerStyle style = this.MarkerStyleNow();
			this._shownMarkerStyle = style;
			this._overlay.SetMarkers(this.FocusMarkers.Take(markers, this.IsFrontClient), style);
		}

		// When the game log last handed its list, on the overlay's clock, and the style the overlay was last given. The game log hands a list
		// again only when it changed (GameLogRunner), so the preview gives the overlay a changed style itself
		private DateTime _hubMarkersAt;
		private MarkerStyle _shownMarkerStyle;

		// At each refresh: a style edited since the last hand-over (the icon row's place or size, the Status markers tab's looks, a refused
		// bleed) takes effect now. Nothing is made while the style is the same: the looks are then the very same object (StatusLooksCache)
		private void KeepMarkerStyle()
		{
			if ((((this._hubMarkers != null) && (this._hubMarkers.Count > 0)) || this._overlay.ShowsCycleGroupIndicator) && !this.MarkerStyleNow().Equals(this._shownMarkerStyle))
			{
				this.ShowHubMarkersAgain();
			}
		}

		// The game log's last list again, each clocked marker with the time that went since it was handed taken off, so giving it again
		// moves no end. The until-focus markers' times are the preview's own (GameLogFocusMarkers): they go as handed
		private void ShowHubMarkersAgain()
		{
			IReadOnlyList<GameLogMarker> handed = this._hubMarkers ?? new GameLogMarker[0];
			TimeSpan gone = this._overlay.Clock() - this._hubMarkersAt;
			if (gone <= TimeSpan.Zero)
			{
				this.ShowMarkersOf(handed);
				return;
			}

			List<GameLogMarker> aged = new List<GameLogMarker>(handed.Count);
			foreach (GameLogMarker marker in handed)
			{
				aged.Add(marker.UntilFocus ? marker : new GameLogMarker(marker.Kind, marker.Life, marker.Remaining - gone, false, marker.Serial));
			}

			this.ShowMarkersOf(aged);
		}

		// What the game log handed this preview, and the system name the same way. The character's own refusals are the character's
		// settings (IThumbnailConfiguration.IsMarkerRefused, IsSystemNameShown) and are asked again at each refresh, so an edit shows
		// at once and not at the hub's next hand-over. A refused Status Symbol is a look only: the marker stays, with its bleed and
		// what the preview remembers of it (GameLogFocusMarkers), and its symbol isn't drawn
		private IReadOnlyList<GameLogMarker> _hubMarkers;
		private readonly HashSet<GameLogMarkerKind> _refusedKinds = new HashSet<GameLogMarkerKind>();
		private string _hubSystem = string.Empty;

		private void NoteRefusedSymbols(IReadOnlyList<GameLogMarker> markers)
		{
			this._refusedKinds.Clear();
			if (markers == null)
			{
				return;
			}

			foreach (GameLogMarker marker in markers)
			{
				if (this.IsRefused(marker.Kind))
				{
					this._refusedKinds.Add(marker.Kind);
				}
			}
		}

		private bool IsRefused(GameLogMarkerKind kind)
		{
			return this._config.IsMarkerRefused(this.Title, ThumbnailView.FeatureNameOf(kind));
		}

		// The name of the profile's box a marker belongs to, which is how a character's set holds it (GameLogHub's own mapping has the
		// same boxes: both invite markers are Invites, every other kind has the box of its own name)
		internal static string FeatureNameOf(GameLogMarkerKind kind)
		{
			return ((kind == GameLogMarkerKind.InviteFleet) || (kind == GameLogMarkerKind.InviteConversation)) ? nameof(GameLogFeature.Invites) : kind.ToString();
		}

		// At each refresh: a refusal edited since the game log last handed over its markers and system name takes effect now
		private void KeepRefusals()
		{
			if ((this._hubMarkers != null) && (this._hubMarkers.Count > 0) && OverlayLayout.RefusalsDiffer(this._hubMarkers.Select(marker => marker.Kind), this._refusedKinds, this.IsRefused))
			{
				this.ShowHubMarkersAgain();
			}

			if (this._hubSystem.Length > 0)
			{
				this.ShowSystemName();
			}

			if (this._hubIsk.Length > 0)
			{
				this.ShowIskCounter();
			}

			// The DPS meter's own box, place and colours, edited since the game log last handed its texts
			if ((this._hubDamage.Incoming.Length > 0) || (this._hubDamage.Outgoing.Length > 0))
			{
				this.ShowDamageTexts();
			}
		}

		private void ShowSystemName()
		{
			string wanted = this.SystemNameWanted();
			if (this._overlay.SystemNameText != wanted)
			{
				this._overlay.SetSystemNameLabel(wanted);
				this._isLocationChanged = true;
			}

			this.ShowWormholeClass(wanted);
		}

		// The class of the wormhole system whose name the preview shows, a component of its own (its own switch and the character's own hide,
		// asked at each refresh as the name's are): none while the name isn't shown, and none for a system of no shown class
		private void ShowWormholeClass(string systemShown)
		{
			int? number = (this._config.GameLogWormholeClass && this._config.IsWormholeClassShown(this.Title)) ? WormholeClasses.ClassOf(systemShown) : null;
			this._overlay.SetWormholeClass(number);
		}

		// While the hub's list holds an until-focus marker, each refresh looks at whether its client came to the front, or left it, or its
		// ten seconds there are over: the marker then changes at once and not at the hub's next read. A preview with none only notes whether its
		// client is in front, for an invite whose line is read after the client was looked at.
		// True when the markers shown changed: Refresh paints them itself, and any other caller has to
		private bool KeepFocusMarkers()
		{
			if (this._focusMarkers?.HasUntilFocus != true)
			{
				if (this._config.GameLogEnabled)
				{
					this.FocusMarkers.Look(this.IsFrontClient);
				}

				return false;
			}

			IReadOnlyList<GameLogMarker> shown = this._focusMarkers.Update(this.IsFrontClient);
			if (shown == null)
			{
				return false;
			}

			this._shownMarkerStyle = this.MarkerStyleNow();
			this._overlay.SetMarkers(shown, this._shownMarkerStyle);
			return true;
		}

		// The looks, made again only when a setting they come from changed, and the refusal they are asked with, made once
		private readonly StatusLooksCache _statusLooks = new StatusLooksCache();
		private Func<GameLogMarkerKind, bool> _bleedRefused;

		private MarkerStyle MarkerStyleNow()
		{
			this._bleedRefused ??= this.IsBleedRefusedHere;
			ulong refusedSymbols = 0;
			foreach (GameLogMarkerKind kind in this._refusedKinds)
			{
				refusedSymbols |= MarkerStyle.SymbolBit(kind);
			}

			return new MarkerStyle(this.GameLogIconPlace, this._config.GameLogIconSizePercent, this._statusLooks.For(this._config, this._bleedRefused),
				ThumbnailLimits.SymbolCapOf(this._config.GameLogLimitSimultaneousSymbols, this._config.GameLogMaxSimultaneousSymbols),
				this._config.GameLogStatusSymbolPulse, refusedSymbols);
		}

		// The character's own refused bleeds take theirs away; the Decloaked status bleeds through the Decloak effect
		private bool IsBleedRefusedHere(GameLogMarkerKind kind)
		{
			return this._config.IsBleedRefused(this.Title, (kind == GameLogMarkerKind.DecloakEffect) ? nameof(GameLogFeature.Decloak) : ThumbnailView.FeatureNameOf(kind));
		}

		// The game log's ISK counter text of this client (empty: none), at the size that goes with the icon row's setting (OverlayLayout.IskTextSizePercent)
		public void SetIskCounter(string text)
		{
			this._hubIsk = text ?? string.Empty;
			this.ShowIskCounter();
			this.PaintGameLogNews();
		}

		// The text the game log handed, unless the character's own set refuses the ISK counter (asked again at each refresh, KeepRefusals)
		private string _hubIsk = string.Empty;

		private void ShowIskCounter()
		{
			bool refused = this._hubIsk.Length > 0 && this._config.IsMarkerRefused(this.Title, nameof(GameLogFeature.IskCounter));
			this._overlay.SetIskText(refused ? string.Empty : this._hubIsk, OverlayLayout.IskTextSizePercent(this._config.GameLogIconSizePercent));
		}

		// The game log's calls (IGameLogPreview): the system name goes on the preview's system name label, its wormhole class on that of its own
		void IGameLogPreview.ShowSystem(string systemName)
		{
			this._hubSystem = systemName ?? string.Empty;
			string wanted = this.SystemNameWanted();
			this._overlay.SetSystemNameLabel(wanted);
			this.ShowWormholeClass(wanted);
			this._isLocationChanged = true;
		}

		// The system name the game log handed, while the System name switch is on (its own switch, asked at each refresh like the
		// character's own refusal, so a tick shows at once and not at the hub's next hand-over) and the character does not hide it
		private string SystemNameWanted()
		{
			return (this._config.GameLogSystemName && this._config.IsSystemNameShown(this.Title)) ? this._hubSystem : string.Empty;
		}

		string IGameLogPreview.ShownSystem => this._overlay.SystemNameText;

		void IGameLogPreview.ShowMarkers(IReadOnlyList<GameLogMarker> markers)
		{
			this.SetMarkers(markers);
		}

		// Asked outside Refresh, at a switch or by the manager's own refresh: painted now, not at the preview's next refresh
		void IGameLogPreview.KeepFocusMarkers()
		{
			this.SyncBorderFocus();
			if (this.KeepFocusMarkers())
			{
				this.PaintGameLogNews();
			}
		}

		void IGameLogPreview.ShowIsk(string text)
		{
			this.SetIskCounter(text);
		}

		// The game log hands the texts only when they change, so they are painted as they arrive
		void IGameLogPreview.ShowDamage(string incoming, string outgoing)
		{
			this._hubDamage = (incoming ?? string.Empty, outgoing ?? string.Empty);
			this.ShowDamageTexts();
			this.PaintGameLogNews();
		}

		private (string Incoming, string Outgoing) _hubDamage = (string.Empty, string.Empty);

		private void ShowDamageTexts()
		{
			// the character's own hide (More settings) leaves its meter out while the profile's meter is on
			bool on = this._config.GameLogDamageMeterEnabled && this._config.IsDamageMeterShown(this.Title ?? "");
			this._overlay.SetDamageStyle(ThumbnailConfiguration.PlaceOf(this._config.GameLogDamagePlace, ThumbnailLimits.GameLogDamageAnchorDefault),
				this._config.GameLogDamageIncomingColor ?? ThumbnailLimits.GameLogDamageIncomingColorDefault, this._config.GameLogDamageOutgoingColor ?? ThumbnailLimits.GameLogDamageOutgoingColorDefault);
			this._overlay.SetDamageText(on ? this._hubDamage.Incoming : string.Empty, on ? this._hubDamage.Outgoing : string.Empty);
		}
	}
}
