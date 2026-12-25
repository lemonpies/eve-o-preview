# EVE-O-Preview privacy notice

Last updated: 25 December 2026. Applies to version 9.0.0.

### Does EVE-O-Preview ask users to log in anywhere, or does it gather data on its users?

**That is a hard no and will never be added.** Everything EVE-O-Preview saves is stored on your PC, it has no telemetry, and it never sends anything to us. Data leaves your PC in the following four cases only, and each can be switched off or left unused:

1: Intel action: sends what you copied, on activation only, to the one intel provider that fits it.
   - A single line, such as the name of a character, system, corporation or alliance, opens as a zKillboard search in your default browser. EVE-O-Preview makes no request of its own for it.
   - Multiple lines of names (a copied Local member list) are sent by EVE-O-Preview itself to localthreat.xyz, and a copied d-scan to dscan.info, as an HTTPS POST that creates a scan report. The report's page then opens in your default browser.

2: Dotlan action: opens your preferred type of Dotlan page, on activation only, for your current system or for the system name you copied, in your default browser.

3: Full character selection screen support and importing EVE characters from your local PC require character IDs to be found and read, before the public endpoint of Fenris Creations (ESI) translates them into the character names these features need to show you or retain for you. Only the character IDs are sent, several in one request. While full character selection screen support is on, this happens in the background.

4: Update check: on by default. Once per start, EVE-O-Preview reads a small version file from its public GitHub repository, to tell you when a newer release is out. This is a read-only HTTPS request, and you can switch it off.

Links you click, such as the GitHub link on the About page or the page of a new release, open in your default browser.

### What does EVE-O-Preview read on my PC?

**Only what its features need, and it never changes EVE's or the EVE launcher's files.** Nothing it reads leaves your PC, except in the four cases above.

1: Windows and programs: reads window titles and the names of running programs, to find your EVE clients and any other program you add. The title of an EVE client holds the character's name. Previews are drawn live and are never saved or sent.

2: Game logs: reads EVE's game logs and Local chat log while a feature that needs them is enabled, for status markers, the system name, the ISK counter and the DPS meter. From the Local chat log only the lines written by EVE itself that name your current system are used, never what players write.

3: EVE launcher logs: reads character IDs and names, account IDs and which characters belong to which account, while full character selection screen support is enabled. The first time, older launcher logs are read too. When you import launch groups as cycle groups, it reads their names and the characters in them. Login tokens in those logs are passed over and never kept.

4: EVE settings folder: reads folder and file names, which hold character IDs, when you import EVE characters from your local PC. No file is opened.

5: Clipboard: reads it once, at the moment you activate an Intel action or the Dotlan action for a copied system name, and never keeps it.

6: Configuration files: looks for settings of earlier versions and other copies so it can offer them to you, and reads the file you choose to import.

7: Mouse buttons: only while a mouse button or the wheel is set as a hotkey, it sees mouse button and wheel events, to recognise that hotkey. It never sends input to EVE.

### What does EVE-O-Preview save on my PC?

**Only its own settings and logs, and the files you ask for.** They are ordinary files, protected by your Windows account and not encrypted by EVE-O-Preview. Where they are depends on how you use it:

| | Standard (default on Windows) | Portable (default on Linux) |
|---|---|---|
| App settings, with your characters and accounts: `EVE-O-Preview.app-settings` | `%APPDATA%\EVE-O Preview` | `%APPDATA%\EVE-O Preview` |
| Profiles: one `.json` file per profile, and `EVE-O-Preview.profile-hotkeys` | `%APPDATA%\EVE-O Preview\Profiles` | `Profiles` folder beside the program |
| Debug logs and snapshots | `%APPDATA%\EVE-O Preview\logs` | `logs` folder beside the program |
| Crash file: `EVE-O-Preview.log` | `%APPDATA%\EVE-O Preview` | Beside the program, or `%APPDATA%\EVE-O Preview` if that folder can't be written |

Older versions kept everything in one `EVE-O-Preview.json`. EVE-O-Preview looks for that file to offer you an import, and leaves it as it is.

1: Profiles: character names, labels, hotkeys, cycle groups, the layout of your previews, and any folder or picture you chose.

2: App settings: character IDs with their names, account IDs, names you gave accounts, which characters belong to which account, the character last played on an account and the date it was last seen.

3: Open clients: a small file beside your profiles notes which character each EVE client window had, with its process ID and, when known, its start time, so EVE-O-Preview recognises it after a restart.

4: Debug logs: only while debug mode is enabled. They hold character names, window titles, labels and process IDs.

5: Snapshots and diagnostics zips: only when you ask for one. A zip goes in the folder you choose, and holds the active profile, the app settings, the logs, any crash file and a few facts about your PC, such as its Windows build and monitors. They stay on your PC until you choose to share them, so look at them first.

6: Crash file: written only when EVE-O-Preview crashes, also with debug mode off. It holds the error and the last events before it, and may contain window titles, character names and file paths. It stays on your PC and is never sent automatically. The Linux build also notes window-switching problems in this file.

### Who receives what leaves my PC?

**Only the service it is meant for.** That is zKillboard, localthreat.xyz, dscan.info or Dotlan for Intel and Dotlan actions, Fenris Creations for character names, and GitHub for the update check. Each handles what it receives under its own privacy policy, and each sees your IP address, as with anything you open on the internet. Requests EVE-O-Preview makes itself use HTTPS, carry its name and version number, and use no cookies.

1: Local lists: a copied Local member list holds the names of the other players in your system.

2: Reports: localthreat.xyz and dscan.info turn what you send into a report page, which anyone with its link may be able to open.

3: Clipboard: text that fits none of the providers is not sent. But any single line that could be a name, even a password, opens as a zKillboard search, so check what you copied before you activate an Intel action.

### How do I opt out, or remove what is saved?

**Everything that sends data can be switched off or left unused.**

1: Intel and Dotlan actions: off until you enable them, and they send nothing until you activate them.

2: Game log features, full character selection screen support and character import: tick "Disable any log related features completely until I turn them back on again" in the setup wizard, which you can open again from the Setup page. No log of EVE or the EVE launcher is then read and no character name is looked up, unless you agree to turn these features back on. What was saved before stays until you remove it.

3: Update check: untick "Check for updates when I start EVE-O-Preview" on the Setup page, or tick "Disable notifications about available updates." in the setup wizard.

4: Forget a character: immediately removes its cached IDs, its name and its imported rows from the app settings, and its settings from the current profile. The account ID goes too when no other character is known on that account and you gave the account no name. Close the character's client first.

5: Forget an account: immediately removes its account ID and name from the app settings, with the cached IDs, names and imported rows of its characters. A character that is also known on another account stays with that account.

6: What Forget does not reach: settings saved for a character in other profiles, and logs, crash files or zips made earlier. For an account, its characters' settings in your profiles stay too. **If "Tell login screens apart when characters log out" stays enabled, EVE-O-Preview can learn a forgotten character or account again after a restart, from the recent logs EVE's own launcher keeps on your PC.** Switch that off first if you want it to stay forgotten.

7: Everything: close EVE-O-Preview and delete the folder `%APPDATA%\EVE-O Preview`. With portable storage, also delete the `Profiles` and `logs` folders and `EVE-O-Preview.log` beside the program. Delete zips you saved elsewhere yourself.

### Changes and contact

This notice is updated when a release changes what EVE-O-Preview reads, saves or sends. Earlier versions are in this file's history on GitHub.

Questions: open an issue at https://github.com/lemonpies/eve-o-preview/issues. Issues are public, so leave out logs, character names and other personal details.
