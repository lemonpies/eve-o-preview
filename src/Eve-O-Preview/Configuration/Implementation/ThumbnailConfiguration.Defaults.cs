using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;

namespace EveOPreview.Configuration.Implementation
{
	sealed partial class ThumbnailConfiguration
	{
		public ThumbnailConfiguration()
		{
			this.ConfigVersion = 2;

			this.Language = "en-US";

			this.CycleGroups = new List<CycleGroupConfiguration>();

			this.CycleGroup1ForwardHotkeys = new List<string> { "F14", "Control+F14" };
			this.CycleGroup1BackwardHotkeys = new List<string> { "F13", "Control+F13" };
			this.CycleGroup1ClientsOrder = new Dictionary<string, int>();

			this.CycleGroup2ForwardHotkeys = new List<string> { "F16", "Control+F16" };
			this.CycleGroup2BackwardHotkeys = new List<string> { "F15", "Control+F15" };
			this.CycleGroup2ClientsOrder = new Dictionary<string, int>();

			this.CycleGroup3ForwardHotkeys = new List<string> { "" };
			this.CycleGroup3BackwardHotkeys = new List<string> { "" };
			this.CycleGroup3ClientsOrder = new Dictionary<string, int>();
			this.CycleGroup4ForwardHotkeys = new List<string> { "" };
			this.CycleGroup4BackwardHotkeys = new List<string> { "" };
			this.CycleGroup4ClientsOrder = new Dictionary<string, int>();
			this.CycleGroup5ForwardHotkeys = new List<string> { "" };
			this.CycleGroup5BackwardHotkeys = new List<string> { "" };
			this.CycleGroup5ClientsOrder = new Dictionary<string, int>();

			this.PerClientActiveClientHighlightColor = new Dictionary<string, Color>();
			this.PerClientPreventPreviewColor = new Dictionary<string, Color>();
			this.PerClientPreventPreviewImage = new Dictionary<string, string>();
			this.PerClientCoreAffinity = new Dictionary<string, string>();
			this.PerClientPreventPreviews = new Dictionary<string, bool>();
			this.PerClientHideName = new Dictionary<string, bool>();
			this.PerClientLabels = new Dictionary<string, string>();
			this.PerClientThumbnailSize = new Dictionary<string, Size>();
			this.PerClientZoomAnchor = new Dictionary<string, ZoomAnchor>();

			this.PerClientLayout = new Dictionary<string, Dictionary<string, Point>>();
			this.FlatLayout = new Dictionary<string, Point>();
			this.ClientLayout = new Dictionary<string, ClientLayout>();
			this.ClientHotkey = new Dictionary<string, string>();
			// The four window hotkeys start with no key
			this.MinimizeAllClientsHotkeys = new List<string>();
			this.RefreshMinimizedClientsHotkeys = new List<string>();
			this.ToggleHideAllPreviewsHotkeys = new List<string>();
			this.ToggleHotkeysHotkeys = new List<string>();
			this.CaretDisable = false;
			this.ContextualDisable = false;
			this.SwitchKeysWithHeldModifiers = false;
			this.DisableThumbnail = new Dictionary<string, bool>();
			this.CycleGroupExclusions = new Dictionary<string, bool>();
			this.PerClientRefusedMarkers = new Dictionary<string, List<string>>();
			this.PerClientHideSystemName = new Dictionary<string, bool>();
			this.PerClientNoLoginSupport = new Dictionary<string, bool>();
			this.PerClientOpacity = new Dictionary<string, int>();
			this.PerClientZoomFactor = new Dictionary<string, int>();
			this.PerClientHideLabel = new Dictionary<string, bool>();
			this.PerClientHideHighlight = new Dictionary<string, bool>();
			this.PerClientHideDamageMeter = new Dictionary<string, bool>();
			this.PerClientHideWormholeClass = new Dictionary<string, bool>();
			this.PerClientRefusedBleeds = new Dictionary<string, List<string>>();
			this.ExcludeLoginScreensTogether = false;
			this.KeepCharacterAfterLogOff = true;
			this.PriorityClients = new List<string>();

			this.ExecutablesToPreview = new List<string> { "exefile" };

			this.MinimizeToTray = false;
			this.StartMinimized = false;
			this.MinimizeInsteadOfClosing = false;
			this.ThumbnailRefreshPeriod = ThumbnailLimits.RefreshPeriodDefault;
			this.ThumbnailResizeTimeoutPeriod = ThumbnailLimits.ResizeTimeoutPeriodDefault;

			this.EnableWineCompatibilityMode = ThumbnailConfiguration.WineCompatibilityModeDefault;

			this.ThumbnailOpacity = 0.5;

			this.EnableClientLayoutTracking = false;
			this.HideActiveClientThumbnail = false;
			this.HideLoginClientThumbnail = false;
			this.MinimizeInactiveClients = false;
			this.CaptionOnClientsStyle = CaptionBarStyle.DoNothing;
			this.WindowsAnimationStyle = AnimationStyle.OriginalAnimation;
			this.ShowThumbnailsAlwaysOnTop = true;
			this.EnablePerClientThumbnailLayouts = false;

			this.UseLazyMinimize = true;
			this.UnminimizeNextInCycle = false;

			this.CycleKeepStackOrder = true;

			this.PriorityBoostEnabled = false;
			this.PriorityBoostNextInCycle = false;
			this.EveOPriorityHigh = false;

			this.HideThumbnailsOnLostFocus = false;
			this.PreventPreviews = false;

			this.ThumbnailSize = new Size(384, 216);
			this.LockThumbnailSizeRatio = false;
			this.ThumbnailSizeMonitor = "";

			this.EnableThumbnailSnap = true;

			this.ThumbnailZoomEnabled = false;
			this.ThumbnailZoomFactor = ThumbnailLimits.ZoomFactorDefault;
			this.ThumbnailZoomAnchor = ThumbnailLimits.ThumbnailZoomAnchorDefault;
			this.OverlayLabelAnchor = ThumbnailLimits.OverlayLabelAnchorDefault;
			this.OverlayLabelPlace = ThumbnailLimits.OverlayLabelPlaceDefault;
			this.SystemNameLabelAnchor = ThumbnailLimits.SystemNameLabelAnchorDefault;
			this.ClientLabelAnchor = ThumbnailLimits.ClientLabelAnchorDefault;
			this.CycleGroupIndicatorEnabled = true;

			this.ShowThumbnailOverlays = true;
			this.LockThumbnailLocation = false;

			this.ThumbnailSnapToGrid = false;

			this.EnableActiveClientHighlight = true;
			this.ActiveClientHighlightColor = Color.GreenYellow;
			this.ActiveClientHighlightDashStyle = ThumbnailLimits.ActiveClientHighlightDashStyleDefault;

			this.PreventPreviewColor = Color.Purple;
			this.PreventPreviewImage = string.Empty;
			this.ActiveClientHighlightThickness = 4;

			this.OverlayLabelColor = Color.Orange;
			this.OverlayLabelOutlineColor = Color.Black;
			this.OverlayLabelOutlineSize = 1;

			this.SystemNameLabelColor = Color.Orange;
			this.SystemNameLabelOutlineColor = Color.Black;
			this.SystemNameLabelOutlineSize = 1;

			// Off, and the character name's look, so a player who switches it on sees what the label looked like before it had its own.
			// The switch, the colours and the font are left unset: their properties answer the defaults (off, Orange, Black, the default
			// font), and an unset one is not written to the profile
			this.ClientLabelOutlineSize = 1;

			this.GameLogEnabled = true;
			this.GameLogSystemName = true;
			this.GameLogDisconnected = true;
			this.GameLogDecloak = true;
			this.GameLogAutopilotArrived = true;
			this.GameLogOutOfAmmo = true;
			this.GameLogInvites = true;
			this.GameLogAggression = false;
			this.GameLogUnderFire = true;
			this.GameLogBountyTicks = false;
			this.GameLogIskCounter = false;
			this.GameLogRattingIdle = false;
			this.GameLogDamageMeterEnabled = false;
			this.GameLogDamagePlace = null;
			this.GameLogDamageIncomingColor = null;
			this.GameLogDamageOutgoingColor = null;
			// The font is left unset, as the custom label's is: its property answers the default font
			this.GameLogWormholeClass = false;
			this.WormholeClassPlace = ThumbnailLimits.WormholeClassPlaceDefault;
			this.GameLogIconAnchor = ThumbnailLimits.GameLogIconAnchorDefault;
			this.GameLogIconPlace = ThumbnailLimits.GameLogIconPlaceDefault;
			this.GameLogIconSizePercent = ThumbnailLimits.GameLogIconSizePercentDefault;
			this.GameLogLimitSimultaneousSymbols = true;
			this.GameLogMaxSimultaneousSymbols = ThumbnailLimits.GameLogMaxSymbolsDefault;
			this.GameLogFolder = "";
			this.GameLogWarpScramble = true;
			this.GameLogWarpDisruption = true;
			this.GameLogDidntWarp = true;
			this.GameLogEnergyOnYou = true;
			this.GameLogNosferatuOnYou = true;
			// The glow pulses (the design rule of 2026-11-27)
			this.GameLogStatusBleedPulse = true;
			this.GameLogDecloakEffect = false;
			// The Status markers tab's new boxes: a Bleed box ticked where the status bled before, every other unticked; the symbol pulses
			// in the Dummy preview; the bleeds' reach and strength the look they had before; the drawn order and colours (null, each status's own)
			foreach (StatusMarkerRow row in StatusMarkerRows.All)
			{
				row.SetSymbolColor(this, row.Drawn);
				row.SetBleedColor(this, null);
			}

			this.GameLogWarpScrambleBleed = true;
			this.GameLogWarpDisruptionBleed = true;
			this.GameLogDidntWarpBleed = true;
			this.GameLogNeutralizerBleed = true;
			this.GameLogNosferatuBleed = true;
			this.GameLogDisconnectedBleed = false;
			this.GameLogAggressionBleed = false;
			this.GameLogOutOfAmmoBleed = false;
			this.GameLogAutopilotArrivedBleed = false;
			this.GameLogInvitesBleed = false;
			this.GameLogBountyTicksBleed = false;
			this.GameLogIskCounterBleed = false;
			this.GameLogRattingIdleBleed = false;
			// The three statuses: the ECM jam's Symbol and Bleed boxes ticked, the fleet moves' Symbol box ticked
			this.GameLogEcmJammed = true;
			this.GameLogEcmJammedBleed = true;
			this.GameLogFleetWarp = true;
			this.GameLogFleetWarpBleed = false;
			this.GameLogFleetRegroup = true;
			this.GameLogFleetRegroupBleed = false;
			this.GameLogUnderFireSymbol = false;
			this.GameLogStatusSymbolPulse = true;
			this.GameLogBleedReach = ThumbnailLimits.BleedReachDefault;
			this.GameLogBleedStrength = ThumbnailLimits.BleedStrengthDefault;
			this.GameLogStatusOrder = null;
			// Off until the player turns it on, and never placed: IntelButtonPlacement.Unplaced
			this.IntelButtonEnabled = false;
			this.IntelButtonLocation = new Point(-32000, -32000);
			// Drawn whenever it is on, and no paste hotkey
			this.IntelButtonHidden = false;
			this.IntelClipboardHotkey = "";
			// The same for the Dotlan button, which opens the system's own page until the player picks another
			this.DotlanButtonEnabled = false;
			this.DotlanButtonHidden = false;
			this.DotlanButtonPage = DotlanPage.System;
			this.DotlanButtonLocation = new Point(-32000, -32000);
			// Neither of its two actions has a key
			this.DotlanSystemHotkey = "";
			this.DotlanClipboardHotkey = "";
			// The intel button at its own 22 logical pixels; the Dotlan button's size is set nowhere here: unset, it is the intel button's
			this.IntelButtonScalePercent = ThumbnailLimits.IntelButtonScalePercentDefault;
			// Both buttons drawn only while an EVE client or EVE-O has the focus
			this.IntelButtonsOnlyWhenFocused = true;

			this.IconName = "";

			this.LoginThumbnailLocation = new Point(5, 5);
			// Sentinel = "no saved location yet" (off all screens); restored only once set on close.
			this.MainWindowLocation = new Point(-32000, -32000);
			this.MainWindowSize = new Size(0, 0);
		}
	}
}
