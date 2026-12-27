using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// A profile file's keys follow the settings window's pages: each written key's Order is its page's number * 1000 + its place on
	// the page (01 General 1001, 02 Previews 2001, ... 07 Setup 7001), the keys EVE-O writes itself, which no page shows, from 9001, and
	// the two version stamps before all of them. A file's key order changes nothing on load
	sealed partial class ThumbnailConfiguration : IThumbnailConfiguration
	{
		#region Private fields
		private bool _enablePerClientThumbnailLayouts;
		private bool _enableClientLayoutTracking;

		#endregion



		// The version of EVE-O that last edited the profile (AppVersionStamp). A save always writes the running version; a load takes
		// nothing from the file (the setter does nothing), so the live configuration never holds another version's stamp. The file's
		// own stamp is read from its text when a first start looks for a config of 9.x.x.x or newer. ConfigVersion below stays the
		// schema number
		private bool _cycleGroupSetupOffered;

		// Set once cycle group setup was offered on the Characters page or non-empty groups exist
		[JsonProperty("CycleGroupSetupOffered", Order = 9011, DefaultValueHandling = DefaultValueHandling.Ignore)]
		[System.ComponentModel.DefaultValue(false)]
		public bool CycleGroupSetupOffered
		{
			get => this._cycleGroupSetupOffered || (this.CycleGroups != null && this.CycleGroups.Count > 0);
			set => this._cycleGroupSetupOffered = value;
		}

		// The version of EVE-O that created the profile file. Read from the file and written back as it was; null for a file
		// that predates the key, which stays without it (ConfigurationStorage.ParseProfile clears it before it reads a file). A
		// configuration made new, not read, is created by the running version
		[JsonProperty(AppVersionStamp.CreatedByKeyName, Order = AppVersionStamp.CreatedByOrder, NullValueHandling = NullValueHandling.Ignore)]
		public string CreatedByVersion { get; set; } = AppVersionStamp.Current;

		[JsonProperty(AppVersionStamp.KeyName, Order = AppVersionStamp.KeyOrder)]
		public string AppVersion
		{
			get => AppVersionStamp.Current;
			set { }
		}

		[JsonProperty("ConfigVersion", Order = 9001)]
		public int ConfigVersion { get; set; }

		[JsonProperty("Language", Order = 7001)]
		public string Language { get; set; }

		[JsonProperty("CycleGroupExclusions", Order = 9010)]
		public Dictionary<string, bool> CycleGroupExclusions
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializeCycleGroupExclusions()
		{
			return this.CycleGroupExclusions.Count > 0;
		}

		// A character's own refusals, over the profile's game log boxes. Each is empty by default, written only when a character
		// has an entry, and means the character follows the profile. One way only: an entry switches off what the profile has on,
		// and nothing here switches on what the profile has off The markers the character does not show: names of GameLogFeature
		// members (Disconnected, WarpScramble, ...), one per box
		[JsonProperty("PerClientRefusedMarkers", Order = 3019)]
		public Dictionary<string, List<string>> PerClientRefusedMarkers
		{
			get => field ??= new Dictionary<string, List<string>>();
			set => field = value ?? new Dictionary<string, List<string>>();
		}

		public bool ShouldSerializePerClientRefusedMarkers()
		{
			return this.PerClientRefusedMarkers.Count > 0;
		}

		// The character's preview leaves out the system name (a title maps to true, as PerClientHideName does for the character's name)
		[JsonProperty("PerClientHideSystemName", Order = 3016)]
		public Dictionary<string, bool> PerClientHideSystemName
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientHideSystemName()
		{
			return this.PerClientHideSystemName.Count > 0;
		}

		// The character is left out of login screen support: it is not kept after a log-off and its login screen is not told apart
		[JsonProperty("PerClientNoLoginSupport", Order = 3005)]
		public Dictionary<string, bool> PerClientNoLoginSupport
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientNoLoginSupport()
		{
			return this.PerClientNoLoginSupport.Count > 0;
		}

		[JsonProperty(Order = 1014, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool ExcludeLoginScreensTogether { get; set; }

		// A client that logs off to character selection keeps its character (its place in cycle groups, own hotkey,
		// priority, affinity, preview place and colours, name and label) until another character logs in on it or it closes, and its
		// preview reads "EVE (Name)" (client-identity design, question 2; see WindowIdentity.ResolveEve). On by default;
		// only written to the profile when off. General tab
		[JsonProperty(Order = 1016, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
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
		[JsonProperty("CycleGroups", Order = 4001)]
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

		// The custom row order of the Characters page: titles of known characters in order. Empty = default order
		[JsonProperty("CharacterOrder", Order = 9009)]
		public List<string> CharacterOrder { get; set; } = new List<string>();
		public bool ShouldSerializeCharacterOrder() => (this.CharacterOrder != null) && (this.CharacterOrder.Count > 0);

		[JsonProperty("PerClientPreventPreviewColor", Order = 3007)]
		public Dictionary<string, Color> PerClientPreventPreviewColor { get; set; }

		// A character's own overwrite image, in place of PreventPreviewImage: a file, or the empty text for the colour with no
		// image. Written only when a character has one, so a profile without images keeps the keys it had before
		[JsonProperty("PerClientPreventPreviewImage", Order = 3008)]
		public Dictionary<string, string> PerClientPreventPreviewImage { get; set; }
		public bool ShouldSerializePerClientPreventPreviewImage() => (this.PerClientPreventPreviewImage != null) && (this.PerClientPreventPreviewImage.Count > 0);

		[JsonProperty("PerClientActiveClientHighlightColor", Order = 3013)]
		public Dictionary<string, Color> PerClientActiveClientHighlightColor { get; set; }
		[JsonProperty("PerClientPreventPreviews", Order = 3006)]
		public Dictionary<string, bool> PerClientPreventPreviews { get; set; }
		[JsonProperty("PerClientCoreAffinity", Order = 3014)]
		public Dictionary<string, string> PerClientCoreAffinity { get; set; }

		// Characters whose name the preview does not show (Show name off): a title maps to true. Empty by default = every name
		// is shown
		[JsonProperty("PerClientHideName", Order = 3015)]
		public Dictionary<string, bool> PerClientHideName { get; set; }

		// A label per character (a role: "Scout"), drawn on the preview at ClientLabelAnchor only when set
		[JsonProperty("PerClientLabels", Order = 3001)]
		public Dictionary<string, string> PerClientLabels { get; set; }

		// The old Alias column (PerClientAliases): read from a profile that still has it and never written (it has no getter).
		// ApplyRestrictions turns each alias into that character's label with its name hidden, so the preview reads as it
		// did; it is held until then because the file may list it before or after the new keys
		private Dictionary<string, string> _legacyAliases;

#pragma warning disable IDE0051 // Kept on purpose: Json.NET sets it by reflection (its JsonProperty), nothing in the code does
		[JsonProperty("PerClientAliases")]
		private Dictionary<string, string> LegacyPerClientAliases
		{
			set => this._legacyAliases = (value == null) ? null : new Dictionary<string, string>(value);
		}
#pragma warning restore IDE0051

		[JsonProperty("PerClientThumbnailSize", Order = 3009)]
		public Dictionary<string, Size> PerClientThumbnailSize { get; set; }

		[JsonProperty("PerClientZoomAnchor", Order = 3012)]
		public Dictionary<string, ZoomAnchor> PerClientZoomAnchor { get; set; }
		[JsonProperty(Order = 7002)]
		public bool MinimizeToTray { get; set; }
		// Written only when ticked: a profile without the keys starts with the window open and ends with it closed, whatever MinimizeToTray says
		[JsonProperty(Order = 7005, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool StartMinimized { get; set; }
		[JsonProperty(Order = 7006, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool MinimizeInsteadOfClosing { get; set; }
		[JsonProperty("MainWindowLocation", Order = 9002)]
		public Point MainWindowLocation { get; set; }
		[JsonProperty("MainWindowSize", Order = 9003)]
		public Size MainWindowSize { get; set; }
		[JsonProperty("MainWindowMinimized", Order = 9004)]
		public bool MainWindowMinimized { get; set; }
		[JsonProperty(Order = 2019)]
		public int ThumbnailRefreshPeriod { get; set; }
		[JsonProperty(Order = 2020)]
		public int ThumbnailResizeTimeoutPeriod { get; set; }

		// Wine compatibility mode is on by default in the Linux build only. A profile holds the key only when it differs from
		// this build's default, so a profile saved by one build takes the other build's own default
#if LINUX
		private const bool WineCompatibilityModeDefault = true;
#else
		private const bool WineCompatibilityModeDefault = false;
#endif

		[JsonProperty("WineCompatibilityMode", Order = 2021)]
		public bool EnableWineCompatibilityMode { get; set; }
		public bool ShouldSerializeEnableWineCompatibilityMode() => this.EnableWineCompatibilityMode != ThumbnailConfiguration.WineCompatibilityModeDefault;

		[JsonProperty("ThumbnailsOpacity", Order = 2003)]
		public double ThumbnailOpacity { get; set; }

		[JsonProperty(Order = 2012)]
		public bool EnableClientLayoutTracking
		{
			get => this._enableClientLayoutTracking;
			set => this._enableClientLayoutTracking = value;
		}

		[JsonProperty(Order = 2009)]
		public bool HideActiveClientThumbnail { get; set; }
		[JsonProperty(Order = 1015)]
		public bool HideLoginClientThumbnail { get; set; }
		[JsonProperty(Order = 1002)]
		public bool MinimizeInactiveClients { get; set; }
		[JsonProperty(Order = 7003)]
		public CaptionBarStyle CaptionOnClientsStyle { get; set; }
		[JsonProperty(Order = 7004)]
		public AnimationStyle WindowsAnimationStyle { get; set; }
		// Set once the user picks an animation style in the GUI; until then NoAnimationGlobal may switch itself (see below)
		[JsonProperty(Order = 9014, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool WindowsAnimationStyleChosen { get; set; }
		// Set (not saved) once the refresh-minimized or minimize-all hotkey has been used
		[JsonIgnore]
		public bool BackgroundMinimizeUsed { get; set; }

		// The style EVE-O works with. NoAnimationGlobal, the default of an EVE-O earlier (a loaded profile holds NoAnimationEve in its
		// place, LoadedAnimationStyle), switches a setting every application shares, many times a second while cycling, and refresh has
		// no handling at all. So while a feature that minimizes or restores clients in the background is in use (minimize inactive
		// clients, the refresh-minimized or minimize-all hotkey) and the user never picked a style, NoAnimationEve is used instead.
		[JsonIgnore]
		public AnimationStyle EffectiveWindowsAnimationStyle =>
			!this.WindowsAnimationStyleChosen && this.WindowsAnimationStyle == AnimationStyle.NoAnimationGlobal
				&& (this.MinimizeInactiveClients || this.BackgroundMinimizeUsed)
				? AnimationStyle.NoAnimationEve
				: this.WindowsAnimationStyle;

		[JsonProperty(Order = 2008)]
		public bool ShowThumbnailsAlwaysOnTop { get; set; }
		[JsonProperty(Order = 1004)]
		public bool UseLazyMinimize { get; set; }
		// With MinimizeInactiveClients: the client the cycle key will most likely switch to next is restored without
		// activation, under the client in front, shortly after each switch (see ThumbnailManager.UpdatePrewarm). Only
		// written to the config file when on
		[JsonProperty(Order = 1003, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool UnminimizeNextInCycle { get; set; }

		// Keep the stacked clients in cycle order (window z-order only, see ThumbnailManager.KeepStackOrder), so a click
		// right after the cycle key lands on the next client even while that client is still busy
		[JsonProperty(Order = 1001, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CycleKeepStackOrder { get; set; }

		// Priority boost (see PriorityBooster): the client in front and the client the cycle key will switch to next get CPU
		// Above Normal. Off by default, as EveOPriorityHigh is
		[JsonProperty(Order = 1005, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool PriorityBoostEnabled { get; set; }
		[JsonProperty(Order = 1006, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool PriorityBoostNextInCycle { get; set; }
		// EVE-O itself at High, so its hotkeys and switches are never delayed by a busy CPU
		[JsonProperty(Order = 1007, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool EveOPriorityHigh { get; set; }

		[JsonProperty(Order = 2011)]
		public bool EnablePerClientThumbnailLayouts
		{
			get => this._enablePerClientThumbnailLayouts;
			set => this._enablePerClientThumbnailLayouts = value;
		}

		[JsonProperty(Order = 2004)]
		public bool PreventPreviews { get; set; }
		[JsonProperty(Order = 2010)]
		public bool HideThumbnailsOnLostFocus { get; set; }

		[JsonProperty(Order = 2001)]
		public Size ThumbnailSize { get; set; }
		[JsonProperty(Order = 2002)]
		public bool LockThumbnailSizeRatio { get; set; }
		// The device name of the monitor the size was chosen for ("Like DISPLAY2"), empty when none was: a profile of an older version
		// has no such key and reads as empty. The editor shows the main monitor's size for a name no monitor has now, and keeps the name
		// Left out of the file while empty, so a profile that never chose a monitor is written as before
		[JsonProperty(Order = 9005, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string ThumbnailSizeMonitor { get; set; }
		// The fixed size limits of a preview (ThumbnailLimits), no profile key: an older profile's ThumbnailMinimumSize and
		// ThumbnailMaximumSize are ignored on load and left out on save
		[JsonIgnore]
		public Size ThumbnailMaximumSize => ThumbnailLimits.ThumbnailMaximumSizeDefault;
		[JsonIgnore]
		public Size ThumbnailMinimumSize => ThumbnailLimits.ThumbnailMinimumSizeDefault;

		[JsonProperty(Order = 2014)]
		public bool EnableThumbnailSnap { get; set; }

		[JsonProperty("EnableThumbnailZoom", Order = 2016)]
		public bool ThumbnailZoomEnabled { get; set; }
		[JsonProperty(Order = 2017)]
		public int ThumbnailZoomFactor { get; set; }
		[JsonProperty(Order = 2018)]
		public ZoomAnchor ThumbnailZoomAnchor { get; set; }
		[JsonProperty(Order = 2023)]
		public ZoomAnchor OverlayLabelAnchor { get; set; }
		[JsonProperty(Order = 2029)]
		public ZoomAnchor SystemNameLabelAnchor { get; set; }
		// Where the per-character label (PerClientLabels) is drawn on every preview
		[JsonProperty(Order = 2035)]
		public ZoomAnchor ClientLabelAnchor { get; set; }

		// Where each preview component stands anywhere on the preview (PartPlace): written only for a place off the nine anchors, which
		// the anchor keys above keep (PlaceOf, Stored), so an older EVE-O still finds every component at an anchor of its own
		// The character name and the status markers start at a place off the anchors: ThumbnailConfiguration.Places.cs has how a file says that
		// one of them stands at its anchor
		[JsonProperty(Order = 2110, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? OverlayLabelPlace { get; set; }
		[JsonProperty(Order = 2111, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? SystemNameLabelPlace { get; set; }
		[JsonProperty(Order = 2112, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? ClientLabelPlace { get; set; }
		[JsonProperty(Order = 2113, NullValueHandling = NullValueHandling.Ignore)]
		public PartPlace? GameLogIconPlace { get; set; }

		// The cycle group mark on a preview left out of its cycle group: on by default, written only when off
		[JsonProperty(Order = 2115, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CycleGroupIndicatorEnabled { get; set; }

		// The mark's symbol colour (the row of Excluded from cycle group on the Status markers tab); null is the drawn red
		[JsonProperty(Order = 2140, NullValueHandling = NullValueHandling.Ignore)]
		public Color? CycleGroupIndicatorSymbolColor { get; set; }

		// A component's place: its own where the profile holds one, else its anchor's
		public static PartPlace PlaceOf(PartPlace? place, ZoomAnchor legacy)
		{
			return place ?? PartPlace.FromAnchor(legacy);
		}

		// The keys a component's place is kept in: one of the nine anchors as its anchor key and no place key, any other place as its place
		// key beside the anchor key it had
		public static (ZoomAnchor Anchor, PartPlace? Place) Stored(PartPlace place, ZoomAnchor legacy)
		{
			return place.TryAsAnchor(out ZoomAnchor anchor) ? (anchor, (PartPlace?)null) : (legacy, place);
		}

		// The game log (game-log design 4.1). Written only when they differ from the default: a profile that never touched them follows
		// a later change of a default, as the reader's own may change after the cost measure (design 1.5)
		[JsonProperty(Order = 2040, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEnabled { get; set; }

		// The intel button: off until the player turns it on. Its box is on the Intel page, so its keys are in the Intel page's block of the
		// file. Its window's place is written when the player drags it, or puts it on its card's spawn slot (05 D13: the card's reset, and
		// switching it on where it was never placed)
		[JsonProperty(Order = 5001, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool IntelButtonEnabled { get; set; }
		// Written only once placed: a profile that never had the button writes no key for it, as older profiles and the lab's hold none
		[JsonProperty(Order = 9012, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(typeof(Point), "-32000, -32000")]
		public Point IntelButtonLocation { get; set; }
		// Its hide box and its paste hotkey, under its box in the card's order: drawn until the player hides it, and no key. Written only
		// off their defaults, so a profile that never used them gets no new key (the lab's base profile holds none: ExclusionSaveKeysTests)
		[JsonProperty(Order = 5002, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool IntelButtonHidden { get; set; }
		[JsonProperty(Order = 5003, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string IntelClipboardHotkey { get; set; }

		// The Dotlan button, the Intel page's second card, keyed as the intel button is: off until the player turns it on, the system's
		// own page until the player picks another, and its window's place written only once dragged
		[JsonProperty(Order = 5005, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool DotlanButtonEnabled { get; set; }
		// Its hide box, under its box: drawn until the player hides it, written only once hidden
		[JsonProperty(Order = 5006, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool DotlanButtonHidden { get; set; }
		[JsonProperty(Order = 5007, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(DotlanPage.System)]
		public DotlanPage DotlanButtonPage { get; set; }
		// Its two actions' hotkeys, after the page in the card's order, each written as every key is (KeyToString), none by default. A
		// click runs the front system's action and a Ctrl+click the clipboard's: the main and side action settings are gone, and a profile
		// that holds them loads without them
		[JsonProperty(Order = 5008, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string DotlanSystemHotkey { get; set; }
		[JsonProperty(Order = 5009, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string DotlanClipboardHotkey { get; set; }
		[JsonProperty(Order = 9013, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(typeof(Point), "-32000, -32000")]
		public Point DotlanButtonLocation { get; set; }
		// The intel button's size, in percent of its 22 logical pixels (the drawn 22 px icon is 100 %); written only off its default
		[JsonProperty(Order = 5004, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.IntelButtonScalePercentDefault)]
		public int IntelButtonScalePercent { get; set; }
		// The Dotlan button's own size, in percent as the intel button's. A profile that holds none takes the intel button's value, so
		// both keep one size until the player sizes one of them: the key is written only while it differs from the intel button's, which
		// a profile that never had it never does, and a fresh profile (both 100) writes none
		[JsonProperty(Order = 5010)]
		public int DotlanButtonScalePercent
		{
			get => this._dotlanButtonScalePercent ?? this.IntelButtonScalePercent;
			set => this._dotlanButtonScalePercent = value;
		}

		private int? _dotlanButtonScalePercent;

		public bool ShouldSerializeDotlanButtonScalePercent() => this.DotlanButtonScalePercent != this.IntelButtonScalePercent;

		// Both buttons drawn only while an EVE client or EVE-O has the focus (the Intel page's shared bar): on by default, written only when off
		[JsonProperty(Order = 5011, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool IntelButtonsOnlyWhenFocused { get; set; }

		[JsonProperty(Order = 2028,DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogSystemName { get; set; }
		[JsonProperty(Order = 2065, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDisconnected { get; set; }
		[JsonProperty(Order = 2074, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDecloak { get; set; }
		[JsonProperty(Order = 2086, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogAutopilotArrived { get; set; }
		[JsonProperty(Order = 2082, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogOutOfAmmo { get; set; }
		[JsonProperty(Order = 2090, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogInvites { get; set; }
		// Off by default by design (the Overlay page's mock-up draws it off): the attribute's default is what a profile leaves out
		[JsonProperty(Order = 2078, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogAggression { get; set; }
		[JsonProperty(Order = 2063, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogUnderFire { get; set; }
		[JsonProperty(Order = 2094, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogBountyTicks { get; set; }
		// The two opt-ins of step 8, off by default: the ISK of the bounty ticks added up, and the hourglass for a client that stopped getting
		// ticks
		[JsonProperty(Order = 2098, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogIskCounter { get; set; }
		[JsonProperty(Order = 2101, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogRattingIdle { get; set; }
		[JsonProperty(Order = 2042)]
		public ZoomAnchor GameLogIconAnchor { get; set; }
		[JsonProperty(Order = 2041, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.GameLogIconSizePercentDefault)]
		public int GameLogIconSizePercent { get; set; }
		// How many symbols of the status markers' row show at once, the most urgent first, while GameLogLimitSimultaneousSymbols is ticked;
		// the rest stay out of the row
		[JsonProperty(Order = 2128, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.GameLogMaxSymbolsDefault)]
		public int GameLogMaxSimultaneousSymbols { get; set; }
		// The logs folder of the player's own choice (design 1.2); empty: EVE\logs under Documents
		[JsonProperty(Order = 2043, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string GameLogFolder { get; set; }
		// The status effects' boxes (status-effects design 3.3), on by default: the Symbol boxes of the warp effects, of the Neutralizer
		// (GameLogEnergyOnYou) and of the Nosferatu (GameLogNosferatuOnYou), the two statuses of their own by design, and the Decloaked
		// status's Bleed box (GameLogDecloakEffect, off by default). The other boxes of the Status markers tab are in
		// ThumbnailConfiguration.StatusMarkers.cs
		[JsonProperty(Order = 2049, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpScramble { get; set; }
		[JsonProperty(Order = 2053, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpDisruption { get; set; }
		[JsonProperty(Order = 2057, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDidntWarp { get; set; }
		[JsonProperty(Order = 2069, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEnergyOnYou { get; set; }
		[JsonProperty(Order = 2070, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogNosferatuOnYou { get; set; }
		[JsonProperty(Order = 2076, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogDecloakEffect { get; set; }
		// The bleeds' glow pulses (the shape E, on by default) or stands still (shape B); written only when off
		[JsonProperty(Order = 2109, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogStatusBleedPulse { get; set; }
		[JsonProperty(Order = 2022)]
		public bool ShowThumbnailOverlays { get; set; }
		[JsonProperty(Order = 2013)]
		public bool LockThumbnailLocation { get; set; }
		[JsonProperty(Order = 2015)]
		public bool ThumbnailSnapToGrid { get; set; }

		[JsonProperty(Order = 2045)]
		public bool EnableActiveClientHighlight { get; set; }
		[JsonProperty(Order = 2048)]
		public OutlineStyle ActiveClientHighlightDashStyle { get; set; }
		[JsonProperty(Order = 2046)]
		public Color ActiveClientHighlightColor { get; set; }
		[JsonProperty(Order = 2005)]
		public Color PreventPreviewColor { get; set; }
		// The overwrite's image: a file the player picked, stretched over the whole preview in place of PreventPreviewColor's fill.
		// Empty (null in a hand-edited file) is none; a file that is missing or will not decode shows the colour. Written only when
		// there is one, so a profile without an image keeps the keys it had before
		[JsonProperty(Order = 2006)]
		public string PreventPreviewImage { get; set; }
		public bool ShouldSerializePreventPreviewImage() => !string.IsNullOrEmpty(this.PreventPreviewImage);
		[JsonProperty(Order = 2025)]
		public Color OverlayLabelColor { get; set; }
		[JsonProperty(Order = 2026)]
		public Color OverlayLabelOutlineColor { get; set; }
		[JsonProperty(Order = 2027)]
		public int OverlayLabelOutlineSize { get; set; }

		[JsonProperty(Order = 2031)]
		public Color SystemNameLabelColor { get; set; }
		[JsonProperty(Order = 2032)]
		public Color SystemNameLabelOutlineColor { get; set; }
		[JsonProperty(Order = 2033)]
		public int SystemNameLabelOutlineSize { get; set; }
		// The default font is made on first read only, so a profile that holds a font makes none to drop
		private Font _overlayLabelFont;
		private Font _systemNameLabelFont;
		[JsonProperty(Order = 2024)]
		public Font OverlayLabelFont
		{
			get => this._overlayLabelFont ??= ThumbnailLimits.CreateDefaultFont();
			set => this._overlayLabelFont = value;
		}
		[JsonProperty(Order = 2030)]
		public Font SystemNameLabelFont
		{
			get => this._systemNameLabelFont ??= ThumbnailLimits.CreateDefaultFont();
			set => this._systemNameLabelFont = value;
		}

		// The Custom Label's own look: the per-character text of PerClientLabels is drawn only while this is on, in this font,
		// colour and outline. A label set while it is off is kept, not drawn
		[JsonProperty(Order = 2034)]
		public bool ClientLabelEnabled
		{
			get => this._clientLabelEnabled ?? false;
			set => this._clientLabelEnabled = value;
		}
		[JsonProperty(Order = 2039)]
		public int ClientLabelOutlineSize { get; set; }
		// Written only when off their defaults, so a profile that never touched the card keeps the keys it had before (and follows a later
		// change of the defaults). The colours and the font are held as set (null: the default, which the properties answer) and written
		// when set
		public bool ShouldSerializeClientLabelEnabled() => this.ClientLabelEnabled;
		public bool ShouldSerializeClientLabelOutlineSize() => this.ClientLabelOutlineSize != 1;

		// null: nobody has set it, and it is off. The aliases of an older profile switch it on only then (MigrateAliases)
		private bool? _clientLabelEnabled;
		private Color? _clientLabelColor;
		private Color? _clientLabelOutlineColor;
		private Font _clientLabelFont;
		// What the font answers while none is set: made once, as the settings read it at every refresh
		private Font _defaultClientLabelFont;

		[JsonProperty("ClientLabelColor", Order = 2037, NullValueHandling = NullValueHandling.Ignore)]
		internal Color? ClientLabelColorSaved
		{
			get => this._clientLabelColor;
			set => this._clientLabelColor = value;
		}

		[JsonProperty("ClientLabelOutlineColor", Order = 2038, NullValueHandling = NullValueHandling.Ignore)]
		internal Color? ClientLabelOutlineColorSaved
		{
			get => this._clientLabelOutlineColor;
			set => this._clientLabelOutlineColor = value;
		}

		[JsonProperty("ClientLabelFont", Order = 2036, NullValueHandling = NullValueHandling.Ignore)]
		internal Font ClientLabelFontSaved
		{
			get => this._clientLabelFont;
			set => this._clientLabelFont = value;
		}

		[JsonIgnore]
		public Color ClientLabelColor
		{
			get => this._clientLabelColor ?? Color.Orange;
			set => this._clientLabelColor = value;
		}

		[JsonIgnore]
		public Color ClientLabelOutlineColor
		{
			get => this._clientLabelOutlineColor ?? Color.Black;
			set => this._clientLabelOutlineColor = value;
		}

		[JsonIgnore]
		public Font ClientLabelFont
		{
			get => this._clientLabelFont ?? (this._defaultClientLabelFont ??= ThumbnailLimits.CreateDefaultFont());
			set => this._clientLabelFont = value;
		}
		[JsonProperty(Order = 6001)]
		public string IconName { get; set; }

		// Debug mode and its reminder's state are app-wide by design: the values live in the AppSettings the storage attaches (AppWide),
		// not in the profile. A profile file holds none of them, so a profile load or switch leaves them as they are, and a file that
		// still carries the old keys is read without them. Until the storage attaches its settings (in a test that builds a configuration
		// on its own) they are a private AppSettings's, at its defaults: debug mode off
		private AppSettings _appWide;

		[JsonIgnore]
		public AppSettings AppWide
		{
			get => this._appWide ??= new AppSettings();
			set => this._appWide = value ?? new AppSettings();
		}

		[JsonIgnore]
		public bool DebugMode
		{
			get => this.AppWide.DebugMode;
			set => this.AppWide.DebugMode = value;
		}

		[JsonIgnore]
		public DateTime? DebugModeSince
		{
			get => this.AppWide.DebugModeSince;
			set => this.AppWide.DebugModeSince = value;
		}

		[JsonIgnore]
		public int DebugModeSessions
		{
			get => this.AppWide.DebugModeSessions;
			set => this.AppWide.DebugModeSessions = value;
		}

		[JsonIgnore]
		public bool DebugModeReminderOff
		{
			get => this.AppWide.DebugModeReminderOff;
			set => this.AppWide.DebugModeReminderOff = value;
		}

		[JsonProperty(Order = 2047)]
		public int ActiveClientHighlightThickness { get; set; }

		[JsonProperty("LoginThumbnailLocation", Order = 1018)]
		public Point LoginThumbnailLocation { get; set; }
		[JsonProperty(Order = 9007)]
		private Dictionary<string, Dictionary<string, Point>> PerClientLayout { get; set; }
		[JsonProperty(Order = 9006)]
		private Dictionary<string, Point> FlatLayout { get; set; }
		[JsonProperty(Order = 9008)]
		private Dictionary<string, ClientLayout> ClientLayout { get; set; }
		[JsonProperty(Order = 3002)]
		private Dictionary<string, string> ClientHotkey { get; set; }
		[JsonProperty(Order = 1008)]
		public List<string> MinimizeAllClientsHotkeys { get; set; }
		[JsonProperty(Order = 1009)]
		public List<string> RefreshMinimizedClientsHotkeys { get; set; }
		[JsonProperty(Order = 1010)]
		public List<string> ToggleHideAllPreviewsHotkeys { get; set; }
		[JsonProperty(Order = 1011)]
		public List<string> ToggleHotkeysHotkeys { get; set; }
		// Hotkeys off while typing in a text box outside EVE (CaretDisable), and while neither a client nor EVE-O is in front
		// (ContextualDisable), both off by default: a profile that sets neither has the keys act everywhere; see HotkeyHold
		[JsonProperty(Order = 1013, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool CaretDisable { get; set; }
		[JsonProperty(Order = 1012, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool ContextualDisable { get; set; }
		// The cycle group hotkeys also work while Ctrl, Shift or Alt is held (HotkeyHandler.TakeHeldModifiers); a character's own hotkey
		// never does, so Alt and Ctrl combinations on its key stay with the game
		[JsonProperty(Order = 1019, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool SwitchKeysWithHeldModifiers { get; set; }
		[JsonProperty(Order = 3004)]
		private Dictionary<string, bool> DisableThumbnail { get; set; }
		[JsonProperty(Order = 3003)]
		private List<string> PriorityClients { get; set; }
		[JsonProperty(Order = 3021)]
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

		// Every place saved for a preview, whichever client is in front: the shared layout's, and with a layout for each client theirs
		public IReadOnlyList<Point> GetThumbnailLocations(string currentClient)
		{
			IEnumerable<Dictionary<string, Point>> layouts = new[] { this.FlatLayout };
			if (this.EnablePerClientThumbnailLayouts)
			{
				layouts = layouts.Concat(this.PerClientLayout.Values);
			}

			return layouts.Where(layout => layout.ContainsKey(currentClient)).Select(layout => layout[currentClient]).Distinct().ToList();
		}

		public Size GetThumbnailSize(string currentClient, Size defaultSize)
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

		// Show name: on unless the profile hides this character's name
		public bool IsClientNameShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || (this.PerClientHideName == null) || !this.PerClientHideName.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// True when the character's set holds the marker (a GameLogFeature name, compared in any case): off for the character whatever the
		// profile says. False for a character with no entry
		public bool IsMarkerRefused(string currentClient, string marker)
		{
			return ThumbnailConfiguration.IsRefused(this.PerClientRefusedMarkers, currentClient, marker);
		}

		// Whether a character's refused set (its markers, PerClientRefusedMarkers; its bleeds, PerClientRefusedBleeds) holds a status, by
		// its name in any case
		private static bool IsRefused(Dictionary<string, List<string>> map, string currentClient, string marker)
		{
			return !string.IsNullOrEmpty(currentClient) && !string.IsNullOrEmpty(marker)
				&& map.TryGetValue(currentClient, out List<string> refused)
				&& (refused != null) && refused.Any(name => string.Equals(name, marker, StringComparison.OrdinalIgnoreCase));
		}

		// The system name on the character's preview: on unless the character hides it. The profile's own box (GameLogSystemName) is asked
		// separately, so a character cannot show a name the profile has off
		public bool IsSystemNameShown(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientHideSystemName.TryGetValue(currentClient, out bool hidden) || !hidden;
		}

		// Login screen support for the character: on unless the character opted out. The app-wide permission and the profile's
		// KeepCharacterAfterLogOff come before it, so this only matters while the feature is on
		public bool IsLoginSupportOn(string currentClient)
		{
			return string.IsNullOrEmpty(currentClient) || !this.PerClientNoLoginSupport.TryGetValue(currentClient, out bool refused) || !refused;
		}

		// The character's label, or an empty string when none is set
		public string GetClientLabel(string currentClient)
		{
			return (!string.IsNullOrEmpty(currentClient) && (this.PerClientLabels != null) && this.PerClientLabels.TryGetValue(currentClient, out string label))
				? (label ?? string.Empty).Trim()
				: string.Empty;
		}

		// The title is listed once, or not at all (a hand-edited file may list it more than once: every copy goes)
		public void SetPriorityClient(string currentClient, bool isPriority)
		{
			if (string.IsNullOrEmpty(currentClient))
			{
				return;
			}

			this.PriorityClients.RemoveAll(client => client == currentClient);
			if (isPriority)
			{
				this.PriorityClients.Add(currentClient);
			}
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

namespace EveOPreview.Services
{
	// Login screen support for one character (PerClientNoLoginSupport): where a window is identified at the log-in screen.
	// WindowIdentity.ResolveEve binds a character to a window (so it is kept after a log-off) and gives a login screen the character
	// its launch line names; ThumbnailManager.ResolveEveWindow and LaunchKeyOf go through here. It sits beside the setting so the
	// settings' tests (EveoLogic.Tests, which compiles this file and WindowIdentity) run the gate the manager runs
	internal static class LoginSupportGate
	{
		// ResolveEve as it always is first, so a live title still frees the windows that only remembered it (R4) whoever the character
		// is. Then, when the name is of a character that opted out (its live title, or the one a window remembers or its launch line
		// names), the window is let go of (WindowIdentity.ForgetEve: the restart record forgets it) and goes by its title as with
		// keep off. released: the other windows to name again, those of both steps
		public static WindowName ResolveEve(WindowIdentity identity, Func<string, bool> isLoginSupportOn, long handle, int processId, string liveTitle, bool keep,
			out IReadOnlyList<long> released, long startTicks)
		{
			WindowName name = identity.ResolveEve(handle, processId, liveTitle, keep, out IReadOnlyList<long> freed, startTicks);
			string character = LoginSupportGate.CharacterOf(name, liveTitle, keep);
			if ((character == null) || isLoginSupportOn(character))
			{
				released = freed;
				return name;
			}

			IReadOnlyList<long> waiting = identity.ForgetEve(handle);
			released = freed.Concat(waiting).Where(other => other != handle).Distinct().ToList();
			return identity.ResolveEve(handle, processId, liveTitle, false, out _, startTicks);
		}

		// The key a launch line gives its window: none for a character that opted out, so its login screen is not told apart
		public static string LaunchKey(string characterKey, Func<string, bool> isLoginSupportOn)
		{
			return ((characterKey != null) && isLoginSupportOn(characterKey)) ? characterKey : null;
		}

		// The character a name identifies the window as, or null: none with keep off, or for a login screen that goes by "EVE"
		private static string CharacterOf(WindowName name, string liveTitle, bool keep)
		{
			if (!keep)
			{
				return null;
			}

			if ((name.Kind == WindowNameKind.Remembered) || (name.Kind == WindowNameKind.Launched))
			{
				return name.Key;
			}

			return WindowIdentity.IsNameless(liveTitle) ? null : liveTitle;
		}
	}
}