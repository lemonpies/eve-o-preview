# EVE-BridgeView privacy notice

Last updated: 1 January 2027. Applies to version 9.0.1.

### Does EVE-BridgeView ask users to log in anywhere, or does it gather data on its users?

**That is a hard no and will never be added.** Everything will always be stored locally, and nothing is ever sent to us. Data leaves your PC in the following four cases only, and each can be opted out of:

1: Intel action: sends what you copied, on activation, to the one intel provider that fits it: a single line to zKillboard, multiple lines of names to localthreat.xyz and lines recognised as a dscan to dscan.info, in your default browser.
   - A single line, such as the name of a character, system, corporation or alliance, opens as a zKillboard search. EVE-BridgeView makes no request of its own for it.
   - Multiple lines of names (a copied Local member list) and a dscan are sent by EVE-BridgeView itself, as an HTTPS POST that creates a scan report. The report's page then opens in your browser.

2: Dotlan action: sends the system name you copied or your current system, on activation, to your preferred type of Dotlan page, in your default browser.

3: Full character selection screen support and importing EVE characters from your local PC require character IDs to be found and read, before the public endpoint of Fenris Creations (ESI) translates them into the character names these features need to show you or retain for you. Only the character IDs are sent, several in one request. While full character selection screen support is on, this happens in the background.

4: Update check: EVE-BridgeView may check for updates when enabled, which sends its version number. This is on by default: once per start, it reads a small version file from its public GitHub repository, to tell you when a newer release is out. It is a read-only HTTPS request, and you can switch it off.

What EVE-BridgeView reads stays on your PC, except in the four cases above: the window titles of your EVE clients and, while game log features are enabled, the log files of EVE and the EVE launcher. Character names, IDs and which characters belong to which account are saved in EVE-BridgeView's settings folders, where you can view or delete them at any time.

Links you click, such as the GitHub link on the About page or the page of a new release, open in your default browser.

### What does EVE-BridgeView read on my PC?

**Only what its features need, and it never changes EVE's or the EVE launcher's files.** Nothing it reads leaves your PC, except in the four cases above.

1: Windows and programs: reads window titles and the names of running programs, to find your EVE clients and any other program you add. The title of an EVE client holds the character's name. Previews are drawn live and are never saved or sent.

2: Game logs: reads EVE's game logs and Local chat log while a feature that needs them is enabled, for status markers, the system name, the ISK counter and the DPS meter. From the Local chat log only the lines written by EVE itself that name your current system are used, never what players write.

3: EVE launcher logs: reads character IDs and names, account IDs and which characters belong to which account, while full character selection screen support is enabled. The first time, older launcher logs are read too. When you import launch groups as cycle groups, it reads their names and the characters in them. Login tokens in those logs are passed over and never kept.

4: EVE settings folder: reads folder and file names, which hold character IDs, when you import EVE characters from your local PC. No file is opened.

5: Clipboard: reads it once, at the moment you activate an Intel action or the Dotlan action for a copied system name, and never keeps it.

6: Configuration files: looks for settings of earlier versions and other copies so it can offer them to you, and reads the file you choose to import.

7: Mouse and keys: while a client or the settings window is open, it checks whether a mouse button is held down, so a switch waits until you release your click. Around a switch or minimize, and while "Prewarm the next client in cycle, by unminimizing this inactive client." is enabled, it also checks whether Alt or a Windows key is held down, and Tab or Esc together with Alt. Mouse button and wheel events are seen only while a mouse button or the wheel is set as a hotkey, to recognise that hotkey; on those events it also checks whether Ctrl, Shift, Alt or a Windows key is held down. While "Allow modifier keys to stay pressed down when cycling through a group" is enabled and a cycle group has a keyboard hotkey, Windows also passes every key press and release to EVE-BridgeView, which looks only for that hotkey, to keep its release from the client you just switched to with Ctrl, Shift or Alt held, and ignores every other key. None of this is sent, and what you type is never recorded. The debug logs, and the crash file after a crash, can note how a click or key press affected a switch, such as whether a mouse button was held down and how long ago it was released. EVE-BridgeView never sends input to EVE.

### What does EVE-BridgeView save on my PC?

**Only its own settings and logs, and the files you ask for.** They are ordinary files, protected by your Windows account and not encrypted by EVE-BridgeView. Where they are depends on how you use it:

| | Standard (default on Windows) | Portable (default on Linux) |
|---|---|---|
| App settings, with your characters and accounts: `EVE-O-Preview.app-settings` | `%APPDATA%\EVE-BridgeView` | `%APPDATA%\EVE-BridgeView` |
| Profiles: one `.json` file per profile, and `EVE-O-Preview.profile-hotkeys` | `%APPDATA%\EVE-BridgeView\Profiles` | `Profiles` folder beside the program |
| Open clients: `EVE-O-Preview.client-record` | `%APPDATA%\EVE-BridgeView\Profiles` | `Profiles` folder beside the program |
| Process IDs and start times of the EVE clients whose CPU priority it raised: `EVE-O-Preview-priority.ledger` | `%APPDATA%\EVE-BridgeView` | Beside the program |
| Windows' minimize animation setting, only while EVE-BridgeView has it turned off: `EVE-O-Preview-animation.marker` | `%APPDATA%\EVE-BridgeView` | Beside the program |
| Your choice of portable storage, only if you made it: `EVE-O-Preview.portable` | Not used | Beside the program |
| Debug logs and snapshots | `%APPDATA%\EVE-BridgeView\logs` | `logs` folder beside the program |
| Crash file: `EVE-O-Preview.log` | `%APPDATA%\EVE-BridgeView` | Beside the program, or `%APPDATA%\EVE-BridgeView` if that folder can't be written |

Up to version 9.0.0 the program was named EVE-O-Preview and kept these files in `%APPDATA%\EVE-O Preview`. The first start of EVE-BridgeView copies them to `%APPDATA%\EVE-BridgeView` and leaves the old folder as it was, so it still holds what was saved there until you delete it.

Older versions kept everything, character names included, in one `EVE-O-Preview.json` or `EVE-O Preview.json`, often beside the program. EVE-BridgeView looks for those files to offer you an import, and leaves them as they are.

1: Profiles: character names, labels, hotkeys, cycle groups, the layout of your previews, and any folder or picture you chose.

2: App settings: character IDs with their names, account IDs, which characters belong to which account, the character last played on an account and the date it was last seen.

3: Open clients: a small file beside your profiles notes which character each EVE client window had, with its process ID and, when known, its start time, so EVE-BridgeView recognises it after a restart.

4: Debug logs: only while debug mode is enabled. They hold character names, window titles, labels and process IDs.

5: Snapshots and diagnostics zips: only when you ask for one. A zip goes in the folder you choose, and holds the active profile, the app settings, the logs, any crash file and a few facts about your PC, such as its Windows build and monitors. "Leave character names and window titles out" is ticked by default: the zip then leaves out character names, window titles, the lists of characters and any crash file, unless you untick it. Paths under a Windows `Users` folder (`X:\Users\<name>`) are replaced with `%USERPROFILE%`. They stay on your PC until you choose to share them, so look at them first.

6: Crash file: written only when EVE-BridgeView crashes, also with debug mode off. It holds the error and the last events before it, and may contain window titles, character names and file paths. It stays on your PC and is never sent automatically. The Linux build also notes window-switching problems in this file.

### Who receives what leaves my PC?

**Only the service it is meant for.** That is zKillboard, localthreat.xyz, dscan.info or Dotlan for Intel and Dotlan actions, Fenris Creations for character names, and GitHub for the update check. Each handles what it receives under its own privacy policy, and each sees your IP address, as with anything you open on the internet. Requests EVE-BridgeView makes itself use HTTPS, carry its name and version number, and use no cookies.

1: Local lists: a copied Local member list holds the names of the other players in your system.

2: Reports: localthreat.xyz and dscan.info turn what you send into a report page, which anyone with its link may be able to open.

3: Clipboard: text that fits none of the providers is not sent. But any single line that could be a name, even a password, opens as a zKillboard search, so check what you copied before you activate an Intel action.

### How do I opt out, or remove what is saved?

**Everything that sends data can be switched off or left unused.**

1: Intel and Dotlan actions: off until you enable them, and they send nothing until you activate them.

2: Game log features, full character selection screen support and scanning your EVE folder to import characters: tick "Disable any log related features completely until I turn them back on again" in the setup wizard, which you can open again from the Setup page. No log of EVE or the EVE launcher is then read and no character name is looked up, unless you agree to turn these features back on. "Tell login screens apart when characters log out" keeps working: it reads no log and looks up no name, it only remembers which character was in a client window that is still open. What was saved before stays until you remove it. If you want to forget accounts, do that first (see 6), as this switches off the setting it needs.

3: Only the launcher logs and the character names looked up in the background: untick "Tell login screens apart by character IDs found in the launcher log and translated into character names through public ESI lookup", on the General page under "Character Selection Screen…". It is one setting for all profiles, and off by default. Forget accounts first here too (see 6).

4: Update check: untick "Check for updates when I start EVE-BridgeView" on the Setup page, or tick "Disable notifications about available updates." in the setup wizard.

5: Forget a character: close its client, then click the bin in its row on the Characters page. This immediately removes its cached IDs, its name and its imported rows from the app settings, and its settings from the current profile. The account ID goes too when no other character is known on that account and you gave the account no name.

6: Forget an account: close its clients, then open the General page, "Character Selection Screen…", "Accounts and their characters…", and click Forget beside the account. It takes effect when you click OK: its account ID and name are removed from the app settings, with the cached IDs, names and imported rows of its characters. A character that is also known on another account stays with that account. "Accounts and their characters…" is greyed unless both "Tell login screens apart when characters log out" and "Tell login screens apart by character IDs found in the launcher log and translated into character names through public ESI lookup" are ticked.

7: Keep it forgotten: **while "Tell login screens apart by character IDs found in the launcher log and translated into character names through public ESI lookup" is ticked, EVE-BridgeView can learn a forgotten character or account again: when you play it, or after a restart from the recent logs EVE's own launcher keeps on your PC.** Forget the account first, click OK, and only then untick that box: unticking it greys "Accounts and their characters…", so you can't forget an account while it is off.

8: What Forget does not reach: settings saved for a character in other profiles, logs, crash files or zips made earlier, the copy EVE-BridgeView keeps of a settings file that was damaged, and the old folder `%APPDATA%\EVE-O Preview` of version 9.0.0 and earlier. For an account, its characters' settings in your profiles stay too.

9: Everything: close EVE-BridgeView and delete the folder `%APPDATA%\EVE-BridgeView` and, if present, the old folder `%APPDATA%\EVE-O Preview`. With portable storage, also delete the `Profiles` folder (it holds `EVE-O-Preview.client-record`), the `logs` folder, `EVE-O-Preview.log`, `EVE-O-Preview.portable`, `EVE-O-Preview-priority.ledger` and `EVE-O-Preview-animation.marker` beside the program and, if present, an older version's `EVE-O-Preview.json` or `EVE-O Preview.json` there, which can hold character names too. Delete zips and import reports you saved elsewhere yourself.

### Changes and contact

This notice is updated when a release changes what EVE-BridgeView reads, saves or sends. Earlier versions are in this file's history on GitHub.

Questions: open an issue at https://github.com/lemonpies/eve-bridgeview/issues. Issues are public, so leave out logs, character names and other personal details.
