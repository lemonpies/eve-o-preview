using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Windows.Shapes;

namespace EveOPreview.Configuration
{
    public interface IThumbnailConfiguration
    {

		string Language { get; set; }

		// Unlimited, named cycle groups (replaces the former fixed CycleGroup1..5 properties).
		List<CycleGroupConfiguration> CycleGroups { get; set; }

		Dictionary<string, Color> PerClientActiveClientHighlightColor { get; set; }
		Dictionary<string, Color> PerClientPreventPreviewColor { get; set; }
		Dictionary<string, string> PerClientCoreAffinity { get; set; }
		Dictionary<string, string> PerClientAliases { get; set; }
		Dictionary<string, bool> PerClientPreventPreviews { get; set; }
		Dictionary<string, Size> PerClientThumbnailSize { get; set; }
		Dictionary<string, bool> CycleGroupExclusions { get; set; }

        bool MinimizeToTray { get; set; }
        bool DarkMode { get; set; }
        Point MainWindowLocation { get; set; }
        bool MainWindowMinimized { get; set; }
        int ThumbnailRefreshPeriod { get; set; }
        int ThumbnailResizeTimeoutPeriod { get; set; }
        bool EnableWineCompatibilityMode { get; set; }
		bool UseLazyMinimize { get; set; }
		bool UnminimizeNextInCycle { get; set; }
		int UnminimizeNextInCycleDepth { get; set; }
		bool CycleWaitForMouseRelease { get; set; }
		int CycleMouseReleaseSettleMs { get; set; }
		int CycleMouseReleaseMaxWaitMs { get; set; }
		bool CycleKeepStackOrder { get; set; }
		bool PriorityBoostEnabled { get; set; }
		bool PriorityBoostFrontGpu { get; set; }
		bool PriorityBoostNextInCycle { get; set; }
		List<string> PriorityBoostAlwaysCpu { get; set; }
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
        Size ThumbnailMinimumSize { get; set; }
        Size ThumbnailMaximumSize { get; set; }

        bool EnableThumbnailSnap { get; set; }

        bool ThumbnailZoomEnabled { get; set; }
        int ThumbnailZoomFactor { get; set; }
        ZoomAnchor ThumbnailZoomAnchor { get; set; }
		ZoomAnchor OverlayLabelAnchor { get; set; }
		ZoomAnchor SystemNameLabelAnchor { get; set; }
		ZoomAnchor CycleGroupIndicatorAnchor { get; set; }
		ZoomAnchor AgressionAnchor { get; set; }

		int AgressionSize { get; set; }

		bool ShowThumbnailOverlays { get; set; }
		bool ShowThumbnailFrames { get; set; }
		bool LockThumbnailLocation { get; set; }
		bool ThumbnailSnapToGrid { get; set; }
		bool CoreAffinity { get; set; }
		int ThumbnailSnapToGridSizeX { get; set; }
		int ThumbnailSnapToGridSizeY { get; set; }

		bool EnableActiveClientHighlight { get; set; }
		Color ActiveClientHighlightColor { get; set; }
		Color[] AlertColors { get; set; }
		Color AgressionColor { get; set; }
		Color PreventPreviewColor { get; set; }
		int ActiveClientHighlightThickness { get; set; }
		int AlertThickness { get; set; }
		OutlineStyle ActiveClientHighlightDashStyle { get; set; }
		int AlertSeconds { get; set; }
		int AgressionSeconds { get; set; }
		Color OverlayLabelColor { get; set; }
		Color OverlayLabelOutlineColor { get; set; }
		int OverlayLabelOutlineSize { get; set; }
		Font OverlayLabelFont { get; set; }
		Color SystemNameLabelColor { get; set; }
		Color SystemNameLabelOutlineColor { get; set; }
		int SystemNameLabelOutlineSize { get; set; }
		Font SystemNameLabelFont { get; set; }

		string IconName { get; set; }
		List<string> MinimizeAllClientsHotkeys { get; set; }
		List<string> RefreshMinimizedClientsHotkeys { get; set; }
		List<string> ToggleHideAllPreviewsHotkeys { get; set; }
		List<string> ToggleHotkeysHotkeys { get; set; }
		bool CaretDisable { get; set; }
		bool ContextualDisable { get; set; }

		Point LoginThumbnailLocation { get; set; }

        Point GetThumbnailLocation(string currentClient, string activeClient, Point defaultLocation);
        Size GetThumbnailSize(string currentClient, string activeClient, Size defaultSize);
        ZoomAnchor GetZoomAnchor(string currentClient, ZoomAnchor defaultZoomAnchor);
        void SetThumbnailLocation(string currentClient, string activeClient, Point location);

        ClientLayout GetClientLayout(string currentClient);
        void SetClientLayout(string currentClient, ClientLayout layout);

        Keys GetClientHotkey(string currentClient);
        // The client hotkey's text as saved (null if none), also when it isn't a key this build reads
        string GetClientHotkeyText(string currentClient);
        void SetClientHotkey(string currentClient, Keys hotkey);
        IReadOnlyList<KeyValuePair<string, Keys>> GetClientHotkeys();
        Keys StringToKey(string hotkey);
        string KeyToString(Keys hotkey);
        bool IsPriorityClient(string currentClient);
        bool IsExecutableToPreview(string processName);

        bool IsThumbnailDisabled(string currentClient);
        void ToggleThumbnail(string currentClient, bool isDisabled);

        // For "Clean up saved window names" (see ProfileCleanup). The titles saved per client, by the profile key they are
        // under: ClientLayout, FlatLayout, DisableThumbnail, ClientHotkey and the PerClient* settings (copies)
        IReadOnlyDictionary<string, IReadOnlyList<string>> GetSavedTitles();
        // PerClientLayout: the client in front -> the previews placed in its layout (copies)
        IReadOnlyDictionary<string, IReadOnlyList<string>> GetPerClientLayoutTitles();
        // Removes one of those entries; inner: PerClientLayout only, one preview's place in the layout of the client in front
        // "title" (null: that whole layout). False when there was no such entry
        bool RemoveSavedTitle(string place, string title, string inner);

        void ApplyRestrictions();
    }
}