using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ThumbnailConfiguration
	{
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
	}
}
