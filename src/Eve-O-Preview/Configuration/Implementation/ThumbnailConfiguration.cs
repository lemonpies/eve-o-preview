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

        public ThumbnailConfiguration()
        {
            this.ConfigVersion = 1;

			this.Language = "en-US";

			this.CycleGroup1ForwardHotkeys = new List<string> { "F14", "Control+F14" };
			this.CycleGroup1BackwardHotkeys = new List<string> { "F13", "Control+F13" };
			this.CycleGroup1ClientsOrder = new Dictionary<string, int>
			{
				{ "EVE - Example DPS Toon 1", 1 },
				{ "EVE - Example DPS Toon 2", 2 },
				{ "EVE - Example DPS Toon 3", 3 }
			};

            this.CycleGroup2ForwardHotkeys = new List<string> { "F16", "Control+F16" };
            this.CycleGroup2BackwardHotkeys = new List<string> { "F15", "Control+F15" };
            this.CycleGroup2ClientsOrder = new Dictionary<string, int>
            {
                { "EVE - Example Logi Toon 1", 1 },
                { "EVE - Example Scout Toon 2", 2 },
                { "EVE - Example Tackle Toon 3", 3 }
            };

            this.CycleGroup3ForwardHotkeys = new List<string> { "" };
            this.CycleGroup3BackwardHotkeys = new List<string> { "" };
            this.CycleGroup3ClientsOrder = new Dictionary<string, int>
            {
                { "EVE - cycle group 3", 1 },
            };
            this.CycleGroup4ForwardHotkeys = new List<string> { "" };
            this.CycleGroup4BackwardHotkeys = new List<string> { "" };
            this.CycleGroup4ClientsOrder = new Dictionary<string, int>
            {
                { "EVE - cycle group 4", 1 },
            };
            this.CycleGroup5ForwardHotkeys = new List<string> { "" };
            this.CycleGroup5BackwardHotkeys = new List<string> { "" };
            this.CycleGroup5ClientsOrder = new Dictionary<string, int>
            {
                { "EVE - cycle group 5", 1 },
            };

			this.PerClientActiveClientHighlightColor = new Dictionary<string, Color>
			{
				{"EVE - Example Toon 1", Color.Red},
				{"EVE - Example Toon 2", Color.Green}
			};
			this.PerClientPreventPreviewColor = new Dictionary<string, Color>
			{
				{"EVE - Example Toon 1", Color.Red},
				{"EVE - Example Toon 2", Color.Green}
			};
			this.PerClientCoreAffinity = new Dictionary<string, string>
			{
				{"EVE - Example Toon 1", "110000000000"},
				{"EVE - Example Toon 2", "001100000000"}
			};
			this.PerClientPreventPreviews = new Dictionary<string, bool>
			{
				{"EVE - Example Toon 1", false},
				{"EVE - Example Toon 2", true}
			};

			this.PerClientAliases = new Dictionary<string, string>
			{
				{"EVE - Example Toon 1", "Main"},
				{"EVE - Example Toon 2", "Alt"}
			};

			this.PerClientThumbnailSize = new Dictionary<string, Size>
			{
				{"EVE - Example Toon 1", new Size(200, 200)},
				{"EVE - Example Toon 2", new Size(200, 200)}
			};

            this.PerClientZoomAnchor = new Dictionary<string, ZoomAnchor>
            {
                {"EVE - Example Toon 1", ZoomAnchor.N },
                {"EVE - Example Toon 2", ZoomAnchor.S}
            };

			this.PerClientLayout = new Dictionary<string, Dictionary<string, Point>>();
			this.FlatLayout = new Dictionary<string, Point>();
			this.ClientLayout = new Dictionary<string, ClientLayout>();
			this.ClientHotkey = new Dictionary<string, string>();
			this.MinimizeAllClientsHotkeys = new List<string> { "Control+F22" };
			this.RefreshMinimizedClientsHotkeys = new List<string> { "Control+F21" };
			this.ToggleHideAllPreviewsHotkeys = new List<string> { "Control+F20" };
			this.ToggleHotkeysHotkeys = new List<string> { "Control+F19" };
			this.CaretDisable = true;
			this.ContextualDisable = true;
			this.DisableThumbnail = new Dictionary<string, bool>();
			this.CycleGroupExclusions = new Dictionary<string, bool>();
			this.ExcludeLoginScreensTogether = false;
			this.KeepCharacterAfterLogOff = true;
			this.PriorityClients = new List<string>();

            this.ExecutablesToPreview = new List<string> { "exefile" };

            this.MinimizeToTray = false;
            this.ThumbnailRefreshPeriod = 500;
            this.ThumbnailResizeTimeoutPeriod = 500;

#if LINUX
			this.EnableWineCompatibilityMode = true;
#else
            this.EnableWineCompatibilityMode = false;
#endif

            this.ThumbnailOpacity = 0.5;

			this.EnableClientLayoutTracking = false;
			this.HideActiveClientThumbnail = false;
			this.HideLoginClientThumbnail = false;
			this.MinimizeInactiveClients = false;
			this.CaptionOnClientsStyle = CaptionBarStyle.DoNothing;
			this.WindowsAnimationStyle = AnimationStyle.NoAnimationGlobal;
			this.ShowThumbnailsAlwaysOnTop = true;
			this.EnablePerClientThumbnailLayouts = false;

            this.UseLazyMinimize = true;
            this.UnminimizeNextInCycle = false;
            this.UnminimizeNextInCycleDepth = 1;
            this.UnminimizeNextInCycleSettleMs = 100;

            this.CycleWaitForMouseRelease = true;
            this.CycleMouseReleaseSettleMs = 20;
            this.CycleMouseReleaseMaxWaitMs = 60;
            this.CycleKeepStackOrder = true;

            this.PriorityBoostEnabled = true;
            this.PriorityBoostFrontGpu = false;
            this.PriorityBoostNextInCycle = true;
            this.PriorityBoostAlwaysCpu = new List<string>();
            this.EveOPriorityHigh = true;

			this.HideThumbnailsOnLostFocus = false;
			this.PreventPreviews = false;
			this.DefaultCoreAffinity = ""; // empty = every logical core (it used to be "11001100": cores 0, 1, 4 and 5 only)
			this.HideThumbnailsDelay = 2; // 2 thumbnails refresh cycles (1.0 sec)

            this.ThumbnailSize = new Size(384, 216);
            this.ThumbnailMinimumSize = new Size(192, 108);
            this.ThumbnailMaximumSize = new Size(960, 540);

            this.EnableThumbnailSnap = true;

            this.ThumbnailZoomEnabled = false;
            this.ThumbnailZoomFactor = 2;
            this.ThumbnailZoomAnchor = ZoomAnchor.NW;
			this.OverlayLabelAnchor = ZoomAnchor.NW;
			this.SystemNameLabelAnchor = ZoomAnchor.NE;
			this.CycleGroupIndicatorAnchor = ZoomAnchor.NW;

            this.ShowThumbnailOverlays = true;
            this.ShowThumbnailFrames = false;
            this.LockThumbnailLocation = false;

            this.ThumbnailSnapToGrid = true;
            this.ThumbnailSnapToGridSizeX = ThumbnailConfiguration.DefaultSnapToGridSizeX;
            this.ThumbnailSnapToGridSizeY = ThumbnailConfiguration.DefaultSnapToGridSizeY;

            this.EnableActiveClientHighlight = false;
            this.ActiveClientHighlightColor = Color.GreenYellow;
            this.ActiveClientHighlightDashStyle = OutlineStyle.DashDotDot;

			this.PreventPreviewColor = Color.Purple;
            this.ActiveClientHighlightThickness = 4;

			this.AlertThickness = 2;

			this.AlertSeconds = 20;

			this.AgressionColor = Color.Red;
			this.AgressionSeconds = 60;
            this.AgressionAnchor = ZoomAnchor.E;
            this.AgressionSize = 20;

			this.OverlayLabelColor = Color.Orange;
			this.OverlayLabelOutlineColor = Color.Black;
			this.OverlayLabelOutlineSize = 1;
			this.OverlayLabelFont = new Font(FontFamily.GenericSansSerif, 10.0F, FontStyle.Bold);

			this.SystemNameLabelColor = Color.Orange;
			this.SystemNameLabelOutlineColor = Color.Black;
			this.SystemNameLabelOutlineSize = 1;
			this.SystemNameLabelFont = new Font(FontFamily.GenericSansSerif, 10.0F, FontStyle.Bold);

			this.IconName = "";

			this.CoreAffinity = false;
			this.LoginThumbnailLocation = new Point(5, 5);
            // Sentinel = "no saved location yet" (off all screens); restored only once set on close.
            this.MainWindowLocation = new Point(-32000, -32000);
		}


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

        // Single shared converter used by all hotkey (de)serialization below.
        private static readonly KeysConverter _hotkeyConverter = new KeysConverter();

        public Keys GetClientHotkey(string currentClient)
        {
            return this.ClientHotkey.TryGetValue(currentClient, out string hotkey)
                ? ParseHotkey(hotkey)
                : Keys.None;
        }

        public void SetClientHotkey(string currentClient, Keys hotkey)
        {
            this.ClientHotkey[currentClient] = HotkeyText.Format(hotkey);
        }

        // Every client with a hotkey of its own, and that key
        public IReadOnlyList<KeyValuePair<string, Keys>> GetClientHotkeys()
        {
            return (this.ClientHotkey ?? new Dictionary<string, string>())
                .Select(entry => new KeyValuePair<string, Keys>(entry.Key, ParseHotkey(entry.Value)))
                .Where(entry => entry.Value != Keys.None)
                .ToList();
        }

        public Keys StringToKey(string hotkey)
        {
            return ParseHotkey(hotkey);
        }

        public string KeyToString(Keys hotkey)
        {
            return HotkeyText.Format(hotkey);
        }

        // Exception-safe + case-tolerant hotkey parsing (issue #15).
        // KeysConverter.ConvertFromInvariantString THROWS on an unknown token (e.g. lowercase
        // "f1" or "a") rather than returning null, so the old "!= null" guard was dead code and
        // the exception bubbled up during startup hotkey registration, crashing the app.
        // This never throws: an unparseable entry is recovered if possible, otherwise ignored.
        // Mouse buttons are hotkey strings like any other ("MButton", "XButton1", "Ctrl+XButton2"),
        // and so is the wheel ("Ctrl+WheelUp", "WheelLeft", see HotkeyText). What can't be a hotkey
        // ("LButton", "RButton") is refused and logged.
        private static Keys ParseHotkey(string hotkey)
        {
            if (!HotkeyText.TryParseWheel(hotkey, ParseHotkeyText, out Keys keys))
            {
                keys = ParseHotkeyText(hotkey);
            }

            string refusal = HotkeyText.RefusalReason(keys);
            if (refusal != null)
            {
                RefuseHotkey(hotkey, refusal);
                return Keys.None;
            }

            return keys;
        }

        private static Keys ParseHotkeyText(string hotkey)
        {
            if (string.IsNullOrWhiteSpace(hotkey))
            {
                return Keys.None;
            }

            // 1) Honor the exact string first (preserves every existing valid config verbatim).
            if (TryConvert(hotkey, out Keys keys))
            {
                return keys;
            }

            // 2) Recover bad casing by canonicalizing each token against the Keys enum ("f1" -> "F1").
            string normalized = NormalizeHotkey(hotkey);
            if ((normalized != null) && TryConvert(normalized, out keys))
            {
                return keys;
            }

            // 3) Give up gracefully instead of throwing.
            return Keys.None;
        }

        // The same entry is parsed again at every hotkey refresh; it is logged once.
        private static readonly HashSet<string> _refusedHotkeys = new HashSet<string>();

        private static void RefuseHotkey(string hotkey, string reason)
        {
            lock (_refusedHotkeys)
            {
                if (!_refusedHotkeys.Add(hotkey))
                {
                    return;
                }
            }

            MouseHotkeyHook.Note("refused", "profile hotkey '" + hotkey + "' ignored: " + reason);
        }

        private static bool TryConvert(string hotkey, out Keys keys)
        {
            try
            {
                object raw = _hotkeyConverter.ConvertFromInvariantString(hotkey);
                keys = raw != null ? (Keys)raw : Keys.None;
                return raw != null;
            }
            catch (Exception)
            {
                keys = Keys.None;
                return false;
            }
        }

        private static string NormalizeHotkey(string hotkey)
        {
            string[] parts = hotkey.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0)
                {
                    return null;
                }

                // Canonicalize via the enum where possible; leave modifier words (Ctrl/Alt/Shift)
                // untouched for KeysConverter to interpret.
                parts[i] = Enum.TryParse(token, ignoreCase: true, out Keys k) && Enum.IsDefined(typeof(Keys), k)
                    ? k.ToString()
                    : token;
            }

            return string.Join("+", parts);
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

        /// <summary>
        /// Applies restrictions to different parameters of the config
        /// </summary>
        public void ApplyRestrictions()
        {
            this.MigrateCycleGroupsIfNeeded();
            this.ReplaceNullCollections();
            this.LoginScreenCharacters.RemoveAll(string.IsNullOrWhiteSpace);
#if LINUX
			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, 10, 1000);
#else
			this.ThumbnailRefreshPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailRefreshPeriod, 100, 2000);
#endif
            this.ThumbnailResizeTimeoutPeriod = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailResizeTimeoutPeriod, 200, 5000);
            this.CycleMouseReleaseSettleMs = ThumbnailConfiguration.ApplyRestrictions(this.CycleMouseReleaseSettleMs, 0, 250);
            this.CycleMouseReleaseMaxWaitMs = ThumbnailConfiguration.ApplyRestrictions(this.CycleMouseReleaseMaxWaitMs, 0, 3000);
            this.UnminimizeNextInCycleDepth = ThumbnailConfiguration.ApplyRestrictions(this.UnminimizeNextInCycleDepth, 1, 3);
            this.UnminimizeNextInCycleSettleMs = ThumbnailConfiguration.ApplyRestrictions(this.UnminimizeNextInCycleSettleMs, 0, 2000);
            this.ThumbnailSize = new Size(ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailSize.Width, this.ThumbnailMinimumSize.Width, this.ThumbnailMaximumSize.Width),
                ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailSize.Height, this.ThumbnailMinimumSize.Height, this.ThumbnailMaximumSize.Height));
            this.ThumbnailOpacity = ThumbnailConfiguration.ApplyRestrictions((int)Math.Round(this.ThumbnailOpacity * 100.00), 20, 100) / 100.00;
            this.ThumbnailZoomFactor = ThumbnailConfiguration.ApplyRestrictions(this.ThumbnailZoomFactor, 2, 10);
			this.OverlayLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.OverlayLabelOutlineSize, 0, 10);
			this.SystemNameLabelOutlineSize = ThumbnailConfiguration.ApplyRestrictions(this.SystemNameLabelOutlineSize, 0, 10);
			this.ActiveClientHighlightThickness = ThumbnailConfiguration.ApplyRestrictions(this.ActiveClientHighlightThickness, 1, 6);

			// A grid cell of 0 (or less) would snap a dropped thumbnail to x or y 0: it takes the default
			if (this.ThumbnailSnapToGridSizeX < 1)
			{
				this.ThumbnailSnapToGridSizeX = ThumbnailConfiguration.DefaultSnapToGridSizeX;
			}
			if (this.ThumbnailSnapToGridSizeY < 1)
			{
				this.ThumbnailSnapToGridSizeY = ThumbnailConfiguration.DefaultSnapToGridSizeY;
			}
			this.ThumbnailSnapToGridSizeX = Math.Min(this.ThumbnailSnapToGridSizeX, ThumbnailConfiguration.MaximumSnapToGridSize);
			this.ThumbnailSnapToGridSizeY = Math.Min(this.ThumbnailSnapToGridSizeY, ThumbnailConfiguration.MaximumSnapToGridSize);

			// A number an enum doesn't define (a hand-edited profile) would make the settings window throw when it shows it
			this.CaptionOnClientsStyle = ThumbnailConfiguration.DefinedOr(this.CaptionOnClientsStyle, CaptionBarStyle.DoNothing);
			if (!Enum.IsDefined(typeof(AnimationStyle), this.WindowsAnimationStyle))
			{
				// Not a style the user picked: the profile behaves as an untouched one (the constructor's style, not chosen)
				this.WindowsAnimationStyle = AnimationStyle.NoAnimationGlobal;
				this.WindowsAnimationStyleChosen = false;
			}
			this.ActiveClientHighlightDashStyle = ThumbnailConfiguration.DefinedOr(this.ActiveClientHighlightDashStyle, OutlineStyle.DashDotDot);
			this.ThumbnailZoomAnchor = ThumbnailConfiguration.DefinedOr(this.ThumbnailZoomAnchor, ZoomAnchor.NW);
			this.OverlayLabelAnchor = ThumbnailConfiguration.DefinedOr(this.OverlayLabelAnchor, ZoomAnchor.NW);
			this.SystemNameLabelAnchor = ThumbnailConfiguration.DefinedOr(this.SystemNameLabelAnchor, ZoomAnchor.NE);
			this.CycleGroupIndicatorAnchor = ThumbnailConfiguration.DefinedOr(this.CycleGroupIndicatorAnchor, ZoomAnchor.NW);
			this.AgressionAnchor = ThumbnailConfiguration.DefinedOr(this.AgressionAnchor, ZoomAnchor.E);

			if (this.AlertColors == null || this.AlertColors.Length != 10)
			{
				this.AlertColors = new Color[10];

				this.AlertColors[PipeAlertClient.AlertTypeIntel] = Color.Gold;
				this.AlertColors[PipeAlertClient.AlertTypeKill] = Color.Red;
				this.AlertColors[PipeAlertClient.AlertTypeDecloak] = Color.DeepSkyBlue;
				this.AlertColors[PipeAlertClient.AlertTypeFaction] = Color.MediumOrchid;
				this.AlertColors[PipeAlertClient.AlertTypeMiningOver] = Color.LimeGreen;
			}
		}

		// Converts the legacy fixed CycleGroup1..5 properties into the dynamic CycleGroups list
		// the first time an old config (ConfigVersion < 2) is loaded.
		private void MigrateCycleGroupsIfNeeded()
        {
            if (this.CycleGroups == null)
            {
                this.CycleGroups = new List<CycleGroupConfiguration>();
            }

            if (this.ConfigVersion >= 2)
            {
                return;
            }

            this.CycleGroups = new List<CycleGroupConfiguration>();
            this.AddLegacyCycleGroup("Group 1", this.CycleGroup1ForwardHotkeys, this.CycleGroup1BackwardHotkeys, this.CycleGroup1ClientsOrder);
            this.AddLegacyCycleGroup("Group 2", this.CycleGroup2ForwardHotkeys, this.CycleGroup2BackwardHotkeys, this.CycleGroup2ClientsOrder);
            this.AddLegacyCycleGroup("Group 3", this.CycleGroup3ForwardHotkeys, this.CycleGroup3BackwardHotkeys, this.CycleGroup3ClientsOrder);
            this.AddLegacyCycleGroup("Group 4", this.CycleGroup4ForwardHotkeys, this.CycleGroup4BackwardHotkeys, this.CycleGroup4ClientsOrder);
            this.AddLegacyCycleGroup("Group 5", this.CycleGroup5ForwardHotkeys, this.CycleGroup5BackwardHotkeys, this.CycleGroup5ClientsOrder);

            this.ConfigVersion = 2;
        }

        private void AddLegacyCycleGroup(string name, List<string> forward, List<string> backward, Dictionary<string, int> order)
        {
            this.CycleGroups.Add(new CycleGroupConfiguration
            {
                Name = name,
                ForwardHotkeys = CleanHotkeyList(forward),
                BackwardHotkeys = CleanHotkeyList(backward),
                ClientsOrder = (order != null) ? new Dictionary<string, int>(order) : new Dictionary<string, int>()
            });
        }

        private static List<string> CleanHotkeyList(List<string> source)
        {
            // Drop the empty placeholder entries the legacy defaults used.
            return (source == null)
                ? new List<string>()
                : source.Where(hotkey => !string.IsNullOrWhiteSpace(hotkey)).ToList();
        }

		public IList<string> GetAllKnownClients()
		{
			// Prefer FlatLayout keys as the source of known clients
			return this.FlatLayout?.Keys?.ToList() ?? new List<string>();
		}

		// A list or dictionary a hand-edited profile holds as null ("ExecutablesToPreview": null) takes its constructor default:
		// null loads without an error, then fails at every use. Properties that are null by default (AlertColors, which
		// ApplyRestrictions builds) stay null here
		private void ReplaceNullCollections()
		{
			ThumbnailConfiguration defaults = null;
			foreach (PropertyInfo property in typeof(ThumbnailConfiguration).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (property.GetIndexParameters().Length > 0 || property.GetMethod == null || property.GetSetMethod(true) == null
					|| property.PropertyType == typeof(string) || property.PropertyType.IsValueType
					|| !typeof(System.Collections.IEnumerable).IsAssignableFrom(property.PropertyType)
					|| property.GetCustomAttribute<JsonIgnoreAttribute>() != null
					|| property.GetValue(this) != null)
				{
					continue;
				}

				defaults ??= new ThumbnailConfiguration();
				property.SetValue(this, property.GetValue(defaults));
			}
		}

		private static T DefinedOr<T>(T value, T fallback) where T : struct, Enum
		{
			return Enum.IsDefined(typeof(T), value) ? value : fallback;
		}

		private static int ApplyRestrictions(int value, int minimum, int maximum)
        {
            if (value <= minimum)
            {
                return minimum;
            }

            if (value >= maximum)
            {
                return maximum;
            }

            return value;
        }
    }
}