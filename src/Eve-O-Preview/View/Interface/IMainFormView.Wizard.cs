using System;
using System.Collections.Generic;
using System.Drawing;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// What Step 5's size reports when Next writes a fresh profile's suggested size: the size shown and whether the ratio is locked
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

	// What Step 5's size opens with, read from the presenter whenever the step is shown: the settings as they are now, except on a fresh
	// profile, where it is the suggested shape at the width 384 (WriteOnNext: Next writes it, as the step shows it). ClientArea is the most
	// common client-area size of the running EVE clients, Monitor the main monitor's size; either is null when unknown. Characters is how
	// many previews the example draws
	public sealed class WizardPreviewSizeSource
	{
		public Size Size { get; set; } = new Size(384, 216);
		public bool Locked { get; set; }
		public Size Minimum { get; set; } = new Size(64, 36);
		public Size Maximum { get; set; } = new Size(960, 540);
		public Size? ClientArea { get; set; }
		public Size? Monitor { get; set; }
		public int Characters { get; set; } = 1;
		// The monitor the saved size was chosen for; empty for a profile that has none
		public string SavedMonitor { get; set; }
		public bool WriteOnNext { get; set; }
	}

	// One cycle group as Step 7's summary names it: its name, its members' count and each direction's first key as shown (null: none)
	public sealed class WizardSummaryGroup
	{
		public string Name { get; set; }
		public int Members { get; set; }
		public string Forward { get; set; }
		public string Backward { get; set; }
	}

	// What Step 7's "This is set now" says, read back from the settings when the step shows (what a restart would find)
	public sealed class WizardSummary
	{
		public string Language { get; set; } = "en-US";
		public AppTheme Theme { get; set; }
		public IReadOnlyList<WizardSummaryGroup> Groups { get; set; } = Array.Empty<WizardSummaryGroup>();
		public bool MinimizeInactive { get; set; }
		public bool Prewarm { get; set; }
		public Size PreviewSize { get; set; }
		public int OpacityPercent { get; set; }
		public bool SnapToGrid { get; set; }
		public bool ActiveClient { get; set; }
		public bool KeepCharacter { get; set; }
		public bool TellApart { get; set; }
		public bool IntelEnabled { get; set; }
		public bool IntelHidden { get; set; }
		public bool DotlanEnabled { get; set; }
		public bool DotlanHidden { get; set; }
		public DotlanPage DotlanPage { get; set; }
	}

	// What the wizard shows when it opens, pushed whole by the presenter: the settings as they are now (every step starts from what is set,
	// and writes nothing until the player acts)
	public sealed class WizardState
	{
		public string Language { get; set; } = "en-US";
		public AppTheme Theme { get; set; } = AppTheme.Dark;
		// The update check (app-wide, on by default): Step 1's "Disable notifications about available updates." shows ticked when it is off
		public bool CheckForUpdates { get; set; } = true;
		// Step 1's "Disable any log related features" (AppSettings.DisableGameLogFeatures, off by default)
		public bool DisableGameLogFeatures { get; set; }
		// Step 6's "Character Selection Screen support": keep the character after log-off and tell login screens apart, both on
		public bool LoginScreenSupport { get; set; }
		// Where the settings are kept now and the folder (Step 7's storage card), and the exe's folder (its messages name it)
		public StorageLocationSource Storage { get; set; } = StorageLocationSource.ApplicationDirectory;
		public string ExeFolder { get; set; }
		// The first start's offer: a config of EVE-O 9.x.x.x or newer was found at this path (null: none); the wizard opens on it
		public string FoundPath { get; set; }
		public string FoundAppVersion { get; set; }
		// Step 5 asks for what its size opens with whenever it is shown (null: the defaults of WizardPreviewSizeSource, as a test builds a
		// bare state)
		public Func<WizardPreviewSizeSource> PreviewSizeRequested { get; set; }
		// True when the view dropped the deferred wizard show before it ever opened (e.g. window hidden or closing before its turn)
		public bool WasNotShown { get; set; }
	}

	// What the storage did when Finish kept the settings next to EVE-BridgeView.exe: done, a file not copied, the folder not writable, or the
	// folder holding profiles already (their names), which Finish asks about first
	public enum WizardPortableOutcome
	{
		Done,
		CopyFailed,
		NotWritable,
		HasProfiles,
	}

	public partial interface IMainFormView
	{
		Action SetupWizardRequested { get; set; }
		// The found screen: bring the found settings in; true when it worked (the wizard closes)
		Func<bool> WizardFoundUseRequested { get; set; }
		// The found screen: keep the found settings available in the profile list (not active); Step 1 follows
		Func<bool> WizardFoundKeepRequested { get; set; }
		// The found screen: delete the found settings to the Recycle Bin; Step 1 follows
		Func<bool> WizardFoundDeleteRequested { get; set; }
		// Step 6's "Character Selection Screen support": (keep the character after log-off, tell login screens apart)
		Action<bool, bool> WizardLoginChosen { get; set; }
		// Step 7: keep the settings next to EVE-BridgeView.exe ticked or not
		Action<bool> WizardPortableChosen { get; set; }
		// Finish: the settings go next to EVE-BridgeView.exe where it is ticked (replace: the profiles there are replaced, after the question);
		// what came of it, the profiles already there with HasProfiles
		Func<bool, (WizardPortableOutcome Outcome, IReadOnlyList<string> Profiles)> WizardFinishRequested { get; set; }
		// Step 1: the language (applied at once, so the rest is translated) and the theme
		Action<string> WizardLanguageChosen { get; set; }
		Action<AppTheme> WizardThemeChosen { get; set; }
		// Step 1: "Disable any log related features" ticked (true) or unticked
		Action<bool> WizardGameLogFeaturesDisabledChosen { get; set; }
		// Step 5's Next on a fresh profile: the suggested size and lock, written as shown
		Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		// The Previews page's saved monitor for the size: empty when none
		string ThumbnailSizeMonitor { get; set; }
		// Step 7's summary: what is set, read back from the settings
		Func<WizardSummary> WizardSummaryRequested { get; set; }
		// Shows the wizard, modal, until the player closes it, starting from this state. On a shown window it opens on the next message-loop
		// turn, so this returns before it has opened: closed is called once, when the wizard has closed (or was never shown), however it ended
		void ShowSetupWizard(WizardState state, Action closed);
		// The refusal of the game log features was lifted (set) behind Step 1's box, which shows it now. Does nothing while the wizard is not
		// open
		void SetWizardGameLogFeaturesDisabled(bool disabled);
		// The found settings could not be loaded, or not all of them deleted: the drawn message (its approved rows)
		void ShowWizardFoundNotLoaded();
		void ShowWizardFoundNotDeleted();
	}
}
