using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using EveOPreview.UI.Hotkeys;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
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
		[JsonProperty("CycleGroupSetupOffered", Order = 911, DefaultValueHandling = DefaultValueHandling.Ignore)]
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

		[JsonProperty("ConfigVersion", Order = 902)]
		public int ConfigVersion { get; set; }

		[JsonProperty("Language", Order = 801)]
		public string Language { get; set; }

		[JsonProperty("CycleGroupExclusions", Order = 909)]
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
		[JsonProperty("PerClientRefusedMarkers", Order = 920)]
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
		[JsonProperty("PerClientHideSystemName", Order = 921)]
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
		[JsonProperty("PerClientNoLoginSupport", Order = 922)]
		public Dictionary<string, bool> PerClientNoLoginSupport
		{
			get => field ??= new Dictionary<string, bool>();
			set => field = value ?? new Dictionary<string, bool>();
		}

		public bool ShouldSerializePerClientNoLoginSupport()
		{
			return this.PerClientNoLoginSupport.Count > 0;
		}

		[JsonProperty(Order = 217, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool ExcludeLoginScreensTogether { get; set; }

		// A client that logs off to character selection keeps its character (its place in cycle groups, own hotkey,
		// priority, affinity, preview place and colours, name and label) until another character logs in on it or it closes, and its
		// preview reads "EVE (Name)" (client-identity design, question 2; see WindowIdentity.ResolveEve). On by default;
		// only written to the profile when off. General tab
		[JsonProperty(Order = 216, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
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
		[JsonProperty("CycleGroups", Order = 205)]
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
		[JsonProperty("CharacterOrder", Order = 200)]
		public List<string> CharacterOrder { get; set; } = new List<string>();
		public bool ShouldSerializeCharacterOrder() => (this.CharacterOrder != null) && (this.CharacterOrder.Count > 0);

		[JsonProperty("PerClientPreventPreviewColor", Order = 208)]
		public Dictionary<string, Color> PerClientPreventPreviewColor { get; set; }

		// A character's own overwrite image, in place of PreventPreviewImage: a file, or the empty text for the colour with no
		// image. The Characters page's keys before it were moved down by one (CharacterOrder to 200) to give it the place after
		// the colour's, where the registry has it. Written only when a character has one, so a profile without images keeps the
		// keys it had before
		[JsonProperty("PerClientPreventPreviewImage", Order = 209)]
		public Dictionary<string, string> PerClientPreventPreviewImage { get; set; }
		public bool ShouldSerializePerClientPreventPreviewImage() => (this.PerClientPreventPreviewImage != null) && (this.PerClientPreventPreviewImage.Count > 0);

		[JsonProperty("PerClientActiveClientHighlightColor", Order = 210)]
		public Dictionary<string, Color> PerClientActiveClientHighlightColor { get; set; }
		[JsonProperty("PerClientPreventPreviews", Order = 207)]
		public Dictionary<string, bool> PerClientPreventPreviews { get; set; }
		[JsonProperty("PerClientCoreAffinity", Order = 213)]
		public Dictionary<string, string> PerClientCoreAffinity { get; set; }

		// Characters whose name the preview does not show (Show name off): a title maps to true. Empty by default = every name
		// is shown
		[JsonProperty("PerClientHideName", Order = 201)]
		public Dictionary<string, bool> PerClientHideName { get; set; }

		// A label per character (a role: "Scout"), drawn on the preview at ClientLabelAnchor only when set
		[JsonProperty("PerClientLabels", Order = 202)]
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

		[JsonProperty("PerClientThumbnailSize", Order = 211)]
		public Dictionary<string, Size> PerClientThumbnailSize { get; set; }

		[JsonProperty("PerClientZoomAnchor", Order = 212)]
		public Dictionary<string, ZoomAnchor> PerClientZoomAnchor { get; set; }
		[JsonProperty(Order = 802)]
		public bool MinimizeToTray { get; set; }
		[JsonProperty("MainWindowLocation", Order = 903)]
		public Point MainWindowLocation { get; set; }
		[JsonProperty("MainWindowSize", Order = 904)]
		public Size MainWindowSize { get; set; }
		[JsonProperty("MainWindowMinimized", Order = 905)]
		public bool MainWindowMinimized { get; set; }
		[JsonProperty(Order = 113)]
		public int ThumbnailRefreshPeriod { get; set; }
		[JsonProperty(Order = 114)]
		public int ThumbnailResizeTimeoutPeriod { get; set; }

		[JsonProperty("WineCompatibilityMode", Order = 115)]
		public bool EnableWineCompatibilityMode { get; set; }

		[JsonProperty("ThumbnailsOpacity", Order = 401)]
		public double ThumbnailOpacity { get; set; }

		[JsonProperty(Order = 415)]
		public bool EnableClientLayoutTracking
		{
			get => this._enableClientLayoutTracking;
			set => this._enableClientLayoutTracking = value;
		}

		[JsonProperty(Order = 105)]
		public bool HideActiveClientThumbnail { get; set; }
		[JsonProperty(Order = 218)]
		public bool HideLoginClientThumbnail { get; set; }
		[JsonProperty(Order = 103)]
		public bool MinimizeInactiveClients { get; set; }
		[JsonProperty(Order = 101)]
		public CaptionBarStyle CaptionOnClientsStyle { get; set; }
		[JsonProperty(Order = 102)]
		public AnimationStyle WindowsAnimationStyle { get; set; }
		// Set once the user picks an animation style in the GUI; until then the default may switch itself (see below)
		[JsonProperty(Order = 901, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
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

		[JsonProperty(Order = 413)]
		public bool ShowThumbnailsAlwaysOnTop { get; set; }
		[JsonProperty(Order = 104)]
		public bool UseLazyMinimize { get; set; }
		// With MinimizeInactiveClients: the client the cycle key will most likely switch to next is restored without
		// activation, under the client in front, shortly after each switch (see ThumbnailManager.UpdatePrewarm). Only
		// written to the config file when on
		[JsonProperty(Order = 110, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool UnminimizeNextInCycle { get; set; }

		// Keep the stacked clients in cycle order (window z-order only, see ThumbnailManager.KeepStackOrder), so a click
		// right after the cycle key lands on the next client even while that client is still busy
		[JsonProperty(Order = 111, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CycleKeepStackOrder { get; set; }

		// Priority boost (see PriorityBooster): the client in front and the client the cycle key will switch to next get CPU
		// Above Normal.
		[JsonProperty(Order = 107, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool PriorityBoostEnabled { get; set; }
		[JsonProperty(Order = 108, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool PriorityBoostNextInCycle { get; set; }
		// EVE-O itself at High, so its hotkeys and switches are never delayed by a busy CPU
		[JsonProperty(Order = 112, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool EveOPriorityHigh { get; set; }

		[JsonProperty(Order = 416)]
		public bool EnablePerClientThumbnailLayouts
		{
			get => this._enablePerClientThumbnailLayouts;
			set => this._enablePerClientThumbnailLayouts = value;
		}

		[JsonProperty(Order = 404)]
		public bool PreventPreviews { get; set; }
		[JsonProperty(Order = 215)]
		public string DefaultCoreAffinity { get; set; }
		[JsonProperty(Order = 414)]
		public bool HideThumbnailsOnLostFocus { get; set; }
		// The delay before the previews are hidden has no control any more: ApplyRestrictions replaces whatever a profile holds with
		// ThumbnailLimits.HideThumbnailsDelayFixed, so the key keeps loading (0, a hand-edited or a negative value too) and is written with that value
		[JsonProperty(Order = 914)]
		public int HideThumbnailsDelay { get; set; }

		[JsonProperty(Order = 402)]
		public Size ThumbnailSize { get; set; }
		[JsonProperty(Order = 403)]
		public bool LockThumbnailSizeRatio { get; set; }
		// The device name of the monitor the size was chosen for ("Like DISPLAY2"), empty when none was: a profile of an older version
		// has no such key and reads as empty. The editor shows the main monitor's size for a name no monitor has now, and keeps the name
		// Left out of the file while empty, so a profile that never chose a monitor is written as before
		[JsonProperty(Order = 915, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string ThumbnailSizeMonitor { get; set; }
		[JsonProperty(Order = 913)]
		public Size ThumbnailMaximumSize { get; set; }
		[JsonProperty(Order = 912)]
		public Size ThumbnailMinimumSize { get; set; }

		[JsonProperty(Order = 417)]
		public bool EnableThumbnailSnap { get; set; }

		[JsonProperty("EnableThumbnailZoom", Order = 410)]
		public bool ThumbnailZoomEnabled { get; set; }
		[JsonProperty(Order = 411)]
		public int ThumbnailZoomFactor { get; set; }
		[JsonProperty(Order = 412)]
		public ZoomAnchor ThumbnailZoomAnchor { get; set; }
		[JsonProperty(Order = 503)]
		public ZoomAnchor OverlayLabelAnchor { get; set; }
		[JsonProperty(Order = 513)]
		public ZoomAnchor SystemNameLabelAnchor { get; set; }
		[JsonProperty(Order = 508)]
		public ZoomAnchor CycleGroupIndicatorAnchor { get; set; }
		// Where the per-character label (PerClientLabels) is drawn on every preview
		[JsonProperty(Order = 525)]
		public ZoomAnchor ClientLabelAnchor { get; set; }

		// The game log (game-log design 4.1). Written only when they differ from the default: a profile that never touched them follows
		// a later change of a default, as the reader's own may change after the cost measure (design 1.5)
		[JsonProperty(Order = 526, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEnabled { get; set; }

		// The intel button: off until the player turns it on. Its box is on the Intel page, which follows Overlay, so it follows
		// the Overlay page's keys and Other programs' (601, 602) in the file. Its window's place is written when the player drags
		// it, or puts it next to Reset position (the card's reset, and switching it on where it was never placed)
		[JsonProperty(Order = 650, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool IntelButtonEnabled { get; set; }
		// Written only once placed: a profile that never had the button writes no key for it, as older profiles and the lab's hold none
		[JsonProperty(Order = 918, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(typeof(Point), "-32000, -32000")]
		public Point IntelButtonLocation { get; set; }
		// Its hide box and its paste hotkey, under its box in the card's order: drawn until the player hides it, and no key. The Dotlan
		// keys' Order numbers moved up by two and three to make room; their order among themselves is as it was. Written only off their
		// defaults, so a profile that never used them gets no new key (the lab's base profile holds none: ExclusionSaveKeysTests)
		[JsonProperty(Order = 651, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool IntelButtonHidden { get; set; }
		[JsonProperty(Order = 652, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string IntelClipboardHotkey { get; set; }

		// The Dotlan button, the Intel page's second card, keyed as the intel button is: off until the player turns it on, the system's
		// own page until the player picks another, and its window's place written only once dragged
		[JsonProperty(Order = 653, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool DotlanButtonEnabled { get; set; }
		// Its hide box, under its box: drawn until the player hides it, written only once hidden
		[JsonProperty(Order = 654, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool DotlanButtonHidden { get; set; }
		[JsonProperty(Order = 655, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(DotlanPage.System)]
		public DotlanPage DotlanButtonPage { get; set; }
		// Its two actions' hotkeys, after the page in the card's order, each written as every key is (KeyToString), none by default. A
		// click runs the front system's action and a Ctrl+click the clipboard's: and side action settings (Order 656 and 657) are gone,
		// and a profile that holds them loads without them
		[JsonProperty(Order = 658, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string DotlanSystemHotkey { get; set; }
		[JsonProperty(Order = 659, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string DotlanClipboardHotkey { get; set; }
		[JsonProperty(Order = 919, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(typeof(Point), "-32000, -32000")]
		public Point DotlanButtonLocation { get; set; }
		// The intel button's size, in percent of its 22 logical pixels (the drawn 22 px icon is 100 %); written only off its default
		[JsonProperty(Order = 660, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.IntelButtonScalePercentDefault)]
		public int IntelButtonScalePercent { get; set; }
		// The Dotlan button's own size, in percent as the intel button's. A profile that holds none takes the intel button's value, so
		// both keep one size until the player sizes one of them: the key is written only while it differs from the intel button's, which
		// a profile that never had it never does, and a fresh profile (both 100) writes none
		[JsonProperty(Order = 661)]
		public int DotlanButtonScalePercent
		{
			get => this._dotlanButtonScalePercent ?? this.IntelButtonScalePercent;
			set => this._dotlanButtonScalePercent = value;
		}

		private int? _dotlanButtonScalePercent;

		public bool ShouldSerializeDotlanButtonScalePercent() => this.DotlanButtonScalePercent != this.IntelButtonScalePercent;

		[JsonProperty(Order = 527,DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogSystemName { get; set; }
		[JsonProperty(Order = 528, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDisconnected { get; set; }
		[JsonProperty(Order = 529, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDecloak { get; set; }
		[JsonProperty(Order = 530, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogAutopilotArrived { get; set; }
		[JsonProperty(Order = 531, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogOutOfAmmo { get; set; }
		[JsonProperty(Order = 532, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogInvites { get; set; }
		// Off by default by design (the Overlay page's mock-up draws it off): the attribute's default is what a profile leaves out
		[JsonProperty(Order = 533, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogAggression { get; set; }
		[JsonProperty(Order = 534, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogUnderFire { get; set; }
		[JsonProperty(Order = 535, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogBountyTicks { get; set; }
		// The two opt-ins of step 8, off by default: the ISK of the bounty ticks added up, and the hourglass for a client that stopped getting
		// ticks. They follow the tick boxes in the window's order, so the icon row's and the folder's orders moved up by two
		[JsonProperty(Order = 536, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogIskCounter { get; set; }
		[JsonProperty(Order = 537, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogRattingIdle { get; set; }
		[JsonProperty(Order = 538, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.GameLogIconAnchorDefault)]
		public ZoomAnchor GameLogIconAnchor { get; set; }
		[JsonProperty(Order = 539, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(ThumbnailLimits.GameLogIconSizePercentDefault)]
		public int GameLogIconSizePercent { get; set; }
		// The logs folder of the player's own choice (design 1.2); empty: EVE\logs under Documents
		[JsonProperty(Order = 540, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue("")]
		public string GameLogFolder { get; set; }
		// The status effects' tick boxes (status-effects design 3.3): the effects on you are on by default. They follow the folder in the file,
		// as they follow the other boxes in the window. The bleed is no feature of the hub (it gates no marker): the overlay reads it from
		// here, as it reads GameLogIconSizePercent. (the page spec): the neut and the nosferatu by you went, with their box, and the neut and
		// the nosferatu on you have a box each. GameLogEnergyOnYou, the box both had, is the neut's, so a profile keeps its choice; the
		// nosferatu's took the free place 545. The Decloak effect (off by default) comes before the bleed, as in the window, and the bleed
		// moved to 547. The bleed is on by default, as Under fire is a bleed only and the spec's Status effects are on
		[JsonProperty(Order = 541, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpScramble { get; set; }
		[JsonProperty(Order = 542, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogWarpDisruption { get; set; }
		[JsonProperty(Order = 543, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogDidntWarp { get; set; }
		[JsonProperty(Order = 544, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogEnergyOnYou { get; set; }
		[JsonProperty(Order = 545, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogNosferatuOnYou { get; set; }
		[JsonProperty(Order = 546, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool GameLogDecloakEffect { get; set; }
		[JsonProperty(Order = 547, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogStatusBleed { get; set; }
		// the bleed's glow pulses (the shape E, on by default) or stands still (shape B); written only when off
		[JsonProperty(Order = 548, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool GameLogStatusBleedPulse { get; set; }
		// Each status effect's own bleed (the page spec, conditions 11 and 12): the reach is their Intensity X (how far in from the edge the
		// glow goes, the fade's fraction of the shorter side), the strength their Intensity Y (the share of the 8 x 8 dither's cells painted
		// at the edge), and the colour is written as every colour of the profile is: a name for a named colour (one of
		// MarkerIcon.BleedColourChoices), "r, g, b" for any other. Unset (null) is the default, GameLogLayout's constants, the look every
		// effect had before, and a key is written only once it is set. The painter holds the reach and the strength to what it can draw
		// (OverlayLayout.BleedReachOf, BleedStrengthOf). File-only until the Overlay page has their controls, so they come last in the file
		[JsonProperty(Order = 923, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogUnderFireBleedReach { get; set; }
		[JsonProperty(Order = 924, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogUnderFireBleedStrength { get; set; }
		[JsonProperty(Order = 925, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogUnderFireBleedColor { get; set; }
		[JsonProperty(Order = 926, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogWarpScrambleBleedReach { get; set; }
		[JsonProperty(Order = 927, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogWarpScrambleBleedStrength { get; set; }
		[JsonProperty(Order = 928, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogWarpScrambleBleedColor { get; set; }
		[JsonProperty(Order = 929, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogWarpDisruptionBleedReach { get; set; }
		[JsonProperty(Order = 930, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogWarpDisruptionBleedStrength { get; set; }
		[JsonProperty(Order = 931, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogWarpDisruptionBleedColor { get; set; }
		[JsonProperty(Order = 932, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogDidntWarpBleedReach { get; set; }
		[JsonProperty(Order = 933, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogDidntWarpBleedStrength { get; set; }
		[JsonProperty(Order = 934, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDidntWarpBleedColor { get; set; }
		[JsonProperty(Order = 935, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogNeutralizerOnYouBleedReach { get; set; }
		[JsonProperty(Order = 936, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogNeutralizerOnYouBleedStrength { get; set; }
		[JsonProperty(Order = 937, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogNeutralizerOnYouBleedColor { get; set; }
		[JsonProperty(Order = 938, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogNosferatuOnYouBleedReach { get; set; }
		[JsonProperty(Order = 939, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogNosferatuOnYouBleedStrength { get; set; }
		[JsonProperty(Order = 940, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogNosferatuOnYouBleedColor { get; set; }
		[JsonProperty(Order = 941, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogDecloakEffectBleedReach { get; set; }
		[JsonProperty(Order = 942, NullValueHandling = NullValueHandling.Ignore)]
		public double? GameLogDecloakEffectBleedStrength { get; set; }
		[JsonProperty(Order = 943, NullValueHandling = NullValueHandling.Ignore)]
		public Color? GameLogDecloakEffectBleedColor { get; set; }
		// The order of the status effects' bleeds: the seven kind names, first the one whose bleed shows over the others'. Unset (null) is
		// the default order, and the key is written only once the player's order differs from it. What a file holds is read by BleedOrder's
		// rule, which drops an unknown name and adds a missing one. After the bleeds' keys, whose rows it orders
		[JsonProperty(Order = 944, NullValueHandling = NullValueHandling.Ignore)]
		public List<string> GameLogStatusEffectOrder { get; set; }

		[JsonProperty(Order = 501)]
		public bool ShowThumbnailOverlays { get; set; }
		[JsonProperty(Order = 406)]
		public bool ShowThumbnailFrames { get; set; }
		// Written after HideActiveClientThumbnail (Order 105), as the General page lists it; the orders that followed (106 to 114) moved up by one
		[JsonProperty(Order = 106)]
		public bool LockThumbnailLocation { get; set; }
		[JsonProperty(Order = 407)]
		public bool ThumbnailSnapToGrid { get; set; }
		[JsonProperty(Order = 408)]
		public int ThumbnailSnapToGridSizeX { get; set; }
		[JsonProperty(Order = 409)]
		public int ThumbnailSnapToGridSizeY { get; set; }

		[JsonProperty(Order = 509)]
		public bool EnableActiveClientHighlight { get; set; }
		[JsonProperty(Order = 511)]
		public OutlineStyle ActiveClientHighlightDashStyle { get; set; }
		[JsonProperty(Order = 510)]
		public Color ActiveClientHighlightColor { get; set; }
		[JsonProperty(Order = 405)]
		public Color PreventPreviewColor { get; set; }
		// The overwrite's image: a file the player picked, stretched over the whole preview in place of PreventPreviewColor's fill.
		// Empty (null in a hand-edited file) is none; a file that is missing or will not decode shows the colour. The last key of
		// the Previews page: its control is the page's last entry in the registry (SettingControls). Written only when there is
		// one, so a profile without an image keeps the keys it had before
		[JsonProperty(Order = 418)]
		public string PreventPreviewImage { get; set; }
		public bool ShouldSerializePreventPreviewImage() => !string.IsNullOrEmpty(this.PreventPreviewImage);
		[JsonProperty(Order = 504)]
		public Color OverlayLabelColor { get; set; }
		[JsonProperty(Order = 505)]
		public Color OverlayLabelOutlineColor { get; set; }
		[JsonProperty(Order = 506)]
		public int OverlayLabelOutlineSize { get; set; }

		[JsonProperty(Order = 514)]
		public Color SystemNameLabelColor { get; set; }
		[JsonProperty(Order = 515)]
		public Color SystemNameLabelOutlineColor { get; set; }
		[JsonProperty(Order = 516)]
		public int SystemNameLabelOutlineSize { get; set; }
		[JsonProperty(Order = 507)]
		public Font OverlayLabelFont { get; set; }
		[JsonProperty(Order = 517)]
		public Font SystemNameLabelFont { get; set; }

		// The Custom Label's own look: the per-character text of PerClientLabels is drawn only while this is on, in this font,
		// colour and outline. A label set while it is off is kept, not drawn
		[JsonProperty(Order = 518)]
		public bool ClientLabelEnabled { get; set; }
		[JsonProperty(Order = 521)]
		public int ClientLabelOutlineSize { get; set; }
		// Written only when off their defaults, so a profile that never touched the card keeps the keys it had before (and follows a later
		// change of the defaults). The colours and the font are held as set (null: the default, which the properties answer) and written
		// when set
		public bool ShouldSerializeClientLabelEnabled() => this.ClientLabelEnabled;
		public bool ShouldSerializeClientLabelOutlineSize() => this.ClientLabelOutlineSize != 1;

		private Color? _clientLabelColor;
		private Color? _clientLabelOutlineColor;
		private Font _clientLabelFont;
		// What the font answers while none is set: made once, as the settings read it at every refresh
		private Font _defaultClientLabelFont;

		[JsonProperty("ClientLabelColor", Order = 519, NullValueHandling = NullValueHandling.Ignore)]
		internal Color? ClientLabelColorSaved
		{
			get => this._clientLabelColor;
			set => this._clientLabelColor = value;
		}

		[JsonProperty("ClientLabelOutlineColor", Order = 520, NullValueHandling = NullValueHandling.Ignore)]
		internal Color? ClientLabelOutlineColorSaved
		{
			get => this._clientLabelOutlineColor;
			set => this._clientLabelOutlineColor = value;
		}

		[JsonProperty("ClientLabelFont", Order = 522, NullValueHandling = NullValueHandling.Ignore)]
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
		[JsonProperty(Order = 701)]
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

		[JsonProperty(Order = 512)]
		public int ActiveClientHighlightThickness { get; set; }

		[JsonProperty("LoginThumbnailLocation", Order = 220)]
		public Point LoginThumbnailLocation { get; set; }
		[JsonProperty("CoreAfffinity", Order = 214)]
		public bool CoreAffinity { get; set; }
		[JsonProperty(Order = 906)]
		private Dictionary<string, Dictionary<string, Point>> PerClientLayout { get; set; }
		[JsonProperty(Order = 907)]
		private Dictionary<string, Point> FlatLayout { get; set; }
		[JsonProperty(Order = 908)]
		private Dictionary<string, ClientLayout> ClientLayout { get; set; }
		[JsonProperty(Order = 203)]
		private Dictionary<string, string> ClientHotkey { get; set; }
		[JsonProperty(Order = 301)]
		public List<string> MinimizeAllClientsHotkeys { get; set; }
		[JsonProperty(Order = 302)]
		public List<string> RefreshMinimizedClientsHotkeys { get; set; }
		[JsonProperty(Order = 303)]
		public List<string> ToggleHideAllPreviewsHotkeys { get; set; }
		[JsonProperty(Order = 304)]
		public List<string> ToggleHotkeysHotkeys { get; set; }
		// Hotkeys off while typing in a text box outside EVE (CaretDisable), and while neither a client nor EVE-O is in front
		// (ContextualDisable, off by default by design: a profile that does not set it has the keys act everywhere); see HotkeyHold
		[JsonProperty(Order = 306, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(true)]
		public bool CaretDisable { get; set; }
		[JsonProperty(Order = 305, DefaultValueHandling = DefaultValueHandling.Ignore), System.ComponentModel.DefaultValue(false)]
		public bool ContextualDisable { get; set; }
		[JsonProperty(Order = 204)]
		private Dictionary<string, bool> DisableThumbnail { get; set; }
		[JsonProperty(Order = 206)]
		private List<string> PriorityClients { get; set; }
		[JsonProperty(Order = 601)]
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
			return !string.IsNullOrEmpty(currentClient) && !string.IsNullOrEmpty(marker)
				&& this.PerClientRefusedMarkers.TryGetValue(currentClient, out List<string> refused)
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