using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using EveOPreview.NamedPipe.Messages;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
    sealed partial class ThumbnailConfiguration : IThumbnailConfiguration
    {
        #region Private fields
        private bool _enablePerClientThumbnailLayouts;
        private bool _enableClientLayoutTracking;

        // The snap grid's cell, in pixels: the default, and what a value below 1 read from a file becomes
        private const int DefaultSnapToGridSizeX = 100;
        private const int DefaultSnapToGridSizeY = 50;
        // What the settings window's cell boxes take at most: a larger value read from a file would make the window throw
        private const int MaximumSnapToGridSize = 999999;
        #endregion



        [JsonProperty("ConfigVersion")]
        public int ConfigVersion { get; set; }

		[JsonProperty("Language")]
		public string Language { get; set; }

		private Dictionary<string, bool> _cycleGroupExclusions;
		[JsonProperty("CycleGroupExclusions")]
		public Dictionary<string, bool> CycleGroupExclusions
		{
			get => this._cycleGroupExclusions ?? (this._cycleGroupExclusions = new Dictionary<string, bool>());
			set => this._cycleGroupExclusions = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializeCycleGroupExclusions()
		{
			return this._cycleGroupExclusions != null && this._cycleGroupExclusions.Count > 0;
		}

		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool ExcludeLoginScreensTogether { get; set; }

		// A client that logs off to character selection keeps its character (its place in cycle groups, own hotkey,
		// priority, affinity, preview place and colours, alias) until another character logs in on it or it closes, and its
		// preview reads "EVE (Name)" (client-identity design, question 2; see WindowIdentity.ResolveEve). On by default;
		// only written to the profile when off. General tab
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool KeepCharacterAfterLogOff { get; set; }

        [JsonProperty("CycleGroup1ForwardHotkeys")]
        public List<string> CycleGroup1ForwardHotkeys { get; set; }

        [JsonProperty("CycleGroup1BackwardHotkeys")]
        public List<string> CycleGroup1BackwardHotkeys { get; set; }

        [JsonProperty("CycleGroup1ClientsOrder")]
        public Dictionary<string, int> CycleGroup1ClientsOrder { get; set; }

        [JsonProperty("CycleGroup2ForwardHotkeys")]
        public List<string> CycleGroup2ForwardHotkeys { get; set; }

        [JsonProperty("CycleGroup2BackwardHotkeys")]
        public List<string> CycleGroup2BackwardHotkeys { get; set; }

        [JsonProperty("CycleGroup2ClientsOrder")]
        public Dictionary<string, int> CycleGroup2ClientsOrder { get; set; }

        [JsonProperty("CycleGroup3ForwardHotkeys")]
        public List<string> CycleGroup3ForwardHotkeys { get; set; }

        [JsonProperty("CycleGroup3BackwardHotkeys")]
        public List<string> CycleGroup3BackwardHotkeys { get; set; }

        [JsonProperty("CycleGroup3ClientsOrder")]
        public Dictionary<string, int> CycleGroup3ClientsOrder { get; set; }

        [JsonProperty("CycleGroup4ForwardHotkeys")]
        public List<string> CycleGroup4ForwardHotkeys { get; set; }

        [JsonProperty("CycleGroup4BackwardHotkeys")]
        public List<string> CycleGroup4BackwardHotkeys { get; set; }

        [JsonProperty("CycleGroup4ClientsOrder")]
        public Dictionary<string, int> CycleGroup4ClientsOrder { get; set; }

        [JsonProperty("CycleGroup5ForwardHotkeys")]
        public List<string> CycleGroup5ForwardHotkeys { get; set; }

        [JsonProperty("CycleGroup5BackwardHotkeys")]
        public List<string> CycleGroup5BackwardHotkeys { get; set; }

        [JsonProperty("CycleGroup5ClientsOrder")]
        public Dictionary<string, int> CycleGroup5ClientsOrder { get; set; }

        // New dynamic, named cycle groups. The legacy CycleGroup1..5 properties above are kept
        // for one-time migration of old configs only and are no longer serialized.
        [JsonProperty("CycleGroups")]
        public List<CycleGroupConfiguration> CycleGroups { get; set; }

        public bool ShouldSerializeCycleGroup1ForwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup1BackwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup1ClientsOrder() => false;
        public bool ShouldSerializeCycleGroup2ForwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup2BackwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup2ClientsOrder() => false;
        public bool ShouldSerializeCycleGroup3ForwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup3BackwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup3ClientsOrder() => false;
        public bool ShouldSerializeCycleGroup4ForwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup4BackwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup4ClientsOrder() => false;
        public bool ShouldSerializeCycleGroup5ForwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup5BackwardHotkeys() => false;
        public bool ShouldSerializeCycleGroup5ClientsOrder() => false;

        [JsonProperty("PerClientPreventPreviewColor")]
        public Dictionary<string, Color> PerClientPreventPreviewColor { get; set; }

        [JsonProperty("PerClientActiveClientHighlightColor")]
        public Dictionary<string, Color> PerClientActiveClientHighlightColor { get; set; }
		[JsonProperty("PerClientPreventPreviews")]
		public Dictionary<string, bool> PerClientPreventPreviews { get; set; }
		[JsonProperty("PerClientCoreAffinity")]
		public Dictionary<string, string> PerClientCoreAffinity { get; set; }

		[JsonProperty("PerClientAliases")]
		public Dictionary<string, string> PerClientAliases { get; set; }

		[JsonProperty("PerClientThumbnailSize")]
		public Dictionary<string, Size> PerClientThumbnailSize { get; set; }

        [JsonProperty("PerClientZoomAnchor")]
        public Dictionary<string, ZoomAnchor> PerClientZoomAnchor { get; set; }
        public bool MinimizeToTray { get; set; }
        [JsonProperty("DarkMode")]
        public bool DarkMode { get; set; }
        [JsonProperty("MainWindowLocation")]
        public Point MainWindowLocation { get; set; }
        [JsonProperty("MainWindowMinimized")]
        public bool MainWindowMinimized { get; set; }
        public int ThumbnailRefreshPeriod { get; set; }
        public int ThumbnailResizeTimeoutPeriod { get; set; }

        [JsonProperty("WineCompatibilityMode")]
        public bool EnableWineCompatibilityMode { get; set; }

        [JsonProperty("ThumbnailsOpacity")]
        public double ThumbnailOpacity { get; set; }

        public bool EnableClientLayoutTracking
        {
            get => this._enableClientLayoutTracking;
            set
            {
                if (!value)
                {
                    this.ClientLayout.Clear();
                }

                this._enableClientLayoutTracking = value;
            }
        }

		public bool HideActiveClientThumbnail { get; set; }
		public bool HideLoginClientThumbnail { get; set; }
		public bool MinimizeInactiveClients { get; set; }
		public CaptionBarStyle CaptionOnClientsStyle { get; set; }
		public AnimationStyle WindowsAnimationStyle { get; set; }
		// Set once the user picks an animation style in the GUI; until then the default may switch itself (see below)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool WindowsAnimationStyleChosen { get; set; }
		// Set (not saved) once the refresh-minimized or minimize-all hotkey has been used
		[JsonIgnore]
		public bool BackgroundMinimizeUsed { get; set; }

		// The style EVE-O works with. The default NoAnimationGlobal switches a setting every application shares, many
		// times a second while cycling, and refresh has no handling at all. So while a feature that minimizes or restores
		// clients in the background is in use (minimize inactive clients, the refresh-minimized or minimize-all hotkey)
		// and the user never picked a style, NoAnimationEve is used instead.
		[JsonIgnore]
		public AnimationStyle EffectiveWindowsAnimationStyle =>
			!this.WindowsAnimationStyleChosen && this.WindowsAnimationStyle == AnimationStyle.NoAnimationGlobal
				&& (this.MinimizeInactiveClients || this.BackgroundMinimizeUsed)
				? AnimationStyle.NoAnimationEve
				: this.WindowsAnimationStyle;

		public bool ShowThumbnailsAlwaysOnTop { get; set; }
		public bool UseLazyMinimize { get; set; }
		// With MinimizeInactiveClients: the client the cycle key will most likely switch to next is restored without
		// activation, under the client in front, shortly after each switch (see ThumbnailManager.UpdatePrewarm). Only
		// written to the config file when on
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool UnminimizeNextInCycle { get; set; }
		// How many clients ahead along the most likely cycle key's chain are kept restored (1-3; 1: only the next one; "Clients
		// to prepare ahead" in the main window). Only written when changed. The former UnminimizeNextInCycleAdaptive key, if a
		// profile still has it, is ignored when loaded (no member of that name: Json.NET skips it) and dropped at the next save
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(1)]
		public int UnminimizeNextInCycleDepth { get; set; }
		// Settle time after a switch that had to restore the new client (a miss), in milliseconds (default 100 ms).
		// Total wait before the next prewarm restore is FIRST_FRAME_MS (500 ms) + UnminimizeNextInCycleSettleMs.
		// Only written to the config file when changed from default. PrewarmSettleMs is accepted as an alias when reading.
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(100)]
		public int UnminimizeNextInCycleSettleMs { get; set; }
		[JsonProperty("PrewarmSettleMs", DefaultValueHandling = DefaultValueHandling.Ignore)]
		private int? PrewarmSettleMsAlias
		{
			get => null;
			set
			{
				if (value.HasValue)
				{
					this.UnminimizeNextInCycleSettleMs = value.Value;
				}
			}
		}
		public bool ShouldSerializePrewarmSettleMsAlias() => false;

		// Only written to the config file when changed from the default, so existing profiles stay untouched
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CycleWaitForMouseRelease { get; set; }
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(20)]
		public int CycleMouseReleaseSettleMs { get; set; }
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(60)]
		public int CycleMouseReleaseMaxWaitMs { get; set; }
		// Keep the stacked clients in cycle order (window z-order only, see ThumbnailManager.KeepStackOrder), so a click
		// right after the cycle key lands on the next client even while that client is still busy
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CycleKeepStackOrder { get; set; }

		// Priority boost (see PriorityBooster): the client in front gets CPU Above Normal and, with PriorityBoostFrontGpu, GPU
		// Above Normal while its window is on the primary monitor (off by default: on a second monitor the GPU raise froze a
		// client for seconds); the client the cycle key will switch to next gets CPU Above Normal, and so does every client
		// (window title) in PriorityBoostAlwaysCpu.
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool PriorityBoostEnabled { get; set; }
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool PriorityBoostFrontGpu { get; set; }
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool PriorityBoostNextInCycle { get; set; }
		[JsonProperty]
		public List<string> PriorityBoostAlwaysCpu { get; set; }
		public bool ShouldSerializePriorityBoostAlwaysCpu() => this.PriorityBoostAlwaysCpu != null && this.PriorityBoostAlwaysCpu.Count > 0;
		// EVE-O itself at High, so its hotkeys and switches are never delayed by a busy CPU
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool EveOPriorityHigh { get; set; }

		public bool EnablePerClientThumbnailLayouts
        {
            get => this._enablePerClientThumbnailLayouts;
            set
            {
                if (!value)
                {
                    this.PerClientLayout.Clear();
                }

                this._enablePerClientThumbnailLayouts = value;
            }
        }

		public bool PreventPreviews { get; set; }
		public string DefaultCoreAffinity { get; set; }
		public bool HideThumbnailsOnLostFocus { get; set; }
		public int HideThumbnailsDelay { get; set; }

        public Size ThumbnailSize { get; set; }
        public Size ThumbnailMaximumSize { get; set; }
        public Size ThumbnailMinimumSize { get; set; }

        public bool EnableThumbnailSnap { get; set; }

        [JsonProperty("EnableThumbnailZoom")]
        public bool ThumbnailZoomEnabled { get; set; }
        public int ThumbnailZoomFactor { get; set; }
        public ZoomAnchor ThumbnailZoomAnchor { get; set; }
		public ZoomAnchor OverlayLabelAnchor { get; set; }
		public ZoomAnchor SystemNameLabelAnchor { get; set; }
		public ZoomAnchor CycleGroupIndicatorAnchor { get; set; }
		public ZoomAnchor AgressionAnchor { get; set; }
        public int AgressionSize { get; set; }
		public bool ShowThumbnailOverlays { get; set; }
        public bool ShowThumbnailFrames { get; set; }
        public bool LockThumbnailLocation { get; set; }
        public bool ThumbnailSnapToGrid { get; set; }
        public int ThumbnailSnapToGridSizeX { get; set; }
        public int ThumbnailSnapToGridSizeY { get; set; }

        public bool EnableActiveClientHighlight { get; set; }
		public OutlineStyle ActiveClientHighlightDashStyle { get; set; }
		public Color ActiveClientHighlightColor { get; set; }
		public Color[] AlertColors { get; set; } 
        public int AlertSeconds { get; set; }
		public Color AgressionColor { get; set; }
		public int AgressionSeconds { get; set; }
		public Color PreventPreviewColor { get; set; }
		public Color OverlayLabelColor { get; set; }
		public Color OverlayLabelOutlineColor { get; set; }
		public int OverlayLabelOutlineSize { get; set; }

		public Color SystemNameLabelColor { get; set; }
		public Color SystemNameLabelOutlineColor { get; set; }
		public int SystemNameLabelOutlineSize { get; set; }
		[JsonProperty]
		public Font OverlayLabelFont { get; set; }
		public Font SystemNameLabelFont { get; set; }
		public string IconName { get; set; }

		public int ActiveClientHighlightThickness { get; set; }
		public int AlertThickness { get; set; }

		[JsonProperty("LoginThumbnailLocation")]
		public Point LoginThumbnailLocation { get; set; }
		[JsonProperty("CoreAfffinity")]
		public bool CoreAffinity  { get; set; }
		[JsonProperty]
		private Dictionary<string, Dictionary<string, Point>> PerClientLayout { get; set; }
		[JsonProperty]
		private Dictionary<string, Point> FlatLayout { get; set; }
		[JsonProperty]
		private Dictionary<string, ClientLayout> ClientLayout { get; set; }
		[JsonProperty]
		private Dictionary<string, string> ClientHotkey { get; set; }
		[JsonProperty]
		public List<string> MinimizeAllClientsHotkeys { get; set; }
		[JsonProperty]
		public List<string> RefreshMinimizedClientsHotkeys { get; set; }
		[JsonProperty]
		public List<string> ToggleHideAllPreviewsHotkeys { get; set; }
		[JsonProperty]
		public List<string> ToggleHotkeysHotkeys { get; set; }
		// Hotkeys off while typing in a text box outside EVE (CaretDisable), and while neither a client nor EVE-O is in
		// front (ContextualDisable); see HotkeyHold
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CaretDisable { get; set; }
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool ContextualDisable { get; set; }
		[JsonProperty]
		private Dictionary<string, bool> DisableThumbnail { get; set; }
		[JsonProperty]
		private List<string> PriorityClients { get; set; }
		[JsonProperty]
		private List<string> ExecutablesToPreview { get; set; }

        public Point GetThumbnailLocation(string currentClient, string activeClient, Point defaultLocation)
        {
            Point location;

            // What this code does:
            // If Per-Client layouts are enabled
            //    and client name is known
            //    and there is a separate thumbnails layout for this client
            //    and this layout contains an entry for the current client
            // then return that entry
            // otherwise try to get client layout from the flat all-clients layout
            // If there is no layout too then use the default one
            if (this.EnablePerClientThumbnailLayouts && !string.IsNullOrEmpty(activeClient))
            {
                Dictionary<string, Point> layoutSource;
                if (this.PerClientLayout.TryGetValue(activeClient, out layoutSource) && layoutSource.TryGetValue(currentClient, out location))
                {
                    return location;
                }
            }

            return this.FlatLayout.TryGetValue(currentClient, out location) ? location : defaultLocation;
        }

        public Size GetThumbnailSize(string currentClient, string activeClient, Size defaultSize)
        {
            Size sizeOfThumbnail;
            return this.PerClientThumbnailSize.TryGetValue(currentClient, out sizeOfThumbnail) ? sizeOfThumbnail : defaultSize;
        }
        public ZoomAnchor GetZoomAnchor(string currentClient, ZoomAnchor defaultZoomAnchor)
        {
            ZoomAnchor zoomAnchor;
            return this.PerClientZoomAnchor.TryGetValue(currentClient, out zoomAnchor) ? zoomAnchor : defaultZoomAnchor;
        }

        public void SetThumbnailLocation(string currentClient, string activeClient, Point location)
        {
            Dictionary<string, Point> layoutSource;

            if (this.EnablePerClientThumbnailLayouts)
            {
                if (string.IsNullOrEmpty(activeClient))
                {
                    return;
                }

                if (!this.PerClientLayout.TryGetValue(activeClient, out layoutSource))
                {
                    layoutSource = new Dictionary<string, Point>();
                    this.PerClientLayout[activeClient] = layoutSource;
                }
            }
            else
            {
                layoutSource = this.FlatLayout;
            }

            layoutSource[currentClient] = location;
        }

        public ClientLayout GetClientLayout(string currentClient)
        {
            ClientLayout layout;
            this.ClientLayout.TryGetValue(currentClient, out layout);

            return layout;
        }

        public void SetClientLayout(string currentClient, ClientLayout layout)
        {
            this.ClientLayout[currentClient] = layout;
        }


        public bool IsPriorityClient(string currentClient)
        {
            return this.PriorityClients.Contains(currentClient);
        }
        public bool IsExecutableToPreview(string processName)
        {
            return this.ExecutablesToPreview.Any(s => s.Equals(processName, StringComparison.OrdinalIgnoreCase));
        }

        public bool IsThumbnailDisabled(string currentClient)
        {
            return this.DisableThumbnail.TryGetValue(currentClient, out bool isDisabled) && isDisabled;
        }

        public void ToggleThumbnail(string currentClient, bool isDisabled)
        {
            this.DisableThumbnail[currentClient] = isDisabled;
        }

    }
}