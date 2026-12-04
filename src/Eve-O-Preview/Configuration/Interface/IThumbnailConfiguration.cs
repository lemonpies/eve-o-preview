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
		bool ExcludeLoginScreensTogether { get; set; }
		// A client that logs off to character selection keeps its character until it closes (see WindowIdentity.ResolveEve)
		bool KeepCharacterAfterLogOff { get; set; }
		// The profile's login-screen preset: names of characters; a login screen goes by the first one that is its account's (never null)
		List<string> LoginScreenCharacters { get; set; }
		// The profile's custom character row order (titles of known characters in display order)
		List<string> CharacterOrder { get; set; }

		bool MinimizeToTray { get; set; }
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
		string DefaultCoreAffinity { get; set; }
		bool HideThumbnailsOnLostFocus { get; set; }
		int HideThumbnailsDelay { get; set; }

		Size ThumbnailSize { get; set; }
		bool LockThumbnailSizeRatio { get; set; }
		string ThumbnailSizeMonitor { get; set; }
		Size ThumbnailMinimumSize { get; set; }
		Size ThumbnailMaximumSize { get; set; }

		bool EnableThumbnailSnap { get; set; }

		bool ThumbnailZoomEnabled { get; set; }
		int ThumbnailZoomFactor { get; set; }
		ZoomAnchor ThumbnailZoomAnchor { get; set; }
		ZoomAnchor OverlayLabelAnchor { get; set; }
		ZoomAnchor SystemNameLabelAnchor { get; set; }
		ZoomAnchor ClientLabelAnchor { get; set; }
		ZoomAnchor CycleGroupIndicatorAnchor { get; set; }

		bool ShowThumbnailOverlays { get; set; }
		bool ShowThumbnailFrames { get; set; }
		bool LockThumbnailLocation { get; set; }
		bool ThumbnailSnapToGrid { get; set; }
		bool CoreAffinity { get; set; }
		int ThumbnailSnapToGridSizeX { get; set; }
		int ThumbnailSnapToGridSizeY { get; set; }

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
		string GameLogFolder { get; set; }
		// The status effects (status-effects design 3.3): one box per marker, and the colour bleed, which the overlay reads.
		// GameLogEnergyOnYou is the neutralizer's box
		bool GameLogWarpScramble { get; set; }
		bool GameLogWarpDisruption { get; set; }
		bool GameLogDidntWarp { get; set; }
		bool GameLogEnergyOnYou { get; set; }
		bool GameLogNosferatuOnYou { get; set; }
		bool GameLogStatusBleed { get; set; }
		// The bleed's glow pulses (on) or stands still
		bool GameLogStatusBleedPulse { get; set; }
		bool GameLogDecloakEffect { get; set; }
		// Each status effect's own bleed: the reach (the Intensity X), the strength (Intensity Y) and the colour; null is the default
		// look, GameLogLayout's constants
		double? GameLogUnderFireBleedReach { get; set; }
		double? GameLogUnderFireBleedStrength { get; set; }
		Color? GameLogUnderFireBleedColor { get; set; }
		double? GameLogWarpScrambleBleedReach { get; set; }
		double? GameLogWarpScrambleBleedStrength { get; set; }
		Color? GameLogWarpScrambleBleedColor { get; set; }
		double? GameLogWarpDisruptionBleedReach { get; set; }
		double? GameLogWarpDisruptionBleedStrength { get; set; }
		Color? GameLogWarpDisruptionBleedColor { get; set; }
		double? GameLogDidntWarpBleedReach { get; set; }
		double? GameLogDidntWarpBleedStrength { get; set; }
		Color? GameLogDidntWarpBleedColor { get; set; }
		double? GameLogNeutralizerOnYouBleedReach { get; set; }
		double? GameLogNeutralizerOnYouBleedStrength { get; set; }
		Color? GameLogNeutralizerOnYouBleedColor { get; set; }
		double? GameLogNosferatuOnYouBleedReach { get; set; }
		double? GameLogNosferatuOnYouBleedStrength { get; set; }
		Color? GameLogNosferatuOnYouBleedColor { get; set; }
		double? GameLogDecloakEffectBleedReach { get; set; }
		double? GameLogDecloakEffectBleedStrength { get; set; }
		Color? GameLogDecloakEffectBleedColor { get; set; }
		// The order of the status effects' bleeds, first the one that shows over the others; null is the default order
		List<string> GameLogStatusEffectOrder { get; set; }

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
		// the one size of both buttons, in percent of 30 logical pixels (50 to 300)
		int IntelButtonScalePercent { get; set; }
		// Its two actions: the one a click runs (main) and the one only its hotkey runs (side), each the other's opposite, and each
		// action's hotkey as the profile writes a key (KeyToString), empty for none
		DotlanAction DotlanMainAction { get; set; }
		DotlanAction DotlanSideAction { get; set; }
		string DotlanSystemHotkey { get; set; }
		string DotlanClipboardHotkey { get; set; }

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

		Point LoginThumbnailLocation { get; set; }

		Point GetThumbnailLocation(string currentClient, string activeClient, Point defaultLocation);
		Size GetThumbnailSize(string currentClient, Size defaultSize);
		ZoomAnchor GetZoomAnchor(string currentClient, ZoomAnchor defaultZoomAnchor);
		void SetThumbnailLocation(string currentClient, string activeClient, Point location);

		ClientLayout GetClientLayout(string currentClient);
		void SetClientLayout(string currentClient, ClientLayout layout);

		// Show name (on unless the profile hides this character's name) and the character's label (empty when none)
		bool IsClientNameShown(string currentClient);
		string GetClientLabel(string currentClient);

		// The character's refusals, each one way: they switch off what the profile has on and never switch on what it has off
		bool IsMarkerRefused(string currentClient, string marker);
		bool IsSystemNameShown(string currentClient);
		bool IsLoginSupportOn(string currentClient);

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