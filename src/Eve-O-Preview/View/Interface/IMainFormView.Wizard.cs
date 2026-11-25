using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// How inactive clients are handled (setup wizard Switching page, settings GUI plan 3.10): the page's two choices, which are two settings.
	// Minimize is MinimizeInactiveClients (the first radio against the second); Prewarm is UnminimizeNextInCycle (the box under the first
	// radio), which only has an effect with Minimize. A profile with minimize on and prewarm off is a choice of its own
	public readonly struct WizardSwitchingChoice : IEquatable<WizardSwitchingChoice>
	{
		public WizardSwitchingChoice(bool minimize, bool prewarm)
		{
			this.Minimize = minimize;
			this.Prewarm = prewarm;
		}

		public bool Minimize { get; }
		public bool Prewarm { get; }

		// The second radio: clients are not minimized, and nothing is prewarmed
		public static WizardSwitchingChoice KeepOpen => new WizardSwitchingChoice(false, false);
		// The first radio with its box ticked
		public static WizardSwitchingChoice MinimizeAndPrepare => new WizardSwitchingChoice(true, true);

		public bool Equals(WizardSwitchingChoice other)
		{
			return (this.Minimize == other.Minimize) && (this.Prewarm == other.Prewarm);
		}

		public override bool Equals(object obj)
		{
			return (obj is WizardSwitchingChoice other) && this.Equals(other);
		}

		public override int GetHashCode()
		{
			return (this.Minimize ? 2 : 0) | (this.Prewarm ? 1 : 0);
		}
	}

	// What the Previews screen's size editor reports when the player changes something: the size now shown and whether the ratio is locked
	public readonly struct WizardPreviewSize
	{
		public WizardPreviewSize(Size size, bool locked, string monitorName = null)
		{
			this.Size = size;
			this.Locked = locked;
			this.MonitorName = monitorName;
		}

		public Size Size { get; }
		public bool Locked { get; }
		// The device name of the monitor the shown shape is "like"; null when the shape is not one of the monitors'
		public string MonitorName { get; }
	}

	// What the Previews screen's size editor opens with, read from the presenter whenever the screen is shown: the settings as they are
	// now, except on a fresh profile, where it is the suggested shape at the width 384 (WriteOnNext: Next writes it, as the screen shows
	// it). ClientArea is the most common client-area size of the running EVE clients, Monitor the main monitor's size (the shapes "Like my
	// EVE window" and "Like my main monitor"); either is null when unknown. Characters is how many previews the example box draws
	public sealed class WizardPreviewSizeSource
	{
		public Size Size { get; set; } = new Size(384, 216);
		public bool Locked { get; set; }
		public Size Minimum { get; set; } = new Size(192, 108);
		public Size Maximum { get; set; } = new Size(960, 540);
		public Size? ClientArea { get; set; }
		public Size? Monitor { get; set; }
		public int Characters { get; set; } = 1;
		// The monitor the saved size was chosen for; empty for a profile that has none
		public string SavedMonitor { get; set; }
		public bool WriteOnNext { get; set; }
	}

	// What the Login screens page's Dotlan section shows, read from the presenter whenever the page is shown: the Dotlan button's page and
	// its two keys as the profile has them (None: an empty box). the two hide boxes and the intel paste key too
	public sealed class WizardRoutingSource
	{
		public DotlanPage DotlanPage { get; set; }
		public Keys DotlanSystemKey { get; set; }
		public Keys DotlanClipboardKey { get; set; }
		public bool IntelButtonHidden { get; set; }
		public Keys IntelClipboardKey { get; set; }
		public bool DotlanButtonHidden { get; set; }
	}

	// What the wizard shows when it opens, pushed whole by the presenter: the settings as they are now (every screen starts from
	// what is set, and writes nothing until the player acts)
	public sealed class WizardState
	{
		public string Language { get; set; } = "en-US";
		public AppTheme Theme { get; set; } = AppTheme.Dark;
		// The import panel of screen 2, nothing listed (the player clicks Look)
		public CharacterImportState Import { get; set; } = new CharacterImportState();
		public bool PreviewsOnTop { get; set; }
		// The Previews screen's size editor asks for what it opens with whenever the screen is shown (null: the defaults of
		// WizardPreviewSizeSource, as a test builds a bare state)
		public Func<WizardPreviewSizeSource> PreviewSizeRequested { get; set; }
		// The opacity of the previews in percent (the track bar's own unit)
		public int OpacityPercent { get; set; } = 100;
		public bool SnapToGrid { get; set; }
		public bool ShowAdvancedOptions { get; set; }
		// The update check (app-wide, on by default): the first screen's "Disable notifications about available updates." shows ticked
		// when it is off
		public bool CheckForUpdates { get; set; } = true;
		// The first screen's "Disable all game log related features" (AppSettings.DisableGameLogFeatures, off by default)
		public bool DisableGameLogFeatures { get; set; }
		// Minimize to tray (a profile setting, off by default): the Done screen adds that closing the window ends EVE-O only while it is off
		public bool MinimizeToTray { get; set; }
		// The keys the Cycle keys screen shows for the first cycle group: its first keys (None: an empty box)
		public Keys ForwardKey { get; set; }
		public Keys BackwardKey { get; set; }
		public bool HideActiveClientPreview { get; set; }
		// The Switching screen's "Hotkeys should be disabled while I'm using other applications ..." (ContextualDisable, off by default)
		public bool OutsideCheck { get; set; }
		// The Previews screen's Highlight active client (EnableActiveClientHighlight, on by default)
		public bool HighlightActiveClient { get; set; }
		// The Switching screen's choice: the two settings as they are (minimize off and prewarm off by default)
		public WizardSwitchingChoice Switching { get; set; } = WizardSwitchingChoice.KeepOpen;
		public bool KeepCharacterAfterLogOff { get; set; }
		public bool TellLoginScreensApart { get; set; }
		// Where the profiles are kept now (the Done screen offers the opt-out only for the AppData default, and shows it done for next to the exe)
		public StorageLocationSource Storage { get; set; } = StorageLocationSource.ApplicationDirectory;
		// The first start's offer: a config of EVE-O 9.x.x.x or newer was found at this path (null: none); the wizard opens on it
		public string FoundPath { get; set; }
		public string FoundAppVersion { get; set; }
		// Older configs found and never taken over (FirstStartDecision.OlderConfigs); the first screen names them
		public IReadOnlyList<string> OlderConfigs { get; set; } = Array.Empty<string>();
		// The standalone "Bring characters in" screen of the Setup page instead of the whole wizard: the first screen's three ways without
		// the language and the theme, and the character screen of the way ticked, nothing else
		public bool BringCharactersInOnly { get; set; }
	}

	public partial interface IMainFormView
	{
		Action SetupWizardRequested { get; set; }
		// The first screen: how the player starts (the screens that follow are the way's)
		Action<WizardWay> WizardWayChosen { get; set; }
		// The Bring in settings screen: the profile import for a file of the list (the path), or for a file the player picks (null)
		Action<string> WizardBringInRequested { get; set; }
		// The Bring in settings screen's "Other folder": the profile import for a folder the player picks
		Action WizardBringInFolderRequested { get; set; }
		// The Bring in settings screen's list: the settings files found on this PC
		Func<IReadOnlyList<DiscoveredConfigFile>> WizardImportFilesRequested { get; set; }
		// The found config screen: bring the found settings in; true when it worked (the wizard closes)
		Func<bool> WizardFoundUseRequested { get; set; }
		// The found config screen: keep the found settings available in the profile list (not active); goes to normal screens
		Func<bool> WizardFoundKeepRequested { get; set; }
		// The found config screen: delete the found settings to Recycle Bin; goes to normal screens
		Func<bool> WizardFoundDeleteRequested { get; set; }
		// The Login screens screen: (keep the character after log-off, tell login screens apart)
		Action<bool, bool> WizardLoginChosen { get; set; }
		// The Login screens screen's intel and Dotlan sections: what they show, read whenever the screen is shown, and their writes, as
		// the Intel page's cards write
		Func<WizardRoutingSource> WizardRoutingRequested { get; set; }
		Action<bool> WizardIntelRoutingChosen { get; set; }
		Action<bool> WizardDotlanRoutingChosen { get; set; }
		Action<DotlanPage> WizardDotlanPageChosen { get; set; }
		Action<DotlanAction, Keys> WizardDotlanHotkeyChosen { get; set; }
		// Their hide boxes and the intel paste key's box, written as the Intel page's cards write them
		Action<bool> WizardIntelHideChosen { get; set; }
		Action<Keys> WizardIntelHotkeyChosen { get; set; }
		Action<bool> WizardDotlanHideChosen { get; set; }
		// The Previews screen: hide the preview of the client in front
		Action<bool> WizardHideActiveChosen { get; set; }
		// The Previews screen: Highlight active client
		Action<bool> WizardHighlightActiveChosen { get; set; }
		// The Done screen: keep the settings next to EVE-O (portable) ticked or not; done when the wizard closes
		Action<bool> WizardPortableChosen { get; set; }
		// Screen 1: the language (applied at once, so the rest is translated) and the theme
		Action<string> WizardLanguageChosen { get; set; }
		Action<AppTheme> WizardThemeChosen { get; set; }
		// Screen 1: "Disable all game log related features" ticked (true) or unticked
		Action<bool> WizardGameLogFeaturesDisabledChosen { get; set; }
		// Screen 3: how inactive clients are handled, and the previews' place
		Action<WizardSwitchingChoice> WizardSwitchingChosen { get; set; }
		Action<bool> WizardPreviewsOnTopChosen { get; set; }
		// (row, isForward, key): a key typed into one of a Cycle keys row's boxes (the row is the group's place in the profile's groups); the
		// presenter refuses a key something else holds
		Action<int, bool, Keys> WizardCycleKeyChosen { get; set; }
		// Next on the Cycle keys screen: for each group the wizard made, with both boxes empty, it gets the default keys
		Action WizardCycleKeysNext { get; set; }
		// The Done screen's note on the keys the groups the wizard made got by themselves (null: none were given)
		Func<string> WizardCycleKeysNoticeRequested { get; set; }
		// Screen 4: the size editor's size and lock
		Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		// The Previews page's saved monitor for the size editor: empty when none
		string ThumbnailSizeMonitor { get; set; }
		Action<int> WizardOpacityChosen { get; set; }
		Action<bool> WizardSnapChosen { get; set; }
		// Screen 5: Show advanced options, and the "Where next?" choice that closes the wizard as finished and opens that page (the
		// page's key, e.g. "CharactersTabPage")
		Action<bool> WizardShowAdvancedChosen { get; set; }
		Action<string> WizardOpenPageRequested { get; set; }
		// Screen 5: the key of the page Finish goes to, which the list marks as recommended (read whenever the screen is shown)
		Func<string> WizardRecommendedPageRequested { get; set; }
		// Screen 5's list: what is set, read back from the settings
		Func<IReadOnlyList<string>> WizardSummaryRequested { get; set; }
		// The Setup by hand screen: a character name typed, or the open clients requested
		Action<string> WizardManualCharacterAdded { get; set; }
		Func<IReadOnlyList<string>> WizardClientWindowsRequested { get; set; }

		// Shows the wizard, modal, until the player closes it, starting from this state. On a shown window it opens on the next
		// message-loop turn, so this returns before it has opened: closed is called once, when the wizard has closed (or was
		// never shown), however it ended
		void ShowSetupWizard(WizardState state, Action closed);
		// After the import panel's Bring in: the titles of the characters it brought in, in the import's order (the Cycle groups screen puts
		// them in a group). Does nothing while the wizard is not open
		void SetWizardImported(IReadOnlyList<string> titles);
		// Selects the Characters page (the standalone Bring characters in screen lands there; the wizard goes through ShowPage)
		void ShowCharactersPage();
		// Asks which of the profiles a file brought in to use (the player's choice, or null when the player leaves it). A dialog over the wizard
		string PromptWizardProfilePick(IReadOnlyList<string> names);
		// After a profile was brought in and made active: every screen shows its settings (state), and says whose they are
		void SetWizardImportedProfile(WizardState state, string profileName);
		// The line on the Bring in settings screen that says what the last try did (empty: nothing yet)
		void SetWizardBringInStatus(string text);
		// Pushes the list of recognized EVE client windows to the wizard while open
		void UpdateWizardClientWindows(IReadOnlyList<string> titles);
		// The Setup page's "Bring characters in..." button: the standalone screen (ShowSetupWizard with WizardState.BringCharactersInOnly)
		Action BringCharactersInRequested { get; set; }
		// The standalone screen's character screen has done its work (the characters came in, or a profile was brought in and is active):
		// the screen closes as finished and the window lands on the Characters page. Does nothing while it is not open
		void CompleteBringCharactersIn();
	}
}
