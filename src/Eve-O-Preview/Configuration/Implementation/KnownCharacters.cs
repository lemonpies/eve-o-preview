using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.Services;

namespace EveOPreview.Configuration
{
	// What a title is, from the title alone (settings GUI plan 4.1, the Kind column)
	public enum KnownCharacterKind
	{
		// "EVE - Name"
		Character,
		// "EVE Frontier - Name"
		FrontierCharacter,
		// "EVE", the name every login screen shares
		LoginScreens,
		// Anything else: an entry's name, a window title or a program key of another program
		OtherProgram
	}

	// One row of the Characters page: a title EVE-O knows, and what is known about it
	public sealed class KnownCharacter
	{
		public KnownCharacter(string title, bool isOpen, bool hasSettings)
		{
			this.Title = title;
			this.Kind = KnownCharacters.KindOf(title);
			this.IsOpen = isOpen;
			this.HasSettings = hasSettings;
		}

		public string Title { get; }
		public KnownCharacterKind Kind { get; }
		// A client with this title is open now
		public bool IsOpen { get; }
		// One of the 21 per-client settings of the profile holds the title (ThumbnailConfiguration.HasAnyClientSetting)
		public bool HasSettings { get; }
	}

	// Who is known (settings GUI plan 4.1): the union of the open clients, every title a per-client setting holds, the
	// characters the launcher identity store has named while the launcher-log route is on, and the names other programs'
	// windows go by (GUI G7 step 1). No list of its own is kept: it is built when asked. Forget is ThumbnailConfiguration.ForgetClient.
	public static class KnownCharacters
	{
		private const string CharacterTitlePrefix = "EVE - ";
		private const string FrontierTitlePrefix = "EVE Frontier - ";
		// The exact titles EVE-O used to seed a new profile with (ThumbnailConfiguration.Defaults.cs previously): two sets of example
		// characters and the only member of each legacy group 3 to 5. Exact, so a real character called "Example ..." is none
		private static readonly FrozenSet<string> ExampleTitles = new[]
		{
			"EVE - Example DPS Toon 1", "EVE - Example DPS Toon 2", "EVE - Example DPS Toon 3",
			"EVE - Example Logi Toon 1", "EVE - Example Scout Toon 2", "EVE - Example Tackle Toon 3",
			"EVE - Example Toon 1", "EVE - Example Toon 2",
			"EVE - cycle group 3", "EVE - cycle group 4", "EVE - cycle group 5"
		}.ToFrozenSet(StringComparer.Ordinal);

		// The kind of a title, by the test WindowIdentity.LooksLikeEve uses (trimmed, any case)
		public static KnownCharacterKind KindOf(string title)
		{
			string trimmed = (title ?? "").Trim();
			if (string.Equals(trimmed, WindowIdentity.LoginTitle, StringComparison.OrdinalIgnoreCase))
			{
				return KnownCharacterKind.LoginScreens;
			}

			if (trimmed.StartsWith(KnownCharacters.FrontierTitlePrefix, StringComparison.OrdinalIgnoreCase))
			{
				return KnownCharacterKind.FrontierCharacter;
			}

			return trimmed.StartsWith(KnownCharacters.CharacterTitlePrefix, StringComparison.OrdinalIgnoreCase) ? KnownCharacterKind.Character : KnownCharacterKind.OtherProgram;
		}

		// A title older profiles were seeded with (taken out when a profile loads, ThumbnailConfiguration.RemoveExampleCharacters): one of the 11 exact titles
		public static bool IsExample(string title)
		{
			return (title != null) && KnownCharacters.ExampleTitles.Contains(title);
		}

		// The character name of a title "EVE - Name", or null for the login screen's title and any other. As the launcher route
		// reads a title (ThumbnailManager.CharacterOfTitle): the prefix exactly, the name trimmed
		public static string NameOfTitle(string title)
		{
			if (string.IsNullOrEmpty(title) || !title.StartsWith(KnownCharacters.CharacterTitlePrefix, StringComparison.Ordinal))
			{
				return null;
			}

			string name = title.Substring(KnownCharacters.CharacterTitlePrefix.Length).Trim();
			return (name.Length > 0) ? name : null;
		}

		// The title of a character name, as the launcher route names a login screen's window: "EVE - Name"
		public static string TitleOfName(string name)
		{
			return KnownCharacters.CharacterTitlePrefix + name;
		}

		// The launcher identity store's names are asked for only while both login-screen settings are on (the profile's
		// KeepCharacterAfterLogOff and the app-wide TellLoginScreensApart). The route that fills that store also needs the log
		// features allowed (AppSettings.DisableGameLogFeatures; ThumbnailManager.SyncLaunchRoute), so a refused player learns
		// no new names, while the names already stored stay listed
		public static bool LauncherNamesWanted(bool keepCharacterAfterLogOff, bool tellLoginScreensApart)
		{
			return keepCharacterAfterLogOff && tellLoginScreensApart;
		}

		// The rows of the active profile: openTitles are the titles of the clients open now (other programs' windows included)
		internal static IReadOnlyList<KnownCharacter> List(ThumbnailConfiguration profile, AppSettings appSettings, IEnumerable<string> openTitles)
		{
			bool wanted = (appSettings != null) && KnownCharacters.LauncherNamesWanted(profile.KeepCharacterAfterLogOff, appSettings.TellLoginScreensApart);
			IEnumerable<string> launcherNames = wanted
				? appSettings.LauncherIdentity.Accounts().SelectMany(account => account.Characters)
				: Enumerable.Empty<string>();
			// (d) The characters the user imported (the app-wide ImportedCharacters of the character import, plan 4.7, step 12): ids
			// and tenants, named by the identity store; one without a name there isn't a row (every setting is keyed by the title).
			// Those brought in from a configuration file are kept by name
			IEnumerable<string> importedNames = (appSettings != null)
				? appSettings.ImportedCharacters.Select(entry => appSettings.LauncherIdentity.TryGetCharacterName(entry.Tenant, entry.Id, out string name) ? name : null).Concat(appSettings.ImportedCharacterNames)
				: Enumerable.Empty<string>();

			// The login-screen preset's keys are names, compared in any case (entry 19); every other setting keys a title exactly
			List<string> open = (openTitles ?? Enumerable.Empty<string>()).ToList();
			List<ThumbnailConfiguration.ClientSettingEntry> settings = profile.GetAllClientSettings().ToList();
			bool ByName(ThumbnailConfiguration.ClientSettingEntry setting) => setting.Name == nameof(ThumbnailConfiguration.LoginScreenCharacters);
			List<string> settingTitles = settings.Where(setting => !ByName(setting)).SelectMany(setting => setting.Keys()).ToList();

			// (e) Other programs (GUI G7 step 1): their entries, open or not. Their windows without an entry are rows by (a)
			// and (b) only, by the names the resolver gives them
			IEnumerable<string> otherProgramTitles = KnownCharacters.OtherProgramTitles(profile);

			IEnumerable<string> exactTitles = settingTitles.Concat(otherProgramTitles);
			IEnumerable<string> nameTitles = settings.Where(ByName).SelectMany(setting => setting.Keys())
				.Concat(launcherNames.Concat(importedNames).Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => KnownCharacters.TitleOfName(name.Trim())));
			return KnownCharacters.List(open, exactTitles, nameTitles, profile.HasAnyClientSetting);
		}

		// The rows other programs give (e) of their own: every usable entry (WindowIdentity.UsableEntries) of a listed program,
		// open or not, under the entry's name, as the resolver names an entry's window (WindowIdentity.Resolve). A program's
		// windows without an entry have a row only where they bind, by the name the resolver gives them: an open one is a row
		// (a) (on "every window" the program's name as Windows spells the process, ThumbnailManager.AddOtherProgramWindow; on
		// "main window only" its title), and a setting under that name keeps the row while the program is closed (b). Never a
		// row in the profile's spelling of an "every window" program while it is closed: that spelling can differ in case from
		// the process's (a typed "discord" for Discord.exe), nothing tells which while the program isn't running, and every
		// per-client setting keys a name exactly, so such a row would hold a hotkey, Hide preview or group place its windows
		// never read. One on "only windows with an entry" gives its other windows no preview. EVE's program gives none: its
		// windows are EVE clients, by their titles
		private static List<string> OtherProgramTitles(ThumbnailConfiguration profile)
		{
			List<string> listed = profile.GetExecutablesToPreview()
				.Where(program => !string.IsNullOrWhiteSpace(program) && !KnownCharacters.IsEveProgram(program))
				.ToList();
			bool IsListed(string program) => listed.Any(name => string.Equals(name.Trim(), (program ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

			return WindowIdentity.UsableEntries(profile.OtherPrograms)
				.Where(usable => IsListed(usable.Program))
				.Select(usable => usable.Entry.Name)
				.ToList();
		}

		// EVE's program (the test client's in a suite build), as ProcessMonitor.IsEveProcessName tells it apart; this file is
		// also compiled into tests that don't have ProcessMonitor
		private static bool IsEveProgram(string program)
		{
			return string.Equals((program ?? "").Trim(), EveOPreview.Services.Implementation.EveProcess.Name, StringComparison.OrdinalIgnoreCase);
		}

		// The union, in the order found: (a) the open titles, (b) the titles the settings key exactly, (c) the titles made from
		// character names ("EVE - Name": the login-screen preset's, the launcher's, the imported ones). (a) and (b) are rows as spelled, since every
		// reader of those settings compares the title exactly: "EVE - Alpha" and "EVE - ALPHA" are two rows, each forgotten on
		// its own. A title of (c) joins a row that equals it in any case, the first one found (an open client's), as the preset
		// and the launcher route compare names so; else it is a row of its own
		public static IReadOnlyList<KnownCharacter> List(IEnumerable<string> openTitles, IEnumerable<string> settingTitles, IEnumerable<string> nameTitles, Func<string, bool> hasSettings)
		{
			List<string> titles = new List<string>();
			HashSet<string> open = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> exact = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> anyCase = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			void Add(string title, bool joinsInAnyCase)
			{
				if (string.IsNullOrEmpty(title) || exact.Contains(title) || (joinsInAnyCase && anyCase.Contains(title)))
				{
					return;
				}

				titles.Add(title);
				exact.Add(title);
				anyCase.Add(title);
			}

			// (a)
			foreach (string title in openTitles ?? Enumerable.Empty<string>())
			{
				if (!string.IsNullOrEmpty(title))
				{
					open.Add(title);
					Add(title, false);
				}
			}

			// (b)
			foreach (string title in settingTitles ?? Enumerable.Empty<string>())
			{
				Add(title, false);
			}

			// (c)
			foreach (string title in nameTitles ?? Enumerable.Empty<string>())
			{
				Add(title, true);
			}

			return titles.Select(title => new KnownCharacter(title, open.Contains(title), (hasSettings != null) && hasSettings(title))).ToList();
		}
	}
}
