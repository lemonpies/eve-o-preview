using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EveOPreview.Configuration
{
	public partial interface IThumbnailConfiguration
	{

		string Language { get; set; }

		// Unlimited, named cycle groups (replaces the former fixed CycleGroup1..5 properties).
		List<CycleGroupConfiguration> CycleGroups { get; set; }
		bool CycleGroupSetupOffered { get; set; }

		Dictionary<string, Color> PerClientActiveClientHighlightColor { get; set; }
		Dictionary<string, Color> PerClientPreventPreviewColor { get; set; }
		// A character's own overwrite image file; the empty text is the colour with no image
		Dictionary<string, string> PerClientPreventPreviewImage { get; set; }
		Dictionary<string, string> PerClientCoreAffinity { get; set; }
		Dictionary<string, bool> PerClientHideName { get; set; }
		Dictionary<string, string> PerClientLabels { get; set; }
		Dictionary<string, bool> PerClientPreventPreviews { get; set; }
		Dictionary<string, Size> PerClientThumbnailSize { get; set; }
		Dictionary<string, ZoomAnchor> PerClientZoomAnchor { get; set; }
		Dictionary<string, bool> CycleGroupExclusions { get; set; }
		// What a character refuses on top of the profile's own game log boxes: the markers it does not show (names of GameLogFeature
		// members), whether its preview leaves out the system name, and whether it is left out of login screen support. Never null; a
		// character that is not in them follows the profile
		Dictionary<string, List<string>> PerClientRefusedMarkers { get; set; }
		Dictionary<string, bool> PerClientHideSystemName { get; set; }
		Dictionary<string, bool> PerClientNoLoginSupport { get; set; }
		// A character's own values of the More settings window, each "no entry" (the profile's applies) or an entry: its opacity (percent)
		// and zoom factor, whether its preview leaves out its custom label, the active client's highlight, the DPS meter, the wormhole class
		// and every status marker, and the status bleeds it does not show (names of GameLogFeature members). Never null
		Dictionary<string, int> PerClientOpacity { get; set; }
		Dictionary<string, int> PerClientZoomFactor { get; set; }
		Dictionary<string, bool> PerClientHideLabel { get; set; }
		Dictionary<string, bool> PerClientHideHighlight { get; set; }
		Dictionary<string, bool> PerClientHideDamageMeter { get; set; }
		Dictionary<string, bool> PerClientHideWormholeClass { get; set; }
		Dictionary<string, bool> PerClientHideStatusMarkers { get; set; }
		Dictionary<string, List<string>> PerClientRefusedBleeds { get; set; }
		bool ExcludeLoginScreensTogether { get; set; }
		// A client that logs off to character selection keeps its character until it closes (see WindowIdentity.ResolveEve)
		bool KeepCharacterAfterLogOff { get; set; }
		// The profile's login-screen preset: names of characters; a login screen goes by the first one that is its account's (never null)
		List<string> LoginScreenCharacters { get; set; }
		// The profile's custom character row order (titles of known characters in display order)
		List<string> CharacterOrder { get; set; }

		// Where a minimized settings window goes: the system tray, or the taskbar
		bool MinimizeToTray { get; set; }
		// The settings window starts minimized
		bool StartMinimized { get; set; }
		// The settings window's close button minimizes it; EVE-O goes on running
		bool MinimizeInsteadOfClosing { get; set; }
		Point MainWindowLocation { get; set; }
		Size MainWindowSize { get; set; }
		bool MainWindowMinimized { get; set; }
		int ThumbnailRefreshPeriod { get; set; }
		int ThumbnailResizeTimeoutPeriod { get; set; }
		bool EnableWineCompatibilityMode { get; set; }
		bool UseLazyMinimize { get; set; }
		bool UnminimizeNextInCycle { get; set; }
		bool CycleKeepStackOrder { get; set; }
		bool PriorityBoostEnabled { get; set; }
		bool PriorityBoostNextInCycle { get; set; }
		bool EveOPriorityHigh { get; set; }
		double ThumbnailOpacity { get; set; }

		bool EnableClientLayoutTracking { get; set; }
		bool HideActiveClientThumbnail { get; set; }
		bool HideLoginClientThumbnail { get; set; }
		bool MinimizeInactiveClients { get; set; }
		CaptionBarStyle CaptionOnClientsStyle { get; set; }
		AnimationStyle WindowsAnimationStyle { get; set; }
		bool WindowsAnimationStyleChosen { get; set; }
		bool BackgroundMinimizeUsed { get; set; }
		AnimationStyle EffectiveWindowsAnimationStyle { get; }
		bool ShowThumbnailsAlwaysOnTop { get; set; }
		bool EnablePerClientThumbnailLayouts { get; set; }

		bool PreventPreviews { get; set; }
		bool HideThumbnailsOnLostFocus { get; set; }

		Size ThumbnailSize { get; set; }
		bool LockThumbnailSizeRatio { get; set; }
		string ThumbnailSizeMonitor { get; set; }
		Size ThumbnailMinimumSize { get; }
		Size ThumbnailMaximumSize { get; }

		bool EnableThumbnailSnap { get; set; }

		bool ThumbnailZoomEnabled { get; set; }
		int ThumbnailZoomFactor { get; set; }
		ZoomAnchor ThumbnailZoomAnchor { get; set; }
		ZoomAnchor OverlayLabelAnchor { get; set; }
		ZoomAnchor SystemNameLabelAnchor { get; set; }
		ZoomAnchor ClientLabelAnchor { get; set; }
		// Where each component stands off the nine anchors (null: at its anchor above), and whether the cycle group mark is shown
		PartPlace? OverlayLabelPlace { get; set; }
		PartPlace? SystemNameLabelPlace { get; set; }
		PartPlace? ClientLabelPlace { get; set; }
		PartPlace? GameLogIconPlace { get; set; }
		bool CycleGroupIndicatorEnabled { get; set; }
		Color? CycleGroupIndicatorSymbolColor { get; set; }

		bool ShowThumbnailOverlays { get; set; }
		bool LockThumbnailLocation { get; set; }
		bool ThumbnailSnapToGrid { get; set; }

		bool EnableActiveClientHighlight { get; set; }
		Color ActiveClientHighlightColor { get; set; }
		Color PreventPreviewColor { get; set; }
		// The overwrite's image file, or empty: shown in place of PreventPreviewColor's fill
		string PreventPreviewImage { get; set; }
		int ActiveClientHighlightThickness { get; set; }
		OutlineStyle ActiveClientHighlightDashStyle { get; set; }
		Color OverlayLabelColor { get; set; }
		Color OverlayLabelOutlineColor { get; set; }
		int OverlayLabelOutlineSize { get; set; }
		Font OverlayLabelFont { get; set; }
		Color SystemNameLabelColor { get; set; }
		Color SystemNameLabelOutlineColor { get; set; }
		int SystemNameLabelOutlineSize { get; set; }
		Font SystemNameLabelFont { get; set; }
		bool ClientLabelEnabled { get; set; }
		Color ClientLabelColor { get; set; }
		Color ClientLabelOutlineColor { get; set; }
		int ClientLabelOutlineSize { get; set; }
		Font ClientLabelFont { get; set; }

		// The game log (game-log design 4.1): the main switch, one tick box per feature, the icon row and the folder override
		bool GameLogEnabled { get; set; }
		bool GameLogSystemName { get; set; }
		bool GameLogDisconnected { get; set; }
		bool GameLogDecloak { get; set; }
		bool GameLogAutopilotArrived { get; set; }
		bool GameLogOutOfAmmo { get; set; }
		bool GameLogInvites { get; set; }
		bool GameLogAggression { get; set; }
		bool GameLogUnderFire { get; set; }
		bool GameLogBountyTicks { get; set; }
		bool GameLogIskCounter { get; set; }
		bool GameLogRattingIdle { get; set; }
		ZoomAnchor GameLogIconAnchor { get; set; }
		int GameLogIconSizePercent { get; set; }
		bool GameLogLimitSimultaneousSymbols { get; set; }
		int GameLogMaxSimultaneousSymbols { get; set; }
		string GameLogFolder { get; set; }
		// The status effects' boxes (status-effects design 3.3); the Status markers tab's others are in IThumbnailConfiguration.StatusMarkers.cs
		bool GameLogWarpScramble { get; set; }
		bool GameLogWarpDisruption { get; set; }
		bool GameLogDidntWarp { get; set; }
		bool GameLogEnergyOnYou { get; set; }
		bool GameLogNosferatuOnYou { get; set; }
		// The bleed's glow pulses (on) or stands still
		bool GameLogStatusBleedPulse { get; set; }
		bool GameLogDecloakEffect { get; set; }

		// The intel button: shown or not, and where the player dragged its window
		bool IntelButtonEnabled { get; set; }
		Point IntelButtonLocation { get; set; }
		// the button not drawn while the feature stays on (its hotkey still works), and the hotkey that does what a click does, written as
		// every key is (KeyToString), empty for none
		bool IntelButtonHidden { get; set; }
		string IntelClipboardHotkey { get; set; }

		// The Dotlan button: shown or not, the page it opens, and where the player dragged its window
		bool DotlanButtonEnabled { get; set; }
		// the button not drawn while the feature stays on (its two hotkeys still work)
		bool DotlanButtonHidden { get; set; }
		DotlanPage DotlanButtonPage { get; set; }
		Point DotlanButtonLocation { get; set; }
		// the intel button's size, in percent of 22 logical pixels (50 to 300); the Dotlan button's own, the intel button's where a
		// profile holds none
		int IntelButtonScalePercent { get; set; }
		int DotlanButtonScalePercent { get; set; }
		// Its two actions' hotkeys, as the profile writes a key (KeyToString), empty for none. A click runs the front system's action and
		// a Ctrl+click the clipboard's
		string DotlanSystemHotkey { get; set; }
		string DotlanClipboardHotkey { get; set; }
		// both buttons drawn only while an EVE client or EVE-O has the focus; drawn whatever has it when off
		bool IntelButtonsOnlyWhenFocused { get; set; }

		string IconName { get; set; }

		// Debug mode and its reminder's state: app-wide by design, so they are not the profile's. They are views of AppWide, the AppSettings
		// the storage attaches when it loads, and no profile file holds them
		AppSettings AppWide { get; set; }
		bool DebugMode { get; set; }
		System.DateTime? DebugModeSince { get; set; }
		int DebugModeSessions { get; set; }
		bool DebugModeReminderOff { get; set; }

		List<string> MinimizeAllClientsHotkeys { get; set; }
		List<string> RefreshMinimizedClientsHotkeys { get; set; }
		List<string> ToggleHideAllPreviewsHotkeys { get; set; }
		List<string> ToggleHotkeysHotkeys { get; set; }
		bool CaretDisable { get; set; }
		bool ContextualDisable { get; set; }
		bool SwitchKeysWithHeldModifiers { get; set; }

		Point LoginThumbnailLocation { get; set; }

		Point GetThumbnailLocation(string currentClient, string activeClient, Point defaultLocation);
		IReadOnlyList<Point> GetThumbnailLocations(string currentClient);
		Size GetThumbnailSize(string currentClient, Size defaultSize);
		ZoomAnchor GetZoomAnchor(string currentClient, ZoomAnchor defaultZoomAnchor);
		void SetThumbnailLocation(string currentClient, string activeClient, Point location);
		bool RemoveSavedPlace(string currentClient, string activeClient);

		ClientLayout GetClientLayout(string currentClient);
		void SetClientLayout(string currentClient, ClientLayout layout);

		// Show name (on unless the profile hides this character's name) and the character's label (empty when none)
		bool IsClientNameShown(string currentClient);
		string GetClientLabel(string currentClient);

		// The character's refusals, each one way: they switch off what the profile has on and never switch on what it has off
		bool IsMarkerRefused(string currentClient, string marker);
		bool IsSystemNameShown(string currentClient);
		bool IsLoginSupportOn(string currentClient);
		bool IsBleedRefused(string currentClient, string marker);
		bool IsClientLabelShown(string currentClient);
		bool IsHighlightShown(string currentClient);
		bool IsDamageMeterShown(string currentClient);
		bool IsWormholeClassShown(string currentClient);
		bool AreStatusMarkersShown(string currentClient);

		// The opacity (0 to 1) and zoom factor a character's preview takes: its own entry, else the profile's
		double GetThumbnailOpacity(string currentClient);
		int GetThumbnailZoomFactor(string currentClient);

		Keys GetClientHotkey(string currentClient);
		void SetClientHotkey(string currentClient, Keys hotkey);
		IReadOnlyList<KeyValuePair<string, Keys>> GetClientHotkeys();
		Keys StringToKey(string hotkey);
		string KeyToString(Keys hotkey);
		bool IsPriorityClient(string currentClient);
		// The Characters page's Never auto-minimize column (settings GUI plan 2.5): into or out of PriorityClients
		void SetPriorityClient(string currentClient, bool isPriority);
		bool IsExecutableToPreview(string processName);

		bool IsThumbnailDisabled(string currentClient);
		void ToggleThumbnail(string currentClient, bool isDisabled);

		void ApplyRestrictions();
	}
}