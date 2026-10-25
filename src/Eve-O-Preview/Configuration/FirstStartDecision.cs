using System;
using System.Collections.Generic;

namespace EveOPreview.Configuration
{
	public enum FirstStartAction
	{
		// Not a first start (profiles existed), or the setup wizard already ran: nothing to offer
		Nothing,
		// A first start and no config of 9.x.x.x or newer was found: the setup wizard runs
		RunWizard,
		// A first start and a config of 9.x.x.x or newer was found elsewhere: the user is asked to use it or run the wizard
		OfferFoundConfig
	}

	// A profile file of EVE-O 9.x.x.x or newer, found outside the folder this start uses
	public sealed class FoundConfig
	{
		public FoundConfig(string path, string appVersion, DateTime lastWritten)
		{
			this.Path = path;
			this.AppVersion = appVersion;
			this.LastWritten = lastWritten;
		}

		public string Path { get; }

		// The stamp in the file (AppVersionStamp)
		public string AppVersion { get; }

		public DateTime LastWritten { get; }
	}

	// What the first start does, decided by ConfigurationStorage.Load; the presenter acts on it (step 1 of the wizard redesign:
	// the decision and a minimal prompt; the screens come with step 2)
	public sealed class FirstStartDecision
	{
		public static readonly FirstStartDecision Nothing = new FirstStartDecision(FirstStartAction.Nothing, null);

		public static readonly FirstStartDecision RunWizard = new FirstStartDecision(FirstStartAction.RunWizard, null);

		public FirstStartDecision(FirstStartAction action, FoundConfig found, IReadOnlyList<string> olderConfigs = null)
		{
			this.Action = action;
			this.Found = found;
			this.OlderConfigs = olderConfigs ?? Array.Empty<string>();
		}

		public FirstStartAction Action { get; }

		// Set for OfferFoundConfig only
		public FoundConfig Found { get; }

		// Files of an older EVE-O (before 9), or of upstream EVE-O, found in the places looked at: the legacy EVE-O-Preview.json /
		// "EVE-O Preview.json" next to the exe or in the config folder, and profiles of the other Profiles folder with no stamp
		// of 9 or newer. Never taken over; the wizard names them so the user can bring one in on purpose. Empty when none
		public IReadOnlyList<string> OlderConfigs { get; }
	}
}
