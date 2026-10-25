using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using EveOPreview.Configuration;

namespace EveOPreview.View
{
	// How inactive clients are handled (setup wizard screen 3, settings GUI plan 3.10). DecideLater changes nothing
	public enum WizardSwitchingChoice
	{
		MinimizeAndPrepare,
		KeepOpen,
		DecideLater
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
		// The first keys of the cycle group the wizard writes to (None when it has no key yet)
		public Keys ForwardKey { get; set; }
		public Keys BackwardKey { get; set; }
	}

	public partial interface IMainFormView
	{
		Action SetupWizardRequested { get; set; }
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
		// Screen 4
		Action<WizardPreviewSize> WizardPreviewSizeChosen { get; set; }
		Action<int> WizardOpacityChosen { get; set; }
		Action<bool> WizardSnapChosen { get; set; }
		// Screen 5: Show advanced options, and the button that closes the wizard and opens the Characters page
		Action<bool> WizardShowAdvancedChosen { get; set; }
		Action WizardOpenCharactersRequested { get; set; }
		// Screen 5's list: what is set, read back from the settings
		Func<IReadOnlyList<string>> WizardSummaryRequested { get; set; }

		// Shows the wizard, modal, until the player closes it, starting from this state
		void ShowSetupWizard(WizardState state);
		// After the import panel's Bring in: the titles of the characters it brought in, in the import's order (the wizard's
		// screen 3 offers them as one cycle group). Does nothing while the wizard is not open
		void SetWizardImported(IReadOnlyList<string> titles);
		// The wizard's group boxes: ticked or not, and the first keys of the group, as they are set now
		void SetWizardCycleGroup(bool on, Keys forward, Keys backward);
		// First start: a config of 9.x.x.x or newer was found at this path (written by that version). true: use it; false: run the
		// setup wizard instead. A plain yes/no question; the wizard redesign puts a screen of its own here
		bool ConfirmUseFoundConfig(string path, string appVersion);
		// Selects the Characters page
		void ShowCharactersPage();
	}
}
