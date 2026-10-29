using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;
using EveOPreview.Configuration.Import;

namespace EveOPreview.View
{
	// How inactive clients are handled (setup wizard screen 3, settings GUI plan 3.10). Mixed is the two settings differing, as an imported profile can have them: neither is ticked
	public enum WizardSwitchingChoice
	{
		MinimizeAndPrepare,
		KeepOpen,
		Mixed
	}

	// The preview sizes screen 4 offers. Custom is a size that is none of the three (it is shown with no choice ticked)
	public enum WizardPreviewSize
	{
		Small,
		Medium,
		Large,
		Custom
	}

	// The three sizes of screen 4 (plan 3.10): small 192 x 108, medium 384 x 216, large 576 x 324
	public static class WizardPreviewSizes
	{
		public static readonly Size Small = new Size(192, 108);
		public static readonly Size Medium = new Size(384, 216);
		public static readonly Size Large = new Size(576, 324);

		// The size of a choice; null for Custom, which is no size to write
		public static Size? SizeOf(WizardPreviewSize choice)
		{
			switch (choice)
			{
				case WizardPreviewSize.Small:
					return WizardPreviewSizes.Small;
				case WizardPreviewSize.Medium:
					return WizardPreviewSizes.Medium;
				case WizardPreviewSize.Large:
					return WizardPreviewSizes.Large;
				default:
					return null;
			}
		}

		public static WizardPreviewSize Of(Size size)
		{
			if (size == WizardPreviewSizes.Small)
			{
				return WizardPreviewSize.Small;
			}

			if (size == WizardPreviewSizes.Medium)
			{
				return WizardPreviewSize.Medium;
			}

			return (size == WizardPreviewSizes.Large) ? WizardPreviewSize.Large : WizardPreviewSize.Custom;
		}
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
		public WizardPreviewSize PreviewSize { get; set; } = WizardPreviewSize.Custom;
		// The opacity of the previews in percent (the track bar's own unit)
		public int OpacityPercent { get; set; } = 100;
		public bool SnapToGrid { get; set; }
		public bool ShowAdvancedOptions { get; set; }
		// The keys the Cycle keys screen shows for the first cycle group: its first keys (None: an empty box)
		public Keys ForwardKey { get; set; }
		public Keys BackwardKey { get; set; }
		public bool HideActiveClientPreview { get; set; }
		// The Cycle keys screen's "Keys act only while EVE or EVE-O is in front" (ContextualDisable, off by default)
		public bool OutsideCheck { get; set; }
		// The Previews screen's Highlight active client (EnableActiveClientHighlight, off by default)
		public bool HighlightActiveClient { get; set; }
		// The Switching screen's ticked choice: the settings as they are (Keep clients open by default)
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
		// The Previews screen: hide the preview of the client in front
		Action<bool> WizardHideActiveChosen { get; set; }
		// The Previews screen: Highlight active client
		Action<bool> WizardHighlightActiveChosen { get; set; }
		// The Done screen: keep the settings next to EVE-O (portable) ticked or not; done when the wizard closes
		Action<bool> WizardPortableChosen { get; set; }
		// Screen 1: the language (applied at once, so the rest is translated) and the theme
		Action<string> WizardLanguageChosen { get; set; }
		Action<AppTheme> WizardThemeChosen { get; set; }
		// Screen 3: how inactive clients are handled, the previews' place, and the one cycle group of the characters brought in
		Action<WizardSwitchingChoice> WizardSwitchingChosen { get; set; }
		Action<bool> WizardPreviewsOnTopChosen { get; set; }
		// The group's box ticked or unticked: the characters brought in join the group, or leave it again
		Action<bool> WizardCycleGroupChosen { get; set; }
		// (isForward, key): a key typed into one of the group's boxes; the presenter refuses a key something else holds
		Action<bool, Keys> WizardCycleKeyChosen { get; set; }
		// Next on the Cycle keys screen (the group's box ticked or not): with both boxes empty, the group the wizard made gets the
		// default keys
		Action<bool> WizardCycleKeysNext { get; set; }
		// The Done screen's note on the keys the wizard's group got by itself (null: none were given)
		Func<string> WizardCycleKeysNoticeRequested { get; set; }
		// Screen 4
		Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		Action<int> WizardOpacityChosen { get; set; }
		Action<bool> WizardSnapChosen { get; set; }
		// Screen 5: Show advanced options, and the button that closes the wizard and opens the Characters page
		Action<bool> WizardShowAdvancedChosen { get; set; }
		Action WizardOpenCharactersRequested { get; set; }
		// Screen 5's list: what is set, read back from the settings
		Func<IReadOnlyList<string>> WizardSummaryRequested { get; set; }
		// The Setup by hand screen: a character name typed, or the open clients requested
		Action<string> WizardManualCharacterAdded { get; set; }
		Func<IReadOnlyList<string>> WizardClientWindowsRequested { get; set; }

		// Shows the wizard, modal, until the player closes it, starting from this state. On a shown window it opens on the next
		// message-loop turn, so this returns before it has opened: closed is called once, when the wizard has closed (or was
		// never shown), however it ended
		void ShowSetupWizard(WizardState state, Action closed);
		// After the import panel's Bring in: the titles of the characters it brought in, in the import's order (the wizard's
		// screen 3 offers them as one cycle group). Does nothing while the wizard is not open
		void SetWizardImported(IReadOnlyList<string> titles);
		// The wizard's group boxes: ticked or not, and the first keys of the group, as they are set now
		void SetWizardCycleGroup(bool on, Keys forward, Keys backward);
		// Selects the Characters page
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
