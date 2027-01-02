# EVE-BridgeView

EVE-BridgeView shows a live preview of every running EVE Online client and allows you to switch between them with a click or a hotkey.
Other features provide log based intel on previews, identify clients while on character selection aka login screen and route/paste clipboard intel to intel service providers.



<!-- Screenshot placeholder: a desktop with a set of previews beside a client -->

## Key features

**Previews**
- A live preview per client, always the **whole client scaled**: set shape, size and opacity, or drag to move and resize.
- **Previews always on top**, **Snap previews to grid**, **Snap previews to other previews**, **Lock preview positions**, **Enlarge when hover over**.
- **Hide preview of active EVE client**, **Hide preview of inactive EVE clients**.
- **Unique layout for each EVE client** and **Track client locations**, which restores each client window's position.
- **Overwrite previews** with a color or an image, for all clients or per character.
- Overlay components: **Character name**, **System name**, and a custom **Label**, each with its own position, font and colors, plus the **Active client** highlight and **Excluded from cycle group**.
- **Dummy preview**: drag components anywhere on the preview to reposition them, and click a status to test its symbol and bleed effect live.

**Switching**
- Click a preview, press a character's own **Hotkey**, or cycle through a **cycle group** with its **Forward** and **Backward** hotkeys.
- Any number of named cycle groups; one can be the **priority group**, which resumes where you left off.
- Mouse buttons and the mouse wheel work as keys too.
- **Keep the clients stacked in cycle order**: the next client in the cycle sits right behind the one in front, so a click right after the cycle key lands on it. Windows only, and only for clients that are not minimized.
- **Minimize inactive EVE clients**, with **Prewarm the next client in cycle** (restores the next client behind the active one ahead of time) and **Minimize after switching to reduce screen flickers** (waits until the new client is in front before minimizing the one you left, avoiding desktop flashes).
- **Raise CPU priority of active client**, **Raise CPU priority for EVE-BridgeView**, and per-character **CPU Affinity**.
- **Caption bar style** and **Animation style** for EVE client windows.
- Global hotkeys: **Minimize all clients**, **Refresh all previews**, **Turns all previews on/off**, **Turns all hotkeys on/off**.

**Status markers** (from EVE's game logs)
- 19 statuses, each as a **Status Symbol**, a **Status Bleed** (a colored glow on the preview) or both, in the priority order you set.
- Warp scrambled, Warp disrupted, Failed warp, Taking damage, Disconnected, ECM jammed, Neutralizer, Nosferatu, Decloaked, Failed to dock or jump, aggression timer, Out of ammo, Autopilot destination reached, Fleet+Chat invites, Fleet warp, Fleet regroup, Bounty ticks, ISK counter, Ratting idle, Excluded from cycle group.
- Any status can be hidden per character.

<!-- Screenshot placeholder: the Dummy preview with character name, system name, a status symbol and a status bleed -->

**Characters and other applications**
- **Add character…**: scan your EVE folder, import from a config file, or enter names manually, so everything can be set before a character logs in.
- Per character: **Label**, **Hotkey**, **Never Minimize**, **Hide Preview**, **Custom Preview Settings**, **Custom Marker Settings** and **Saved Preview Positions**.
- **Add application…**: preview and switch to windows of other programs (a browser, voice comms) like any character.
- **Login screen support**: characters and accounts are recognized on the log-in screen, with full preview and hotkey support.

**Intel**
- **Intel Action**: copy intel in EVE, then click the floating button or press its **Paste hotkey** to open the right intel provider in your default browser.
- **Dotlan Actions**: opens the **System page**, **Region page** or **Constellation page** of your current system, or of a system name you copied.

**Profiles and setup**
- **Profiles** for separate setups, each with its own icon and a **Profile hotkey** to switch at any time.
- **Setup wizard** in 7 steps: Welcome, Characters, Cycle groups, Switching, Previews, Login & Intel, Done.
- **Import configuration…** from any preview manager: EVE-O-Preview, EVE-O Plus, EVE-X-Preview, EVE MultiPreview, EVE-APM Preview and EVE-Maj Preview files, with a report of what was imported as-is, converted and not imported.
- **Search settings…** in the top bar, a **Dark**, **Light** or **OS default** theme, and 12 languages.
- **Check for updates when I start EVE-BridgeView** (on by default): you'll receive a notification when a new version is available. Turn it off in the wizard or on the **Setup** page.
- No telemetry and no logins: EVE-BridgeView never gathers your data.

## Quick start & requirements

| For | Requirement |
| --- | --- |
| Windows | Windows 10 or 11 (x64) with the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), or `winget install Microsoft.DotNet.DesktopRuntime.10` |
| Linux | Wine / Lutris. The Linux build is self-contained (no .NET install) and needs `wmctrl` on the host. |
| EVE | Start your EVE clients in window mode (**Fixed Window** or **Window Mode**), not fullscreen. |

1. Download the latest `.zip` for your system from the [Releases page](https://github.com/lemonpies/eve-bridgeview/releases) and extract it anywhere.
2. Start `EVE-BridgeView.exe` and your EVE clients, in any order.
3. Follow the **Setup wizard**, which opens on the first start; run it again any time from the **Setup** page.
4. Keep EVE-BridgeView running while you play. Closing the settings window ends it, unless **Minimize to system tray** is enabled.

## Usage & configuration

### Settings window

<!-- Screenshot placeholder: the settings window with its side menu, on the General or Previews page -->

| Page | What it holds |
| --- | --- |
| **General** | Client switching, CPU use and window handling; **Global hotkeys**; **Character Selection Screen…** |
| **Previews** | Preview settings, overlay components, status markers and the dummy preview |
| **Characters** | Your characters and other applications, with their label, hotkey and per-character settings |
| **Cycle groups** | Groups, their members in cycle order and their hotkeys; import from a config file or the EVE Launcher |
| **Intel** | **Intel Action** and **Dotlan Actions** |
| **Profiles** | Activate, rename, duplicate, delete, import, export and reset profiles |
| **Setup** | Setup wizard, imports, **Preferences and appearance**, **EVE-BridgeView files and logs** |
| **About** | EULA & client interaction, version info, support |

The tray icon's menu has **Profiles**, **Hide all previews**, **Hotkeys on**, **Open settings window** and **Close EVE-BridgeView**.

### Mouse on previews

| Gesture | What it does |
| --- | --- |
| Click | Brings that client to the front. |
| Ctrl + click | Minimizes that client. |
| Shift + click | Leaves that client out of cycling, or takes it back in. |
| Ctrl + Shift + click | Switches to the last window of another program you previewed. |
| Right-button drag | Moves the preview. |
| Ctrl + right-button drag | Moves all previews together. |
| Left + right buttons drag | Resizes the preview. Press the right button first, then the left. |
| Hover over | Shows the preview fully opaque. If enlarge on hover is enabled it will enlarge the preview in the configured direction. |

### Hotkeys

| Hotkey | Set on |
| --- | --- |
| Minimize all clients | General |
| Refresh all previews | General |
| Turns all previews on/off | General |
| Turns all hotkeys on/off | General |
| A character's own hotkey | Characters |
| Cycle group Forward / Backward | Cycle groups |
| Profile hotkey | Profiles |
| Intel and Dotlan hotkeys | Intel |

- Click a key box and press the keys, a mouse button or turn the wheel. The left and right mouse buttons can't be hotkeys.
- **Keys…** gives a global hotkey or a cycle group key more than one key.
- A hotkey is taken by EVE-BridgeView and is not passed on to EVE, so use keys EVE and your typing don't need (F13 to F24 work well).
- **Disable hotkeys when other applications have focus** and **Disable hotkeys when typing in supported editors** keep hotkeys out of the way.

<details>
<summary>Where settings are stored</summary>

- Default: `%APPDATA%\EVE-BridgeView`, with one `.json` file per profile in its `Profiles` folder.
- Up to version 9.0.0 the program was named EVE-O-Preview and the folder `%APPDATA%\EVE-O Preview`. The first start of EVE-BridgeView copies your profiles and settings from it and leaves the old folder as it was.
- Portable: tick **Keep my settings in the same folder as EVE-BridgeView.exe** on the wizard's last step, or create an empty file `EVE-O-Preview.portable` next to the exe before the first start.
- The Linux build is portable by default; an empty file `EVE-O-Preview.appdata` next to the exe switches it to AppData.
- `--userappdata` always uses AppData; `--show` brings an already running EVE-BridgeView to the front.
- Profiles can be edited in a text editor while EVE-BridgeView runs. Back the file up first.

</details>

<details>
<summary>Linux (Wine / Lutris)</summary>

- The Lutris install script is `src/eve-o-preview.yaml`.
- Clients are brought to the front with `wmctrl`. If it is not on the usual paths, set `EVEO_WMCTRL` to its path and restart EVE-BridgeView.
- By default previews are drawn in **Wine compatibility mode**, from copies of the client's picture instead of live thumbnails.

</details>

<details>
<summary>Troubleshooting and reporting a problem</summary>

1. On **Setup**, open **EVE-BridgeView files and logs…** and tick **Debug mode: write diagnostic logs**.
2. Make the problem happen again and press **Write a snapshot** while it is on screen.
3. Press **Collect diagnostics** and attach the zip and the snapshot to an [issue on GitHub](https://github.com/lemonpies/eve-bridgeview/issues). Nothing is sent by itself.

- **Leave character names and window titles out** is on by default when collecting a diagnostics zip (scrubbing both the profile and debug logs inside the zip). Standalone logs and snapshots still hold character names, window titles and labels — look at them before you send them.
- A crash writes `EVE-O-Preview.log`, with debug mode on or off.
- Turn debug mode off afterwards and use **Delete the logs**.

</details>

## What EVE-BridgeView does NOT do

**This program does NOT:**

* modify EVE Online processes or its interface in any way
* display cropped parts of EVE Online clients
* broadcast any keyboard or mouse events

**This program interacts with EVE Online only by:**

* bringing it to the front, resizing, moving, minimizing and restoring it
* turning the Windows title bar and border around it on or off, if configured by the user
* setting its CPU priority and core affinity, if configured by the user
* looking up character names at CCP's ESI, unless disabled by the user (it sends character ids)

**Under any conditions you should NOT use EVE-BridgeView for any actions that break EULA or ToS of EVE Online.** If a feature or a combination of features could be used that way, treat it as a bug and open an issue on this repository.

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

## Building from source

Windows and Linux share one code base. You need the .NET 10 SDK.

```
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained false -p:EVEOTARGET=Windows
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained true -p:EVEOTARGET=Linux
```

The Linux build is a self-contained Windows executable for Wine. Changes by version are in [CHANGELOG.md](CHANGELOG.md).

## License & credits

Released under the [MIT License](LICENSE), except the EVE Online materials named in the notice below.

EVE-BridgeView is an independent fork of [Proopai's EVE-O-Preview](https://github.com/Proopai/eve-o-preview) (`v8.0.2.36`). It is developed and maintained completely separately from EVE-O-Preview, which continues to be actively maintained at https://github.com/Proopai/eve-o-preview. This project was previously published under the EVE-O-Preview name through version 9.0.0 before being renamed to EVE-BridgeView in 9.0.1.

Original EVE-O-Preview credits:
- **Created by:** StinkRay
- **Active EVE-O-Preview maintainers (Proopai/eve-o-preview):** Devilen, Dal Shooth, Izakbar
- **Past EVE-O-Preview maintainers:** Aura Asuna (now maintaining EVE-O Plus), Phrynohyas Tig-Rah, Makari Aeron, StinkRay
- **With contributions from:** CCP FoxFour
- **Original repositories:** https://bitbucket.org/ulph/eve-o-preview-git and https://github.com/Proopai/eve-o-preview

- **Translations:** HuntingFighter Oramara (German), Ahikl (Chinese, plus some of the language code and ideas), Atris Chastot (Polish) and AI (Claude) for the other languages and newer features. Better texts are welcome.

## EVE Online copyright and trademark notice

© 2014 CCP hf. All rights reserved. "EVE", "EVE Online", "CCP", and all related logos and images are trademarks or registered trademarks of CCP hf. CCP hf. now operates as Fenris Creations hf. All other trademarks are the property of their respective owners.

Five of the status markers (warp scramble, warp disruption, neutralizer, nosferatu and ECM jam) show icons of EVE Online items, and the solar system and wormhole class tables are made from EVE Online's static data. EVE-BridgeView is a free, non-commercial application that uses these materials under the [EVE Online Developer License Agreement](https://developers.eveonline.com/license-agreement). They are not covered by the MIT License; [THIRD-PARTY-NOTICES.txt](src/Eve-O-Preview/THIRD-PARTY-NOTICES.txt) lists each one and its source.

Fenris Creations hf. does not endorse, and is not in any way affiliated with, EVE-BridgeView. Fenris Creations hf. is in no way responsible for the content on or functioning of this program, nor can it be liable for any damage arising from the use of this program.
