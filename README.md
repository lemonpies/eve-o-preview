[![en](https://img.shields.io/badge/lang-en-red.svg)](README.md)
[![cn](https://img.shields.io/badge/lang-cn-yellow.svg)](README-cn.md)

## Overview

The purpose of this application is to provide a simple way to keep an eye on several simultaneously running EVE Online clients and to easily switch between them. While running it shows a set of live thumbnails for each of the active EVE Online clients. These thumbnails allow fast switch to the corresponding EVE Online client either using mouse or configurable hotkeys.

It's essentially a task switcher, it does not relay any keyboard/mouse events and suchlike. The application works with EVE, EVE through Steam, or any combination thereof.

If you have questions come to the Discord and chat.

Discord: https://discord.gg/xYt8R9AFXB

The program does NOT (and will NOT ever) do the following things:

* modify what EVE Online draws (its own interface)
* display modified EVE Online interface
* broadcast any keyboard or mouse events
* interact with EVE Online except for: bringing its window to the front, resizing, moving, minimizing and restoring it; turning the Windows title bar and border around it on or off, if configured by the user; setting its CPU priority and core affinity, if configured by the user; reading its log files and the launcher's on this PC; and looking up character names at CCP's ESI, only if enabled by the user (it sends character ids).

EVE-O Preview uses only standard Windows window management and stays within CCP's EULA and Terms of Service.

<div style="page-break-after: always;"></div>

**Under any conditions you should NOT use EVE-O Preview for any actions that break EULA or ToS of EVE Online.**

If you have find out that some of the features or their combination of EVE-O Preview might cause actions that can be considered as breaking EULA or ToS of EVE Online you should consider them as a bug and immediately notify the Developer ( Devilen ) via in-game mail or contact via Discord Server: 

<div style="page-break-after: always;"></div>

## How To Install & Use

1. Download the latest `.zip` release archive for your operating system from the repository's GitHub Releases page (`8.0.2.67-heavy` onwards, available as a Windows `.zip` or a Linux Wine/Lutris `.zip`), and extract its contents to a location of your choice (ie: Desktop, CCP folder, etc).
..* **Where the settings are kept**: a new install keeps its profiles and settings in `%APPDATA%\EVE-O Preview` (the profiles in its `Profiles\` folder), so EVE-O Preview can sit in any folder, also a write-protected one such as *Program Files*. To keep everything next to the executable instead ("portable", for example on a USB stick), create an empty file named `EVE-O-Preview.portable` next to `EVE-O Preview.exe` before the first start: the profiles then go in a `Profiles\` folder beside it. An install that already has profiles in a `Profiles\` folder next to the executable (every earlier version kept them there), or only an old `EVE-O-Preview.json` / `EVE-O Preview.json` there (upstream EVE-O Preview, or this one before profiles), stays portable by itself and nothing is moved; the old file is not taken over (see First start). If both folders hold profiles, the one next to the executable is used. Launched with `--userappdata`, EVE-O Preview always uses `%APPDATA%\EVE-O Preview\Profiles`. If a chosen folder cannot be written, it falls back to `%APPDATA%\EVE-O Preview\Profiles`, copying any existing profiles over. The app-wide settings file (`EVE-O-Preview.app-settings`) is always in `%APPDATA%\EVE-O Preview`. The Linux build is portable by default (see Good to know below).
..* **Good to know**: (1) A new install keeps its profiles in `%APPDATA%\EVE-O Preview` where no other copy of EVE-O Preview needs them; two copies in different folders share them, and only one runs at a time. (2) If you delete the `Profiles\` folder next to the executable to start over (and there is no `EVE-O-Preview.portable` file), the next start counts as a new install and uses `%APPDATA%\EVE-O Preview`, loading any profiles it already holds (and shows a notice at launch with where they are now and how to go back); to start over in a mode, delete the profiles in that mode's folder, or the marker file to leave portable mode. (3) The Linux (Wine) build is portable by default: its profiles stay in `Profiles\` next to the executable, so recreating or removing the Wine prefix (Lutris, Proton) does not delete them; to use the Wine prefix's `%APPDATA%` instead, create an empty file named `EVE-O-Preview.appdata` next to `EVE-O Preview.exe` (or launch with `--userappdata`).
..* **First start**: when the profiles folder in use holds no profile yet, EVE-O Preview opens the setup wizard, whatever other copies of EVE-O Preview on this PC did before (a new folder, the marker file or `--userappdata` with an empty profiles folder each get their own first start). If it finds a configuration saved by EVE-O Preview 9.x.x.x or newer in the other place (the `Profiles\` folder next to the executable or the one in `%APPDATA%\EVE-O Preview`), the wizard opens on a screen that offers to use that one or to run the wizard. "Use it" brings in that folder's whole set (all its profiles, the profile hotkeys and the client record, never overwriting a file), makes the profile it offered the active one, and replaces the untouched Default profile the start made. A configuration of an older EVE-O Preview, or of another program, is never taken over by itself: the wizard's first screen names the older files it found, they can be brought in on purpose (**Importing a configuration file**, or the **Profiles** tab), and an old `EVE-O-Preview.json` next to the executable is left where it is, untouched (the start uses the defaults and the wizard). Every profile and the app settings file carry the key **AppVersion** (the version of EVE-O Preview that saved it); a file without it counts as older than 9.
..* **Starting it a second time**: EVE-O Preview runs once. A second start while a copy runs shows a message, "EVE-O Preview is already running", with that copy's version and folder (for example `8.0.2.84-heavy in C:\Tools\EVE-O`), and two buttons: **Show it** brings the running copy's window to the front, **Close** changes nothing. Either way the second start then ends. A running copy of an older version cannot tell its version (nor, most likely, one run as administrator when you are not): the message then says that another copy of EVE-O Preview is already running. The message is in your Windows display language when EVE-O Preview has it, otherwise in English. To bring the running copy to the front **without** the message, start it with the switch `--show` (`EVE-O-Preview.exe --show`, for a shortcut or a script; any letter case): that is what a second start did before, and it is also what a second start does when nobody can answer a message (a scheduled task, say). The running copy tells its version and folder through a named block of memory in your Windows session (no process of yours is opened for it, and nothing leaves the PC); the second start only asks the running copy to show its window. Of an EVE client it reads only which process a window belongs to and that process's name, to leave its windows alone while it looks for the running copy's, and nothing else.
2. Start up both EVE-O Preview and your EVE Clients (the order does not matter)
3. Adjust settings as you see fit. Program options are described below

Video Guides:

* [Eve online , How To : EVE-O Preview (multiboxing; legal)](https://youtu.be/2r0NMKbogXU)

Support:
* Discord: https://discord.gg/xYt8R9AFXB

## Development Details
We have migrated to a unified source code where Windows and Linux share the same code base. No GitHub Actions or other hosted CI run for this repository: builds and checks run locally (see [Release build](#release-build) for the commands). If you would like to make changes to the code for yourself, fork this repo, make changes to the code as you see fit and build the .exe files with `dotnet publish`. If you would like to share your code changes with the community open a PR for approval.

For a full history of changes by version, see [CHANGELOG.md](CHANGELOG.md).

## System Requirements

* Windows 10, Windows 11, Linux Wine / Lutris
* Windows: the .NET 10 Desktop Runtime, x64 ([download link](https://dotnet.microsoft.com/download/dotnet/10.0), select the "Desktop Runtime" installer) or `winget install Microsoft.DotNet.DesktopRuntime.10`; the Linux (Wine / Lutris) build is self-contained
* Linux: no .NET runtime needed (the Linux build is self-contained, and the Lutris script installs none); `wmctrl` installed on the host (in `/usr/bin`, `/bin` or `/usr/local/bin`, NixOS's `/run/current-system/sw/bin`, Nix's `/nix/var/nix/profiles/default/bin`, Guix System's `/run/current-system/profile/bin`, or a Unix folder of the `PATH` Wine passes on; anywhere else, set the environment variable `EVEO_WMCTRL` to its path, such as `/home/me/.nix-profile/bin/wmctrl`, in the Wine prefix's environment; in a Flatpak EVE-O runs it on the host through `flatpak-spawn --host`). With Wine compatibility mode on (the Linux build's default) EVE-O brings a client to the front with it. EVE-O asks the client's window for its X11 window id, so clients that share a title (login screens, all titled "EVE") are told apart, and falls back to the window title when there is no id (Wine's Wayland driver, older Wine). When wmctrl is missing, the switch is dropped: the client in front stays up, nothing is minimized, and the cycle doesn't move on. EVE-O then says so once, in a tray notice when it starts: install the package `wmctrl` (or set `EVEO_WMCTRL`) and restart EVE-O. Not in a Flatpak: there wmctrl runs on the host, where EVE-O can't look for it
* EVE clients Display Mode should be set to **Fixed Window** or **Window Mode**. **Fullscreen** mode is not supported.

<div style="page-break-after: always;"></div>

## EVE Online EULA/ToS

This application is legal under the EULA/ToS:

CCP FoxFour wrote:
> Please keep the discussion on topic. The legitimacy of this software has already been discussed
> and doesn't need to be again. Assuming the functionality of the software doesn't change, it is
> allowed in its current state.

CCP Grimmi wrote:
> Overlays which contain a full, unchanged, EVE Client instance in a view only mode, no matter
> how large or small they are scaled, like it is done by EVE-O Preview as of today, are fine
> with us. These overlays do not allow any direct interaction with the EVE Client and you have
> to bring the respective EVE Client to the front/put the window focus on it, in order to
> interact with it.

<div style="page-break-after: always;"></div>

## Application Options

### Application Options Available Via GUI

The settings window has a **page list** on its left, in this order: **General**, **Characters**, **Previews**, **Overlay**, **Profiles**, **Setup**, **About**. Other programs have no page of their own: their windows are rows of the **Characters** page (see _Other programs_ below). It is open all the time by default, with the page names next to the icons, and the window is wide enough for it (800 + 100 = 900 wide with the Advanced switch on, 780 + 100 = 880 with it off; the open menu is 126 wide, the minimized strip 26). **Minimize menu** at the bottom of the list (the chevrons) is the opt-in (it reads **Keep menu open** while the menu is minimized, which opens it again): minimized, it is a thin strip of icons next to the page, the window is 100 narrower, and the pointer on it (after a short delay) or the keyboard focus on it slides it out over the page with the page names; it closes when the pointer leaves, on Esc and when a page is picked, so the page itself keeps its room. Each page is built the first time it is shown. The window opens on **General** on every start (the one exception is right after the setup wizard finishes, where it lands once on the page the wizard's last screen sends it to: **Characters** when the profile has characters or cycle groups, otherwise **General**, or the page you picked there).

**Advanced options.** The switch **Hide advanced options** (app-wide; one box on the **General** page, one on the **Setup** page and one on the setup wizard's **Done** screen, always showing the same state) hides the settings marked _Advanced_ below on every page. It is unticked by default, so they are shown; while it is ticked and an advanced setting differs from its default, one line under it on **Setup** says how many. The switch changes no setting. An install updated from 8.0.2.84 may find it ticked: 8.0.2.84 saved its own default, advanced options off (its **Show advanced options** unticked), with its app settings, and a saved choice is kept. To show them again, untick **Hide advanced options** on **General** or **Setup**.

**Reset to default.** Right-clicking any registered setting's control shows a context menu item **Reset to default (<default>)**, which restores the setting to its default value through the same save path as a normal edit. (Not on JSON-only options or the Characters grid.)

**Settings search.** The magnifier in the top bar, left of the active profile icons, opens a search box. Each keystroke ranks every setting of the window (its label, the JSON key, synonyms and tooltips, with typos and abbreviations forgiven) and lists up to twelve results as _page › setting_; Enter or a click opens the page (or the **CPU cores…**, **Login screens…**, **Cycle groups…** or **Preferences and look…** window, or a character's **Other…** window) and puts the focus on the setting or column, and an Advanced result unticks **Hide advanced options**. Esc, or a click elsewhere while the box is empty, closes it.

**Profile icons.** The top bar shows a row of icons for each configured profile with the active profile highlighted. Clicking an icon (or navigating with Tab/arrows and pressing Enter or Space) switches directly to that profile; when profiles exceed available space, an overflow button (**…**) opens a menu listing the remaining profiles.

**Setup wizard.** It opens by itself once, on the first run (**SetupWizardShown** in the app settings), never while the window is hidden in the tray, and **Setup wizard…** on the **Setup** page opens it again. When an existing 9.x.x.x configuration is detected on first start (in default AppData %APPDATA%\Eve-O Preview\Profiles\ or portable Profiles\), the wizard opens on a **Found** screen offering three choices: **Use these settings** (takes over the found profile as active), **Keep them, set up anew** (keeps the found profile in the profile list as inactive, leaving **Default** active), or **Delete them** (prompts for confirmation and moves the found profile files to the Recycle Bin, never a hard delete). Closing without making a choice leaves the offer open for the next launch. The first screen has the welcome and its intro line, the language and theme at the top, and under them a **Privacy notice:** heading with one paragraph: EVE-O gathers no data of yours, has no telemetry, never asks you to log in, and uses game log scans only for the features you choose to use. Under the notice are two boxes, both unticked by default: **Disable notifications about available updates.** (the setting **CheckForUpdates**, the one of the **Preferences and look** window; ticked saves it off), and **Disable all game log related features (Import Characters, Status Events and Status Effects, Open Dotlan for current system and Login Screen Support)**. Ticking the second saves the refusal (**DisableGameLogFeatures**, not part of any profile) and unticks the name lookup and **Tell login screens apart** (app-wide) and the active profile's **KeepCharacterAfterLogOff**, **GameLogEnabled**, **GameLogSystemName**, **GameLogStatusBleed** and **DotlanButtonEnabled** settings, so their boxes read unticked; unticking it saves only the box. Under the heading **Importing configs or characters** it asks *How would you like to get started?*, with nothing ticked to begin with: **Importing a configuration file** (**Bring in settings**, **Cycle groups**, **Login screens**, then the same global settings showing imported values), **Import characters played on this PC before** (the character import, **Cycle groups**, then **Login screens**, Switching, Previews, Done), or **Setup manually later.. (not recommended)** (no character or cycle group step: **Login screens**, then Switching, Previews, Done). With that third way ticked, **Next** asks first, saying that no cycle keys are set up and no cycle group is made; **No** stays on the first screen. It asks once: Back to the first screen and **Next** again do not ask again, and ticking the ways asks nothing. The Done screen ends with **Where next?**: a choice for each page (**Characters**, **Previews**, **Overlay**, **General**), each with a line on what is set up there. A click on one finishes the wizard (everything **Finish** does) and opens that page. The recommended choice is marked, and **Finish** goes there: **Characters** when the profile has characters or cycle groups, otherwise **General**, on a first run and a re-run alike. Skipping the wizard (**Skip setup**), Esc and the close box change no page (later starts open on General). The step count is that of the way you ticked, and Back from the first screen after the first one returns to it, where you can tick another way. **Bring in settings** lists the settings files found on this PC (other preview programs, older EVE-O) with **Other file…** and **Other folder…**; picking one shows what comes over and what does not before anything is saved (your file is only read), and after **Import** the new profile becomes the active one (a file with several profiles asks which to use). The Switching, Previews and Done screens then show that profile's settings, with a line at the top saying whose they are, and a change you make there is saved in that profile. A cancelled or failed try changes nothing: pick another file, or go on. Every choice has a line under it that says what it does, for example that minimizing inactive clients helps performance but the previews of minimized clients are not live. **Import characters played on this PC before** has nothing to do with where the profiles are kept: as its page opens, it lists the characters EVE has played here (the EVE launcher's log and the file names `core_char_<id>.dat`, no file opened) and looks the names up with CCP's name lookup when that is on (it is on by default, and the first screen's log box turns it off); the page says it looks while it does, then how many characters it found. It lists once: Back and Next into the page find the list as it was. The rows come unticked, and **Next** brings in the ones you tick that have a name. The **Login screens** screen, on every way, has three titled sections, each with one box ticked when the screen is first shown (Next takes what it shows; each can be unticked, which writes at once). **Login Screen Support**: *Enable recognizing characters and accounts even when they are on the log-in screen, giving full preview and hotkey support to any character on the log-in screen.*, one box for both **KeepCharacterAfterLogOff** and **Tell login screens apart**. **Intel Routing Support**: the intel button's box (**IntelButtonEnabled**), under it **Hide intel routing button** and **Paste intel by hotkey** with its key box (the **Intel** page's hide box and paste hotkey), and under them what a paste opens: one line a zKillboard search, Local's members localthreat.xyz, several d-scan lines dscan.info. **Dotlan Routing Support**: the Dotlan button's box (**DotlanButtonEnabled**), **Hide Dotlan routing button** (unticked, as is the intel one), its two keys **Current system to Dotlan** and **Pasted system to Dotlan** (**DotlanSystemHotkey** and **DotlanClipboardHotkey**, refused as on the **Intel** page when something else has the key), and **Default Dotlan page to open:** with the pages the **Intel** page offers (**DotlanButtonPage**); the keys and the page are written as they are changed. When the first screen's log box is ticked, the login and Dotlan boxes stay unticked, so Next does not turn those features on again. **Cycle groups** follows the screen of the two ways that bring characters or settings in and is among the steps only while a character was brought in or is open, or the profile brought in on **Bring in settings** has cycle groups of its own (the step count leaves it out otherwise). It is the settings window's own **Characters** page, its three columns (the cycle groups with **New group** on the left, the **Cycle groups**, **Available characters** and **Other programs** tabs over the grid in the middle, the settings of the picked group or character on the right), lent to the wizard while the screen is shown: what you do there is what the page does in the settings window, and you find it there afterwards. While it is lent, the settings window's **Characters** page says that it is open in the wizard; when you leave the screen or close the wizard, the page comes back as it was there (its tab, its picked group and its filter). No group is made for you: the characters brought in or open wait on **Available characters**, and a profile's groups are kept as they are. Above the page, the groups found in the EVE launcher's logs and, after **Bring in settings**, the cycle groups of the profile brought in are listed with a tick box each: a tick makes the group a cycle group on the page, and taking the tick off takes it out again. While the profile has no group and a character is brought in, typed or open, the list ends with one more offer, "Group 1" with those characters, unticked: a tick makes that group from them, and taking the tick off removes it. You make a group with **New group** and drag characters onto it from **Available characters**; a group's keys are in its settings on the right. Each edit is saved at once; Back and Next keep what the screen shows. A group made from a tick that still has no key when you press **Next** on the screen gets the first free pair of F13 to F24 (**F13** forward and **Ctrl+F13** back for the first on a new profile, **F14** and **Ctrl+F14** for the next), as it does when you leave the wizard (**Skip setup**, Esc or the close box), and the **Done** screen says which keys each got and that they can be put on mouse buttons in the mouse's own software (a message says it when the wizard is closed before the **Done** screen). A group made with **New group** asks its keys, as on the page. A group that was there before the wizard keeps the keys it has. A profile brought in on **Bring in settings** after a tick made a group leaves that group in the profile you left: with no key, it gets its pair there, and a message names the group, its keys and that profile. A group with no characters in it takes the keys through all open clients, in the order EVE-O found them. **Previews** has the size, the opacity, *Previews stay on top*, *Snap previews to a grid*, *Highlight active client* (ticked on a new profile, as the setting is; an imported profile keeps its own value) and *Hide the preview of the client in front* (the border's color, line and thickness are on the **Overlay** page). **Done** lists what is set, names the first mouse gestures on a preview (a click, Shift + click, a right-button drag) and that the **Previews** page lists every one under **Mouse on previews**, has *Hide advanced options* (the same switch as on General and Setup; the lines of **Where next?** name the advanced cards of a page only while they are shown), says to start your EVE clients in window mode, not fullscreen, and to keep EVE-O running (with *Minimize to system tray* off it adds that closing the window ends EVE-O) and, for a new install, offers *Keep my settings next to EVE-O (portable)*: ticked, EVE-O copies the profiles next to the executable when the wizard closes (it says why when it cannot, for example because the folder already holds EVE-O files or cannot be written) and uses them from then on, at once, with no restart; the copy in `%APPDATA%\EVE-O Preview` is left as it was and the app settings stay there. Keyboard navigation: Enter presses the button that has the focus (Back goes back, Skip setup skips) and with no button focused triggers Next (or Finish on the final screen), while the boxes and the grid of the **Cycle groups** screen's page keep Enter (the boxes Esc too) when focused, as they do in the settings window; past the first screen, Esc prompts to confirm leaving setup ("Leave the setup? What you set stays."). Each answer is saved as you give it; Back, Skip, Esc and the close box undo nothing. It saves only through the same paths as the pages.

**Character import.** **Import characters…** (on the **Setup** page) and **Import characters** (at the top of the first column of the **Characters** page) list the characters EVE knows on this PC. Only when you click **Scan EVE settings folder** (or open the character page of the setup wizard's **Import characters played on this PC before** way, which lists as it opens), EVE-O lists the _file names_ `core_char_<id>.dat` under `%LOCALAPPDATA%\CCP\EVE\*\settings_*\`; it never opens, reads, copies or changes any file there. The ids found stay on the PC, unless **Look up character names from CCP's public API** is on (**Login screens…** window or the one-click bar above the import list; it is on by default, and the setup wizard's log box turns it off): then, and only then, the ids (nothing else) go to CCP's public ESI to get names. The characters you tick are brought onto the **Characters** page, where their hotkeys and cycle groups can be set before they log in.

**What moved.** The old **Windows and CPU** page and the old **Login screens** page are gone. Their settings are on **General** (switching, priority, caption bar and animation style, compatibility), in the **CPU cores…** window (core affinity) and the **Login screens…** window (everything about login screens and the EVE launcher), both opened by buttons of **General**. The old **Zoom** page is a card of **Previews**; the old **Language** tab, the theme and the tray switch are in the **Preferences and look…** window of **Setup** (the old **Start** page is **Setup**, a page of launchers); the old **Active Clients** tab is the grid of **Characters**. The old **Hotkeys** page is gone too: its global hotkeys are the **Global hotkeys** card of **General**, its per-client keys the **Hotkey** column of **Characters**, and its cycle groups the first column of **Characters** and its **Cycle groups…** window (the members are set on its **Cycle groups** tab). The old **Other programs** page is gone as well: programs and their entries are rows of **Characters** (see _Other programs_ below).

#### **General** Tab
What is per profile: how clients are switched, how much CPU they get, how EVE-O handles their windows, and the global hotkeys. Cards: **EVE windows** (across the top), **Switching**, **Performance** (with **Run EVE-O itself at High priority** and **Also boost the client the cycle key switches to next**, Advanced), **Global hotkeys** and, unless **Hide advanced options** is ticked, **Compatibility and timing**; then the **Hide advanced options** box. **Performance** holds the button **CPU cores…** and **EVE windows** the button **Login screens…**, which open the two windows described below. The card **Previews and layouts** is on the **Previews** page.

| Option | Description |
| --- | --- |
| Minimize inactive EVE clients | Minimizes the clients that are not in front (**MinimizeInactiveClients**). **Unminimize the next client in the cycle** needs it; **Keep the clients stacked in cycle order** is greyed while it is on. The trade-off, as its tooltip says: minimized clients use less of the graphics card, but their previews are not live; **Never minimize** on the **Characters** page keeps a client up and its preview live, and the **Refresh all clients** key refreshes the previews of the minimized ones |
| Use lazy minimize | Delays some minimize operations to reduce client focus issues during rapid window switching (**UseLazyMinimize**, default on). Windows of other programs in **ExecutablesToPreview** are left as they are: background minimize operations never minimize them |
| Hide preview of active EVE client (**HideActiveClientThumbnail**) | Determines whether the thumbnail corresponding to the active EVE client is not displayed |
| Lock preview positions (**LockThumbnailLocation**) | In the **Switching** card. Locks the position of previews, preventing misclicks moving your previews: it stops the three drags of _Mouse Gestures and Actions_ (move one, move all, resize). Its tooltip names the drags and points to **Mouse on previews** on the **Previews** page |
| Unminimize the next client in the cycle | Only with **Minimize inactive EVE clients** (**UnminimizeNextInCycle**, default off). Shortly after each switch, the client the cycle key will most likely switch to next is restored in the background, without activation, under the client in front (same stack only), so the switch to it doesn't wait for EVE's first frame after a restore. Prewarm is on or off only: it prepares only the next client in the cycle. A priority client that is part of the cycle counts as prepared (it is kept visible anyway, with neither restore nor minimize issued), is placed in cycle order in the stack, and switches to it count as prewarm hits. A client no longer wanted ahead is minimized again 1.5 s after the prediction moves on. After a switch that had to restore the new client (a miss), the next restore waits out the 500 ms first-frame allowance plus 100 ms settle time; after a hit it starts 50 ms after the switch. |
| Boost CPU priority of the client in front | Master switch of the priority boost (**PriorityBoostEnabled**, default on): the client in front runs at Above Normal CPU priority and so does the client the cycle key will switch to next (the always-CPU list is retired). The GPU priority boost this setting once had (`PriorityBoostFrontGpu`, off by default) is removed: in lab runs of 15 settings, 3 sessions each, with test clients under a recorded load, it gained nothing bigger than the spread between sessions on cycle and contention, gained very little on prewarm for about 370 ms more of dwm CPU, and raising the next client's GPU class too about doubled late front frames under contention; it had frozen a client alone on a second monitor in 8.0.2.75. A profile that still holds the key loads without error and without a notice, and the key is dropped at the next save. A GPU priority raise an older EVE-O left on a running client ends with that client; EVE-O no longer takes it back. A client run as administrator can only be raised if EVE-O runs as administrator too: Windows refuses EVE-O the handle, and the only trace is one row in `EVE-O-Preview-priority.csv` |
| Also boost the client the cycle key switches to next | Advanced (**PriorityBoostNextInCycle**, default on; needs the switch above): the client the cycle key will most likely switch to next also gets Above Normal CPU priority |
| Keep the clients stacked in cycle order | Keeps the clients stacked on one spot in cycle order, by window order only (nothing is activated), so a click right after the cycle key lands on the next client even while that client is still busy (**CycleKeepStackOrder**, default on; greyed, with a hint, while **Minimize inactive EVE clients** is on, since it matters only then; it was in the profile file only before) |
| Run EVE-O itself at High priority | Advanced (**EveOPriorityHigh**, default on): EVE-O runs at High priority so its hotkeys and switches are never delayed by a busy CPU. Read when EVE-O starts |
| Caption bar style | Show caption bar, Hide caption bar or Windows default (change nothing) on all eve clients (**CaptionOnClientsStyle**, default **Windows default**). Switching back to **Windows default**, switching to a profile set to **Windows default**, or quitting EVE-O puts back the title bar and resize border that EVE-O removed or added, on EVE clients that are still open and still as EVE-O left them (a client whose window mode was changed in game meanwhile is left alone). Windows of other programs in **ExecutablesToPreview** are left as they are. |
| Animation style | **Original animation (0)**, **No animation (all windows) (1)**, or **No animation (EVE clients only) (2)** (**WindowsAnimationStyle**, default 1). Original is cleaner with fixed window mode. For windowed mode or when minimizing inactive clients, **No animation (EVE clients only)** disables minimize/restore animations per window without altering system-wide Windows settings. While unchosen (the profile key **WindowsAnimationStyleChosen** is false), using minimize inactive clients or the minimize/refresh hotkeys automatically switches to **No animation (EVE clients only)**; choosing an animation style in the GUI sets **WindowsAnimationStyleChosen** to true and preserves your selection. |
| Refresh period, Resize timeout, Wine compatibility mode | Advanced (**ThumbnailRefreshPeriod** (100 to 2000 ms on Windows, 10 to 1000 on Linux), **ThumbnailResizeTimeoutPeriod** (200 to 5000 ms; raise it if preview windows resize wrongly on startup), **WineCompatibilityMode** (**EnableWineCompatibilityMode** in the code)): how often the previews are refreshed and how long resize events are ignored after a size change, in milliseconds (default 500 each), and drawing the previews from copies of the client pictures instead of live thumbnails (default off, on in the Linux build). The Wine mode works only in the Linux build: the Windows build shows the box but always draws live thumbnails. Restart EVE-O after changing the refresh period or the Wine mode |
| Minimize all clients | In the **Global hotkeys** card, with the four rows below. The key that minimizes all clients (**MinimizeAllClientsHotkeys**, default Control+F22). See _Minimize All Clients with Hotkey Setup_ |
| Refresh all clients | The key that refreshes all minimized clients (**RefreshMinimizedClientsHotkeys**, default Control+F21). See _Refresh all minimized clients with Hotkey Setup_ |
| Hide all previews (toggle) | The key that hides and shows all previews (**ToggleHideAllPreviewsHotkeys**, default Control+F20). The clients themselves stay as they are. See _Hide all thumbnails toggle with Hotkey Setup_ |
| Toggle hotkeys, Hotkeys are disabled when using other application than Eve and Eve-O-Preview, Hotkeys are disabled when typing is detected in supported text editors and browsers. | See _Turning hotkeys off_ (**ToggleHotkeysHotkeys**, **ContextualDisable**, **CaretDisable**) |
| Keys… | Next to each of the four key boxes: opens a window with every key of that hotkey, where **Add**, **Replace** and **Remove** change the list and **OK** closes it; the box on the page shows the first key. Each key is written as `modifier+key`, and every change in the card is saved at once |
| CPU cores… | In the **Performance** card: opens a window with **Enforce Core Affinity** and **Cores for characters without their own**. See _The CPU cores… window_ below |
| Login screens… | In the **EVE windows** card: opens a window with everything about login screens: their previews, the launcher's log and the character names lookup. See _The Login screens… window_ below |
| Hide advanced options | The same app-wide switch as on **Setup**, see _Advanced options_ above |

#### **Characters** Tab
One row for every title EVE-O knows: the clients that are running (first), and the titles a per-client setting of the profile holds, shown greyed with "not open" while their window isn't there. Every change is saved at once. The grid fills the page and scrolls inside itself, so a long list (60 characters, say) never makes the page scroll.

| Option | Description |
| --- | --- |
| Filter | The filter box, right above the grid, keeps the rows whose name contains the text. On the **Available characters** tab the box **Exclude already in selected cycle group** stands beside it. The **Other programs** tab hides it: it filters the grid's rows, not that tab's list |
| Three columns | The page is three columns. **Cycle groups**, on the left, top down: **Import characters** (the character import, see above), **Import cycle groups** (the cycle groups of another configuration, beside the ones you have), **Import launch groups** (the EVE launcher's launch groups as cycle groups: the question **Add from launcher…** of the **Cycle groups…** window asks, in a window of its own) and **Add character…** (a row for a character that hasn't logged in yet, under the title **EVE - name**, so its hotkey and cycle groups can be set before it does; it stays listed in this session until a setting holds it, and it is selected), which wrap onto more rows when the column is narrow; then **New group** (it asks the name, the keys and **Resume where this group left off** in one question); then one row per cycle group with its name, its member count, its keys (forward / back) and whether it resumes where it left off. A click on a row (or the arrow keys moving to it) picks the group the middle shows and shows it in the **Settings** column. **Known characters**, in the middle: the three tabs on top, then the filter, then the grid. **Settings**, on the right: the character or the group you clicked last, and it says which. For a character clicked in the grid, its settings (see _The **Settings** column_ below); for a group clicked in the first column, its name, its two keys with their **Keys…** lists, **Resume where this group left off**, and the buttons **Add member…**, **Move group up**, **Move group down** and **Remove group** (which asks first). The page has no gear and no right-click menu: what they held is in the **Settings** column. The **Cycle groups…** window, which the search opens, is a second way to the same settings. Another program's window becomes a row with its tick on the **Other programs** tab |
| Tabs | **Cycle groups** lists the members of the group picked on the left, in cycle order, under a header that names the group, its size and its keys (forward / back), with **Add member…** (it lists the characters not in the group; the ones you tick join its end in the order you tick them). A character in two groups has a row under each, with *also in* and the other group's name after its name. The **Place** column shows the character's place in the picked group, and a number from 1 to 999 typed there sets it, and a character that held that number leaves the group (0 or empty takes the character out of that group). **Available characters** lists every character once, the EVE characters and the other programs' entries together, in the character order (below), and its box **Exclude already in selected cycle group** leaves out the picked group's members. **Other programs** lists the windows of other programs that are open now, each with a tick that keeps it as an entry. The page opens on Cycle groups while the profile has a cycle group and on Available characters while it has none, until you pick one of the two character tabs. The tab you pick is saved, and the page opens on it at every start; Other programs is not saved |
| Order (drag) | Rows are dragged to change their order. On the **Cycle groups** tab, a member dragged between two rows of its group (or **Alt+Up** and **Alt+Down** in the grid) moves earlier or later in its group's cycle; the members take the group's places in the new order, so typed gaps stay. On the **Available characters** tab, one character dragged between two rows of the list (or **Alt+Up** and **Alt+Down**) moves there in the character order (**CharacterOrder** in the profile JSON), with or without a filter: it goes next to the row it is dropped on; custom-ordered characters appear first, followed by un-ordered characters in the default order. The row stays selected, so the key can be pressed again. The window also widens itself once when opened if needed, up to the smallest supported screen's width (1280 px); columns that still do not fit scroll sideways in the grid. The name column is as wide as the longest name shown, up to a limit |
| A character's groups | A drag from **Available characters** onto a group's row in the first column puts the characters dragged in that group, last (onto **New group**, in a new group). The bin (🗑) at the end of a member's row on the **Cycle groups** tab takes it out of that group only, with no question: its settings and its other groups stay |
| Custom label | The character's label, read only in the row: it is typed in the **Settings** column (below) |
| Hotkey | The key that jumps straight to this client (**ClientHotkey**): click the cell and press the keys, a middle or side mouse button, or turn the wheel; Backspace or Delete clears it. See _Hotkey Setup_ |
| Cycle groups… window | Opened by the search (the page's own **Cycle groups…** button is gone), the **Cycle groups…** window manages cycle groups (**Add**, which asks the new group's keys, **Remove**, **Rename**), each group's **Forward:** and **Back:** keys (with **Keys…** for further keys), and **Resume where this group left off** (_Keep place_); the members and their order are set on the **Cycle groups** tab, and a group clicked in the first column has the same settings in the **Settings** column. See _Cycle Clients with Hotkey Setup_ |
| Forget… | A button at the end of a character's **Settings** column: it takes the character's settings out of this profile, after asking, and the question names the cycle groups that still hold it (greyed while its client is open, with *Close the client first to forget it.* under it; a row the character import brought in goes from every profile). Nothing records example characters any more: with no characters the page shows one greyed example row as text, with a line on how characters arrive, and it goes with the first character. The example rows an older profile started with are taken out when the profile loads (and are gone from the file at its next save) |

Other programs have rows too, with a program icon, wherever a preview can go by a name; their cells save under that name as a character's do. Every entry has its row, open or not, under the entry's name with the program in brackets, e.g. **Wanderer [chrome]**, and a preview hidden here stays hidden whatever page it shows. A program in **Every window** mode has one row for its windows without an entry, e.g. **chrome (other windows)**, which hides all of them: it goes by the program's name as Windows spells it, capitals included, so it appears when one of those windows first opens and stays while a setting holds it; one in **Main window only** mode shows its open main window by its title; one in **Only windows with an entry** has its entries' rows only. The row's **Other…** window (**More settings…** in the **Settings** column) holds the entry's and the program's own settings (see _Other programs_ below).

#### The **Settings** column (Characters tab)
The settings of the character clicked in the grid, top to bottom, then its two buttons, **More settings…** and **Forget…** (above); nothing here is per group, and every change is saved at once. **Show name**, **Hide preview**, **Never minimize** and the login-screen mark were columns of the grid's rows until they moved here, where each has its name in full (what each does did not change). The longer parts fold (**Preview mode**, whose header names the mode picked, **Own value overrides**, **Core mask (CPU affinity)**, the not-shown list and **Saved places**), closed at first, so the column fits the page at its default size without a scroll bar; it scrolls down only when you open more than fits. The settings search lands here too: it shows the character the grid has picked (or the first one) and puts the focus on the setting. An _override_ is a tick box with its value under it: unticked, the value shown is the global one in force; ticked, the character has its own. Nothing is greyed: a value changed while its box is unticked becomes the character's own and ticks the box.

| Option | Description |
| --- | --- |
| Custom label | A role or any text for the character ("Scout", "Hauler"; **PerClientLabels**, by client name), empty by default; Enter or leaving the box saves it, Esc puts it back, and the grid's row shows it. A custom label is drawn on the preview only when it is set and the **Overlay** tab's **Custom label** row is on, at that row's position, whether the name is shown or not and even with **Character name** off |
| Show name | When ticked (the default), the preview shows the character's name; unticked hides the name on that client's preview (**PerClientHideName**, by client name; no entry means shown). The name itself is not editable. The **Character name** box on the **Overlay** tab hides all names |
| Hide preview | When ticked, the client has no preview (**DisableThumbnail**, by client name); it stays hidden on the next EVE client or EVE-O Preview run, until unticked again |
| Never minimize | When ticked, the client is left where it is when another client comes to the front with **Minimize inactive EVE clients** on (**PriorityClients**), and **Minimize all clients** skips it too |
| Login-screen character | Read only, shown only for a character picked as an account's login-screen character, with **Accounts and their characters…** in the **Login screens…** window of the **General** tab |
| Client state | Whether its client is open now. Not an action: nothing here starts, closes or brings a client to the front |
| Preview mode | **Global**, **Plain preview** or **Live** (**PerClientPreventPreviews**: no entry follows **Overwrite previews**, an entry forces the plain or the live preview). While it is not **Live**, **A plain preview shows** asks **A color** or **An image**: the color is the **Plain-preview color** override under it (**PerClientPreventPreviewColor**), the image a file picked with **Choose…** (**PerClientPreventPreviewImage**, the overwrite image of the Previews page). Answering **A color** over a global image saves "no image" for the character; over a global color it takes the character's image away |
| Own value overrides | **Highlight color** (**PerClientActiveClientHighlightColor**), **Preview size** (**PerClientThumbnailSize**) and **Zoom anchor** (**PerClientZoomAnchor**, the 3x3 grid) |
| Core mask (CPU affinity) | **PerClientCoreAffinity**: **All cores** and a box per core of this PC; unticking the last core goes back to all cores. Not shown for another program's window |
| Not shown on this character's preview | A list that folds (**Show the list**), with a line that counts what is off: the **Status events** and **Status effects** of the Overlay page and **System name**. A tick switches it off for this character only (**PerClientRefusedMarkers**, **PerClientHideSystemName**); one way only, so what the Overlay page has off stays off. The ISK counter is text, not a marker, and has no box here. An EVE character's only |
| Don't use login screen support for this character | **PerClientNoLoginSupport**: the character is not kept after a log-off and its login screen is not told apart; it matters only while login screen support is on. An EVE character's only |
| Saved places | **Preview position** and **Client window position and size**, each with its value and a **Reset**. With **EnablePerClientThumbnailLayouts** on a character has a preview position per client in front: the column shows where its preview goes while it is in front itself, says how many are saved, and **Reset** takes out every one of them (**FlatLayout**, **PerClientLayout**), as the **Other…** window's does. The window's value is **ClientLayout** (width × height at x, y, and whether maximized). Both wait while the client is open: it writes its places again as it is used |
| More settings… | Opens the character's **Other…** window (below), which also holds what this column does not: **Don't read this character's game log** and, for another program's window, its entry and its program's settings |

#### The **Other…** window (Characters tab)
Everything that is set for one character, in a window with the character's name. It is made when **More settings…** in the **Settings** column is clicked, or when the search lands on one of its settings, and closes with **Close** or Esc; every change is saved at once. Each setting is an _override_: unticked, the character follows the global value; ticked, it has its own.

| Option | Description |
| --- | --- |
| Preview mode, Plain-preview color | **Global**, **Plain preview** or **Live** (**PerClientPreventPreviews**), and the plain preview's color (**PerClientPreventPreviewColor**): whether the character's preview shows the client or a plain color, and which color |
| Overwrite image | The image the character's overwritten preview shows (**PerClientPreventPreviewImage**): **Choose…** gives it a file of its own, **Remove** gives it none, so it shows its color; unticked, it uses the global **Image file** of **Overwrite previews** |
| Highlight color | The color of the active client highlight for this character (**PerClientActiveClientHighlightColor**) |
| Preview size | The preview's size for this character (**PerClientThumbnailSize**) |
| Zoom anchor | Where this character's preview zooms from (**PerClientZoomAnchor**) |
| Core mask | The cores this character's client may run on (**PerClientCoreAffinity**; greyed for another program's window) |
| Don't read this character's game log | Leaves the character out of the game log, in every profile (**GameLogOptedOutCharacters** in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`, none by default): its log files are not read, and its preview shows no marker and no system name from the log. Forget takes it out too. An EVE character's row only |
| Saved places | Whether a preview position (**FlatLayout**, **PerClientLayout**) and a client window layout (**ClientLayout**) are saved for the character, each with a **Reset** that takes out only this character's entries |

Another program's row has a card of its own at the top of the window, **Another program's window** (see _Other programs_ below for what each setting does). An entry's row shows its program and the entry's settings, saved to the entry, and the previews are named again: **Entry name** (a new name must be free, and the settings saved under the old name go with it; the window follows the row), **Title contains**, **App window**, **Keep until closed**, **While another tab is in front** (**Placeholder**, **Show it**, **Hide the preview**) and **Restore this window's position**, then **Remove this entry…**. A typed text is taken when its box is left, on Enter, or when the window closes. The row of a program's windows without an entry (**chrome (other windows)** on **Every window**, or a window on **Main window only** by its title) has **Create a permanent entry for this window** instead. It asks for the entry from the program's open windows (the row's own window first), and the window then shows the new entry. The settings saved under a window's title go with it only when the new entry takes that window (the dialog's tick on, and its match finds the window); those under a program's name stay there, for its other windows. A window known only by its title has its program found from its open window when its **Other…** window opens, so for a closed one the action waits until it opens. Under these, on every row whose program is known, are the program's own settings: **Windows of the program with a preview** and **Remove the program…**.

#### The **CPU cores…** window (General tab)
The CPU cores. It is made when the button is clicked and closes with **Close** or Esc; every change is saved at once.

| Option | Description |
| --- | --- |
| Enforce Core Affinity | Request EVEOnline clients to have CPU core affinity as per configuration (stored in profile JSON under **CoreAfffinity**, spelled with three *f*s for backward compatibility). A character's own cores are set in its **Other…** window; the cores of a client without any are the next row's. It is applied when a client opens or logs in to a character, and on a profile switch (not at once to the running clients). Unticking it doesn't release the clients already kept on their cores: they stay so until they restart. A client run as administrator can only be kept on its cores if EVE-O runs as administrator too |
| Cores for characters without their own | The cores such a client may run on: **All cores** (the default, the empty text of **DefaultCoreAffinity**) or only the ones ticked (one 0 or 1 for each core, core 0 first; unticking the last ticked core goes back to all cores). A line under the list says how many of this PC's cores a mask allows, e.g. **Allows 4 of 16 cores** for the old default `11001100`, which leaves the other cores out |

#### The **Login screens…** window (General tab)
Everything about login screens and the launcher. It is made when the button is clicked and closes with **Close** or Esc; every change is saved at once.

| Option | Description |
| --- | --- |
| Exclude login screens together | When ticked, a Shift+click excluding or including one login screen excludes or includes all login screens together across restarts (**ExcludeLoginScreensTogether**). When unticked (default), a Shift+click excludes only that one |
| No preview for a client at the login screen | Clients that are still at the login screen get no preview (**HideLoginClientThumbnail**, default off) |
| X, Y | Advanced (**LoginThumbnailLocation**, default 5, 5): where the first preview of a client at the login screen goes, in pixels from the top left corner of the screen; more go side by side from there, each on a spot of its own: to the right, then in the next row below when a row is full (and, when those are full, in the rows above it), never over another preview; the first one always goes on this spot itself, whatever stands there, as before, and with no free spot left on its monitor the next ones go there too. A spot a client leaves when it logs in is taken by the next login screen; none is saved. With **Lock preview positions** on, a dragged one goes back to its own spot. A place off the screen is moved onto it |
| Clients keep their character after logging off | When ticked (**KeepCharacterAfterLogOff**, default on), a client window keeps the last character it showed until the window closes, also after it logs off to the login screen: the preview is labelled **EVE (Pilot)** (or plain **EVE** when the character's **Show name** is off), and everything set for that character keeps applying: its place in a cycle group (and _Keep place_), own hotkey, priority client, core affinity, preview place and size, colours, name and label. A Shift+click exclusion stands, and **No preview for a client at the login screen** hides the logged-off preview but not its place in the cycle. A different character logging in on that window takes it over, and the character is free for another window. A window EVE-O never saw with a character stays plain **EVE**. After EVE-O restarts, a window still logged off gets its character back from `Profiles\EVE-O-Preview.client-record`, which EVE-O writes when a window's character changes or a window with one closes (never for a log-off). Unticked: a logged-off window is **EVE** until it logs in, as before |
| Tell login screens apart by the EVE launcher's log | When ticked (**TellLoginScreensApart**, in the Login screens… window, under *Clients keep their character after logging off*, which it needs; off by default; app-wide, saved in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`), EVE-O reads the EVE launcher's log files (read only) and each client's start time, to see which account, and which character, a client was started for. A login screen started for a character goes by that character (**EVE (Name)**); one started for an account goes by the character chosen for it under **Accounts and their characters…** (**LoginScreenCharacters** in the active profile), or by the account's only known character, labelled **EVE (Name's account)**. If an account has several known characters and no preset pick, it stays plain **EVE** until a character is chosen. (The launcher's last-played character is not used, avoiding guesses across multi-character accounts.) A window's own title wins as soon as it names a character. EVE-O learns which characters belong to which account as you log in and keeps that on this PC; nothing is sent anywhere unless **Look up character names from CCP's public API** is turned on (which queries character IDs only). Login tokens and command-line arguments written by the launcher are never kept, stored, or logged. Start accounts one by one, or at least 1 second apart in the launcher's groups: clients started within a few hundredths of a second of each other are told apart only once they log in. In debug mode, what it did is in `EVE-O-Preview-identity.csv` in the log folder (names only). Unticked: nothing is read, asked or written, as before |
| Accounts and their characters… | Opens a dialog to pick which character a login screen goes as for each account EVE-O knows (**LoginScreenCharacters**, saved per profile in the profile JSON; button enabled only when **Tell login screens apart by the EVE launcher's log** is on). Each profile is a separate preset: switch profiles to switch presets. Without a pick, an account with one known character goes by that character, and one with several stays plain **EVE**. A **Forget** button allows removing an account from the launcher identity store |
| Look up character names from CCP's public API | When ticked (**LookUpCharacterNames**, on by default; app-wide, saved in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`; enabled only when **Tell login screens apart by the EVE launcher's log** is on), EVE-O queries CCP's public ESI (`POST https://esi.evetech.net/latest/universe/names/?datasource=tranquility`) for character names matching IDs found in the launcher log, displaying names without waiting for them to log in. Only character IDs are sent: no account IDs, tokens, names, or log text are sent. On by default; the setup wizard's **Disable all game log related features** box turns it off |

#### **Previews** Tab
What the previews look like and where they go. Cards: **Display**, **Snap to grid**, **Zoom on hover**, **Previews and layouts**, **Mouse on previews** and, unless **Hide advanced options** is ticked, **Edge snapping**. (This page was the **Thumbnail** tab and, for zoom, the **Zoom** tab.)

**Mouse on previews.** A card with one line on the three gestures a player needs first (a click brings that client to the front, Shift + click leaves the client out of cycling or takes it back in, a right-button drag moves the preview) and **Mouse action list…**, which opens a small window with every gesture and what it does, the list of _Mouse Gestures and Actions_ below, and a **Close** button (Esc closes it too). The window is made when the button is clicked and gone when it closes. The settings search finds the button by words such as Shift, click, exclude, minimize, move or resize, opens this page and puts the focus on it.

**Where a new preview goes.** A preview with no saved place (a character EVE-O hasn't seen before, a login screen's client that logs in as one, or another program's window with an entry, also one that takes an entry while open) goes to the first free spot next to the previews already placed: on the monitor that holds the most of them (the main monitor when there are none), to the right of the last preview in their first row, then in the next row below (and, when those are full, in the rows above them), never over another preview, the login screens' spot (**LoginThumbnailLocation**) or a spot a login screen's preview holds next to it, and on the grid with **Snap to grid** on. The spot is saved as if the preview had been dragged there (with **Unique layout for each EVE client**, in the layout of the client in front). A saved place always wins, and a preview that has a place keeps it. With no room left on that monitor, the preview goes where it went before (a new window to the top left corner of the main monitor, a client that logs in stays at its login screen's spot) and nothing is saved, so it is placed again the next time it comes. A program's window that goes by its title (**Main window only (as before)**, no entry matched) is placed the same way, but its spot isn't saved: its title changes, and a place saved under the title it first showed would stay in the profile, with a row on the **Characters** page, for every title it starts with. It is placed again the next time it comes; a drag still saves its place, as before. On the very first start, while the profile EVE-O made from the defaults is still unchanged and in use, a placed spot isn't saved either (it is placed again the next time), so **Use these settings** on the setup wizard's offer of settings found elsewhere still replaces that profile. That lasts until something in it is changed (a setting, or a preview dragged) or **Use these settings** takes the found settings instead; **Keep them, set up anew** and **Delete them** leave it unchanged. A preview that comes while the pointer rests on another one keeps clear of the spot that one moves to when the pointer leaves (a client that logs in under the pointer stays there until then).

| Option | Description |
| --- | --- |
| Opacity | Determines the inactive EVE thumbnails opacity (from almost invisible 20% to 100% solid), in steps of 1% (stored in profile JSON under **ThumbnailsOpacity**, default 0.5). A preview shows the opacity as set: 90% to 99% no longer show as 100% (before 8.0.2.68 everything from 90% was shown solid). Dragging the bar updates previews immediately and coalesces disk saves to write once after 300 ms quiet |
| Width (**ThumbnailSize**) | Thumbnails width. Can be set to any value from **192** to **960** points. Number boxes are directly typeable, and coalesce disk saves to write once after 300 ms quiet |
| Height (**ThumbnailSize**) | Thumbnails Height. Can be set to any value from **108** to **540** points |
| Lock aspect ratio (**LockThumbnailSizeRatio**) | When on, changing width or height proportionally updates the other to preserve the aspect ratio. A scale slider scales preview size between minimum and maximum while keeping the ratio; dragging updates live and coalesces saves |
| Size example | Under the size boxes, a picture of the monitor with one rectangle for each EVE client running now (at least one), drawn to scale at the size you set, and a line with the share of the monitor they would cover. It follows clients as they start and close. It is a picture only: it changes no size, limit or setting. The setup wizard's **Previews** screen has the same example, drawn for the characters EVE-O knows, because no client need be running there |
| Overwrite previews | Overwrite the previews of clients with a solid color, so they show no picture (**PreventPreviews**) - unless overridden by PerClient settings (**Preview mode** in a character's **Other…** window) |
| Color (of **Overwrite previews**) | (**PreventPreviewColor**) Background colour to use for preview windows if not showing preview (and not overridden by PerClient settings). Do NOT select #000001 else you will be clashing with Transparency settings. |
| Image file (of **Overwrite previews**) | (**PreventPreviewImage**) An image file shown in place of the color: **Choose…** picks it, **Remove** goes back to the color. Any file Windows decodes as a picture is taken (png, jpg, bmp, gif, tiff, ico and the rest): a file is judged by whether it decodes, not by its name, and an animated one animates. It is stretched to fill the whole preview, so all of it shows, though not at its own ratio. It is read and decoded once, not at every repaint, and previews of the same file share it. A file that is missing, locked or will not decode shows the color instead, and the cycle log says why, once per client |
| Show frames (**ShowThumbnailFrames**) | Determines whether previews should be displayed with window caption and borders |
| Snap previews to grid (**ThumbnailSnapToGrid**) | Force Thumbnails to snap to defined grid when moved. Works on borderless previews only (dragging a preview by its window frame when **Show frames** is enabled does not snap to grid) |
| Snap X / Snap Y | X/Y grid pixels (**ThumbnailSnapToGridSizeX**, **ThumbnailSnapToGridSizeY**) |
| Enable zoom on hover (**EnableThumbnailZoom**) | Determines whether a thumbnail should be zoomed when the mouse pointer is over it. The zoom lasts while the pointer is over the preview's own place: moving on to the part only the zoom covers ends it, and a click there, with or without Control or Shift, does nothing but end it (it is a neighbour's place, which the zoom hid). A preview that, zoomed, would no longer be under the pointer (one left across the edge of the monitor's work area, over the taskbar say) doesn't zoom |
| Zoom factor (**ThumbnailZoomFactor**) | Thumbnail zoom factor. Can be set to any value from **2** to **10** |
| Zoom anchor (**ThumbnailZoomAnchor**) | Sets the starting point of the thumbnail zoom |
| Previews always on top (**ShowThumbnailsAlwaysOnTop**) | Determines whether EVE client thumbnails should stay on top of all other windows |
| Hide previews when EVE client is not active (**HideThumbnailsOnLostFocus**) | Determines whether all thumbnails should be visible only when an EVE client is active. The previews are hidden after a fixed delay of 2 refresh periods of the previews (about 1 second at the default refresh period), so a quick switch to another window and back does not hide them and show them again. The **Hide all previews (toggle)** hotkey uses the same delay (its own refresh counts as the first of the 2). The delay is not a setting (**HideThumbnailsDelay**, see **Configuration File-Only Options**) |
| Track client locations (**EnableClientLayoutTracking**) | Determines whether the client's window position should be restored when it is activated or started, and tracked whenever a client comes to the front (via cycling, Alt+Tab, or click). EVE clients only: windows of other programs in **ExecutablesToPreview** (a browser, for example) are neither recorded nor moved, except an entry's window with **Restore this window's position** on (the entry's **Other…** window, see _Other programs_) |
| Unique layout for each EVE client (**EnablePerClientThumbnailLayouts**) | Determines whether thumbnails positions are different depending on the EVE client being active |
| Snap previews to other previews | Advanced, the **Edge snapping** card (**EnableThumbnailSnap**, default on): a preview dragged near another shown preview docks against it, edge to edge. Only previews without frames: with **Show frames** on it does nothing. It doesn't snap to screen edges. Right-click it and choose **Reset to default (On)** to put the snapping back and also the smallest and largest preview size back to their defaults (**ThumbnailMinimumSize** and **ThumbnailMaximumSize**, see **Configuration File-Only Options**) |

#### **Overlay** Tab
What is drawn on a preview. Under the intro, one table of the components: **Character name**, **System name** and **Custom label**, each a row with its tick box, **Size** (the font's point size, **6** to **36**, the same font the **Font** button picks), **Position** (Top left ... Bottom right), **Font**, **Font color**, **Edge color** and **Edge thickness**; then **Status events** (the icons' size and corner) and **Status effects**; then **Highlight active client** with its style, color and thickness. Under the table the two lists, **Status events (symbols)** and **Status effects (bleed effects)**, and last **Use alternative logs location**. Everything shows whether **Hide advanced options** is ticked or not, except the highlight's thickness. The **Open dummy preview** button opens the **Dummy preview** window (below).

| Option | Description |
| --- | --- |
| Character name (**ShowThumbnailOverlays**) | The box of the **Character name** row: determines whether character and client names should be displayed on previews. With it off only the name is hidden: each other component of the table shows by its own box (**System name**, **Custom label**, **Status events**, **Status effects**), and the cycle group mark (Shift + click), which has no box, and the border of **Highlight active client** are still drawn. With every component off a preview shows the border alone |
| Highlight active client (**EnableActiveClientHighlight**) | Determines whether the thumbnail of the active EVE client should be highlighted with a bright border (default on; the setup wizard's **Previews** screen offers it too). The border is drawn whether **Character name** is on or off |
| Color (**ActiveClientHighlightColor**) | Color used to highlight the active client's thumbnail in case the corresponding option is set |
| Outline Style | Dash style of the active client's highlight border (**ActiveClientHighlightDashStyle**): **Solid**, **Dash**, **Dot**, **DashDot**, or **DashDotDot** (default **Solid**; a saved profile keeps the style it holds, so one saved with the earlier default keeps **DashDotDot**) |
| Cycle Group Indicator Position | The position of Exclude from Cycle Group Indicator (**CycleGroupIndicatorAnchor**), set in **Where things sit on a preview…**, which the **Previews** page's zoom anchor line opens; the Overlay page does not show it. Valid values in the configuration file are **0-8**: 0-NW, 1-North, 2-NE, 3-West, 4-Center, 5-East, 6-SW, 7-South, 8-SE. The default value is **0** (NW) |
| Character name: Font (**OverlayLabelFont**), Size | The font name, style and size of the character name; the row's **Size** slider sets the same font's point size |
| Character name: Font color (**OverlayLabelColor**) | The color of the character name |
| Character name: Edge color (**OverlayLabelOutlineColor**) | The color of the name's outline (the same color as the font draws it the original way) |
| Character name: Edge thickness (**OverlayLabelOutlineSize**) | The size of the name's outline (0 draws it the original way) |
| Character name: Position (**OverlayLabelAnchor**) | The position of the character name on the preview |
| Custom label: Position (**ClientLabelAnchor**) | The place of the characters' own labels (the **Custom label** column of the **Characters** tab) on every preview, in the look of the **Custom label** row. Valid values in the configuration file are **0-8**: 0-NW, 1-North, 2-NE, 3-West, 4-Center, 5-East, 6-SW, 7-South, 8-SE. The default is **7** (South, bottom centre): none of the overlay's other elements starts there |
| Highlight thickness | Advanced (**ActiveClientHighlightThickness**, default 4, **1** to **10**): the thickness of the border that highlights the active client; the picture of the client leaves that much room for it |
| System name (**GameLogSystemName**), its Position, Font color, Edge color, Edge thickness, Font and Size | The **System name** row (its box on by default; **SystemNameLabelAnchor**, default NE; **SystemNameLabelColor**, default Orange; **SystemNameLabelOutlineColor**, default Black; **SystemNameLabelOutlineSize**, **0** to **10**, default 1; **SystemNameLabelFont**, default GenericSansSerif, 10pt, Bold): the solar system name label on a preview, which shows the system name from the game log. The box is a switch of its own, whatever **Character name** and **Status events** say: on by itself it starts the game log reader, which then reads for the system name alone. Positions are **0-8**: 0-NW, 1-North, 2-NE, 3-West, 4-Center, 5-East, 6-SW, 7-South, 8-SE |
| Custom label, its Font color, Edge color, Edge thickness, Font and Size | The **Custom label** row (**ClientLabelEnabled**, off by default; **ClientLabelColor**, default Orange; **ClientLabelOutlineColor**, default Black; **ClientLabelOutlineSize**, **0** to **10**, default 1; **ClientLabelFont**, default GenericSansSerif, 10pt, Bold): a character's own label (the **Custom label** column of the **Characters** tab) is drawn on its preview only while the row's **Custom label** box is on, in this font, color and outline, and not in the character name's. A label set while it is off is kept and not drawn. The place is **ClientLabelAnchor** |
| Status events (**GameLogEnabled**) | The box of the **Status events** row, on by default, so a profile from an older version has it on too: the status events of its list, their icon row, the Decloaked alert border, the ISK counter and Ratting idle. **Status events**, **System name** and **Status effects** are each a switch of their own, and the setup wizard's **Disable all game log related features** turns all three off. EVE-O reads EVE's log files, read only, while any of the three is on, and only for those that are on: the Gamelogs, and of the chat logs only the Local files and of those only the lines of `EVE System`. Nothing leaves the PC. With the three off, or every box of their lists off, the reader does not start. Ticking one of the three while the game log features are refused asks first, as **Status events** always did. The system name from the log shows on the preview's system label; the log is its only source. Events from the log also show as icons in the icon row of the character's preview, each with its own colour: **Disconnected** (until the client writes again, 10 minutes at most), **Decloak** (with its alert border, which waits with it until focus; ended by a jump), **Autopilot arrived** (ended by a jump), **Out of ammo** (no icon when the module's reload line follows within a second) and **Invites** to a fleet or a conversation (no name of the inviter; the fleet join line ends the fleet invite). Those four say something happened on a client you were not watching, so no timer ends them: one that fires while its client is in the back stays until that client is brought to the front (the client EVE-O last saw in front), and goes then; one that fires while its client is in the front shows for 10 seconds. If the client goes to the back inside those 10 seconds, the marker waits again for the next time it is in front. The clears that are no timer stay: a jump ends Decloak and Autopilot arrived, and a marker never outlives its client. The combat events: **Under fire** (a status effect with no icon and no border: a red color bleed while **GameLogStatusBleed** is on, for 10 seconds after the last hit line, started again by each hit and ended by a jump; only a hit by another player counts, the `[corp](ship)` of the line tells a player from an NPC, so NPC fire gives none), **Aggression** (crossed swords in a ring that shrinks with the time left, when a stargate refuses the client for its recent acts of aggression; for 60 seconds, ended by a jump) and **Bounty ticks** (a coin, 10 seconds after the last bounty payout line; off by default). Two more are opt-ins, off by default and made from the same bounty payout lines: the **ISK counter**, the ISK of those lines added up since EVE-O began reading that character (it starts again with EVE-O, with a new character and when the tick box goes off), as short text (`1.2M ISK`) at the bottom left of its preview, moved to the next corner when a label is there and kept clear by the icon row, and **Ratting idle**, an hourglass once a client that was getting bounty payout lines has had none for 3 minutes. Its clock renews itself, so it stays however long the wait lasts, until the next payout line; bringing that client to the front does not end it, as it is a condition and not news. Each has its tick box, and an opted out character shows none. The line beside **Use alternative logs location** says whether the log folder was found and how many clients are bound |
| Status events (symbols) | The left list, one tick box per status event: Disconnected (**GameLogDisconnected**), Decloaked (**GameLogDecloak**), Autopilot complete (**GameLogAutopilotArrived**), Out of ammo (**GameLogOutOfAmmo**) and Chat+fleet invites (**GameLogInvites**), on by default, and Aggression+stargate denied (**GameLogAggression**), Bounty ticks (**GameLogBountyTicks**) and ISK counter (**GameLogIskCounter**), off by default; after them Ratting idle (**GameLogRattingIdle**, off by default). A bounty payout line counts for the last three. They apply to every character; a character can be left out in its **Other…** window. The log text is English: in another language of the game client some or all of them may not show |
| Status effects (bleed effects) | The right list, one tick box per status effect, each with its **Intensity X**, **Intensity Y** and **Color**: Warp scrambled (**GameLogWarpScramble**), Warp disrupted (**GameLogWarpDisruption**), Neuts, an energy neutralizer on the client (**GameLogEnergyOnYou**), and Nosferatu, a nosferatu on the client (**GameLogNosferatuOnYou**), then Under fire, players only (**GameLogUnderFire**) and Failed warp, a fleet warp a bubble held back (**GameLogDidntWarp**), on by default; the client's own neutralizers and nosferatu give none. Decloak (**GameLogDecloakEffect**), off by default, is the Decloak event's effect: the same line also tints the preview blue until that client is brought to the front, beside the Decloak symbol and its own tick box, so a player may have the symbol, the bleed, both or neither. The box of the **Status effects** row (**GameLogStatusBleed**, on by default) is the switch of the status effects, whatever **Character name** and **Status events** say: on, the preview is tinted in the color of the strongest status effect on the client, as long as it lasts; Under fire and the Decloak effect show only as this bleed, and the other effects' symbols are on the icon row of **Status events** while that is on. Off, no status effect is read or shown, and the list is greyed. A status effect box starts the reader while **Status effects** is on; the switch alone, with every box of its list off, does not. An effect's **Intensity X**, **Intensity Y** and **Color** are its bleed's reach, strength and color, each a setting of its own in the rows below, with a search and a reset entry: **Reset to default** puts the default look back, and the key is left out of the profile again |
| Under fire: Intensity X, Intensity Y, Color (**GameLogUnderFireBleedReach**, **GameLogUnderFireBleedStrength**, **GameLogUnderFireBleedColor**) | Under fire's bleed, a smooth glow in from every edge of the preview that fades to nothing (task 1083). **Intensity X** (reach) is how far in the glow reaches: unset by default, which is 0.10 (100 on the slider), the glow's standard depth, 0.16 of the preview's shorter side with the pulse and 0.22 without; the depth follows the reach in step (50 is half as far), and the reach is held between 3/129 (about 0.023) and 0.125. **Intensity Y** (strength) is how strong the glow is at the preview's edge, in 64ths: unset by default, which is 0.20 (13 on the slider) (an alpha of 0.80 at the top of the pulse, 0.35 at its bottom; 0.55 without the pulse, over a wash of 0.18); a higher strength lays that alpha on more times, so every step from 1 to 64 is its own, the highest near solid. **Color** is a color name (such as `Gold`) or `"r, g, b"` in the file; unset by default, which is red (255, 0, 0), and **Its own** on the dropdown. Each is written only once set |
| Warp scrambled: Intensity X, Intensity Y, Color (**GameLogWarpScrambleBleedReach**, **GameLogWarpScrambleBleedStrength**, **GameLogWarpScrambleBleedColor**) | As Under fire's, for the warp scramble's bleed; its default color is dark blue (36, 71, 184) |
| Warp disrupted: Intensity X, Intensity Y, Color (**GameLogWarpDisruptionBleedReach**, **GameLogWarpDisruptionBleedStrength**, **GameLogWarpDisruptionBleedColor**) | As Under fire's, for the warp disruption's bleed; its default color is blue (63, 127, 224) |
| Failed warp: Intensity X, Intensity Y, Color (**GameLogDidntWarpBleedReach**, **GameLogDidntWarpBleedStrength**, **GameLogDidntWarpBleedColor**) | As Under fire's, for the bleed of a client that did not warp with its fleet; its default color is the warp disruption's blue (63, 127, 224) |
| Neuts: Intensity X, Intensity Y, Color (**GameLogNeutralizerOnYouBleedReach**, **GameLogNeutralizerOnYouBleedStrength**, **GameLogNeutralizerOnYouBleedColor**) | As Under fire's, for the bleed of an energy neutralizer on the client; its default color is yellow (230, 194, 41) |
| Nosferatu: Intensity X, Intensity Y, Color (**GameLogNosferatuOnYouBleedReach**, **GameLogNosferatuOnYouBleedStrength**, **GameLogNosferatuOnYouBleedColor**) | As Under fire's, for the bleed of a nosferatu on the client; its default color is orange (232, 168, 46) |
| Decloak: Intensity X, Intensity Y, Color (**GameLogDecloakEffectBleedReach**, **GameLogDecloakEffectBleedStrength**, **GameLogDecloakEffectBleedColor**) | As Under fire's, for the Decloak effect's bleed; its default color is the Decloak border's blue (0, 191, 255) |
| Pulse the glow (**GameLogStatusBleedPulse**) | The box beside **Status effects**, on by default: the status effect's glow pulses, its strength rising and falling about once a second. Off, it stands still, and a light wash of its color lies over the whole preview under a glow that reaches further in. The glow is a window of EVE-O's own over each preview's client area and under its labels and icons, made only while a bleed is shown: see-through, click-through and never taking the focus, and nothing of it is read from the screen. One timer drives the pulse of all previews, and only while a pulsing glow is shown. The **Dummy preview** pulses with it. Greyed while **Status effects** is off |
| Status events: Position, Size | The corner of the preview where the row of status event symbols starts (**GameLogIconAnchor**, default Bottom right; in the configuration file **0** NW, **2** NE, **6** SW, **8** SE, and another value counts as the corner on its right and bottom side) and the size of the symbols (**GameLogIconSizePercent**, **50** to **200** percent of the size that follows the preview, default 100) |
| Use alternative logs location | The folder that holds **Gamelogs** and **Chatlogs** (**GameLogFolder**, empty by default: `EVE\logs` under Documents), for EVE under Wine or Proton in another prefix than EVE-O's. Ticking the box opens a folder picker when no folder is set yet (**Browse…** picks another); unticking it reads the default folder again. A typed folder is taken when the box is left |
| Open dummy preview | Opens the **Dummy preview** window: a made-up preview of the components that are on, drawn as the page's settings draw them, which follows every edit of the page at once. Drag a component to another of the nine cells and it snaps there when let go; that is its **Position** setting, so the page's dropdown follows, and a dropdown change moves it in the window. On first open the components are spread out where their places allow. Along the bottom, one toggle per status effect the page ticks shows that effect's bleed, one at a time: a preview control that saves nothing and ignores the effects' own timers. The small X in its corner, its **Close** button or Esc closes it; it goes when the page goes, and keeps its place and size for the session |

#### **Intel** Tab
Lookups of what you copy in EVE, and Dotlan for the system you are in. Cards: **Intel button** and **Dotlan button**. Per profile.

| Option | Description |
| --- | --- |
| Show the intel button (**IntelButtonEnabled**, card **Intel button**) | Off by default. On, a small button stays on top of your screen, and you drag it where you like (its place is kept in the profile). Copy a character name, Local's member list or a d-scan in EVE as you already do, then click the button: the matching site opens in your default browser. Each click sends the text you copied and nothing else; see _Intel button_ below for what goes where |
| Hide the button (its hotkey still works) (**IntelButtonHidden**) | Off by default. On, the intel button is not drawn while the feature stays on: its paste hotkey still works. With **Show the intel button** off nothing works, whatever this box says |
| Paste hotkey (**IntelClipboardHotkey**) | A hotkey that does what a click on the intel button does: it reads what you copied, once at the press. Empty by default; none is registered while the intel button is off. Written as every hotkey is (for example `Control+F11`); a key another hotkey of the profile has is refused |
| Reset its position | Puts the intel button back at the top of the main monitor, for when it ends up off screen |
| Show the button that opens Dotlan for your system (**DotlanButtonEnabled**, card **Dotlan button**) | Off by default. On, a second small button stays on top of your screen, beside the intel button until you drag it elsewhere (its place is kept in the profile). A click opens Dotlan (`evemaps.dotlan.net`) in your default browser for the system of the client EVE-O last saw in front. It needs the game log's **System name** on for that character (**System name** on the **Overlay** tab, and the character not left out of the game log); without a system it opens nothing and says why. That is the main action by default; the clipboard is read only by the **Clipboard system** action, once at its press; see _Dotlan button_ below |
| Hide the button (its hotkeys still work) (**DotlanButtonHidden**) | Off by default. On, the Dotlan button is not drawn while the feature stays on: its two hotkeys still work. With the Dotlan button off nothing works, whatever this box says |
| Page (**DotlanButtonPage**) | Which Dotlan page a click opens: **System page** (the default), or the system's region map with the system marked: **Region map**, **Map: jumps**, **Map: ship kills**, **Map: pod kills**, **Map: NPC kills** or **Map: NPC kill delta**. In the configuration file **0** to **6** in that order; another value counts as **0** |
| Main action (a click) (**DotlanMainAction**), Side action (hotkey only) (**DotlanSideAction**) | The button has two lookups: **Current system**, the system of the client last in front, from the game log (**0**), and **Clipboard system**, the system name you copied (**1**). Each box's tooltip says what its words mean. A click runs the main action only; picking one box swaps the other. Defaults: the current system is the main action, the clipboard the side one. The clipboard is read once, at the press, and the name must be in EVE-O's own list of systems (trimmed, any case); otherwise nothing opens and the line by the button says so |
| Current system hotkey (**DotlanSystemHotkey**), Copied name hotkey (**DotlanClipboardHotkey**) | A hotkey per action, main or side, that does what a click does for that action. Empty by default. Written as every hotkey is (for example `Control+F9`); a key another hotkey of the profile has is refused |
| Reset its position | Puts the Dotlan button back at the top of the main monitor, just right of where the intel button starts, for when it ends up off screen |

#### Other programs
The programs whose windows get a preview (**ExecutablesToPreview**), and, for each program other than EVE's (a browser, for example), how its windows are found and named. An EVE client always goes by its window title (its character's name); nothing here changes anything for EVE clients. Every change is saved at once. Written to the profile only when used (**OtherPrograms**). They had a page of their own, **Other programs**, until GUI G7: its controls are now on the **Characters** page, where every window that goes by a name is a row, and in the row's **Other…** window. The search finds them under **Characters** and shows the page with **Show** on **Other programs**.

| Option | Description |
| --- | --- |
| Programs | A tick on one of its open windows on the **Characters** page's **Other programs** tab adds a program, with that window's entry (**+ Add…**, **Application…** did until it went with the page's new layout). **Remove the program…** in the **Other…** window of any of its rows asks first (No is the default) and removes the program and all its entries; the settings saved under their names stay in the profile. EVE's own program can't be added or removed: its clients are the character rows. Every program shows through its rows (**Show**: **Other programs**): its entries' rows always, its windows' rows while it runs. A program with no row (one closed, without an entry or a setting under its windows' name; or, from an older profile or a hand edit, one on **Only windows with an entry** without an entry) is reached by making an entry for it with a tick on the **Other programs** tab: that entry's **Other…** window has the program's settings |
| Windows of the program with a preview | In the **Other…** window of every row whose program is known; it applies to every window of the program. Which of the program's windows get a preview: **Only windows with an entry** (the default for a program added on the **Other programs** tab), **Every window** (the windows without an entry share the program's name, e.g. **chrome**: one row on the Characters page, one hotkey, and in a cycle group they are cycled by window, like login screens under **EVE**; like the login screens' previews, theirs start where Windows puts a new window and stay where they are dragged, unsaved), or **Main window only (as before)** (one window per process, as EVE-O always did; a window matching an entry goes by the entry, the others by their title). A program listed before entries existed, or without a record, behaves as **Main window only (as before)**; when such a program gets its first entry, EVE-O asks whether to switch it to **Only windows with an entry**. On the row of the program's windows without an entry a change names those windows anew, so it asks first (No is the default; the question says where the setting is found again) and then closes that row's window; its settings stay under its name. **Only windows with an entry** needs an entry first: for a program without one it is refused with the reason, as none of its windows would get a preview and it would have no row |
| Entries | Names for the program's windows (up to 256 characters), in the card of an entry's **Other…** window. **Entry name** is the key every per-client setting of the window goes under (hotkey, hidden preview, cycle groups, preview place, colours, name and label); it can't be a name EVE clients have, a program's name or another entry's, and renaming an entry takes its settings along and updates cycle group membership immediately. **Title contains**: text the window's title contains, in any case, with `*` for any text in between (`*` alone matches every window; empty matches none). **App window**: an installed web app's AppUserModelID, matched instead of the title. **Keep until closed** (default on): the window keeps the entry whatever page it shows, until it closes; off, it lets go of the entry when its title stops matching, unless the entry's preview is hidden. **While another tab is in front**: **Placeholder** (default: the fill of **Overwrite previews**, labelled with the entry's name, still clickable), **Show it**, or **Hide the preview**; a preview hidden on the **Characters** page stays hidden. **Restore this window's position** (default off; needs **Track client locations**): the window's position is saved under the entry and restored when the window is first found, never at a page change. One window per entry: the first matching window gets it, and the next one when that window closes. **Remove this entry…** asks first; the settings saved under its name stay in the profile, where they keep a row of their own. The last entry of a program on **Only windows with an entry** takes the program off the list with it (its question says so, and No is its default), since the program would show no window and have no row |
| New entries | A tick on the **Other programs** tab makes an entry for that window at once, named after its title. **Create a permanent entry for this window** in the **Other…** window of a row of its windows without an entry lists the program's open windows; the one picked fills in the name and **Title contains** (its title without the program's own name), and can be matched by its app ID instead. It offers to move the settings saved under that window's current title to the new entry: cycle groups (same place in the order), hotkey, hidden preview, preview places, colours, name and label and the rest. Only from a plain page title: not a name an EVE client, a program or another entry goes by. Nothing the entry already has is overwritten, except that a hidden preview wins |

#### **Profiles** Tab
Profiles store separate configuration sets in the `Profiles\` folder. Switching profiles applies the new settings at once.

| Option | Description |
| --- | --- |
| Profiles list | Lists all available profiles. Selecting a profile displays its name and lets you assign a profile hotkey or perform profile actions |
| Profile hotkey | The hotkey that switches directly to the selected profile while playing, without opening the EVE-O Preview window (**ProfileHotkeys**). Saved in `Profiles\EVE-O-Preview.profile-hotkeys`. See _Switching profiles with hotkeys_ |
| Activate | Switches to the selected profile immediately |
| New | Prompts for a profile name and creates a new clean profile from default settings (no characters, hotkeys or cycle groups), activating it immediately |
| Duplicate | Prompts for a profile name and creates a copy of the active profile's settings, activating it immediately |
| Rename | Prompts for a new profile name and renames the selected profile, updating its file, active pointer, and profile hotkey mapping |
| Delete | Deletes the selected profile (cannot delete the active profile) |
| Export Active | Exports the active profile to a JSON file |
| Import | Discovers and imports older EVE-O, EveOPlus, EVE-X-Preview / EVE MultiPreview, and EVE-APM Preview profiles, showing a preview report of kept, changed and dropped settings before saving |
| Reset Active to Defaults | Resets the active profile back to default settings |
| Profile icon | The icon EVE-O uses (**IconName**, per profile): **IconDefault** (also for an empty or invalid value), **IconAmber**, **IconBlue**, **IconCherry**, **IconDal**, **IconDark**, **IconMint**, **IconPurple** or **IconUrns** |

#### **Setup** Tab
A hub of launchers. Under a short header are six cards, each with a title, one line saying what it does and a button (**Setup wizard**, **Bring characters in**, **Import characters**, **Import configuration**, **Preferences and look**, **EVE-O files and logs**), then **Hide advanced options**. The details of what a button starts are behind it, not on the page. The window opens on **General** at every start, not on this page.

| Option | Description |
| --- | --- |
| Setup wizard… | Opens the setup wizard: find your characters, bring in settings from another program, or set up characters by hand, then the global settings (switching, previews). It also opens by itself on the first run |
| Bring characters in… | Opens the first screen of the setup wizard and the screen of the way you tick on their own, in the wizard's window with **Cancel** in place of **Skip setup**: **Importing a configuration file** (the settings files found on this PC, then the preview), **Import characters played on this PC before** (the character import) or **Set up characters by hand** (the live list of open clients and the names you type). It has none of the first screen's top (language, theme, update check, what leaves the PC, older configs), no heading or question above the ways, and none of the wizard's later screens (cycle groups, login screens, switching, previews, done). Nothing is saved until you confirm: **Bring in** on the character list adds the characters you ticked, **Import** in the preview brings the profile in and makes it the active one, **Finish** on the by-hand screen adds the names on its list (the wizard adds each name when you press **+ Add**). Then the **Characters** page opens. **Cancel**, Esc and the close box change nothing (the lookup box on the character list saves when it is ticked, and goes back to what it was). It does not set **SetupWizardShown** |
| Import characters… | Lists the characters EVE knows on this PC (file names only, nothing is opened) and brings the ones you tick onto the **Characters** tab |
| Import configuration… | The same import as **Import** on the **Profiles** tab: a menu under the button lists the settings files EVE-O found on this PC (an older EVE-O configuration, or the profiles of the other Profiles folder) and has **Other file...** and **Other folder...** for an EVE-O Preview or EVE-APM file or folder; picking one shows what comes over before anything is saved, and after **Import** it is a new profile (the active profile is not changed) |
| Preferences and look… | Opens a small window with the three settings below and the update check (see _The update check_ below **About**) and a **Close** button (Esc closes it too). It is made when the button is clicked and gone when it closes. The search finds the three settings, opens this page and the window, and puts the focus on the one found; a right click on one of them offers **Reset to default** as on the pages. A theme picked in the window shows at once (the window and the page in front turn to the new look, every other page when it is next opened); only the settings window's own handle is recreated for it, when the window is closed |
| Language (in the window) | Language of the settings window (**Language**, in the profile). Supported values **en-US** (default), **de-DE**, **zh-CN**, **es-ES**, **fr-FR**, **ru-RU**, **pl-PL**, **nl-NL**, **sv-SE**, **da-DK**, **fi-FI**, **nb-NO**. A text that a language has no translation for is shown in English. The open window shows its own texts in the new language at once |
| Theme (in the window) | Native color theme for the settings window (**Theme** in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`: **Dark** (default), **Light**, or **Follow Windows**; the profile key **DarkMode** is retired). The tray icon's menu toggles between Dark and Light mode |
| Minimize to System Tray (in the window) | Determines whether the main window is minimized to the Windows tray when it is closed (**MinimizeToTray**, in the profile) |
| EVE-O files and logs… | Opens a small window holding the card that was at the bottom of the **Profiles** tab, where it left the profile list no room, with a **Close** button (Esc closes it too). It is made when the button is clicked and gone when it closes; the search finds **Debug mode: write diagnostic logs**, opens this page and the window, and puts the focus on it, and a right click on the box offers **Reset to default (Off)**, which turns debug mode off as unticking it does. In the window: **Profiles folder:** and **App settings folder:** show where the files are, **Location chosen by:** how the profiles folder was picked (**Default (AppData)**, **Application folder**, **Command-line argument (--userappdata)** or **Automatic AppData fallback**), **Open folder** opens the profiles folder in Windows Explorer, and **Debug mode: write diagnostic logs** turns the CSV logs on or off (off by default), a line says what they hold, **Log folder:** shows their folder and its size, **Open log folder** opens it, **Delete the logs** deletes the CSV logs in that folder (snapshots stay), **Diagnostic logs:** names the CSV logs (`EVE-O-Preview-*.csv`) (see _Diagnostic logs_), **Write a snapshot** writes a text file of what EVE-O believes at that moment into the log folder (see _State snapshot_), and **Collect diagnostics** makes one zip to attach to a report (see _Diagnostics zip_) |
| Hide advanced options (**ShowAdvancedOptions**, inverted: ticked hides) | Ticked, hides the advanced settings on every page; unticked (the default), shows them (app-wide, saved in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`; the same switch as on **General** and on the setup wizard's **Done** screen). While it is ticked and an advanced setting differs from its default, one line under it says how many. An install updated from 8.0.2.84 may find it ticked, see _Advanced options_ above |
| Minimize menu (**KeepMenuOpen**, shown inverted) | The toggle with the chevron icon at the bottom of the page list on the left of the settings window (app-wide, saved in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings` as `KeepMenuOpen`, on by default, so the box is unticked by default). Unticked, the list is always open next to the page and the window is wider by the list's extra width (100), so the page keeps its size; the page under the mouse gets a soft highlight. Ticked, the menu is minimized (the toggle then reads **Keep menu open**, what a click does): the list is a narrow icon strip that slides out over the page when the mouse is over it (a short slide, about 0.12 s) and slides back a moment after the mouse leaves, and the window is narrower by the same amount. A settings file an earlier version saved keeps the value it says |

#### **About** Tab
The version, the credits, the link to the forum thread and the runtime EVE-O needs (.NET 10 Desktop Runtime, x64).

#### The update check
In the **Preferences and look** window of the **Setup** tab. It is not on the About page, whose texts already fill that page in the longer languages.

| Option | Description |
| --- | --- |
| Check for a newer version when EVE-O starts (**CheckForUpdates**, in the **Preferences and look** window of the **Setup** tab) | On by default; app-wide, saved in `%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`, and on the setup wizard's first screen too, under the language and the theme. At each start EVE-O sends one HTTPS GET for a small file, `update.json`, that holds the newest version number: to `https://raw.githubusercontent.com/lemonpies/eve-o-preview/heavy/update.json` and, at the same time, to the base fork's `https://raw.githubusercontent.com/Proopai/eve-o-preview/master/update.json`. The highest version among the files that name this program wins. When a newer version is in hand within five seconds of the start, a small window says so, with **Open the download page**, **Later** and **Skip this version** (a skipped version is never offered again). After five seconds nothing shows that session, and the next start tries again. What leaves the PC is that one request, with a User-Agent that names EVE-O Preview heavy and its version; nothing about you, your PC, your profiles or your characters is sent, and EVE is not looked at. Until the repository is public, or when there is no network, the check finds nothing and says nothing. Untick to turn it off. A build for the test suite never checks |
| The update line and Check now | Under the box and its hint: what the last check said (a newer version is out, with a link to its page; this is the newest version known; or no version information could be read), with no time limit, and **Check now**, a link that asks again whether or not the box is ticked |


<div style="page-break-after: always;"></div>

### Mouse Gestures and Actions

Mouse gestures apply to the preview under the pointer. The settings window lists the same gestures under **Mouse action list…** in the **Mouse on previews** card of the **Previews** page, and the setup wizard's **Done** screen names the main three (a click, Shift + click, a right-button drag). **Lock preview positions** (**General**) stops the three drags.

| Gesture | What it does |
| --- | --- |
| Click | Brings that client to the front. With **Enable zoom on hover**, a click on the part only the zoom covers does nothing but end the zoom, also with Ctrl, Shift or both held (no client is minimized, taken out of cycling or switched away from); what counts is where the button went down, not where the pointer is when EVE-O handles the click |
| Ctrl + click | Minimizes that client; if it was in front, the foreground goes to the priority client behind it |
| Shift + click | Leaves that client out of cycling, or takes it back in. On a login screen: only that one for this session, unless **Exclude login screens together** (the **Login screens…** window of the **General** tab) is on, which excludes every login screen across restarts |
| Ctrl + Shift + click | Switches to the last window of another program you used that EVE-O previews (one listed under **Other programs**), on any preview; with none, it does nothing |
| Right-button drag | Moves the preview once the pointer has gone more than 4 pixels from where the button went down, so a right click that slips a pixel or two moves, snaps and saves nothing. While it moves, the pointer shows the move cursor (not with **Lock preview positions**, which moves nothing) |
| Ctrl + right-button drag | Moves all previews together (once past 4 pixels, as a single move): every preview of the layout moves by the same offset and keeps its arrangement, hidden previews included (a login screen's preview and a preview under a program's shared name stay where they are, as no layout places them). On release, **Snap previews to grid** snaps the dragged preview and the others move by its snapped offset, and a preview that would end on no monitor goes inside the nearest one. Each new place is saved as a single move saves it (with **Unique layout for each EVE client**, in the layout of the client in front). **Lock preview positions** blocks it, as it blocks a single move |
| Left + right buttons drag | Resizes the preview: up or down for the height, left or right for the width (saved to the profile on mouse release; once past 4 pixels, with the resize cursor, as a move). Press the right button first: the left press then only starts the resize. A left press first is a click, and switches to that client before the resize. Once the resize has begun, letting go of either button first ends it without moving the preview |
| Pointer over it | Shows the preview on top and fully opaque; with **Enable zoom on hover** on, bigger |

<div style="page-break-after: always;"></div>

### Configuration File-Only Options

Everything else in a profile and in the app settings has a control and is described on its page above. These are written by EVE-O itself, and have no control; they are listed so they are known. A profile is in the `Profiles\` folder, the app settings in `%APPDATA%\EVE-O Preview\`. The completeness test of `tests/unit/SettingsWindow.Tests` fails when a key has neither a control nor a place in this table. Keys of earlier versions that were removed (such as **PriorityBoostAlwaysCpu**, **UnminimizeNextInCycleDepth**, **CycleMouseReleaseSettleMs**) are dropped on load and save.

**Order of the keys.** EVE-O writes a profile's keys in the order of the settings window: General (EVE windows, Switching, Performance, Compatibility and timing), Characters (the grid, Other..., Cores..., Login screens...), the **Global hotkeys** card of General (it keeps the place the **Hotkeys** page had), Previews, Overlay, other programs (**ExecutablesToPreview**, **OtherPrograms**: they keep their place from when they had a page), Profiles, Setup, then the keys that have no control. The order is only for reading the file; a file in any order loads the same.

**Note on editing configuration files:** Profiles can be edited directly while EVE-O Preview is running. EVE-O automatically watches profile files and hot-reloads valid changes (updating controls is deferred while the settings window is hidden until it is shown again). If an invalid edit is saved (such as malformed JSON syntax or an unreadable file), the edit is rejected: EVE-O keeps the previous valid configuration active, displays a notice explaining that the profile could not be read, logs the error to `EVE-O-Preview-cycle.csv` (in debug mode), and suspends saving so the file is not overwritten until the syntax is corrected.

| Option | Description |
| --- | --- |
| **WindowsAnimationStyleChosen** | <div style="font-size: small">Set when an animation style is picked in the **Animation style** choice of **General**; locks the style against the automatic switch to **No animation (EVE clients only)** that **Minimize inactive EVE clients** makes while no style was picked.<br />Written only when **true**.</div> |
| **ConfigVersion** | <div style="font-size: small">The format marker of a profile: 1 for an old file, 2 after the old cycle groups (**CycleGroup1** to **CycleGroup5**, read once and no longer written) were migrated to **CycleGroups**, when such a file is loaded or brought in with the import (see _Cycle Clients with Hotkey Setup_).</div> |
| **CreatedByVersion** | <div style="font-size: small">The version of EVE-O Preview that created the profile, and the app settings file. The first key of the file. Written when the file is created and kept as it was by every later save; a file made before this key existed has none, and none is added. An older EVE-O Preview drops it on its next save. An imported profile is created by the EVE-O Preview that imported it, and a duplicate by the one that duplicated it.</div> |
| **AppVersion** | <div style="font-size: small">The version of EVE-O Preview that last edited (saved) the profile, and the app settings file (`%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`). The second key of the file. Written on every save, not read back. A first start uses it to tell a configuration of 9.x.x.x or newer from an older one; a file without it counts as older than 9. **ConfigVersion** stays the format marker.</div> |
| **MainWindowLocation** | <div style="font-size: small">Where the settings window was when it closed, in the form "x, y". A place off every screen is ignored.</div> |
| **MainWindowSize** | <div style="font-size: small">How big the settings window was when it closed. Clamped to the screen.</div> |
| **MainWindowMinimized** | <div style="font-size: small">Whether the settings window was minimized when it closed.</div> |
| **PerClientLayout** | <div style="font-size: small">The preview places per client in front, kept with **Unique layout for each EVE client**; written when a preview is dragged, or placed by EVE-O (a new preview with no saved place, see the **Previews** tab). The **Other…** window of a character resets its entries.</div> |
| **FlatLayout** | <div style="font-size: small">The preview places by client; written when a preview is dragged, or placed by EVE-O (a new preview with no saved place, see the **Previews** tab). The **Other…** window of a character resets its entry.</div> |
| **ClientLayout** | <div style="font-size: small">The client window places (x, y, width, height, maximized), written with **Track client locations** on. The **Other…** window of a character resets its entry.</div> |
| **CycleGroupExclusions** | <div style="font-size: small">The clients left out of the cycle keys, toggled by a Shift+click on a preview. Written only when not empty.</div> |
| **PerClientRefusedMarkers** | <div style="font-size: small">Per character, the game log markers (events and effects, by the name of the **Status Events** and **Status Effects** box) its preview does not show, whatever the profile's boxes say. One way only: a character can switch off what the profile has on, never switch on what the profile has off. Written only when not empty; a character with no entry follows the profile. The Characters page's Settings column sets it too (**Not shown on this character's preview**); it has no entry in the settings search or the reset menus.</div> |
| **PerClientHideSystemName** | <div style="font-size: small">The characters whose preview leaves out the system name, whatever **GameLogSystemName** says. Written only when not empty. The Characters page's Settings column sets it too (**Not shown on this character's preview**); it has no entry in the settings search or the reset menus.</div> |
| **PerClientNoLoginSupport** | <div style="font-size: small">The characters left out of login screen support: not kept after log-off and their login screen is not told apart. It matters only while login screen support is on. Written only when not empty. The Characters page's Settings column sets it too (**Don't use login screen support for this character**); it has no entry in the settings search or the reset menus.</div> |
| **CycleGroupSetupOffered** | <div style="font-size: small">Set once cycle group setup was offered on the **Characters** page or when non-empty groups exist; written only when **true**, so the prompt is not offered again.</div> |
| **ThumbnailMinimumSize** | <div style="font-size: small">The smallest size a preview can have, in pixels, "width, height" (default 192, 108). The settings window has no control for it: it applies as it is in the profile, to the preview windows, to the **Width** and **Height** boxes and to the scale slider. Each side is kept between 1 and 999999. **Reset to default** on **Snap previews to other previews** puts it back to the default.</div> |
| **ThumbnailMaximumSize** | <div style="font-size: small">The largest size a preview can have, in pixels, "width, height" (default 960, 540). The settings window has no control for it, and it applies like **ThumbnailMinimumSize**. Each side is kept between 1 and 999999, and not below the minimum. **Reset to default** on **Snap previews to other previews** puts it back to the default.</div> |
| **HideThumbnailsDelay** | <div style="font-size: small">Not a setting any more: how many refresh periods of the previews they wait before being hidden by **Hide previews when EVE client is not active** and the **Hide all previews (toggle)** hotkey. Whatever a profile holds here (0, 5, 10, an older choice or a hand edit) loads without error and is replaced by the fixed 2 (about 1 second at the default refresh period), and EVE-O writes 2. Before it was fixed, 0 meant no delay.</div> |
| **ThumbnailSizeMonitor** | <div style="font-size: small">The device name of the monitor the preview shape was chosen for in the size editor. Empty by default and then not written. If that monitor is not present, the shape uses the main monitor's size and the name is kept, so the choice returns with the monitor. A profile without it behaves as before.</div> |
| **DebugModeSince** | <div style="font-size: small">App settings file (`%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`). When debug mode was turned on, or its reminder last answered with **Remind me later** (UTC): where the reminder's counts start. Left out while no count runs (see _Debug mode_).</div> |
| **DebugModeSessions** | <div style="font-size: small">App settings file. How many times EVE-O started since **DebugModeSince**, the reminder's other count. 0 while debug mode is off.</div> |
| **DebugModeReminderOff** | <div style="font-size: small">App settings file. Set when the debug mode reminder is answered with **Never remind me again**. Turning debug mode off clears it.</div> |
| **DebugModeMigrated** | <div style="font-size: small">App settings file. Set once the first start after debug mode became an app-wide setting took the value, and the reminder's counts, from the profile that was active then (see _Debug mode_); never read again after that.</div> |
| **CharactersGroupsView** | <div style="font-size: small">App settings file. The tab the **Characters** page was on when the player last picked one: **Cycle groups** (true) or **Available characters** (false). The page opens on it at every start. Left out until a tab is picked; a pick on the **Other programs** tab saves nothing, and a tab picked in the setup wizard, on the page it lends, is not saved either.</div> |
| **IntelButtonLocation** | <div style="font-size: small">Where the intel button's window was dragged, "x, y" on the screen (default -32000, -32000: never placed, which shows it at the top of the main monitor); written only once the button has been placed. A place on no monitor is moved onto the nearest one when the button is shown. **Reset its position** on the **Intel button** card puts the default back.</div> |
| **DotlanButtonLocation** | <div style="font-size: small">Where the Dotlan button's window was dragged, "x, y" on the screen (default -32000, -32000: never placed, which shows it at the top of the main monitor, just right of where the intel button starts); written only once the button has been placed. A place on no monitor is moved onto the nearest one when the button is shown. **Reset its position** on the **Dotlan button** card puts the default back.</div> |
| **LauncherBackfillDone** | <div style="font-size: small">App settings file (`%APPDATA%\EVE-O Preview\EVE-O-Preview.app-settings`). Set once the EVE launcher's older logs were read for what they teach (accounts, characters, ids); never read again after that.</div> |
| **LauncherIdentity** | <div style="font-size: small">App settings file. What EVE-O learned from the EVE launcher's log: accounts, their characters and ids, and the names found. Stays on the PC.</div> |
| **ImportedCharacters** | <div style="font-size: small">App settings file. The characters the character import brought onto the **Characters** page.</div> |
| **SetupWizardShown** | <div style="font-size: small">App settings file. Set when the setup wizard ran or was left, so it does not open by itself again.</div> |
| **DisableGameLogFeatures** | <div style="font-size: small">App settings file. Set by **Disable all game log related features** on the setup wizard's first page: the player turned down the features that read EVE's logs (Import Characters, Status Events and Status Effects, Open Dotlan for current system and Login Screen Support). **false** by default. Never in a profile, so a profile switch does not change it.</div> |
| **LastPage** | <div style="font-size: small">App settings file. Legacy option, no longer written: the settings window opens on General on every start. Older files with this key still load without error.</div> |
| **LastStorageLocation** | <div style="font-size: small">App settings file. The storage location of the previous run; used to detect when a portable `Profiles\` folder next to the executable was deleted and falls back to AppData, to show a notice once at launch.</div> |
| **UpdateSkippedVersion** | <div style="font-size: small">App settings file. The version **Skip this version** in the update notice skipped: it, and any older one, is not offered again. Left out until a version is skipped.</div> |
| **UpdateSource** | <div style="font-size: small">App settings file. An address an `update.json` named in its `source` field, asked at the next start beside the two built-in ones; only an https address on `raw.githubusercontent.com`, `github.com` or `objects.githubusercontent.com` is taken. Left out until a file names one.</div> |

<div style="page-break-after: always;"></div>

### Hotkey Setup

It is possible to set a key combination to immediately jump to a certain EVE window. On the **Characters** tab, every client has a row: click its **Hotkey** cell and press the keys, for example **F1** or **Control+Shift+F4**. Backspace or Delete clears it. The key is saved at once, in the profile, under the client's name (**ClientHotkey**).

The rows are the clients that are running and the titles the profile holds a setting for. To set a key for a character that hasn't logged in yet, add its row with **Add character…** in the first column. Settings the tab doesn't show can be edited in the configuration file directly; don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **ClientHotkey**. Most probably it will look like

    "ClientHotkey": {},

This means that no hotkeys are defined. Edit it to be like

    "ClientHotkey": {
      "EVE - Phrynohyas Tig-Rah": "F1",
      "EVE - Ondatra Patrouette": "F2"
    }

This simple edit will assign **F1** as a hotkey for Phrynohyas Tig-Rah and **F2** as a hotkey for Ondatra Patrouette, so pressing F1 anywhere in Windows will immediately open EVE client for Phrynohyas Tig-Rah if he is logged on.

The following hotkey is described as `modifier+key` where `modifier` can be **Control**, **Alt**, **Shift**, or their combination. F.e. it is possible to setup the hotkey as

    "ClientHotkey": {
      "EVE - Phrynohyas Tig-Rah": "F1",
      "EVE - Ondatra Patrouette": "Control+Shift+F4"
    }

**Note:** Do not set hotkeys to use the key combinations already used by EVE. It won't work as "_I set hotkey for my DPS char to F1 and when I'll press F1 it will automatically open the DPS char's window and activate guns_". Key combination will be swallowed by EVE-O Preview and NOT retranslated to EVE window. So it will be only "_it will automatically open the DPS char's window_".

#### Mouse buttons as hotkeys

Every EVE-O Preview hotkey (a client's own hotkey, the cycle group keys, minimize all, refresh minimized, toggle previews, toggle hotkeys) can also be a mouse button or the wheel:

* **Which buttons:** the middle button (**MButton**) and the two side buttons (**XButton1**, usually "back", and **XButton2**, usually "forward"), alone or with **Ctrl**, **Shift** and **Alt**, f.e. `"XButton1"`, `"Ctrl+XButton2"` or `"Shift+Alt+MButton"`. As with keys, the modifiers must match exactly: `"XButton1"` doesn't fire while Ctrl, Shift, Alt or the Windows key is held.
* **The wheel:** tilted left or right (**WheelLeft**, **WheelRight**, on mice with a tilting wheel) or turned up or down (**WheelUp**, **WheelDown**), alone or with modifiers (**Ctrl+WheelUp**, **Alt+WheelDown**). A hotkey fires once per notch, and a tilt held down repeats like a key held down. Binding the plain wheel (**WheelUp** or **WheelDown** with no modifier) is your choice, and it means EVE-O Preview takes every turn in that direction while its hotkeys are active, so EVE's camera zoom no longer works in that direction.
* **Left and right** can't be hotkeys. The settings refuse them, and a profile entry `"LButton"` or `"RButton"` is ignored (noted, in debug mode, in `EVE-O-Preview-mouse-hotkeys.csv` in the log folder).
* **In the settings:** click the hotkey box, then click it with the middle or side button, or turn or tilt the wheel over it, holding the modifiers you want. A button that is already a hotkey can be recorded again this way: while the box has the focus, mouse hotkeys are paused.
* **Nothing recorded after 10 seconds:** a click on a hotkey box (or on a **Hotkey** cell of the **Characters** page), moving to the box with Tab or Shift+Tab, or the settings search taking you to it, waits 10 seconds for a key, a button or the wheel. When none comes, the box stops recording, keeps the key it had, and a message says no key was detected: a mouse button that sends nothing Windows sees has to be bound to a keyboard key in the mouse's own software first (see below), then click the box and press it again. A key that another program uses as its own hotkey reaches no box either (Windows gives it to that program), so the message also says to choose another key or change that program's hotkey. Leaving the box ends the wait without the message. A box that gets the focus back with its window (after another program or a message) or has it when a window opens waits as long as it has it, as before.
* **The button is taken:** like a key, a button that fires a hotkey doesn't reach the window in front (neither its press nor its release), and neither does the wheel in a direction that is a hotkey. That holds in every program, not only in EVE, and also while no EVE client is running: with **XButton1** a hotkey, "back" no longer works in your browser. Only _Hotkeys are disabled when using other application than Eve and Eve-O-Preview_ (**ContextualDisable**, off by default) lets it through outside EVE (see _Turning hotkeys off_), and the hotkey box says so when you record a button or the wheel without a modifier. Any other button, and every button while the hotkeys are off, goes on untouched.
* **Windows may refuse the switch:** Windows lets a program bring a window to the front only if that program got the last input, and a mouse button EVE-O Preview took isn't input it got (a key hotkey is). After you click or press Ctrl in EVE, a mouse hotkey's switch can be refused. EVE-O Preview then briefly minimizes the client it switches to and restores it, which brings it to the front (the client shows its first frame again, as after any restore); a client that was minimized is simply restored. Key hotkeys and cycle keys use the same fallback if Windows refuses their switch. EVE-O Preview doesn't do this for priority clients, for another program's window, or for a client that is hidden or isn't answering. Each refusal is noted in `EVE-O-Preview-mouse-hotkeys.csv`.
* **How:** EVE-O Preview watches the mouse with a low-level mouse hook in its own process, installed only while a mouse button is a hotkey. It sends no input and puts nothing into EVE.

**More side buttons (mice with 3 to 12 or more):** Windows itself reports only the middle button and two side buttons, to every program. Further buttons are seen only by the mouse vendor's software, so the way that works for every vendor is to have that software turn each button into a key press, and set that key as the EVE-O Preview hotkey:

1. In the vendor's software (Logitech G HUB, Razer Synapse, Corsair iCUE, SteelSeries GG, ...), assign each side button a keyboard key nobody else uses. Best are **F13** to **F24**: no keyboard has them, so they never clash with EVE or typing. If the software doesn't offer F13-F24 (some versions of iCUE and SteelSeries GG don't, and neither does G HUB for onboard-memory profiles), use a combination with modifiers instead, f.e. **Ctrl+Alt+Shift+F1** to **Ctrl+Alt+Shift+F12**, or **Ctrl+Alt+NumPad0** to **Ctrl+Alt+NumPad9**. The modifiers may be Ctrl, Alt and Shift, not the Windows key.
2. In EVE-O Preview's settings, click the hotkey box and press the side button: the box records the key the mouse sends, f.e. `F13` or `Ctrl+Alt+Shift+F1`. If a message says after 10 seconds that no key was detected, the button doesn't send a key yet: check step 1.
3. If the buttons must work without the vendor's software running, save the assignment to the mouse's onboard memory, if it has one, and check it still sends the key with the software closed (some wireless dongles only send F13-F24 while the software runs; then use a modifier combination).

EVE-O Preview doesn't read the vendor-specific data some mice send for their extra buttons: it differs for every vendor and model, often only appears after the vendor's software switches it on, and would stop working with a firmware update.

<div style="page-break-after: always;"></div>

### Cycle Clients with Hotkey Setup

A cycle group is a set of clients that one pair of keys cycles through: the forward key goes to the next client of the group, the back key to the previous one. There can be any number of groups, each with a name of your choice. They are set in the first column of the **Characters** page and its **Settings** column, and in the **Cycle groups…** window (the settings search opens it), and every change is saved at once:

* **Add**, **Remove** and **Rename** manage the list of groups. Select a group to edit it. **Add** asks the name, then the new group's keys (see below).
* **Forward** and **Back**: click the box and press the keys, for example **F14**. Backspace or Delete clears it. **Keys…** next to a box lists all the keys of that direction (see below).
* The members, the clients the group cycles through in order, are set on the **Characters** page, which has three columns: the cycle groups on the left, the grid in the middle under its tabs, and the settings of the picked character or group on the right. The **Cycle groups** tab lists the members of the group picked on the left, with **Add member…** in its header (tick the characters to add: they go to the end of the group in the order ticked); a member's row is dragged to change the order (**Alt+Up** and **Alt+Down** do it with the keyboard), and its **Place** cell shows its place as **#N**. Type a number from 1 to 999 there to put the client at that place (gaps are allowed and the cycle keys skip them; a client that had the number leaves the group), or 0 to take it out. Characters are dragged from the **Available characters** tab onto a group on the left, or onto **New group**. A character that hasn't logged in yet gets a row with **Add character…** in the first column.
* **Resume where this group left off**: see _Keep place_ below.

A new or reset profile has no cycle group. **New group** (the button in the first column of the **Characters** page) asks one question instead, in one window: the name, the keys and **Resume where this group left off**. An empty name gives the next free `Cycle group N`; **Cancel** makes no group, and there is no **Skip**. Every group you add with **Add** in the **Cycle groups…** window, or from the offer below, asks for its keys right after its name: a small window with a **Forward** and a **Back** box, **OK** and **Skip**. A key you set is that group's key (with one box filled, the other direction has none), and a key something else holds (another group, a global hotkey, a character's key, a profile's switch key) is refused and named, as in every key box. **Skip**, or **OK** with both boxes empty, gives the group one F-key of its own: **Fx** forward and **Ctrl+Fx** back, for the lowest x from 13 to 24 whose two keys nothing holds (so the first group gets F13 and Ctrl+F13, the next F14 and Ctrl+F14, and a removed group's pair is given again). A message then says which keys the group got: most keyboards have no F13 to F24 keys, so put them on mouse buttons in your mouse's own software. When every pair from F13 to F24 is in use, **Skip** gives no keys (the window says so); set them later with the boxes or **Keys…**. The setup wizard asks the same question on its own **Cycle keys** screen, without a window (see **Setup wizard** above): **Next** with both boxes empty is its **Skip**, and its **Done** screen says which keys the group got. Groups that come from an import or an older profile keep their keys. The first time the **Characters** page lists characters in a profile without a group, it offers once to set one up (**Set up a cycle group?**) with all the listed characters in their order, asks its name and keys, and then opens the **Cycle groups…** window. Add the groups you need with **Add**, or remove the ones you don't need; existing profiles keep any example rows they already had until forgotten (**Forget the examples…** on the **Characters** tab, or finishing the setup wizard).

**Launch groups as cycle groups.** The EVE launcher's launch groups often are the cycle groups you want. EVE-O reads, from the launcher's log files it already reads (read only), the name of each launch group and the characters launched from it, nothing else; it stays on your PC. A group's characters are all those seen in any of its launches, in the order of its largest launch; a group of one character is left out, and a character can be in several groups. The setup wizard's **Cycle groups** screen lists these groups at its top, above the **Characters** page, each with its characters (a character whose name EVE-O doesn't know yet shows as its id and is not added): a tick makes one a cycle group of the wizard's, in the launcher's order, which gets its keys when you press **Next** while it has none, and taking the tick off removes it again. If you skipped the wizard, **Import launch groups** in the first column of the **Characters** page, or **Add from launcher…** in the **Cycle groups…** window, does the same; each group you tick gets the next free F13 to F24 pair at once. A group that has the name of a cycle group already is not offered. After that it is a cycle group like any other: nothing changes it by itself when the launcher's groups change.

**Note**: Use keys that EVE and your typing don't use, such as F13 to F24 (see _Mouse buttons as hotkeys_), and bind them with a gaming device if you can.

A member that is not currently logged in is simply skipped.
A character that is not a member of the group never becomes active when cycling clients with its keys.
If "EVE" is used instead of a character name, it matches active clients with no active character (on the character selection screen or after logging off). If a character logs off while in front, cycling resumes from the login screen if "EVE" is in the group, or continues to the next group member if not. With **Clients keep their character after logging off** on (the **Login screens…** window of the **Characters** tab, default), a window that logged off keeps its character's place in the group, and "EVE" then matches only the login screens whose character the group doesn't list: in the order of the characters' places in the groups (the group whose keys were used last first), then the windows that never had a character, in the order EVE-O first saw them. A group with no members cycles through the windows in that order of first sight. Other programs in **Every window** mode (see _Other programs_) participate in cycle groups the same way under their program name (e.g. "chrome").
If a group has no members but has hotkeys then ALL active clients will be cycled through with those hotkeys.

**Switching after click or Alt+Tab:** If you switch clients manually by clicking a window or using Alt+Tab, pressing a cycle key immediately continues the cycle from the client currently in front. You do not need to wait for the thumbnail refresh timer to catch up.

**Rapid cycling during client hitching:** If a client is slow or hitches when switching to it, pressing your cycle key again immediately targets the next client. When the slow client finishes hitching, EVE-O Preview's focus guard prevents its delayed activation from stealing focus back from your newer target.

In the configuration file the groups are the entry **CycleGroups** (a new profile has `"CycleGroups": []`). A group looks like this:

    "CycleGroups": [
      {
        "Name": "Group 1",
        "ForwardHotkeys": [
          "F14",
          "Control+F14"
        ],
        "BackwardHotkeys": [
          "F13",
          "Control+F13"
        ],
        "ClientsOrder": {
          "EVE - Example DPS Toon 1": 1,
          "EVE - Example DPS Toon 2": 2,
          "EVE - Example DPS Toon 3": 3
        }
      }
    ]

The numbers in **ClientsOrder** are used to force the order in which the clients cycle.

A group can have more than one key for each direction. The boxes of the **Cycle groups…** window show the first key of **ForwardHotkeys** and of **BackwardHotkeys** only: setting or clearing a box changes that first key and keeps the others, so the second key (**Control+F14** next to **F14**) stays. To add or remove a further key, use **Keys…** next to the box (**Add**, **Replace**, **Remove**), or edit the list in the configuration file.

A profile made before the named groups has the entries **CycleGroup1ForwardHotkeys**, **CycleGroup1BackwardHotkeys**, **CycleGroup1ClientsOrder** and so on up to group 5. They are converted to **CycleGroups** when the profile is first loaded, and are not used afterwards. An older EVE-O's `EVE-O-Preview.json` brought in with the import (**Import** on the **Profiles** tab, **Import configuration…** on the **Setup** page, or **Importing a configuration file** in the setup wizard) has them converted the same way: each of the five that has characters becomes **Group 1** to **Group 5**, with its characters, their order and its keys (empty key entries left out); one without characters is left out, as for every import, and the preview lists the conversion under Changed. The file itself is only read.

#### Keep place (per cycle group)

Normally a cycle group's key goes to the member after the client in front, and when the client in front is not one of the group's members (you were playing with another group) it starts again at the group's first member. With **Resume where this group left off** ticked for a group (in the **Cycle groups…** window of the **Characters** tab; off by default), the group remembers which of its members was last in front, however it got there (its cycle key, the client's own hotkey, a thumbnail click, Alt+Tab), and coming back from another group its forward key goes on to the member after that one, its backward key to the member before it, skipping members that aren't running. If that client has gone (closed, logged off, renamed), it starts at the first member as before. While a member is in front nothing changes. The place is kept only while EVE-O runs; the setting is saved per group in the profile (`"KeepPlace": true` in the group's entry under `CycleGroups`).

### Minimize All Clients with Hotkey Setup

It is possible to set a key combination to Minimize all the Eve Windows. Set it in the **Minimize all clients** box under **Global hotkeys** on the **General** tab: click the box and press the keys, Backspace or Delete clears it. The default is **Control+F22**. Minimize all minimizes every EVE client EVE-O previews, including priority clients, login screens and clients with previews off; other programs' windows are left as they are. If an EVE client is frozen or hung, EVE-O Preview times out after 1 second so other windows and hotkeys remain responsive. In the configuration file (don't forget to make a backup copy of the file before editing it) it is stored as a list:

    "MinimizeAllClientsHotkeys": [
      "Control+F22"
    ],

The GUI box displays and edits the first key in the list. Additional hotkeys can be added with **Keys…** next to the box (**Add**, **Replace**, **Remove**), or directly to the list in the configuration file (for example, `[ "Control+F22", "Shift+F22" ]`), and editing the key in the GUI replaces only the first entry while preserving the extra keys.

### Refresh all minimized clients with Hotkey Setup

It is possible to set a key combination to refresh all the minimized Eve Windows. It only works with **Minimize inactive EVE clients** on. Other programs' windows previewed under **ExecutablesToPreview** are left as they are: they are neither minimized nor restored by this hotkey. Set it in the **Refresh all clients** box under **Global hotkeys** on the **General** tab; the default is **Control+F21**. In the configuration file (don't forget to make a backup copy of the file before editing it) it is stored as a list:

    "RefreshMinimizedClientsHotkeys": [
      "Control+F21"
    ],

As with minimize all, the GUI box shows and edits the first key, while extra keys can be added with **Keys…** next to it or to the list in the configuration file.

### Hide all thumbnails toggle with Hotkey Setup

It is possible to set a key combination to toggle showing or hiding all client thumbnails without affecting the clients themselves. Set it in the **Hide all previews (toggle)** box under **Global hotkeys** on the **General** tab (default **Control+F20**). In the configuration file it is stored as a list:

    "ToggleHideAllPreviewsHotkeys": [
      "Control+F20"
    ],

The GUI box displays and edits the first key, while extra keys can be added with **Keys…** next to it or to the list in the configuration file.

### Turning hotkeys off

EVE-O Preview takes the keys of its hotkeys away from every other window. These settings under **Global hotkeys** on the **General** tab turn hotkeys off, so their keys reach the window in front untouched:

* **Toggle hotkeys** (**ToggleHotkeysHotkeys**, default Control+F19): this hotkey turns all other hotkeys off, and on again. They are on at launch. Like the other global hotkeys, this is stored as a list in the configuration file (`"ToggleHotkeysHotkeys": [ "Control+F19" ]`); the GUI box displays and edits the first key, while extra keys can be added with **Keys…** next to it or in the file. While the hotkeys are off, every preview carries a border in its highlight colour, whatever your *Highlight active client* setting, so you can see from the previews that they are off, and the client in front has its own look: its border is dash-dotted (dash-dot-dotted when your highlight style is itself dash-dotted), the other previews' dashed (dotted when your highlight style is itself dashed). A lone preview is the client in front, so it shows the dash-dotted one. The border goes when you press the key again.
* _Hotkeys are disabled when using other application than Eve and Eve-O-Preview_ (**ContextualDisable**, default off since task 454; the setup wizard offers it first on its Switching page): when on, all hotkeys are off in any other application (any application EVE-O Preview doesn't preview). The desktop and the taskbar count as nothing in front, so hotkeys keep their last state there and still work after _Minimize all clients_.
* _Hotkeys are disabled when typing is detected in supported text editors and browsers._ (**CaretDisable**, default on): all hotkeys are off while a text box with a blinking cursor (the Windows caret) has the focus, in another application or in EVE-O Preview's settings. EVE draws its own text cursor, so EVE's chat and other in-game text boxes can't be detected: for those, use the toggle hotkey, or hotkeys on keys you don't type.

For example

    "ContextualDisable": false,
    "CaretDisable": false,

The window in front is checked every 25 ms and again when a hotkey is pressed; a key pressed within those 25 ms of a text box getting the focus or of another application coming to the front is still taken by EVE-O Preview, but does nothing.

**Hints** 
* Minimise the use of modifiers or standard keys to minimise issues with the client playing up. In the cycle group example above unusual Function keys (e.g. F14) are used which are then bound to a game pad or gaming mouse.
* The Eve client can be somewhat less than stable, often getting confused as client focus switches. It is near certain that you will experience issues such as keys sticking or even in some cases D-Scan running each time the client swaps. So far I have found no perfect solution and opt for the most stable solution instead, of sticking to the F14+ keys.
* For the best experience try to use the Control modifier. In the cycle group example above F14 is used to cycle to the next client, but if pressed mid locking a target (Control + Clicking) then the client will not cycle. By registering Control+F4 as an additional hotkey, the client will cycle.
* For a list of supported keys, see: https://docs.microsoft.com/en-us/dotnet/api/system.windows.forms.keys

### Switching profiles with hotkeys
A profile can have a hotkey that switches to it while you play, without opening EVE-O Preview's window:

1. Open the **Profiles** tab and select the profile in the list.
2. Click the **Profile hotkey** box and press the keys, for example `Control+F10`. Backspace or Delete clears it.

* **One key, one use, in every profile.** A profile hotkey works whichever profile is active. So the Profiles tab refuses a key that switches to another profile, or that any profile uses for a client, a cycle group or one of the global hotkeys on the General page; and the General page refuses a key that switches to a profile.
* **No dialogs while you play.** The hotkey of the profile already active does nothing. A switch that fails is told by a notice from the tray icon and a quick flash of the active preview's border (since Windows "Do not disturb" / Focus Assist hides tray notices during full-screen games; cycle keys with nowhere to go flash the active border too).
* **Your clients stay where they are.** A switch doesn't restore, activate or minimize any client. With _Track client locations_ on, the new profile's window positions are applied as they are: a client that is up is moved, and a minimized one comes back at its new place when it's next restored. A client that would have to be maximized or un-maximized gets its new layout the next time you bring it to the front.
* **Switching saves first,** by hotkey, the top bar profile icon row or in the Profiles tab, without asking. Continuous adjustments such as spinning number boxes or dragging the opacity bar coalesce to save after 300 ms quiet and flush immediately on window close or profile switch. Switching never saves over an edit of the profile file that EVE-O hasn't applied yet (or can't read).
* **The same rules as the other hotkeys:** profile hotkeys are held back when the others are: while the toggle hotkey has turned hotkeys off, and, with those settings on, while you type in a text box outside EVE or while no EVE client or EVE-O is in front (see _Turning hotkeys off_).
* **Where they are kept:** one file for all profiles, `Profiles\EVE-O-Preview.profile-hotkeys`, since a switch swaps the profile files. It's written only when a profile hotkey is set or cleared, or a profile that has one is renamed or deleted, so nothing changes for players who set none. A new or imported profile starts without a hotkey.
* **A key that can't be registered** is left out and logged in `EVE-O-Preview-hotkeys.csv` as `not registered`, with the reason: another application holds it, another hotkey of EVE-O has it (the log names that hotkey), or the active profile uses it itself. The tabs refuse such a key, so that comes from a hand edit of a profile file, an import or _Reset Active to Defaults_; the last two tell you which profile hotkeys the profile takes.

### Per Client Border Color
Have you ever wanted your main client to show up in a different color so that it more easily catches your eye? Or maybe your Logi to stand out?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Highlight color**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientActiveClientHighlightColor**. Most probably it will look like

    "PerClientActiveClientHighlightColor": {
      "EVE - Example Toon 1": "Red",
      "EVE - Example Toon 2": "Green"
    }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The names on the right represent which highligh color to use for that clients border.

If a client does not appear in this list, then it will use the global highlight color by default.

**Hint** For a list of supported colors see: https://docs.microsoft.com/en-us/dotnet/api/system.drawing.color#properties

### Per Client Thumbnail Size
Would you like to have different clients with different thumbnail sizes ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Preview size**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientThumbnailSize**. Most probably it will look like

    "PerClientThumbnailSize": {
      "EVE - Example Toon 1": "240, 180",
      "EVE - Example Toon 2": "200, 100",
      "EVE": "320, 240"
    }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The values on the right represent the size of the thumbnail.

If a client does not appear in this list, then it will use the global thumbnail size by default.

### Per Client Zoom Anchor
Would you like to have different clients with different ZoomAnchor for each thumbnail ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Zoom anchor**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientZoomAnchor**. Most probably it will look like

    "PerClientZoomAnchor": {
      "EVE - Example Toon 1": 1,
      "EVE - Example Toon 2": 2,
      "EVE": 3
    }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The values on the right represent the Zoom Anchor for the thumbnail (which sets the starting point of the thumbnail zoom).
Valid values are 0-8 : 0-NW, 1-North, 2-NE, 3-West, 4-Center, 5-East, 6-SW, 7-South, 8-SE.

If a client does not appear in this list, then it will use the global Zoom Anchor by default.

### Per Client Prevent Preview
Would you like to prevent previews of some clients, or enforce preview of some clients ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Preview mode**: **Global**, **Plain preview** or **Live**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientPreventPreviews**. Most probably it will look like

    "PerClientPreventPreviews": {
        "EVE - Example Toon 1": false,
        "EVE - Example Toon 2": true
      }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The values on the right allow you to enforce always showing preview (if not minimized) or never showing preview.

If a client does not appear in this list, then it will use the global Prevent Preview by default.

### Per Client Prevent Preview Color
Would you like different background colors for specific clients when you prevent preview on those clients ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Plain-preview color**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientPreventPreviewColor**. Most probably it will look like

    "PerClientPreventPreviewColor": {
      "EVE - Example Toon 1": "Red",
      "EVE - Example Toon 2": "Blue"
    }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The values on the right allow you to set a background color for when that client has prevent preview true (either Per Client or global). Do NOT select #000001 else you will be clashing with Transparency settings.

If a client does not appear in this list, then it will use the global Prevent Preview Color by default.

### Per Client Overwrite Image
Would you like a picture of its own on the overwritten preview of a client, or the plain color for one client while the others show an image ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Overwrite image**). In the configuration file the entry is **PerClientPreventPreviewImage**:

    "PerClientPreventPreviewImage": {
      "EVE - Example Toon 1": "C:\\Users\\Me\\Pictures\\scout.gif",
      "EVE - Example Toon 2": ""
    }

A file is shown as the global **Image file** is (any format that decodes, stretched to fill the preview); an empty text shows the client's color with no image. If a client does not appear in this list, then it will use the global image by default.

### Per Client Name and Label
Would you like something other than the character name to appear in the preview window ? Maybe you want Main, Scout, Miner1,Miner2,etc... or just wish to hide your toon names when streaming on Eve-O-Previews....

Both are set in the **Settings** column of the **Characters** tab, for the character picked in the grid: untick **Show name** to hide a character's name on its preview, and type a role or any text into **Custom label** to have it drawn on the preview (with the **Overlay** tab's **Custom label** row on, at its **Position**, bottom centre by default). They are saved in the profile as the entries **PerClientHideName** and **PerClientLabels**, which can also be edited in a text editor (**Note** Don't forget to make a backup copy of the file before editing it):

    "PerClientHideName": {
      "EVE - Example Toon 1": true
    },
    "PerClientLabels": {
      "EVE - Example Toon 1": "Main",
      "EVE - Example Toon 2": "Alt"
    }

Replace "Example Toon 1", etc with the name of your character. A character that is not in **PerClientHideName** shows its name; one that is not in **PerClientLabels** has no label.

A profile from an older version that has the entry **PerClientAliases** (the old **Alias** column) is read into these two when it loads: each alias becomes that character's label with its name hidden, so the preview looks as it did, and the old entry is not written again.

### Per Client Core Affinity
Would you like to have specific clients set CPU core affinity to individual cores ?

These per client overrides are set in the character's **Other…** window on the **Characters** tab (**Core mask**). It can also be done via editing the configuration file directly. 
**Note** Don't forget to make a backup copy of the file before editing it.

Open the file using any text editor. find the entry **PerClientCoreAffinity**. Most probably it will look like

    "PerClientCoreAffinity": {
        "EVE": "1111",
        "EVE - Example Toon 1": "1000",
        "EVE - Example Toon 2": "0100"
      }

You should modify this entry with a list of each of your clients replacing "Example Toon 1", etc with the name of your character. The values on the right allow you to set CPU Core affinity. You will need to find how many cores you have (look in Windows Task Manager, Performance Tab). Set string to have 1 in each position you wish core allocated. For example "1100" allocates cores 0 and 1.

If a client does not appear in this list, then it will use the global Core Affinity by default. That is the entry **DefaultCoreAffinity**. A new or reset profile has it empty, which allows every core:

    "DefaultCoreAffinity": "",

A profile that already has a mask keeps it, for example `"11001100"` allows cores 0, 1, 4 and 5 only (a core beyond the end of the string is off).

**Note:** In the profile JSON file, the master toggle that enables core affinity is named **"CoreAfffinity"** (spelled with three *f*s, a legacy typo preserved for backward compatibility), for example: `"CoreAfffinity": true`.

### Automatic Profile Keys

EVE-O Preview automatically manages and updates several properties in the profile JSON:

* **MainWindowLocation** (`"x, y"`): Screen coordinates where EVE-O Preview's settings window was last placed, saved when closed or minimized.
* **MainWindowSize** (`"w, h"`): Dimensions of EVE-O Preview's settings window, saved when closed or minimized (default 780 x 520 compact / 800 x 660 with Advanced options, minimum 660 x 507: the **Overlay** page's five cards need that much height to show without a scroll bar).
* **MainWindowMinimized** (`true`/`false`): Saved when **Minimize to System Tray** is enabled and the settings window is minimized.
* **WindowsAnimationStyleChosen** (`true`/`false`): Tracks whether the animation style was explicitly chosen by the user in the GUI. When `false` (the default) and **WindowsAnimationStyle** is `NoAnimationGlobal` (1), EVE-O automatically switches to `NoAnimationEve` (2) as soon as inactive clients are minimized or a background-minimize hotkey is pressed. Setting or choosing an animation style in the GUI sets this to `true`, locking the style against automatic switching. If you hand-edit `"WindowsAnimationStyle": 1` in the profile JSON, set `"WindowsAnimationStyleChosen": true` to prevent the automatic switch to style 2.
* **FlatLayout**: Dictionary mapping client titles to preview coordinates (`{"EVE - Character": "x, y"}`) used when **Unique layout for each EVE client** is off.
* **PerClientLayout**: Dictionary mapping active client titles to coordinates for each preview (`{"Active Character": {"Other Character": "x, y"}}`) used when **Unique layout for each EVE client** is on.
* **ClientLayout**: Dictionary of client window coordinates and placements saved when **Track client locations** is on.
* **CycleGroupExclusions**: Dictionary of client windows excluded from cycle groups via Shift+click on previews.

### Intel button

One button for the lookups players already do by hand: a pilot on zkillboard, a whole Local on localthreat, a d-scan on dscan.info. It is off until you tick **Show the intel button** on the **Intel button** card of the **Intel** page (a page of its own, after **Overlay**; it is per profile). Copy in EVE as you always do, then click the button; the right site opens in your default browser. A drag moves the button, and it never takes the focus from the client in front.

What one click does, and all it sends:

* The clipboard is read once, at the click. EVE-O never watches it and never writes to it, and reads nothing of EVE for this.
* **One line that could be a character's name** (3 to 37 letters, digits, spaces, `-` and `'`): the name goes to CCP's public ESI (`esi.evetech.net`, names to ids), and the character's page on `zkillboard.com` opens for the id that comes back. zkillboard is sent nothing but the page request your browser makes; a name ESI does not know opens nothing.
* **Several lines of names** (Local's member list): the list is posted to `localthreat.xyz` as it was copied (plain text), and the report page it answers with opens.
* **Lines in a d-scan's columns** (with tabs): the d-scan is posted to `dscan.info`, and the shareable link it answers with opens (from the answer's `Location`, or else a `dscan.info/v/` link in the answer itself; with neither, nothing opens).
* Anything else (nothing copied, a picture, a sentence, a web address, more than 128 KB of text) sends nothing, and a line under the button says why.

Every request names EVE-O Preview heavy and its version in its User-Agent and carries no cookie. A page opens only when it is an https address on `zkillboard.com`, `localthreat.xyz` or `dscan.info` itself: an answer that points anywhere else opens nothing. When a site asks EVE-O to wait (a 429 with `Retry-After`), the button says so and sends nothing to that site until the wait is over; nothing is ever retried by itself. A second click within a second is ignored. The copied text is never written to a log; with debug mode on, the cycle log has one line per click with the route, the number of lines and the outcome. A build for the test suite sends nothing.

Copy only what you mean to look up: the button cannot tell a name from a password on one line, and sends what you copied.

### Dotlan button

A second button, beside the intel button and made the same way, that opens Dotlan (`evemaps.dotlan.net`) for the system you are in, on the page you chose. It is off until you tick **Show the button that opens Dotlan for your system** on the **Dotlan button** card of the **Intel** page (per profile), and the **Page** box there picks the page. A drag moves it, and it never takes the focus from the client in front.

What one click does, and all it sends:

* The system is the one EVE-O already shows on the system label of the preview of the client it last saw in front. With several characters logged in, that is the client you last switched to. The name comes from the game log (the jump line of the Gamelog or Local's line by `EVE System`, read from the files EVE wrote) alone, so it is there only while the game log's system name is on; EVE-O reads nothing new of EVE for the button.
* It needs the game log's **System name** on for that character. With it off, before any jump or Local line was seen, or after the name was lost (the character logged off, the game log stopped), the button opens nothing and a line under it says why. It never opens a page for a system the label does not show.
* **System page**: the address is built from that name alone (`/system/<name>`, with a space written as `_`); nothing is sent anywhere but the page request your browser makes.
* A **map** page needs the system's region, which the name alone does not give: EVE-O finds it in its own list of every system and its region, wormhole space included, built into EVE-O from CCP's static data and read the first time a map page is used. Nothing is asked of ESI or anyone else, so a map page never waits on the network. A system newer than that list (or a name that is no system) opens no map, and the button says so; its **System page** still opens. The page is the region's map with the system marked (`/map/<region>/<name>`), and the map's view (jumps, ship kills, pod kills, NPC kills, NPC kill delta) is the address's `#` part, which Dotlan's page reads in your browser.
* The **Clipboard system** action (the side action by default, or the main one when you swap the boxes) reads the clipboard once, at the click or the hotkey, and never otherwise: the text, trimmed, must be a system in EVE-O's own list (any case), or nothing opens and the button says so. What was copied is kept nowhere and written in no log.

A page opens only when it is an https address on `evemaps.dotlan.net` itself. A second click within a second is ignored. With debug mode on, the cycle log has one line per click with the page and the outcome. A build for the test suite opens nothing.

### Compatibility Mode

This setting (**WineCompatibilityMode** in the configuration file) allows to enable an alternate thumbnail render. This render doesn't use advanced DWM API to create live previews. Instead it is a screenshot-based render with the following pros and cons:
* `+`  Should work even in remote desktop environments
* `-`  Consumes significantly more memory. In the testing environment EVE-O Preview did consume around 180 MB to manage 3 thumbnails using this render. At the same time the primary render did consume around 50 MB when run in the same environment.
* `-`  Thumbnail images are refreshed at 1 FPS rate
* `-`  Possible short mouse cursor freezes

The Windows build ignores this setting: its box on the General page is greyed out, and the saved value is kept for the Linux build.

### Release build

Release builds are built locally from git tags (such as `8.0.2.83-heavy`) using `dotnet publish` with version flags, and published with `gh release` (no GitHub Actions). If you wish to build locally (the Linux build is a self-contained Windows executable for Wine / Lutris):

* `dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained false -p:EVEOTARGET=Windows -p:AssemblyVersion=8.0.2.83 -p:FileVersion=8.0.2.83`
* `dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained true -p:EVEOTARGET=Linux -p:AssemblyVersion=8.0.2.83 -p:FileVersion=8.0.2.83`

The Lutris install script is `src/eve-o-preview.yaml`. `release.py prepare` stamps its `version:` field with the release's version, in the same commit as the csproj stamp; its `url:` is filled in by hand (the placeholder `EVE_O_PREVIEW`) when the script is published.

## Diagnostic logs

### Debug mode

The diagnostic CSV logs below are written only in **debug mode**, which is **off unless you turn it on**: with it off, EVE-O Preview writes no CSV log and makes no log folder. Only the crash dump (`EVE-O-Preview.log`, below) is always written. Debug mode is the **Debug mode: write diagnostic logs** box in the **EVE-O files and logs** window of the **Setup** page (the app setting **DebugMode**, in the app settings file, so it is the same in every profile: switching profiles leaves it as it was; a version before this one kept it per profile, and the first start of this one took the value of the profile that was active then and dropped the others). It takes effect at once, without a restart.

With debug mode on, every log goes in **one folder, `logs\`**, made when the first line is written. It is inside the folder that takes the crash dump: next to the executable for a portable copy, and `%APPDATA%\EVE-O Preview\logs` when the profiles are kept in app data (`--userappdata`, or EVE-O chose app data at start), so a portable copy and an installed copy each keep their own. The card shows the folder and its size, **Open log folder** opens it, and **Delete the logs** deletes the CSV files in it (never the crash dump, `EVE-O-Preview-priority.ledger` or `EVE-O-Preview-animation.marker`, which are not in it: the ledger and the marker are EVE-O's own state, not logs, and are written whether debug mode is on or not).

**What the logs hold:** character names (in window titles), window titles, the labels you gave clients, and process ids. Look at them before you send them to anyone.

Debug mode stays on until you turn it off. Once it has been on for both 10 starts of EVE-O and 7 days, EVE-O asks you, in the first seconds after it starts (when the update notice shows, never during play), and says how much the logs take: **Turn it off**, **Remind me later** (asks again after another 10 starts and 7 days) or **Never remind me again** (debug mode stays on; the card still shows the folder's size). Closing the window or Esc is **Remind me later**. The app settings file keeps only what this needs: when the counts started (**DebugModeSince**), the starts since (**DebugModeSessions**) and the never answer (**DebugModeReminderOff**); turning debug mode off clears them.

The list of logs in the **EVE-O files and logs** window is taken from the logs themselves, so it always names every log EVE-O writes. In debug mode EVE-O Preview writes these thirteen CSV logs:

* **EVE-O-Preview-cycle.csv**: Records cycle-key presses and switches (gated by the mouse-release wait, with fixed 20 ms settle / 60 ms max wait timings), as well as direct client switches triggered by thumbnail clicks or per-client hotkeys. Rows record key and switch timestamps, mouse-release wait times, from/to client titles, foreground refusal status, stack movement, switch outcome, and columns at the end for `queued_ms` (press queuing delay before EVE-O handling), `switch_ms` (switch execution duration), and `target` (the intended target client, also when refused or dropped).
* **EVE-O-Preview-hotkeys.csv**: Records hotkey state changes (**CaretDisable**, **ContextualDisable**, or manual toggles) and hotkeys left unregistered.
* **EVE-O-Preview-priority.csv**: Records process CPU priority boosts and resets (**PriorityBoostEnabled**).
* **EVE-O-Preview-animation.csv**: Records per-window DWM animation disables and restores (**WindowsAnimationStyle**).
* **EVE-O-Preview-prewarm.csv**: Records background client unminimizes, pre-stacking steps, and predictions (**UnminimizeNextInCycle**). Created on its first write.
* **EVE-O-Preview-mouse-hotkeys.csv**: Records the mouse hook going on and off, mouse hotkeys refused in a profile (`LButton`, `RButton`), each press of a mouse hotkey (the hotkey it went to, or that it was held back or no hotkey had the button any more), and each switch Windows refused for a mouse hotkey with what EVE-O did about it (see _Mouse buttons as hotkeys_).
* **EVE-O-Preview-identity.csv**: Records launcher log route events when **Tell login screens apart by the EVE launcher's log** is enabled (character launches, account assignments, and name resolutions; created on first write; records timestamps, events, and character names only, never IDs or tokens).
* **EVE-O-Preview-cycle-groups.csv**: Records each change to a profile's cycle groups (added, removed, renamed, reordered, members added, moved or removed) and what made it; groups and characters appear as short tags, never by name.
* **EVE-O-Preview-previews.csv**: Records preview and overlay windows found out of their layer (not topmost, hidden or cloaked) and their repair.
* **EVE-O-Preview-windows.csv**: Records client windows that went away and came back, and how long EVE-O kept their preview for them.
* **EVE-O-Preview-exclusions.csv**: Records clients left out of the cycle keys or taken back in (Shift+click on a preview).
* **EVE-O-Preview-import.csv**: Records profile imports (the file, what was taken over, and failures).
* **EVE-O-Preview-page-timing.csv**: Records how long the settings window takes to put a page on screen, so a slow page can be measured: one `switch` row per page put in front (the page, `first_visit`, and in milliseconds the page's build (with its first theming) on its first visit, its theming again after a theme change, the swap and the layout of the page host, what the page does once shown, the total, then the time to the window's first paint after the switch, `paint_ms`, and to the idle after it, `idle_ms`, both empty when the window was not shown or another switch came first; on the first visit after a theme change, the making again of the page's handles, `recreate_ms`, and how many, `handles`), one `dpi` row per DPI change of the window (a move to a monitor of another scale: `old_dpi`, `new_dpi`, `dpi_handler_ms`, the page in front, and the same `paint_ms` and `idle_ms`) and one `theme` row per theme change (the page in front, the theming at the choice, `style_ms`, the window's recreation for the new theme, `recreate_ms`, the `handles` it made again, the built pages left for their next visit, `later_pages`, the total from the choice, which holds the wait for the Preferences and look window, the files and logs window or the setup wizard when the choice was made in one, and the same `paint_ms` and `idle_ms`, from the choice). Only EVE-O's own work on its own window is timed; nothing is read from the screen or from another program, and the log holds no name.

The crash dump is not a debug log and is always written:

* **EVE-O-Preview.log**: Records unhandled exceptions with their stack traces (written only if the application crashes), each crash complete on its own: time, version, exception type, message and stack, then the last few hundred events (the last 2,000 lines the logs above were given, kept in memory with debug mode on or off, so a crash arrives with its history; they hold character names and window titles, and are written to disk only in this file, when EVE-O crashes). The file is kept within 10 MB: when it would pass that, its oldest crashes are dropped and the newest says so. It goes next to the executable, or to `%APPDATA%\EVE-O Preview` when the profiles are kept in app data; when the first of the two can't be written (such as `C:\Program Files`), it goes to the other.

**Each log starts with a block describing the run.** A few rows that start with `#` go above the column header of a new log file, and a later run of EVE-O appends its own block to the file before its first line, so a log you are sent says which EVE-O wrote each part of it. The block holds: the time that log's writing began (each log says its own, so two logs of one run say two times), EVE-O's version, the Windows version, the number of logical CPUs, the monitors (how many, and each one's size and position, `(primary)` on the main one), and `on` or `off` for the settings that change behaviour most: **MinimizeInactiveClients**, **UseLazyMinimize**, **UnminimizeNextInCycle** (the prewarm), **PriorityBoostEnabled**, **PriorityBoostNextInCycle** and **CycleKeepStackOrder**, as the loaded profile has them when the log's first line is written. It holds no user name, no path and no machine name, and nothing it did not already know: monitor scaling and refresh rate, and whether a frame limiter runs, are not in it. It is written once per run and file, not per line. Programs that read the CSV skip the `#` rows; the column header is the first row that does not start with `#`.

When a log writes its first line, a log file exceeding 10 MB is moved aside to `<name>.old.csv` first. If the file is within 10 MB but has different header columns (e.g. from an older version), it is moved aside as `<name>.before-<timestamp>.csv`.

When a log can't be written (another program holds the file, such as Excel with it open, or the folder can't be written), it tries again a minute later. The lines it couldn't write meanwhile are lost, and the first line written after them comes with a `note` row saying how many lines are missing, from when to when, and why.

### State snapshot

The logs say what happened; a **state snapshot** says what EVE-O believes at one moment. **Write a snapshot**, in the **EVE-O files and logs** window of the **Setup** page, writes one text file, `EVE-O-Preview-snapshot-<date>-<time>.txt`, into the log folder (made when it is missing), with debug mode on or off. It holds only what EVE-O already knows: the clients it has found with their titles and labels, the client it believes is in front, where the last cycle key went and the client last picked by its own hotkey or preview, each preview's place, size and zoom and whether it is shown (and, with **Previews always on top**, what the last look at its layer found wrong, such as cloaked), the cycle groups with their order and the position of the client in front, the prewarm, any switch not carried out yet or waiting for the mouse release, the hotkeys registered and those that failed to register, the monitor layout, and the active profile's name. Taking it changes nothing: no switch, no refresh, and no window is touched.

Take one **while the problem is on screen** (a preview of the wrong size, the wrong client in front, a preview gone), then send it with the logs. It holds character names, window titles and labels, as the line under the button says: look at it before you send it. The title of another program's window (_Other programs_) is not in it: the entry's name, or the window's number when it has no entry, stands for the window, as a title can hold a folder or a user name. **Delete the logs** deletes only the CSV logs; delete snapshots yourself in the folder (**Open log folder**).

### Diagnostics zip

**Collect diagnostics**, in the **EVE-O files and logs** window of the **Setup** page, puts what a report needs into one zip, so there is one file to attach instead of a folder to find. Press it, look at the list it shows, choose a folder (the desktop is offered), and EVE-O writes `EVE-O-Preview-diagnostics-<version>-<date>.zip` there and shows it in Windows Explorer. Nothing is sent anywhere: there is no upload and no address in it; you attach the zip yourself, wherever you choose.

The zip holds these files and nothing else, under names that carry no folder of yours and no user name:

* `about.txt`: EVE-O's version, the Windows build, the monitor layout (each monitor's size and place), the number of logical CPUs, the .NET version, whether debug mode is on, and what became of the logs. It holds no user name, folder or machine name.
* `profile.json`: your active profile, as EVE-O saved it.
* `EVE-O-Preview.app-settings`: the app settings.
* `crash/EVE-O-Preview.log`: the crash dump, when EVE-O has crashed (the newest one, if there are two).
* `logs/`: the CSV logs in the log folder (`EVE-O-Preview-*.csv`, with the copies EVE-O moved aside). Snapshots (see _State snapshot_) are not in the zip: attach one yourself.

Everything in it is a file EVE-O already wrote or a value it already holds: nothing is read off the screen, and nothing is taken from EVE. Before it writes anything, EVE-O shows the file names and their total size, and says that the logs and the profile hold character names, window titles and labels. Look at the list, and say **No** if you would rather not send it.

With **debug mode** off there are no new logs, and the zip holds `about.txt`, the profile, the app settings and the crash dump; `about.txt` then says the logs are empty because debug mode is off, and names the setting (**Debug mode: write diagnostic logs**). Logs an earlier run left in the folder are still put in, and `about.txt` says they are from earlier runs.

The box **Leave character names out of the profile** (off by default, since the logs and the profile are most useful read together) replaces the character names in `profile.json` with `Character 1`, `Character 2`, and so on (in the per-client settings, the cycle groups and the lists of names), and leaves the lists of characters out of the app settings. It does not change the logs, which keep their names: the list says so before it writes. A profile EVE-O can't read as JSON is not put in with its names; the line under the button says so.

When something can't be done, the line under the button names what failed, and no zip, whole or partial, is left behind: a missing profile, a file that can't be read (another program holds a log open without sharing it, such as a spreadsheet), a log that changed while the zip was written (collect again), or a folder that can't be written to.

### Reporting a Problem

The simplest way: turn on debug mode (see _Debug mode_), make the problem happen again, press **Write a snapshot** while it is on screen (see _State snapshot_), then press **Collect diagnostics** (see _Diagnostics zip_) and attach the zip and the snapshot. To do it by hand instead: attach the `logs\` folder (or `EVE-O-Preview.log` if the application crashed) and your active profile (`Profiles\<ProfileName>.json`). Note that the logs contain character names, window titles, labels and process ids; you may blank them out before sharing if you prefer. Turn debug mode off afterwards and use **Delete the logs** in the **EVE-O files and logs** window of the **Setup** page.

<div style="page-break-after: always;"></div>

## Credits

### Maintained by

* Devilen
  
* Dal Shooth

* Izakbar


### Created by

* StinkRay


### Previous maintainers

* Aura Asuna

* Phrynohyas Tig-Rah
 
* Makari Aeron

* StinkRay

### Translations by :
* HuntingFighter Oramara - German
* Ahikl - Chinese plus some of the language code/ideas !
* Atris Chastot - Polish
* LemonCreamPie - Dutch
* AI for other languages - if you think the translation is horrible - please DO help us out and send us better text!

### With contributions from

* CCP FoxFour


### Forum thread

https://forums.eveonline.com/t/eve-o-preview-v8-0-2-0/463600


### Original repository

https://bitbucket.org/ulph/eve-o-preview-git

<div style="page-break-after: always;"></div>

## CCP Copyright Notice

The game log markers show symbols of EVE Online items (a cloaking device, and a warp scrambler, a warp disruptor and an energy neutralizer for later markers), taken from CCP's image server and used under CCP's developer license for non-commercial applications (https://developers.eveonline.com/license-agreement). These EVE assets remain the property of CCP hf. (the owner of EVE Online, also known as Fenris Creations), and the notice below applies to them. The notice is also shown on the About page, in English in every language.

EVE Online and the EVE logo are the registered trademarks of CCP hf. All rights are reserved worldwide. All other trademarks are the property of their respective owners. EVE Online, the EVE logo, EVE and all associated logos and designs are the intellectual property of CCP hf. All artwork, screenshots, characters, vehicles, storylines, world facts or other recognizable features of the intellectual property relating to these trademarks are likewise the intellectual property of CCP hf. CCP hf. has granted permission to EVE-O Preview to use EVE Online and all associated logos and designs for promotional and information purposes but does not endorse, and is not in any way affiliated with, EVE-O Preview. CCP is in no way responsible for the content on or functioning of this program, nor can it be liable for any damage arising from the use of this program.


