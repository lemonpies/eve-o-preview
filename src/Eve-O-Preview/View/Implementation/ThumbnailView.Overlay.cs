using EveOPreview.Configuration;
using EveOPreview.Services;
using EveOPreview.Services.Implementation;
using EveOPreview.UI.Hotkeys;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace EveOPreview.View
{
	public abstract partial class ThumbnailView
	{
		public void SetHighlight(bool forceSet = false)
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

			if (!enabled)
			{
				this.StopFlash();
			}

			this.ApplyBorder();
			this._overlay.Invalidate();
			this._isSizeChanged = true;
			// The border's width moves the destination: the next refresh puts it there
			this._followedClientSize = null;
		}

		// The hotkeys-off mark (SetHotkeysOffMark), and the overlay's PaintVersion when the mark was last put on its border or a
		// refresh last looked at it (KeepHotkeysOffMark)
		private bool _hotkeysOffMark;
		private int _hotkeysOffMarkVersion = -1;
		// Whether this preview was the client in front when the mark was last put on its border
		private bool _hotkeysOffMarkFront;

		// while the toggle-hotkeys hotkey holds the hotkeys off, every preview shows it, whatever the highlight settings: a border
		// in this preview's highlight colour (its per-client colour, else the active-client highlight colour) and the highlight
		// thickness, in a style that is never the player's own highlight style. It needs no new setting or colour. The player's
		// highlight (its on/off, colour, width and style) is kept as SetHighlight set it, and is painted again as it was when the
		// mark goes. the contract is that while the hotkeys are off a player sees both that they are off (every preview, a lone
		// one included, shows a border its hotkeys-on look doesn't have) and which client is in front (its border's style differs
		// from the other previews'). Only the style differs between the two marks, see HotkeysOffMarkStyle
		public void SetHotkeysOffMark(bool on)
		{
			if (this._hotkeysOffMark == on)
			{
				return;
			}

			this._hotkeysOffMark = on;
			this.StopFlash();
			this.ApplyBorder();
			this._overlay.Invalidate();
		}

		// The client in front, as the manager has it (a view without a manager is never in front)
		private bool IsFrontClient => this._thumbnailManager?.GetActiveClient()?.Id == this.Id;

		// The one place the two marks' styles are chosen: the others dashed (dotted when the player's highlight is dashed), the
		// client in front dash-dotted (dash-dot-dotted when the player's highlight is dash-dotted). The four differ pairwise from
		// each other and from the player's own style
		private OutlineStyle HotkeysOffMarkStyle(bool front)
		{
			OutlineStyle own = this._config.ActiveClientHighlightDashStyle;
			if (front)
			{
				return (own == OutlineStyle.DashDot) ? OutlineStyle.DashDotDot : OutlineStyle.DashDot;
			}

			return (own == OutlineStyle.Dash) ? OutlineStyle.Dot : OutlineStyle.Dash;
		}

		// The border the overlay paints: the hotkeys-off mark while it is on, the player's highlight otherwise
		private void ApplyBorder()
		{
			if (this._hotkeysOffMark)
			{
				bool front = this.IsFrontClient;
				this._overlay.SetBorder(true, this.BorderColor, this._config.ActiveClientHighlightThickness, this.HotkeysOffMarkStyle(front));
				this._hotkeysOffMarkFront = front;
				this._hotkeysOffMarkVersion = this._overlay.PaintVersion;
			}
			else
			{
				this._overlay.SetBorder(this._isHighlightRequested, this._highlightColor, this._highlightWidth, this._highlightDashStyle);
			}
		}

		// A border flash (FlashBorder, Flash.cs) paints the player's highlight, and leaves it on when it ends: the mark is put back
		// at the first refresh after the overlay changed outside a refresh, once no flash runs. Only then: each SetBorder is a
		// repaint of the overlay. It is put again too when this preview came to the front or left it since (the mark's style
		// says which client is in front)
		private void KeepHotkeysOffMark()
		{
			if (this._hotkeysOffMark && !this.IsFlashing
				&& ((this._overlay.PaintVersion != this._hotkeysOffMarkVersion) || (this.IsFrontClient != this._hotkeysOffMarkFront)))
			{
				this.ApplyBorder();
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
			this.KeepHotkeysOffMark();
			this.KeepFocusMarkers();
			this.RefreshThumbnail(forceRefresh);
			this.HighlightThumbnail(this._isSizeChanged && (this._followedClientSize != this.ClientSize));
			this._followedClientSize = null;
			// IsOverlayStale first: it also brings the overlay's settings up to date, forced or not
			bool overlayStale = this.IsOverlayStale();
			bool repaint = forceRefresh || this._isSizeChanged || overlayStale;
			this.RefreshOverlay(repaint || this._isLocationChanged, repaint);
			// The bleed's glow window follows the overlay as it now is (ThumbnailView.Glow.cs)
			this.RefreshGlow();

			this._isSizeChanged = false;
			// A refresh sets no border: what it changed on the overlay is no flash for KeepHotkeysOffMark to undo
			this._hotkeysOffMarkVersion = this._overlay.PaintVersion;
		}

		// The character's own label (the Label column) is drawn only while the Custom label switch is on: set while it is off, it is kept
		// in the profile and not drawn. Asked at every refresh, so the switch takes effect on the open previews without a new title
		private void ApplyClientLabel()
		{
			string clientLabel = this._config.ClientLabelEnabled ? this._config.GetClientLabel(this.Title ?? "") : string.Empty;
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
			this.ApplyClientLabel();
			this._overlay.EnableOverlayLabel((this.IsOverlayEnabled || this._placeholder) && this.Visible);
			this._overlay.ShowStatusEvents(this._config.GameLogEnabled);
			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, _config.SystemNameLabelAnchor);
			this._overlay.SetPropertiesClientLabel(_config.ClientLabelFont, _config.ClientLabelColor, _config.ClientLabelOutlineColor, _config.ClientLabelOutlineSize, _config.ClientLabelAnchor);
			this._overlay.DropEndedMarkers();

			if (this._overlay.PaintVersion != this._overlayPaintedVersion)
			{
				return true;
			}

			return this._overlay.IsAnimated && ((++this._overlayAnimationRefreshes % ThumbnailView.OVERLAY_ANIMATION_REFRESHES) == 0);
		}

		// The overlay window exists while any part needs it (each component of the Overlay page by its own switch): the character
		// name, a label, the highlight, the cycle group mark where it applies, a component of the game log that is on
		// (NeedsOverlayForGameLog), and a fake preview. Only while the preview is shown, the fake preview's too: a refresh of a
		// hidden preview (a hidden active client's, at a profile switch) would show its fill over the client, and nothing hid it
		// again. Show refreshes after it shows the preview, so a shown one gets its fill
		private bool NeedsOverlayWindow(bool visible)
		{
			bool parts = this.IsOverlayEnabled || this._hasClientLabel || this.NeedsOverlayForHighlight() || this._overlay.ShowsCycleGroupIndicator || this.NeedsOverlayForGameLog();
			return (parts && visible) || (this._preventPreviews.Value && visible) || (this._placeholder && visible);
		}

		// The game log's components on the Overlay page, Status events, System name and Status effects: while one of them is on the window
		// is there, as it is with the character name on, so what the game log hands paints on a window that is already up and makes none.
		// A status effect's glow is a window of its own beside it (ThumbnailView.Glow.cs), made only while a bleed is shown
		private bool NeedsOverlayForGameLog()
		{
			return this._config.GameLogEnabled || this._config.GameLogSystemName || this._config.GameLogStatusBleed;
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
		// off, before the next refresh clears it) has one too, and so does one that shows the hotkeys-off mark
		// (SetHotkeysOffMark), with the setting off
		private bool NeedsOverlayForHighlight()
		{
			return this._config.EnableActiveClientHighlight || this._isHighlightRequested || this._hotkeysOffMark;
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

			// Only show overlay if enabled AND thumbnail is active/visible. A placeholder always has its label: it is the
			// only way to tell which entry it stands for
			this._overlay.EnableOverlayLabel((this.IsOverlayEnabled || this._placeholder) && this.Visible);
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

			this._overlay.SetPropertiesOverlayLabel(_config.OverlayLabelFont, _config.OverlayLabelColor, _config.OverlayLabelOutlineColor, _config.OverlayLabelOutlineSize, _config.OverlayLabelAnchor);
			this._overlay.SetPropertiesSystemNameLabel(_config.SystemNameLabelFont, _config.SystemNameLabelColor, _config.SystemNameLabelOutlineColor, _config.SystemNameLabelOutlineSize, _config.SystemNameLabelAnchor);
			this._overlay.SetPropertiesClientLabel(_config.ClientLabelFont, _config.ClientLabelColor, _config.ClientLabelOutlineColor, _config.ClientLabelOutlineSize, _config.ClientLabelAnchor);

			this._overlay.Location = overlayLocation;
			if (!repaint && wasVisible && (this._overlay.PaintVersion == this._overlayPaintedVersion))
			{
				return;
			}

			// Before the paint: what the paint itself changes (a mark that ran out) is painted at the next refresh
			this._overlayPaintedVersion = this._overlay.PaintVersion;
			this.OverlayRepaintCount++;
			this._overlay.Invalidate();
		}

		// Test seam: how often RefreshOverlay asked the overlay to paint again
		internal int OverlayRepaintCount { get; private set; }

		// The four until-focus markers (GameLogMarker.UntilFocus) end here and not in the hub, as only the preview asks which client is in
		// front: the hub's list goes through GameLogFocusMarkers on its way to the overlay, and Refresh asks it again (KeepFocusMarkers)
		private GameLogFocusMarkers _focusMarkers;

		private GameLogFocusMarkers FocusMarkers => this._focusMarkers ??= new GameLogFocusMarkers(() => this._overlay.Clock());

		// The game log markers of this client, most urgent first (the hub's list): their icons, the border of Decloak, and the bleed of
		// the status effects. The game log reaches it through IGameLogPreview, not IThumbnailView: the L1 fake view has no markers. The
		// border's colour and width are the markers' own (MarkerIcon), not settings
		public void SetMarkers(IReadOnlyList<GameLogMarker> markers)
		{
			this._hubMarkers = markers;
			this._overlay.SetMarkers(this.FocusMarkers.Take(this.WithoutRefused(markers), this.IsFrontClient), this.MarkerStyleNow());
		}

		// What the game log handed this preview before the character's own refusals took anything out, and the system name the same way.
		// The refusals are the character's settings (IThumbnailConfiguration.IsMarkerRefused, IsSystemNameShown) and are asked again at
		// each refresh, so an edit shows at once and not at the hub's next hand-over. They only take away what the profile's boxes let
		// through: the hub has already left out every marker whose box is off
		private IReadOnlyList<GameLogMarker> _hubMarkers;
		private int _refusedMarkerCount;
		private string _hubSystem = string.Empty;

		private IReadOnlyList<GameLogMarker> WithoutRefused(IReadOnlyList<GameLogMarker> markers)
		{
			this._refusedMarkerCount = 0;
			if ((markers == null) || (markers.Count == 0))
			{
				return markers;
			}

			List<GameLogMarker> kept = markers.Where(marker => !this.IsRefused(marker)).ToList();
			this._refusedMarkerCount = markers.Count - kept.Count;
			return kept;
		}

		private bool IsRefused(GameLogMarker marker)
		{
			return this._config.IsMarkerRefused(this.Title, ThumbnailView.FeatureNameOf(marker.Kind));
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
			if ((this._hubMarkers != null) && (this._hubMarkers.Count > 0) && (this._hubMarkers.Count(this.IsRefused) != this._refusedMarkerCount))
			{
				this.SetMarkers(this._hubMarkers);
			}

			if (this._hubSystem.Length > 0)
			{
				this.ShowSystemName();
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
		}

		// While the hub's list holds an until-focus marker, each refresh looks at whether its client came to the front, or left it, or its
		// ten seconds there are over: the marker then changes at once and not at the hub's next read. Nothing is done for a preview with none
		private void KeepFocusMarkers()
		{
			if (this._focusMarkers?.HasUntilFocus != true)
			{
				return;
			}

			IReadOnlyList<GameLogMarker> shown = this._focusMarkers.Update(this.IsFrontClient);
			if (shown != null)
			{
				this._overlay.SetMarkers(shown, this.MarkerStyleNow());
			}
		}

		private MarkerStyle MarkerStyleNow()
		{
			Color decloak = MarkerIcon.BorderColour(GameLogMarkerKind.Decloak).Value;
			return new MarkerStyle(this._config.GameLogIconAnchor, this._config.GameLogIconSizePercent, decloak, decloak, MarkerIcon.BorderWidth, this._config.GameLogStatusBleed,
				ThumbnailView.BleedLooksOf(this._config), BleedOrder.KindsOf(this._config.GameLogStatusEffectOrder));
		}

		// Each status effect's bleed as the profile sets it: what it leaves unset is the default look
		public static BleedLooks BleedLooksOf(IThumbnailConfiguration config)
		{
			return new BleedLooks(new Dictionary<GameLogMarkerKind, BleedLook>
			{
				[GameLogMarkerKind.UnderFire] = ThumbnailView.BleedLookOf(GameLogMarkerKind.UnderFire,
					config.GameLogUnderFireBleedReach, config.GameLogUnderFireBleedStrength, config.GameLogUnderFireBleedColor),
				[GameLogMarkerKind.WarpScramble] = ThumbnailView.BleedLookOf(GameLogMarkerKind.WarpScramble,
					config.GameLogWarpScrambleBleedReach, config.GameLogWarpScrambleBleedStrength, config.GameLogWarpScrambleBleedColor),
				[GameLogMarkerKind.WarpDisruption] = ThumbnailView.BleedLookOf(GameLogMarkerKind.WarpDisruption,
					config.GameLogWarpDisruptionBleedReach, config.GameLogWarpDisruptionBleedStrength, config.GameLogWarpDisruptionBleedColor),
				[GameLogMarkerKind.DidntWarp] = ThumbnailView.BleedLookOf(GameLogMarkerKind.DidntWarp,
					config.GameLogDidntWarpBleedReach, config.GameLogDidntWarpBleedStrength, config.GameLogDidntWarpBleedColor),
				[GameLogMarkerKind.NeutralizerOnYou] = ThumbnailView.BleedLookOf(GameLogMarkerKind.NeutralizerOnYou,
					config.GameLogNeutralizerOnYouBleedReach, config.GameLogNeutralizerOnYouBleedStrength, config.GameLogNeutralizerOnYouBleedColor),
				[GameLogMarkerKind.NosferatuOnYou] = ThumbnailView.BleedLookOf(GameLogMarkerKind.NosferatuOnYou,
					config.GameLogNosferatuOnYouBleedReach, config.GameLogNosferatuOnYouBleedStrength, config.GameLogNosferatuOnYouBleedColor),
				[GameLogMarkerKind.DecloakEffect] = ThumbnailView.BleedLookOf(GameLogMarkerKind.DecloakEffect,
					config.GameLogDecloakEffectBleedReach, config.GameLogDecloakEffectBleedStrength, config.GameLogDecloakEffectBleedColor)
			});
		}

		// The colour's alpha is dropped: the glow's alpha is its own (OverlayLayout.GlowPixels). An empty colour (a file's "") is unset
		private static BleedLook BleedLookOf(GameLogMarkerKind kind, double? reach, double? strength, Color? colour)
		{
			int? rgb = (colour.HasValue && !colour.Value.IsEmpty) ? colour.Value.ToArgb() & 0xFFFFFF : (int?)null;
			return BleedLooks.LookOf(kind, reach, strength, rgb).Value;
		}

		// The game log's ISK counter text of this client (empty: none), at the size of the icon row's setting
		public void SetIskCounter(string text)
		{
			this._overlay.SetIskText(text, this._config.GameLogIconSizePercent);
		}

		// The game log's calls (IGameLogPreview): the system name goes on the preview's system name label
		void IGameLogPreview.ShowSystem(string systemName)
		{
			this._hubSystem = systemName ?? string.Empty;
			this._overlay.SetSystemNameLabel(this.SystemNameWanted());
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

		void IGameLogPreview.ShowIsk(string text)
		{
			this.SetIskCounter(text);
		}
	}
}
