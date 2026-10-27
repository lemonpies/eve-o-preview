# EVE-O Preview (heavy branch) Changelog

EVE-O Preview `heavy` is a fork for large multibox setups (such as 14+ stacked full-screen clients). It focuses on bounce-free switching, cycle key responsiveness, CPU/GPU priority, profile hotkeys and robust window management. Base version: release 8.0.2.36 (commit [`0c523daaa`](https://github.com/lemonpies/eve-o-preview/commit/0c523daaa), the merge base of `heavy` and `main`).

> **Note on version numbering and gaps:** From `8.0.2.49-pre` on, every merge into `heavy` raises the version in the `.csproj`. Earlier builds were tagged (`8.0.2.37-pre` to `8.0.2.42-pre`) while the `.csproj` stayed at `8.0.1.9`, and `8.0.2.48-pre` is the label of the merge of PR #40. Missing numbers were never `heavy` versions: `8.0.2.40` was an untagged test build replaced the same day by `8.0.2.41`, and `8.0.2.43` to `8.0.2.47` are lab labels of test builds (for example `8.0.2.43-prewarm`, `8.0.2.44-bfix` and `8.0.2.45-play`, builds of the play branch that reached `heavy` with PR #38).


To build any version listed below from its commit:
```powershell
git checkout <commit-sha>
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained false -p:EVEOTARGET=Windows -p:AssemblyVersion=<version> -p:FileVersion=<version>
```

---

## How 8.0.2.77 is tested

Testing for `heavy` has three layers:

* **Unit tests (`tests/unit`):** pure rules of EVE-O's code (cycle order, prewarm state, profile hotkeys, window identity, configuration storage, mouse-hotkey matching, the pipe, vanish grace, launcher identity), tested in isolation without Win32 calls.
* **L1 desktop simulation (`tests/unit/L1`):** runs EVE-O's real application code against a simulated Windows desktop, with no real window, hotkey, input or process access. Every change to `heavy` must pass the L1 gate, run on the test PC before each merge: seeds 1 to 1,000 of randomized play plus the regression repros, checked against invariants such as "the key lands on the client it names" and "no bounce".
* **The lab suite (`tests/suite`):** runs multi-client scenarios on the test PC, with test clients (`test clients`) in place of EVE clients and EVE-O suite builds that look for them. Scenario families cover cycle keys and the client stack, prewarm, priority, mouse-release wait, profiles, login screens, keeping a character after a log-off, mouse-button hotkeys, hitching clients (stalls), other programs' windows, previews, the pipe (alerts), EVE-O's own CPU time and a long soak. Every run counts where each click and key landed (on target, bounce, third window, wrong client) and compares the outcome with a recorded baseline of an earlier version.
* **8.0.2.77 and 8.0.2.76 results (lab runs r096, r099, r100, r101):**
  - **r096:** the target in front 2-4 ms after the key against 17-21 ms before, measuring the switch speedup from skipping DWM thumbnail re-registration and synchronous overlay repainting.
  - **r099 and r100:** the refused-key fallback and the closed-target race could **not** be provoked on the lab PC (Windows never refused a key there), so they are proven in the L1 simulation and by review only; live testing with real EVE is the real check.
  - **r101:** the release check of 8.0.2.76 (18 of 27 families) found no new failure.
  - Switching "always on top" back on at runtime and the hotkey message window have no lab run yet.
* **8.0.2.75 results (lab runs r088 and r090):**
  - **r088:** ran test clients (which cannot freeze) and confirmed that the GPU priority boost raises only clients on the primary monitor (#422); whether the freeze with real EVE is gone awaits live client testing.
  - **r090 (first lab run on the new Windows 11 PC):** 24 and 32 clients cycled with every client reached, and previews follow a monitor that is removed and comes back.
* **8.0.2.68 results (lab runs r068 to r072, 2026-10-06 and 2026-10-07):**
  - **Every existing family against the 8.0.2.66-pre baselines:** r068 ran the release candidate (the source of commit `e622bfa2f`): 114 of 119 sessions pass; the others are the deliberate opacity change (below), two scenarios that have no baseline yet, one scenario whose definition changed since the baseline (the pipe), and priority-contention-eveonormal, whose EVE-O test copy didn't close within 5 s under that scenario's heavy load (a known flake of that scenario, seen in earlier versions too). r070 ran every family again on a build that has everything in 8.0.2.68 except #379 (about 20 lines): 113 of 119 pass, 1 improved (prewarm-pace-on), and 2 differ from the baseline: preview-opacity-topmost (the deliberate #375 change: it expected 95% opacity to show as 100%) and prewarm-fast (one more client up for about 100 ms at times, which the next build fixed, below). The priority family passed 12 of 12 there.
  - **New families:** login-keep 6 of 6 scenarios, every press on target and every check ok (r068 to r070). Mouse-hotkeys: on the release candidate 2 of 4 scenarios matched, as every Ctrl+mouse-button hotkey was refused by Windows after a click in a client and the target never came to the front; with the refusal fallback (#380) all 4 of 4 match (r069 and r070): each refused switch minimizes and restores the target and it comes to the front (about 30 ms after the press in two of the three Ctrl cases), a refused switch to a minimized target restores it, and no fallback failed. Stalls (clients that hitch): every case on target with the same timing on 8.0.2.67 and the candidate, and, after #381, stall-placement's check that a profile stays as it was passes (it failed on every build before). Perf (14 clients stacked, one session per build): EVE-O used about 0.8% of one core idle and 2.8% while cycling every 0.7 s on the build with #378 (r069), against 0.9% and 2.7% on the release candidate and 0.8% and 2.4% on 8.0.2.67, so the process total barely moves at this scale.
  - **The late minimize:** r069 and r070 showed prewarm-fast with one more client up for 64 to 115 ms (shown_max 4 against 3), because a late minimize waited for the next one. The build with the fix (the final source of 8.0.2.68) batches 0 to 2 minimizes a session where r070's build batched 6, and reads 3 (once 4, for 117 ms) in r071, with prewarm-fast-on improved. r071 ran the families its changes touch (75 sessions): 68 pass, 2 improved, 3 differ from the baseline (preview-opacity-topmost as above, prewarm-pace and prewarm-watch, below).
  - **prewarm-pace and prewarm-watch are timing noise, not changes:** prewarm-pace reads 5 clients up at the peak against the baseline's 4, in the stretch where a key comes every 200 ms and a minimize lands 300 to 500 ms after its key; r072 repeated it three times per build and 8.0.2.68 read 5, 4, 4 and the build with the fix 5, 4, 5, with the same minimize timing. prewarm-watch drew four frames late in one r071 session; r072's six sessions (three on each build) all drew in time, with the same timings on both.
  - The last soak before this one was r066 on 8.0.2.66.
  - **Soak on the final build (r073):** about an hour of dense cycling with 14 clients: 1000 presses on target, no bounce, third window or wrong client, 960 of 960 clicks landed, and EVE-O's handles, GDI and USER objects flat (484 to 481, 103 to 103, 134 to 133).

### Testing gaps and known open findings
* **No preconfigured display emulator plugs:** the lab tests only the monitor layout the lab PC has. Other resolutions, scalings and monitor arrangements, and headless display emulator plugs, are covered only by the L1 simulation (Blueprint decision D22, section 5.6), though a monitor removed and put back mid-session is now covered on real displays (r090, monitors/mon-remove-return).
* **Never against real EVE clients:** under EVE's EULA nothing automated runs against EVE. The test clients reproduce EVE's window behaviour, and EVE's stalls (such as the first frame after a restore) are simulated with scripted delays. A mouse-hotkey switch that Windows refuses is tested with test clients, which are refused the same way after a click; whether EVE's own windows come to the front after the minimize and restore the same way isn't tested.
* **One machine:** timings come from one PC (Ryzen 9 9900X, RX 6700 XT), now on Windows 11 (r090: Windows 11 Pro 26H2, build 26300); its Windows 10 timing references no longer hold and are being measured again on Windows 11 (r090's sentinel ran much faster: switch settle 50 ms against 84).
* **Known findings on 8.0.2.77:**
  - Switching "always on top" back on at runtime and the hotkey message window have no lab run yet.
  - r088 ran test clients (which cannot freeze) and showed that the GPU boost raises only clients on the primary monitor (#422); whether the freeze with real EVE is gone awaits live client testing.
  - r090 showed 24 and 32 clients cycled with every client reached on Windows 11, and previews follow a monitor that is removed and comes back.

---

## Bounce mitigations (what heavy adds to EVE-O 8.0.2.36)

A **bounce** is a click or key meant for the client just switched to that lands on the client just left (or on a third window), because the switch hasn't completed. These mechanisms prevent it.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Cycle key waits for the mouse release** | A cycle key pressed while the left or right mouse button is down, or just released, waits for the release plus a short settle before switching, so EVE gets the click first | `CycleWaitForMouseRelease` (default on) | 8.0.2.37-pre | The wait's poll looks every 4 ms instead of 1 ms (8.0.2.68, #378); poll relaxed to 16 ms, cutting idle CPU in half (8.0.2.81); wait is always on with fixed 20 ms settle / 60 ms max wait timings, settings removed (8.0.2.82) |
| **Client stack kept in cycle order** | The clients a key will switch to next are kept directly behind the client in front, so a switch uncovers the right window | `CycleKeepStackOrder` (default on) | 8.0.2.37-pre | Every cycle group's key and the clients' own hotkeys, each monitor's stack on its own (8.0.2.41); a client's own hotkey prepared only once used (8.0.2.42); stack timer churn (8.0.2.62, #191); one z-order look per tick (8.0.2.68, #378); user switches outside EVE-O followed on 25 ms stack tick instead of up to 500 ms (8.0.2.78, review P2-04); prepared clients stacked first in prewarm chain order, with priority clients not in the chain placed beneath them (8.0.2.79) |
| **A later key wins** | A late restore or late activation of the client a previous key switched to can't override a later key | Automatic | 8.0.2.48-pre (#40, late restore) | Late activation of a client that was already up (8.0.2.52, #62); switch to a hung client held across Windows handing the foreground on (8.0.2.69, #390) |
| **Previews never take the foreground** | A new preview or its overlay no longer takes the foreground when it appears; a Shift+click on a preview no longer takes it from the client in front | Automatic | 8.0.2.50-pre (#53) | Previews start topmost only with "always on top" on (8.0.2.64, #207); Shift+click (8.0.2.66, #320) |
| **Client left goes under the new client at once** | With 8.0.2.36's *Use Lazy Minimize* on, the client a switch leaves is placed under the new client immediately instead of waiting up to 500 ms for its minimize, and a minimize that has to wait retries every 50 ms | `UseLazyMinimize` (exists in 8.0.2.36) | 8.0.2.63-pre (#249, #183) | A key back to a client whose lazy minimize is still waiting restores it (8.0.2.68, #369, #349); with Use Lazy Minimize off, minimize is posted asynchronously without sleeping or synchronous wait (8.0.2.76, the October 2026 review); a client awaiting its own restore is not minimized behind it when switching away first, eliminating hitch bounces (8.0.2.79, lab r112) |
| **Ctrl+click handover** | A Ctrl+click on the front client's preview minimizes it, and EVE-O follows the foreground to the priority client behind it at once | Ctrl+click on a preview | 8.0.2.48-pre (#38, with the prewarm) | Handover fix (8.0.2.49, #41); handover restored after 8.0.2.66 broke it (8.0.2.67, #345) |
| **Refused key fallback** | When Windows refuses a cycle key or client hotkey switch (`SetForegroundWindow`), EVE-O minimizes and restores the target client so it comes to the front, instead of leaving the keyboard on the client underneath; if the fallback fails, the client left is raised again | Automatic | 8.0.2.76-pre | Integrated with preview highlight transfer (8.0.2.76) |

---

## Faster switching (latency) (what heavy adds to EVE-O 8.0.2.36)

These mechanisms shorten the time until the client switched to is in front and drawing.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Priority boost** | Raises the CPU priority of the client in front and of the likely next client; GPU priority for the client in front is off by default and applies only to a client on the primary monitor | `PriorityBoostEnabled`, `PriorityBoostFrontGpu` (default off), `PriorityBoostNextInCycle` | 8.0.2.37-pre | Resets only clients EVE-O raised itself, through a ledger of process ID and start time (8.0.2.56, #132); GPU boost off by default and primary monitor only (8.0.2.75, #422); depth 2 or 3 also boosts the most recently picked hotkey target as Next (8.0.2.78, review P3-03) |
| **No minimize/restore animation per EVE client** | Turns the window animation off for EVE client windows only, instead of 8.0.2.36's system-wide switch around each minimize and restore | `WindowsAnimationStyle` NoAnimationEve; used automatically while no style was picked and a background minimize feature is on | 8.0.2.38-pre | Three styles to choose from: OriginalAnimation, NoAnimationGlobal (8.0.2.36's NoAnimation), NoAnimationEve (8.0.2.39); other programs' windows keep their animation (8.0.2.65, #303); system-wide animation toggles removed around posted async window operations (8.0.2.78, review P2-08) |
| **Unminimize the next client in the cycle (prewarm)** | With *Minimize inactive EVE clients* on, restores the client the key will most likely switch to next ahead of time, without activating it, so the switch doesn't wait about 500 ms for EVE's first frame | `UnminimizeNextInCycle` (default off), `UnminimizeNextInCycleDepth` 1 to 3 (*Clients to prepare ahead*) | 8.0.2.48-pre (#38) | No 900 ms wait after a switch back from another program (8.0.2.62, #256); post-miss settle cut to 100 ms (600 ms total wait) and configurable via UnminimizeNextInCycleSettleMs / PrewarmSettleMs (8.0.2.78, review P3-01); depth 2 or 3 also prepares hotkey targets and keeps left client restored (8.0.2.78, review P3-03); priority clients in the prewarm chain count toward depth as prepared and switches to them count as prewarm hits (8.0.2.79); prewarm simplified to on/off only, depth fixed at 1 (Clients to prepare ahead control and depth > 1 removed), settle time constant at 100 ms and setting removed (8.0.2.82) |
| **No thumbnail re-registration on switch** | Switching clients or clicking a preview refreshes the border and highlight without re-registering DWM thumbnails or repainting overlays synchronously; target client in front 15-17 ms sooner | Automatic | 8.0.2.76-pre | — |
| **Inline client activation on Windows** | Client hotkeys and preview clicks activate the client directly on the UI thread, eliminating thread-pool dispatch and duplicate foreground calls and restores | Automatic | 8.0.2.78-pre | — |

---

## Cycling and control (what heavy adds to EVE-O 8.0.2.36)

New ways to control many clients.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Keep place per cycle group** | A group's key resumes after the member last in front instead of starting again at the group's first member | *Keep place: resume after this group's last client* (`CycleGroups[].KeepPlace`, default off), Hotkeys tab | 8.0.2.48-pre (#38) | Place kept when a member logs off in front (8.0.2.62, #188); label clarified to resume after the group's client last in front, updated across all 12 languages (8.0.2.82) |
| **Profile hotkeys** | A key per profile switches to that profile while playing, without opening EVE-O's window | Profiles tab | 8.0.2.48-pre (#38) | — |
| **Other programs' windows by entry name** | Windows of other programs (such as a browser in `ExecutablesToPreview`) are known by an entry name, matched by title rules or by an installed web app's AppUserModelID, instead of by the page title, so their settings, hotkey and cycle group place stay put when the page changes | Other programs tab | 8.0.2.49-pre (#41) | Left as they are by EVE-O's minimizes (8.0.2.52, #62); tab fixes (8.0.2.54, #105); Cycle Groups list follows entries (8.0.2.57, #119) |
| **A key goes on from the client in front** | A cycle key right after a click or Alt+Tab continues from the client actually in front; a group's key keeps working after the client in front logs off; after Windows refuses a switch the next key targets the refused client again | Automatic | 8.0.2.51-pre (#52), 8.0.2.52-pre (#62) | Refused switch (8.0.2.66, #317) |
| **Mouse buttons as hotkeys** | Any hotkey can be the middle button, a side button (X1, X2) or the wheel (tilt, up, down), alone or with Ctrl, Shift and Alt, through one low-level mouse hook in EVE-O's own process, installed only while a mouse button is a hotkey. When Windows refuses the switch (the last input went to a client), EVE-O minimizes and restores the target so it comes to the front | Any hotkey box, e.g. `"XButton1"`, `"Ctrl+WheelUp"` | 8.0.2.68-pre (#360) | Refused switch comes back by minimize and restore (8.0.2.68, #380) |
| **Keep character after log-off** | A client window that logs off keeps its character's cycle place, own hotkey, priority, affinity, preview place, colours and alias until it closes; its preview reads `EVE (Pilot)` | `KeepCharacterAfterLogOff` (default on), General tab | 8.0.2.68-pre (#361) | — |
| **Login screen exclusions** | One Shift+click on a login screen can exclude every login screen and keep it across restarts; with the setting off, a Shift+click excludes only that login screen, for the session | `ExcludeLoginScreensTogether` (default off), Overlay tab | 8.0.2.64-pre (#207) | — |
| **Tell login screens apart by launcher log** | Matches login screens to accounts and characters before login using launcher log start lines and process start times; per-profile character presets; optional ESI name lookup | `TellLoginScreensApartByLauncherLog` (default off), General tab | 8.0.2.70-pre (#393) | — |
| **Notice when all group members excluded** | When a cycle key finds every open client of its group excluded via Shift+click, a tray notice alerts the player; note written to cycle log | Automatic | 8.0.2.72-pre (#400) | Active preview border flashes 3 quick blinks on notices (cycle key nowhere to go, failed profile switch) so alerts are visible during full-screen games (8.0.2.78, review P8-03) |
| **Exclusion marker from start** | Previews excluded by the profile show their cycle group indicator immediately on startup | Automatic | 8.0.2.74-pre (#418) | — |
| **Hotkeys work during modal dialog loops** | Keyboard hotkeys are received by a dedicated message-only window (`HotkeyMessageWindow`), so they continue firing while modal dialogs (color picker, settings, file dialogs, message boxes) run their own message loop | Automatic | 8.0.2.77-pre | — |
| **Skip closed clients** | When an EVE window closes between scans or during a switch, cycle keys skip destroyed window handles and advance to the next live client instead of dropping the key press | Automatic | 8.0.2.76-pre | — |
| **Refused hotkeys retried** | A hotkey that Windows `RegisterHotKey` refuses (held by another program) is retried on state changes and every 2 s until registered; clashes logged to `EVE-O-Preview-hotkeys.csv` | Automatic | 8.0.2.76-pre | — |
| **Hotkeys kept across reload and profile switch** | Unchanged hotkeys are re-bound rather than torn down and re-registered during profile switches or configuration reloads, preventing lost or leaked keystrokes | Automatic | 8.0.2.79-pre | — |

---

## Performance and reliability (what heavy adds to EVE-O 8.0.2.36)

Fixes to behaviour that EVE-O 8.0.2.36 already had (base commit `0c523daaa`).

| Mechanism | Description | 8.0.2.36 behaviour | Arrived | Later fixes |
|---|---|---|---|---|
| **A hung client can't freeze EVE-O** | EVE-O waits at most 1 s for a client to carry out a minimize | The minimize was sent with `SendMessage`, so a Ctrl+click or a switch on a frozen client stopped EVE-O (previews, hotkeys, every other client) for as long as the client was frozen | 8.0.2.52-pre (#62) | Also with the Original animation style and Windows' animation off (8.0.2.62, #254); one Minimize all waits 1 s in all (8.0.2.68, #372, #364) |
| **No growth over long sessions** | Process objects disposed after each scan, a closed preview's DWM thumbnail unregistered, a removed preview's handlers cleared | Process objects from each scan were left undisposed and a closed preview's DWM thumbnail stayed registered | 8.0.2.53-pre (#89) | heavy's own CSV logs moved aside at start above 10 MB (8.0.2.53, #89); an unwritable log folder no longer crashes EVE-O (8.0.2.62, #203) |
| **Profile switch keeps each profile's own settings** | Switching profiles or *Reset to Defaults* loads the profile without writing the window's old values into it | The profile switched to was saved with a mix of both profiles' settings | 8.0.2.48-pre (#38) | The new profile's language always applied, en-US when it has none (8.0.2.59, #156); a client that hasn't moved yet isn't recorded at its old place (8.0.2.68, #381, #364); settings window rebuild deferred while hidden in tray or minimized, theme and localization rebuilds skipped when unchanged (8.0.2.78, review P7-01) |
| **Settings kept across restarts** | A dragged preview size, client positions after any change of front (with *Track client locations* on) and Shift+click exclusions are saved | These were lost on restart | 8.0.2.58-pre (#155) | Login screen exclusions per session unless `ExcludeLoginScreensTogether` is on (8.0.2.64, #207); unticking layout tracking preserves saved layouts in profile (8.0.2.82); per-client preview size applied at creation and for login screens, dragging resizes only that client (8.0.2.82); character forget cleans up client titles across all 17 per-client settings (8.0.2.83) |
| **Previews and clients kept on a monitor** | A saved preview position or client layout that a monitor change left off-screen goes to the nearest monitor's work area, and a zoomed preview stays inside its monitor | Previews and restored clients could land off-screen after a monitor or resolution change, and hover zoom pushed previews past the screen edge | 8.0.2.61-pre (#163) | A preview refresh no longer saves the profile (8.0.2.62, #236); a client spanning monitors isn't shrunk, a new preview with its own size is placed for it, snapping uses each preview's own size (8.0.2.68, #374, #366); client coordinates down to -30,000 accepted so clients far left of primary monitor are not treated as minimized (8.0.2.76); locked preview with frame cannot be moved or resized by frame, and size limits apply to client area (8.0.2.82) |
| **Profile files protected** | A save never overwrites a hand edit not yet applied; a malformed profile at start is moved aside as `.bad` and a locked one is never overwritten; a profile read mid-write is retried; nothing is written when nothing changed; a failed write is retried at the next save | A malformed profile at start wasn't handled, every save rewrote the file and could overwrite a pending hand edit, and a failed write was silently dropped | 8.0.2.60-pre (#152), 8.0.2.62-pre (#203) | No save when nothing changed, failed write rolls back (8.0.2.66, #302); an empty or unwritable profile no longer ends EVE-O or blocks saves, profiles written through a temporary file (8.0.2.68, #373, #362); start-up falls back to AppData when installation folder is unwritable, copying profiles once (8.0.2.81); client record save retried on failure (8.0.2.81); app settings live in %APPDATA%\EVE-O Preview always; AppData fallback copies client record (8.0.2.82); profile import discovers older EVE-O, EveOPlus, EVE-X and MultiPreview files with tolerant reading, report dialog, section switches, and AHK translation (8.0.2.83) |
| **Crash and robustness fixes** | A `None` hotkey or a missing hotkey list no longer stops the other keys registering; an unknown pipe alert type is ignored; a bad or zero core affinity mask means all cores; *Minimize to tray* lets Windows shut down and saves first; a second instance brings the first to the front | A `None` key stopped the rest of its list registering, a missing list, an out-of-range alert type or a bad mask threw, *Minimize to tray* cancelled the close at Windows shutdown, and a second instance didn't show the first | 8.0.2.59-pre (#156), 8.0.2.60-pre (#152), 8.0.2.62-pre (#203) | A malformed pipe line no longer drops the connection (8.0.2.68, #371, #350); hand-edited values, a broken locale file and a second launch (8.0.2.68, #373, #362); a hotkey another program owns is reported while hotkeys are held back (8.0.2.68, #370, #365); crash dump written next to exe without modal message box, alerts dispatched directly on UI thread, LightInject factory overloads (8.0.2.76, the October 2026 review); client transitions restore skips closed window (8.0.2.76); second launch restores running instance without broadcast (8.0.2.82); core affinity uses single handle with start-time verification against PID reuse (8.0.2.82); Windows build ignores WineCompatibilityMode (8.0.2.82) |
| **Settings window changes apply at once** | A new highlight colour reaches the open previews, *Do not display previews* drops the live thumbnail, and a caption bar change redraws the frame | Open previews kept the old highlight colour, a prevented preview's live thumbnail stayed registered underneath, and a caption bar change showed only once the window moved | 8.0.2.60-pre (#154) | The opacity set is the opacity shown, 90% to 99% no longer 100%; aliases show after a profile switch; overlay marks follow a resized preview (8.0.2.68, #375, #367); active-client preview border drawn once per paint (8.0.2.81); preview height box maximum 999999 and opacity floor 20% (8.0.2.82) |
| **The alert pipe keeps working** | A bad or empty line is answered or skipped, alerts are handled on the UI thread so a race with a preview being added or removed doesn't lose them, the listener goes on after an error, a line over 1 MiB ends only its connection | A malformed line dropped the connection, an alert could be lost to a race, and the listener stopped for the session after an error | 8.0.2.68-pre (#371, #363, #350) | Pipe message fields and unknown client CSV names capped at 100 characters; first pipe instance claimed (8.0.2.82) |
| **Fewer full passes on timers** | New DWM thumbnails and overlay repaints forced every 10 s (and on resume, display, DWM composition and session events) instead of every 1.5 s, a client coming up forces only its own preview, and EVE-O looks for the processes by name | Every third refresh (1.5 s) took a new DWM thumbnail for every preview and painted every overlay again, and every refresh listed all processes of the PC | 8.0.2.68-pre (#378, #379, #368) | Fallback thumbnail re-registration interval raised from 10 s to 60 s; forbidden DWM source-rectangle names removed (8.0.2.76); single EnumWindows walk and single process snapshot per 500 ms scan tick (8.0.2.78, review P4-01); UI timers run at Normal priority, eliminating input-pending deferral (8.0.2.78, review P2-03) |
| **Vanish grace for brief window loss** | An EVE window dropping out of a process scan while its process runs keeps character, place, hotkeys and groups for 3 s; preview hides until it returns | The window was removed immediately, losing its kept character and layout | 8.0.2.71-pre (#395, #396) | — |
| **Exclusions log** | Shift+click exclusion toggles, start exclusions, and opened previews left out are recorded in `EVE-O-Preview-exclusions.csv` | No log of exclusions | 8.0.2.73-pre (#416) | — |
| **Refresh-minimized foreground guard** | The refresh-minimized hotkey skips clients that are active in their thread with prewarm off | Clients active in their thread could steal foreground when restored | 8.0.2.69-pre (#391) | — |
| **Debounced priority ledger and async layout** | Client layout moves on discovery and login are posted asynchronously; priority ledger disk saves are debounced by 100 ms to coalesce bursts into a single write | Synchronous layout moves and immediate per-change disk writes | 8.0.2.76-pre | — |
| **Launcher route store writes on worker** | Launcher route store writes offloaded to a background worker thread, flushed at shutdown; window identity tracks first character title per window handle | Synchronous disk writes on UI thread | 8.0.2.76-pre | Launcher-log parsing scans only new text with binary search insertion and capped read (8.0.2.82) |
| **Prewarm steal refusal guard** | A prewarm steal that Windows refuses to hand back is declined and minimized with the bounded minimize message instead of being accepted | Stolen client remained active in front | 8.0.2.76-pre | Superseded switch late restores with refused hand-back are declined or front client restored, with follow held until restore lands (8.0.2.79, unit test evidence) |
| **"Always on top" toggle order** | Toggling "always on top" back on at runtime sets the owner preview topmost before its owned overlay form, ensuring Windows 11 applies `WS_EX_TOPMOST` reliably | Setting owned overlay topmost first prevented owner preview from becoming topmost | 8.0.2.77-pre | — |
| **Login tokens never kept** | The launcher log's command line, with the login token, is skipped while reading and never kept, stored or logged | Tokens were read into parser buffer | 8.0.2.77-pre | — |
| **Cycle log timing and target diagnostics** | EVE-O-Preview-cycle.csv records message queue delay (queued_ms), switch execution duration (switch_ms), and intended target title (target) even on refused switches | Queuing delay showed as 0 ms, switch execution was unmeasured, and refused switches logged the client left in front | 8.0.2.78-pre | — |

---

## 8.0.2.85-pre (Windows only)
*2026-10-27* | Commit: [`61da00bec`](https://github.com/lemonpies/eve-o-preview/commit/61da00bec) (tag: `8.0.2.85-pre`)

Build 8.0.2.85 covers everything on `develop` since 8.0.2.84: the settings window rebuild is finished, with seven pages in one style (General, Characters, Previews, Overlay, Profiles, Setup, About; the Zoom, Active Clients, Hotkeys and Other programs pages are gone, Thumbnail is now Previews and Start is now Setup), a new setup wizard that brings characters in first, new installs keeping their settings in `%APPDATA%\EVE-O Preview`, previews that get their place on top back after Windows Photos or a screenshot overlay, *Minimize all* leaving *Never minimize* clients up, new previews placed beside the others, Ctrl + right-button drag moving every preview, a message on a second start, security pass 4 and more .NET 10 simplifications. Tested on the test PC with test clients (no EVE): the lab release check r175, a full regression of this build (208 sessions), is clean, with only the three known failed checks of earlier releases.

> **Windows only release:** As 8.0.2.84, this release requires the **.NET 10 Desktop Runtime (x64)** on Windows 10 or 11. You can install it via `winget install Microsoft.DotNet.DesktopRuntime.10` or download the installer from the [.NET 10 download page](https://dotnet.microsoft.com/download/dotnet/10.0) (select "Desktop Runtime x64"). Linux (Wine / Lutris) users should stay on **8.0.2.82** for now; the .NET 10 Linux build is still being tested under Wine.

### What users notice first
- **Settings GUI:** **Settings window rebuild (finished)**: every page now has the new look: cards, drawn page icons, segmented choices and a sky blue accent, with a muted intro line on each page (tasks 267, 326). This ends the mixed styles of 8.0.2.84. The pages, in order:
  - **General** (per profile; tasks 300, 375, 399): cards *Switching* (now with *Lock preview positions*, moved from Previews), *Performance*, *EVE windows* and *Global hotkeys*. *Global hotkeys* holds the six global hotkey settings of the old Hotkeys page, with a *Keys…* editor for keys beyond the first (task 278). With advanced options shown there is also *Compatibility and timing*. The caption bar choices read *Windows default*, *Show caption bar* and *Hide caption bar* (8.0.2.84 listed the raw names DoNothing, ForceCaptionBar and ForceNoCaptionBar; task 375), the animation choices *Original animation*, *No animation (all windows)* and *No animation (EVE clients only)* (8.0.2.84: OriginalAnimation, NoAnimationGlobal, NoAnimationEve; tasks 357, 385), and the two hotkey-off options read as worded in the UI (task 375). The stored values are unchanged.
  - **Characters** (tasks 276, 298, 361, 378, 395, 403): one grid row for every character and for every other program's window, with the columns *Show name*, *Label*, *Hotkey*, *Hide preview*, *Never minimize* and one per cycle group, and an *Other…* button per row. *Other…* opens a small window with the row's preview mode, colours, preview size, zoom anchor, cores and saved places, and, for another program's window, its entry's settings (tasks 404, 405). The toolbar has *+ Add…* (*Character…*, *Application…*), *Move up* / *Move down* (`CharacterOrder`, per profile), *Cycle groups…*, *Cores…*, *Login screens…* and *Import characters…*.
  - **Previews** (tasks 251, 385, 396, 397): cards *Display* (now with *Show frames*), *Snap to grid*, *Zoom on hover* (the old Zoom page), *Previews and layouts* and *Edge snapping*. Width and height are typed (no spin buttons), with a *Lock aspect ratio* button (`LockThumbnailSizeRatio`, per profile) and a *Scale* slider.
  - **Overlay** (tasks 257, 361, 385): *Name and label* (*Show character names*, *Name position:*, *Label position:*) and *Highlight*, plus *System label* and *Alerts and markers* with advanced options shown.
  - **Profiles** (tasks 268, 324, 386): *New* makes a clean profile from the defaults and *Duplicate* (new) copies the active one; both become active at once. *Rename* renames the selected profile with its file and profile hotkey. *Files and logs* shows the profile and app settings folders and has *Open folder* and *Open log folder*.
  - **Setup** (tasks 401, 402): a page of launchers: *Setup wizard…*, *Bring characters in…*, *Import characters…*, *Import configuration…* and *Preferences and look…* (a small window with Language, Theme and *Minimize to system tray*), plus *Hide advanced options*.
  - **About**.
  - **Where 8.0.2.84's Start page went**: switching, priority, caption bar and animation to General; its preview settings to the *Previews and layouts* card of Previews; Language, Theme and tray to Setup > *Preferences and look…*; core affinity to Characters > *Cores…*; *Clients keep their character after logging off*, *Tell login screens apart*, the login screens' characters and *Look up character names from CCP's public API* to Characters > *Login screens…*.
  - **Settings that were profile-file only in 8.0.2.84 now have controls** (8.0.2.84's README File-Only table against the registered controls at cd7edf41b): on General, `PriorityBoostEnabled`, `CycleKeepStackOrder`, and with advanced options `PriorityBoostNextInCycle`, `EveOPriorityHigh`, `ThumbnailRefreshPeriod`, `ThumbnailResizeTimeoutPeriod` and `WineCompatibilityMode`; on Previews, `EnableThumbnailSnap` (*Edge snapping*, advanced); on Overlay, with advanced options, `ActiveClientHighlightThickness`, the `SystemNameLabel*` keys, `AlertThickness`, `AlertSeconds`, `AlertColors` and the `Agression*` keys; on Characters, `PriorityClients` (the *Never minimize* column); in the *Login screens…* window, `HideLoginClientThumbnail` and `LoginThumbnailLocation` (advanced). `ThumbnailMinimumSize` and `ThumbnailMaximumSize` stay JSON-only, and `HideThumbnailsDelay` is fixed (see Previews below).
  - **Across the window**: the page list is an icon strip that slides out on hover or keyboard focus, and *Keep menu open* pins it (tasks 299, 358). The top bar shows the profiles' icons instead of a drop-down (task 382) and has a search for any setting (tasks 270, 273, 321). A right click on any setting offers *Reset to default (…)* (task 327). Advanced options are shown by default on a new install, with *Hide advanced options* on General, Setup and the wizard's Done screen; an app-settings file saved by 8.0.2.84 holds them off (it always wrote the key, `false` unless the switch was on), so updated installs keep them hidden until unticked (tasks 357, 390). The window opens on General at every start (task 400). Texts fit in all 12 languages at 100 % and 150 % (tasks 304, 371; the cut Profiles hotkey hint of 8.0.2.84, the second known issue, is now a short hint with the full text as tooltip). Push buttons are 26 px high at 100 % (task 390). Deleting a profile, removing a cycle group and removing another program's entry ask Yes/No, naming the item (task 352). Hotkey boxes no longer trap Tab, Enter or Esc (task 373). Typed numbers are kept on close, minimize and profile switch (task 316), and a held spin arrow or a dragged opacity bar saves once after 300 ms (task 325).
- **Characters:** *Show name* (on by default) and an optional *Label* replace the alias; an existing alias becomes a label with the name hidden, so previews look as before (task 361). Cycle group positions are kept as typed (1 to 999, gaps allowed; the cycle keys skip empty places; task 377). Cycle groups are managed from the Characters page: a *Cycle groups…* window and a right-click menu on a group's column header (task 395). When a profile has characters but no cycle group, the Characters page offers once to make one of all of them, in list order (`CycleGroupSetupOffered`, per profile; task 395). A client hotkey that a hotkey list or another client already holds is refused, naming the holder (tasks 284, 354). A new profile has no cycle group and no example characters, and imports drop empty cycle groups (tasks 323, 381).
- **Window Management & Switching:** ***Minimize all* leaves *Never minimize* clients up** (`PriorityClients`), as the other minimize paths do; 8.0.2.84 minimized them too (task 292). Prewarm keeps the next client down when Windows hands the focus to the client left up (task 294; lab r141 found it in the first build of 292, r143 clean).
- **Previews:**
  - **Previews keep their place on top** (with *Previews always on top* on): after Windows Photos or a screenshot overlay closed, the first switch could bury every preview until EVE-O restarted. EVE-O now reads its own preview and overlay windows at each refresh and switch, and re-applies `HWND_TOPMOST` without activation (task 306). Each state that differs is logged to the new `EVE-O-Preview-previews.csv`. The covered check walks up from each preview, so there is no needless `SetWindowPos` at switches (task 328, lab r148/r149).
  - **New previews placed next to the others**: a preview with no saved place goes to the first free spot beside the placed previews (to the right in their row, then the next row), on the monitor with the most previews and on the grid when snap is on. It is saved as a drag saves it. A full monitor keeps the old spot, unsaved. Login screens are unchanged (task 409).
  - **Ctrl + right-button drag moves every preview** of the layout by the same offset, shown or hidden. The dragged preview's grid snap sets the offset, each place is saved as a drag saves it, and a preview that would end on no monitor goes inside the nearest one. *Lock preview positions* blocks it (task 410).
  - **Hide delay fixed**: *Hide previews when EVE client is not active* hides after a fixed 2 refresh periods (about 1 s at the default 500 ms). `HideThumbnailsDelay` is no longer honoured: every load sets it to 2 and it is written as 2. The default was 2 already; a profile with another value now waits 2 periods, so one with 0 (hide at once) waits too, and so does the *Hide all previews (toggle)* hotkey, which then hides at the next refresh tick (a press counts as one tick, as before). The size limits `ThumbnailMinimumSize` and `ThumbnailMaximumSize` (192 x 108 and 960 x 540 by default) stay JSON-only, as in 8.0.2.84, and *Reset to default* on the edge snapping box now restores them (task 397).
- **Setup and profiles:** **Setup wizard and where settings are kept** (tasks 293, 362, 387, 392, 395, 402):
  - The wizard opens once on the first run. Its first screen has language and theme, then three ways to bring characters in: *Find my characters on this PC*, *Bring in my settings from another program* or *Set up characters by hand* (a live list of open clients and typed names). Then come *Switching*, *Cycle keys* (a group only when keys are set) and *Previews*, and *Finish* on the last screen lands once on the Characters page; skipping lands on General.
  - The cycle group the wizard makes starts with the keys EVE-O comes with (F14 and Control+F14 forward, F13 and Control+F13 back), so a key box left empty keeps them, as the Cycle keys screen's note says; a direction whose key something else holds gets none, and the wizard says what holds it. Groups made on the Characters page or in the Cycle groups window start without keys (task 413).
  - *Bring in my settings* lists the settings files found on this PC and opens the import preview over the wizard. The imported profile becomes the active one, and the next screens show its values. *Bring characters in…* on the Setup page runs only the character part later.
  - **A new install keeps its profiles in `%APPDATA%\EVE-O Preview`**, and uses the profiles already there without opening the wizard (copies in different folders share them). An install with profiles (or an old `EVE-O-Preview.json`) next to the exe stays where it is. An empty `EVE-O-Preview.portable` file next to the exe makes a new install portable, and so does *Keep my settings next to EVE-O (portable)* on the wizard's Done screen (offered for the AppData default, not for `--userappdata` or the unwritable-folder fallback; it copies the profiles next to the exe and switches to them at once; task 362 step 2). Every saved profile and the app settings carry an `AppVersion` stamp. A configuration of an older version is never taken over by itself: an old `EVE-O-Preview.json` next to the exe is no longer copied into `Default.json`, and the wizard names it so it can be brought in on purpose. Prepared for 9.x: a found configuration stamped 9.x or newer will get *Use these settings*, *Keep them, set up anew* or *Delete them* (to the Recycle Bin, after a confirmation; task 387). Files saved by 8.0.2.85 are stamped 8.0.2.85 and count as older, so they are only named, never taken over, and this release never shows that screen. A notice at launch says when the portable `Profiles` folder is gone and AppData profiles are used (task 388).
  - **Character import** (tasks 280, 322): *Import characters…* lists the characters EVE knows on this PC from the file names `core_char_<id>.dat` only, after *Scan EVE settings folder*. When names are missing and the name lookup is off, a one-click bar turns on *Look up character names from CCP's public API* (only character ids are sent).
- **Startup:** **A second start says "EVE-O Preview is already running"**, with the running copy's version and folder, and offers *Show it* or *Close*. An older running copy gives the message without a version. `--show` brings the running copy up without a word, as a second start did before (task 408).
- **Retired:** the per-character "always CPU boost" list `PriorityBoostAlwaysCpu` (a profile-file key; old profiles load and drop it on the next save; the front and next-in-cycle boosts are unchanged; task 290).
- **Look:** a new, sharper logo for all nine icons, on a transparent background (task 291).

### Under the hood
- **Security hardening (Security Pass 4)**: no critical, high or medium finding. The seven low findings are fixed (task 374):
  - Labels capped: a per-character label at 64 characters, another program's window title as a preview name at 100, surrogate pairs kept whole.
  - Every profile-folder file is read through one size-capped helper (16 MB; a too-big file is unreadable and never overwritten unread). A too-big hot-reload edit gets the reload-rejected notice and holds saves.
  - The first-start scans skip symbolic links. The EVE-APM folder import reads at most 100 `.ini` files of up to 16 MB.
  - The character-folder scan runs off the UI thread with limits (200 server folders, 500 settings folders, 10,000 file names).
  - Locale texts are formatted through `LocalizationExtensions.Format` (a source-scan test holds it), and window titles in logs are cut.
- **Settings window cost** (lab r139, r145, r148, r155; measured on development builds during the rebuild, no release had the slow versions): pages are built on their first show, the Characters page too (tasks 285, 318). The Advanced switch lays out only the page in front (task 310). There are no recursive layout handlers (task 329). A page's first build takes one pass (task 345). In-process figures: Advanced toggle 60-380 ms down to 2-110 ms, a number edit 30-120 ms down to about 0 (task 310), and the first build of all pages (nine at the time) 812 ms down to 460 ms (task 345).
- **Settings window robustness**:
  - Popups and prompts open right after the click, and closing the settings window closes an open one (tasks 335, 343, lab r153/r155).
  - Nothing is written to the wrong profile across a profile switch or reload (task 317).
  - The *Other…* window is modeless: another character's *Other…* replaces it (task 376).
  - Profile keys are written in the window's page order (task 302), and a completeness test checks that every saved key is registered (task 301).
- **Start-up crash caught before release**: the container no longer fills properties (`EnablePropertyInjection` off). Development builds from the setup wizard's merge (task 293) to this fix crashed when the settings window was shown (lab r144); no release had it. A smoke test builds the window through the production container (task 315).
- **Code simplifications (.NET 9/10)**, with zero behaviour change: frozen lookup tables, span params and collection expressions (task 260); `System.Threading.Lock` and the C# 14 `field` keyword outside the switching core (task 261); `CountBy` in the L1 Gate and the lab compare (task 262).
- **Hygiene review 2**: every catch in the touched files says what it protects (task 384); test hygiene (task 383); search keywords in English only, with the 91 copies in the other 11 languages removed (task 391).
- **Translations**: 610 machine translations of texts that were still English (task 301). German uses the formal register throughout (tasks 385, 391), and "thumbnail" is gone from visible texts (task 385).
- **Diagnostics**: a new log, `EVE-O-Preview-previews.csv` (`time,event,client,lost,preview_topmost,overlay_topmost,shown,cloaked,client_above,client_topmost,repair`), for the previews-on-top repairs; the Profiles page lists eleven logs (task 306).
- **Tests**:
  - The settings window's UI tests run on a desktop in a window station of their own, so a run can't freeze or show anything on the user's desktop (tasks 279, 407). There is no UI Automation in the unit tests (task 347), and no leaks to the desktop (task 348).
  - The L1 Gate and the YAML scenario tests run their seeds in parallel with identical outcomes (tasks 253, 259). The L1 simulator models profile hitches (task 207), and its oracle's steal-key excuse is narrowed (task 256).
  - Several flaky tests were made deterministic (tasks 272, 274, 363, 364, 370). The settings-window tests hold up under load
    (task 331), and parallel test runs no longer slow down (task 394).
- **Linux build (not published in this release)**: portable by default, and an `EVE-O-Preview.appdata` file next to the exe opts into AppData profiles (task 388).

### Testing and validation
- **Lab release check r175** (full regression of `heavy` cd7edf41b, with test clients standing in for EVE; the release commit adds only task 413, the wizard's cycle keys, which no lab scenario runs and whose own tests pass, SettingsWindow 858 and L1 832, and documentation): 30 steps, 208 sessions, 1 h 54 min; 0 aborted, disturbed or not run; EVE-O started in all 208 sessions with no crash; 2,453 checks ok and 17 failed, all known (preview-topmost-toggle 1, w1-late-click-activation 7, w1b-click-after-key-busy 9, as in r174); every family's tally as in r174, harness4/groups case 7 on target in all four runs (r174: one late foreground); login-exclusion-on check 12 and setups/stack-maximized-min-orig `shown` ok after the suite fixes; settings-ui shows seven pages and every second start ends at once (`--show`). Timing: no verdicts (the baselines date from 8.0.2.80/82).
- **Full regression r174** (heavy d95041e04, the build before tasks 405, 408, 409 and 410; 29 families, 205 sessions, 0 aborted, EVE-O started in all 205): every tally as in the family's last run except one WRONG in harness4/groups (login1 came to the front 642 ms after the key, against about 500 ms in the other runs; a one-off in the lab's reading). 19 failed checks in 5 sessions: 3 known (previews/preview-topmost-toggle, also in the 8.0.2.82 baseline, and the windows-rules w1 and w1b triage checks), and 2 new, on the suite's side in the lab's reading: login-exclusion-on check 12 doesn't know the new profile keys `LockThumbnailSizeRatio` and `CycleGroupSetupOffered`, and the last case of setups/stack-maximized-min-orig was written before task 292, so its lap after *Minimize all* doesn't expect the *Never minimize* client to stay up (setups last ran in r132). No timing verdicts: the baselines are from 8.0.2.80 and 8.0.2.82, before the settings window rebuild and .NET 10.
- **Lab checks during this cycle**:
  - **Minimize all and Never minimize (r141 to r143)**: r141 found prewarm restoring the next client after *Minimize all* in the first build of task 292, r142 a regression of the first fix, and r143 ran clean.
  - **Settings window (r144, r145, r148, r153, r155)**: the start-up crash (r144), the UI thread stalls (r145, r148, r155), and popups that held the lab's UI Automation call (r145, r153, r155; EVE-O itself did not hang, popups now open after the click) were found and fixed (see Under the hood).
  - **Previews on top (r148, r149)**: the covered check's false positive was found and fixed (task 328).
  - **Cycle group positions and the Other… window (r166, r167)**: the four cycle-gaps scenarios equal the scenarios they copy in all 19 cases, prewarm-press-on passes, and settings-ui-other-switch (twice) and settings-ui-pages pass every step. r166 judged the new settings-ui-other-switch's memory and CPU checks (8c, 8d) by the default limits and failed them; r167 used the scenario's own limits and passed both, twice.
  - **Settings window scenarios (r171 to r173)**: after tasks 385 to 387 (r171), 390, 392, 395 and 396 (r172), and 397 and 399 to 404 (r173), every settings-ui scenario passed every step; r173 added settings-ui-preferences (both cases) and saw preview-hide hide after the fixed delay.
- **Open finding of the desktop simulation (seed 187)**: while task 409 was built, the L1 Gate's seed 187 (keep-character-off pass) once ended with a client taking the foreground at a busy client's late minimize (invariant I6), when the placement's save was posted as one more work item on the UI thread. With the save written at once, as merged, the seed passes. The race is in the switching, which task 409 doesn't touch; it has no task of its own yet.

### Known issues
- **Tooltip defaults in English:** in the 11 languages other than English, the "Default: …" at the end of many tooltips is still English (119 tooltips in German).

---

## 8.0.2.84-pre (Windows only)
*2026-10-18* | Commit: [`d2f7b8f74`](https://github.com/lemonpies/eve-o-preview/commit/d2f7b8f74) (tag: `8.0.2.84-pre`)

Build 8.0.2.84 covers everything on `develop` since 8.0.2.83: *Minimize all* now reliably minimizes busy clients, the settings window rebuild begins with a borderless shell, page navigation, and a new Start page, profile import preserves EVE client process monitoring and hardens against malformed data, security pass 3 fixes, and code simplifications enabled by .NET 10. Tested on the test PC with test clients (no EVE): lab release checks r134, r136, and r138, every switching family twice against 8.0.2.82, and hang/crash and busy Ctrl+click checks all pass.

> **Windows only release:** As 8.0.2.83, this release requires the **.NET 10 Desktop Runtime (x64)** on Windows 10 or 11. You can install it via `winget install Microsoft.DotNet.DesktopRuntime.10` or download the installer from the [.NET 10 download page](https://dotnet.microsoft.com/download/dotnet/10.0) (select "Desktop Runtime x64"). Linux (Wine / Lutris) users should stay on **8.0.2.82** for now; the .NET 10 Linux build is still being tested under Wine.

### What users notice first
- **Window Management & Switching:** ***Minimize all* minimizes a busy client**: when a client is busy (loading, stalled) as you press *Minimize all*, it could previously stay up or come back up a moment later. Three fixes resolve this:
  - EVE-O no longer brings a client back up that Windows put in front while EVE-O was still minimizing it (`FollowForeground` and `FollowForegroundAtKey` skip a client with a pending minimize unless user input occurred since that minimize was requested; task 236, lab r135/r136, L1 seeds 187/229).
  - When EVE-O can't wait for a busy client any longer (`MinimizeWaiting` times out after `WindowManager.SendMinimize`), the minimize is now queued asynchronously (`MinimizeWindowAsync` / `ShowWindowAsync(SW_MINIMIZE)`) so the client minimizes as soon as it wakes instead of Windows dropping the timed-out message (task 246, lab r132, r135, r136, r138).
  - A client hotkey to a minimized, busy client followed quickly by *Minimize all* now leaves that client minimized: posts `SW_MINIMIZE` behind the pending restore and clears the pending switch hold (the known issue of 8.0.2.83; task 217).
- **Settings GUI:** **Settings window rebuild (Part 1)**:
  - **Borderless window shell**: a custom window without the standard Windows title bar (`MainForm.Chrome.cs`), with EVE-O's icon and title at top left, and Minimize and Close buttons at top right (no maximize button; double-clicking the background does nothing). The window can be dragged by any empty background (`HTCAPTION`) and resized from its invisible 6-logical-px outer edges and corners. Supports `Alt+Space` window menu (`Move`, `Size`, `Minimize`, `Close`), `Alt+F4` close, and explicitly requests Windows 11 rounded corners (`DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND`, with `DWMWA_BORDER_COLOR = DWMWA_COLOR_NONE` suppressing the 1-px border; tasks 244, 249).
  - **Navigation & theme**: sizable window (minimum size 660x420, default 720x480) with a page list on the left instead of tabs, scaling properly at 125–150% display scaling. Native dark mode (`Application.SetColorMode`) with app-wide `Theme` (Dark default, Light, FollowWindows) in `AppSettings`, retiring per-profile `DarkMode`. Top bar active profile picker, and footer with save timestamp and "Saving paused" warning (task 219).
  - **New Start page**: `GeneralTabPage` is replaced with a code-built Start page in layout panels with balanced columns, fitting without scrollbars at minimum size (660x420). Presents everyday settings in groups, moves the Language dropdown to the Start top bar (retiring `LanguageTabPage`), and introduces an app-wide "Show advanced options" switch (`AppSettings.ShowAdvancedOptions`, default `false`, with a difference counter for non-default advanced options; task 247).
  - **Profiles page update**: the profile icon and 16-px preview are moved to the Profiles page. (Other pages retain their previous layout and will move into the new style over upcoming releases; everything works as before, with only the look mixed for now).
- **Profiles:** **Profile import fixes and robustness**:
  - **Preserves EVE client monitoring**: importing foreign profiles (EveOPlus with `PreviewApplications`, EVE-APM with `processNames`, or hand-edited heavy/EVE-O profiles) keeps EVE's client process name (`exefile`) first in `ExecutablesToPreview`, preventing imported profiles from dropping EVE client discovery and previews (the known issue of 8.0.2.83; task 225).
  - **Tolerant parsing & validation**: malformed values in EVE-X files are safely dropped into the report as "unparseable"; out-of-range per-client sizes and thumbnail dimensions in EVE-X and EVE-APM are clamped during report generation (reported as "clamped" in Changed); EVE-APM placeholders and unconvertible cycle-group hotkeys are reported in Dropped; renamed APM keys are reported as Changed; literal `+` key parsed in AHK hotkeys; `ConfigurationStorage.ImportProfile` preserves `DefaultProfileName`; invalid file paths and files > 16 MB are refused gracefully without unhandled exceptions (task 226).
  - **Regex timeout handling**: Qt value regex timeouts in `TryParsePoint`, `TryParseSize`, and `TryParseRect` are treated as unreadable lines instead of throwing unhandled `RegexMatchTimeoutException` (task 248).

### Under the hood
- **Security hardening (Security Pass 3)**: following review 230 (task 232):
  - `CharacterNameLookup` failure backoff preserved during import pacing via a separate `_backoffUntil` deadline.
  - `ConfigurationStorage.Discovery` catches `UnauthorizedAccessException` on `Default.json` copy.
  - `QtIniReader` caps unreadable lines at 100 with omitted count and adds 250 ms `matchTimeout` to regexes.
  - `ProfileImportReader` validates process names in `ExecutablesToPreview` (no path separators or control characters, max length 64) and reports dropped names.
  - `SettingsSearch` caps query length at 64 characters to guard against pathological UI thread scans.
- **Code simplifications (.NET 9/10)**: cleanups enabled by .NET 9/10 with zero behaviour change (task 229):
  - Vectorized `SearchValues<char>` for `ClientRecord` (invalid title characters), `LauncherLogLayout` (Base64 characters), and `ProfileNames` (invalid file name characters).
  - `ArgumentNullException.ThrowIfNull` in `AtomicFile` and `CharacterImportService`.
  - `Enumerable.Chunk` in `CharacterNameLookup.Batches`.
- **Profile import refactoring**: shared `ProfileImportHelpers` extracts duplicate `TryParseColor`, section-filtering config factory lambda, client title normalization, and per-client thumbnail size clamping; `ProfileImportReader.EveApm.cs` split by extracting VK hotkey, font, and anchor parsers into `ProfileImportReader.EveApm.Hotkeys.cs` partial class (749 lines, down from 956); five dialect golden characterization tests added covering all import formats (task 231).
- **Settings GUI controls & search backend**:
  - Controls kit 1: `ColorSwatch`, `AnchorPicker`, and `FontButton` controls in `View/Controls/` (AutoScaleMode and DPI friendly, keyboard accessible, screen reader names set, test seams for modal dialogs; task 221).
  - Controls kit 2: `CoreMaskPicker` (per-core checkboxes, "All cores", 0/1 mask round-trip) and `HotkeyListEditor` (hotkey list, `HotkeyInputControl`, Add/Replace/Remove, inline refusal reasons, hint text), with `HotkeyListEdit.Add/Remove/Replace` (task 222).
  - Settings search ranking: `SettingsSearch` and `SettingsSearchEntry` scorer and ranking (pure logic with no WinForms/System.Drawing, invariant culture case- and accent-insensitive, zero heap allocation per keystroke except result list, top 12 results, comma-separated synonyms parser; task 220).
  - Test harness & localization: `SettingsWindow.Tests` UI test harness with 11 tests, screenshot generator, and per-page memory reporting; `LocalizationExtensions` maintains at most two languages in memory (`en-US` and active language), re-reading on change (tasks 219, 247).
- **Desktop simulation realism**:
  - `SimDesktop.SendMessageTimeout` drops timed-out `SC_MINIMIZE` sends to match Windows behavior (task 246).
  - L1 simulator realism and regression tests expanded for hitched restores followed by *Minimize all* and promotion during freeze (tasks 217, 236, 246).

### Testing and validation
- **Lab runs with test clients** (standing in for EVE):
  - **Minimize all fixes (r134, r136, r138)**: in r138 the busy client ended minimized in every frozen run (compared to remaining up in r135/r136).
  - **Switching families twice against 8.0.2.82 (r136)**: no check that passed on 8.0.2.82 fails, apart from one timing reading also seen on 8.0.2.83.
  - **Hang and crash family and busy Ctrl+click case (r138)**: all pass.
- **Performance & resource impact**: on a clean PC, .NET 10 costs about +0.26 s of CPU per EVE-O start and no extra memory against 8.0.2.82 (measured in r136; the larger numbers reported for 8.0.2.83 were measured while another process loaded the PC).

### Known issues
- **Settings window mixed styles:** the settings window's pages are in two styles while the rebuild goes on (see above).
- **Profiles page hotkey hint:** on the Profiles page, the profile hotkey box's hint text is cut off.

---

## 8.0.2.83-pre (Windows only)
*2026-10-17* | Commit: [`09cf7cc58`](https://github.com/lemonpies/eve-o-preview/commit/09cf7cc58) (tag: `8.0.2.83-pre`)

Build 8.0.2.83 is the first release built on **.NET 10** (`net10.0-windows8.0`). It introduces a comprehensive multi-dialect profile import system, backend foundations for the upcoming Characters settings page and character import, centralized configuration limits, and L1 simulator fidelity improvements. Tested on the test PC with test clients (no EVE): lab release check r132 on the release build, every family twice against 8.0.2.82 (376 sessions), zero regressions.

> **Windows only release:** This release requires the **.NET 10 Desktop Runtime (x64)**. You can install it via `winget install Microsoft.DotNet.DesktopRuntime.10` or download the installer from the [.NET 10 download page](https://dotnet.microsoft.com/download/dotnet/10.0) (select "Desktop Runtime x64"). Linux (Wine / Lutris) users should stay on **8.0.2.82** for now until the .NET 10 Linux build has been validated under Wine.

### What users notice first
- **Framework:** **Move to .NET 10**: EVE-O Preview and its unit tests now target .NET 10 LTS (`net10.0-windows8.0`), with the SDK pinned to 10.0.100.
- **Profiles:** **Multi-dialect profile import and migration**:
  - The *Import* button on the Profiles tab now opens an auto-discovery menu listing importable profiles found on the system, with an "Other file..." option to browse manually.
  - Automatically discovers standard `EVE-O-Preview.json` files as well as legacy `EVE-O Preview.json` files (with space, used by upstream releases 2.0 to 5.2 and Proopai builds up to 8.0.1.x) in executable and configuration directories.
  - An interactive import preview dialog displays categorized properties across Kept, Changed, and Dropped tabs with section toggles, clamping out-of-range values, mapping renamed keys, and dropping retired settings. Source files are never modified; imports are cleanly written as new profiles.
- **Profiles:** **EveOPlus profile support**:
  - Automatically discovers and converts EveOPlus (versions 6.1 to 10.x) profiles from `%LOCALAPPDATA%\Eve-O Preview\Profiles\`.
  - Converts EveOPlus cycle groups, maps single-member client hotkey groups (`ClientHk - X`) to client hotkeys, maps application lists, and converts overlay fonts and colors. Docking region keys and unsupported settings are safely ignored.
- **Profiles:** **EVE-X-Preview and EVE MultiPreview salvage importer**:
  - Detects and converts `EVE-X-Preview.json` and `EVE MultiPreview.json` multi-profile files.
  - Includes a profile checklist to select which profiles to import, converting layouts (with DPI notes), per-client sizes, highlight colors, and cycle groups.
  - Full AutoHotkey hotkey translator converts AHK modifier syntax (`^`, `+`, `!`, `&`, etc.) and key aliases into standard EVE-O hotkeys, dropping invalid mouse button hotkeys.
  - Forbidden crop settings (`Crops`, `CropEnabled`) are dropped unread, ensuring preview compliance (whole clients only).

### Under the hood
- **Characters & Settings:** **Character management backend and "Forget"**: groundwork for the settings window's Characters page and the character import; no visible change yet.
  - Unified per-client settings backend tracking all 17 per-client configuration keys.
  - Support for forgetting retired character entries (`ForgetClient`, `ForgetExamples`), removing them from all 17 per-client settings and cleaning up empty preview layouts while leaving open clients untouched.
  - Safe character ID discovery from client settings file names (`core_char_<id>.dat` in `%LOCALAPPDATA%\CCP\EVE\`) without ever opening, reading, or modifying files, laying the foundation for character importing with opt-in ESI name resolution.
- **Configuration:** **Centralized limits and validation**:
  - Centralized `ThumbnailLimits` constants for opacity (20–100%), zoom factors, snap grid dimensions, highlight thicknesses, and font styling, ensuring identical boundary validation across settings, profile loading, and imports.

### L1 simulator and testing improvements (no runtime behaviour change)
- **Simulator realism:** stalls a restored client's first frame after activation to match lab r126 timing measurements, models mouse hotkey hook processing via `MouseHotkeyHook.HookProc`, and expands oracle assertions for steal guards and fallback branches.
- **Build & CI hygiene:** suppressed `WFO1000` with design rationale; applied `UseNls` on Linux to avoid unimplemented Wine ICU functions; updated CI workflows to .NET 10.

### Testing and validation
- **Lab release check r132** (2026-10-17 on Windows 11 with test clients, no EVE):
  - Full double pass (every family x2) against 8.0.2.82 baselines across 376 sessions: no check that passed on 8.0.2.82 fails, no switch to a wrong client, all restores confirmed.
  - .NET 10 performance impact: startup initialization uses ~0.5 s of additional CPU time during initial JIT/tiering, and private memory usage increased by only a few MB, running flat during cycling.

### Known issues
- **Minimize all during switch to busy client:** triggering *Minimize all* while a switch to a minimized busy client is actively waiting on its restore can race with the pending restore (scheduled for fix in task 217 for the next release).

---

## 8.0.2.82-pre
*2026-10-17* | Commit: [`be2a042d2`](https://github.com/lemonpies/eve-o-preview/commit/be2a042d2) (tag: `8.0.2.82-pre`)

Build 8.0.2.82 covers every change on `develop` since 8.0.2.81: simplified prewarm and mouse-release mechanics, persistent application settings in AppData, full translations across all 12 supported languages, preview locking and per-client layout fixes, security pass 2 enhancements, and further code simplifications. Tested on the test PC with test clients (no EVE): lab release checks r128, r129 and r130 on the release build, every family against 8.0.2.81, no check that passed on 8.0.2.81 fails.

### What users notice first
- **Performance & Switching:** **Prewarm simplified to on/off**: prewarm (`UnminimizeNextInCycle`) is now strictly on or off. The *Clients to prepare ahead* UI control and its translations have been removed; prewarm depth is fixed to 1 client ahead, and post-miss settle time is constant at 100 ms. Previous settings (`UnminimizeNextInCycleDepth`, `UnminimizeNextInCycleSettleMs` / `PrewarmSettleMs`) are safely ignored on profile load and omitted on save.
- **Performance & Switching:** **Mouse-release wait always active**: the cycle key wait for mouse button release is now permanently on with fixed timings (20 ms settle, 60 ms maximum wait). The three settings `CycleWaitForMouseRelease`, `CycleMouseReleaseSettleMs`, and `CycleMouseReleaseMaxWaitMs` have been retired and are ignored when loading older profiles.
- **Reliability:** **App-wide settings stored in AppData**: application settings (`EVE-O-Preview.app-settings`, holding the app-wide switches *Tell login screens apart by the launcher log* and *Look up character names*, plus what the launcher route learned: accounts, character ids and names) now always reside in `%APPDATA%\EVE-O Preview\`, automatically migrated once from the install directory (copied if read-only) without overwriting existing files; profiles stay where they were. The AppData fallback also brings the client record (`EVE-O-Preview.client-record`).
- **Localization:** **Complete translations in all 11 non-English languages**: all 11 supported non-English locales (de-DE, es-ES, fr-FR, ru-RU, pl-PL, nl-NL, nb-NO, zh-CN, etc.) now provide 100% key coverage for every en-US string (approximately 155 keys added per language), verified with back-translation checks and native-speaker corrections. 10 missing user-facing keys were also added to `en-US`.
- **Localization:** **Keep place label clarified**: the *Keep place* option label and documentation now accurately describe its behaviour: cycling resumes after the group's client last in front (active client), rather than the last client in the configured list.
- **Display & Layouts:** **Per-client preview sizes applied consistently**: per-client preview sizes now properly apply when previews are created and apply to "EVE" login screens; dragging a preview that has its own size entry modifies and saves only that client's entry in the profile.
- **Display & Layouts:** **Saved layouts preserved when tracking disabled**: unticking *Track client locations* (`EnableClientLayoutTracking`) or *Unique layout per client* (`EnablePerClientThumbnailLayouts`) preserves existing saved layouts in the profile rather than wiping them on save.
- **Display & Layouts:** **Locked previews respect window frames**: when preview window frames are enabled, a locked preview cannot be resized or dragged by its frame (it snaps back to its configured coordinates without saving changes to the profile), and minimum/maximum size limits apply strictly to the preview's client area.
- **Settings:** **Numeric inputs and bounds cleaned up**: the preview height numeric box maximum now reaches 999999 (matching width), and the opacity setter floor is clamped to 20% (matching the slider minimum).

### Security and robustness (Security Pass 2)
Following the second security review (`reviews/security-pass2.md`):
- **Single-instance notification targeted without broadcast**: restoring an already running instance sends the wakeup message directly to other EVE-O processes matching the executable name or main window title and class, never broadcasting to top-level desktop windows or `exefile.exe`.
- **Core affinity PID reuse prevention**: affinity is applied through a single handle opened with `PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION`, verifying process start time via `GetProcessTimes` against the client's recorded start time before applying affinity masks.
- **Windows build enforces DWM thumbnails**: the screenshot-based preview mode (`WineCompatibilityMode`) is strictly ignored on Windows builds, ensuring Windows always uses hardware-accelerated DWM thumbnails (`DwmRegisterThumbnail`).
- **Named pipe input limits**: incoming pipe message fields (`Client`, `SystemName`, `AlertText`) and unknown client names in CSV logs are capped at 100 characters, and the pipe server instance is claimed with `PipeOptions.FirstPipeInstance`.
- **Launcher log parse efficiency**: launcher log parsing scans only newly appended bytes, inserts launch events in sorted order via binary search, and caps live buffer reads to prevent excessive CPU or memory utilization.
- **Linux process security**: on Linux, `wmctrl` switches clients by exact window title match (`-F`) with a 1-second timeout, and `xdg-open` launches via absolute path.

### Code simplification (no behaviour change)
Building upon the simplification review (`reviews/simplification.md`):
- **Client lookup (S-01):** `GetClientByPointer` performs direct dictionary lookup instead of linear iteration over thumbnail views.
- **Hidden state fields eliminated (S-02):** removed three transient fields (`_uncoveredMoved`, `_mousePress`/`_mouseSwitch`, `_layoutShowTarget`) in the switching core, passing them explicitly as parameters across call boundaries.
- **Per-client settings table (S-03):** consolidated the list of per-client settings shared between `HasClientSettings` and `MoveClientSettings` into a single table.
- **RefreshHotkeys phases (S-04):** unified hotkey refresh execution phases into dedicated methods in fixed order and removed redundant null checks.
- **Small shapes (S-08):** unified deactivation checks in `Picks` and combined the prevent-previews check into `RefreshMinimizedClients`'s filter.
- **Seam tests & unit test fixes:** added `IProcessControl` seam tests for `PriorityBooster` (`OpenDenied`, `Adopt`, `RestoreAll`), unit tests for `ClientTransitions` hold-off and closed handles, isolated test directories for exit saves, and a test asserting 100% key parity across all locales.

### Testing and validation
- **Lab release checks r128, r129, and r130** (2026-10-16/17 on Windows 11 with test clients):
  - Ran against the 8.0.2.82 release build across every scenario family evaluated against 8.0.2.81 baselines.
  - Zero wrong-client switches, zero focus leaks, and no check that passed on 8.0.2.81 failed.

---

## 8.0.2.81-pre
*2026-10-16* | Commit: [`27a61355c`](https://github.com/lemonpies/eve-o-preview/commit/27a61355c) (tag: `8.0.2.81-pre`)

Build 8.0.2.81 covers every change on `develop` since 8.0.2.80: lower idle CPU, automatic AppData fallback, reliability fixes, and a comprehensive code hygiene pass following four independent discovery reviews. Tested on the test PC with test clients (no EVE): lab release check r126 (~11 hours across 27 scenario families).

### What users notice first
- **Performance:** **Lower idle CPU**: the mouse-release polling interval was relaxed from 4 ms to 16 ms (`MouseReleaseGate`), roughly halving EVE-O's own idle CPU usage from about 4.8–5.6% to 2.5–2.9% of one core (measured in lab r125 vs r126), while mouse release events still reliably reach the departing client before switching.
- **Reliability:** **Unwritable client record retried**: if the client record file (`Profiles\EVE-O-Preview.client-record`) cannot be saved on window close or character change (due to temporary file lock or write failure), `SaveClientRecord` propagates the failure so the save is retried at the next update rather than silently abandoned.
- **Reliability:** **Automatic AppData fallback on start-up**: when EVE-O Preview is installed in a write-protected folder (such as *Program Files*) and cannot create or write to the `Profiles\` folder next to the executable, it automatically falls back to `%APPDATA%\EVE-O Preview\Profiles` (the same directory used by `--userappdata`), copying any existing profiles, active-profile pointer, and profile hotkeys over once without overwriting existing files.
- **Display:** **Active-client preview border drawn once per paint**: the active preview's highlight border is drawn once per paint cycle rather than four times; a solid, opaque border is unchanged, while translucent or dashed highlight borders appear slightly lighter.
- **Documentation:** **README settings corrections**: updated documentation for AppData fallback and `--userappdata`, the *Login screens…* dialog and CCP public ESI character name lookup, multi-key lists in profile JSON for global hotkeys, profile *New* copying the active profile, hot reload of profile files, keys EVE-O writes automatically, seven CSV logs, and exact JSON key names (`"CoreAfffinity"` and `"ThumbnailsOpacity"`).

### Code hygiene (no behaviour change)
In accordance with repository hygiene rules, this release includes the results of four independent discovery passes and approximately 35 clean-up tasks:
- **Dead code and unused members:** removed unused hotkey registration methods, uncalled methods (`ShowAllClients`, `MaximizeWindow`), dead local variables and fields, unused parameters, and unreferenced constants across interop and UI code.
- **Interop and Win32:** deleted unused DWM and User32 P/Invokes along with their simulation twins; consolidated duplicated `SW_*` constants into `User32NativeMethods`; removed redundant `#if WINDOWS` guards.
- **Seams and interfaces:** removed single-implementation and unused interfaces (`IAppConfig`, `IThumbnailDescription`, `IMainFormPresenter`, `IProcessInfo`), retaining production implementations and named test seams.
- **Catches and comments:** documented every `catch` block with clear rationale for the failure, lab run, or Win32 behavior it protects; removed stale TODO comments and commented-out code; corrected outdated comments.
- **Duplication and structure:** merged repetitive blocks across UI dialogs, anchor radio groups, palette handling, and settings application; moved `PipeServer` to `EveOPreview.NamedPipe`; unified file writes through `AtomicFile.WriteAllBytes`.
- **Formatting and analyzers:** configured .NET code analyzers at suggestion severity across the project; applied consistent whitespace and formatting (tabs, trimmed trailing whitespace) via a dedicated format pass.
- **Switching core:** all switching-core cleanups were proven by identical or equivalent compiled IL and 100% pass on the L1 Gate simulation.

### Testing and validation
- **Lab release check r126** (2026-10-15/16, ~11 hours on Windows 11 with test clients):
  - **Drill all:** all 42 drills passed (21 drills x 2 rounds), 0 failed, 0 skipped; all window restores confirmed.
  - **Scenario families:** all 27 scenario families were evaluated against 8.0.2.80 baselines; tallies matched across all non-aborted families with zero wrong-client switches or focus leaks.
  - **Single-reading differences:** only three individual readings differed slightly across thousands of presses (one click landing in `prewarm-press-nolazy` rep 1, and three single presses across 1,200 in `prewarm-depth`), traced to normal timing noise or measurement boundary edges.
  - **Long soak:** `soak-dense` (3,472 s, 1,000 targets) and `soak-play` (6,466 s, 1,575 targets) ran completely flat: CPU steady at 2.7–2.9% of one core, private memory flat at ~45 MB (44.6 → 45.3 MB), and GDI/USER handle counts steady with zero leaks.
  - **Control block:** window animation sentinels remained within established Windows 11 reference bands at both the start and end of the 11-hour run.
- **Known testing gaps:**
  - The `priority-gpu` and `priority-prewarm` families (and 4 contention scenarios of `priority`) aborted before EVE-O launched due to a test suite runner cursor-spot settle issue introduced in task 115 (suite bug addressed in task 182); their comparison will be run once the runner fix lands.

---

## 8.0.2.80-pre
*2026-10-15* | Commit: [`e6d5678a1`](https://github.com/lemonpies/eve-o-preview/commit/e6d5678a1)

Build 8.0.2.80 covers every change on `develop` since 8.0.2.79: the fixes from the broad review and the security review. The source files split into smaller ones along the way changed no behaviour. 8.0.2.79 was not released separately: this release also brings its changes (below). Checked on the test PC with test clients (no EVE): the lab release check r117 (18 families) and r118.

> **Linux users, please check:** this build starts the window switch on Linux in a new way (see *Changed*). Please confirm that EVE-O starts, shows previews, and brings a client to the front when you click its preview, both in a plain install and in the Flatpak. The test lab can't run Wine, so this hasn't been tried on Linux yet.

### Fixed
- **Display:** **Caption bar *Do Nothing* puts the frames back**: after *Force show caption bar* or *Force no caption bar*, choosing *Do Nothing* again, switching to a profile set to *Do Nothing*, or quitting EVE-O puts back the title bar and resize border that EVE-O removed or added. Before, the clients kept EVE-O's frame until each one was restarted. Only EVE clients that are still open and still as EVE-O left them are changed: a client whose window mode you changed in game meanwhile is left alone. EVE-O also leaves a client's frame alone when Windows can't read its window style.
- **Control:** **A hotkey on the login title "EVE" works with several login screens open**: a client hotkey set for "EVE" is shared between the open login screens. One of them holds it, and when that one logs in or closes, the next login screen takes it over. Before, the second login screen couldn't get the key (an error in the log) and the key wasn't handed on until the next reload.
- **Reliability:** **A mistyped or hand-edited profile no longer crashes EVE-O**: preview minimum and maximum sizes out of range (negative, say) are brought into range, with the minimum no larger than the maximum; an empty label font falls back to the default; empty entries in the cycle groups, the other programs and the other lists are dropped. Before, such a profile could crash EVE-O at start or when the profile file was reloaded.
- **Reliability:** **Saves can't be cut in half**: every file EVE-O saves (profiles, the active profile choice, profile hotkeys, the restart record, the characters learned from the launcher log, the priority boost ledger) is written to a temporary file and flushed to disk before it replaces the old file, so a crash, a full disk or a power cut leaves the old file whole.
- **Reliability:** **No hang while windows change order**: EVE-O's walks down the window stack always end, also when windows change order at that moment.
- **Control:** **Keep place takes effect at once**: ticking or clearing a cycle group's *Keep place* now also updates what EVE-O prepares for the next key press (the client prepared ahead, the window stack). Before, the next press could find the wrong client prepared.
- **Display:** **Hide delay no longer cut short**: with *Hide previews when EVE client is not active*, the delay (**HideThumbnailsDelay**, in preview refresh periods) counts only the regular preview refresh, not the extra refreshes (after a switch, a pick or a hover, and on the 25 ms stack timer), so the previews wait the full delay. The hide-all hotkey keeps its timing, and a negative delay in a hand-edited profile counts as 0.
- **Display:** **Dark mode everywhere**: hotkey rows of clients found after start, or made again by a switch between two Dark mode profiles, and the text dialogs (a new or renamed profile or cycle group) now come up dark in Dark mode.
- **Display:** **Windows' animation setting kept**: with *No animation (global)*, EVE-O reads the Windows animation setting each time it turns it off around a minimize, so a change you make in Windows while EVE-O runs is kept instead of undone at the next minimize.
- **Linux:** **Compatibility mode previews keep going**: when Windows (Wine) can't hand out a drawing handle, the screenshot-based preview keeps its last picture for that refresh instead of failing.

### Changed
- **Security:** **Linux: switching without a shell**: on Linux, EVE-O now starts `wmctrl` (in the Flatpak `flatpak-spawn --host wmctrl`) directly, with the window title as one plain argument, instead of through a shell, and notes a failed switch in `EVE-O-Preview.log` next to the executable. A window title holding shell characters (from a browser page or a chat channel, say) can no longer run commands on your PC. Please check it as asked above.
- **Security:** **System DLLs from System32 only**: EVE-O loads the Windows DLLs it uses from the system folder (System32) only, never from its own folder.
- **Security:** **Alert pipe for your own programs only**: only programs running under your own Windows account can connect to EVE-O's alert pipe. A program that drops the connection mid-message ends only that connection, and EVE-O keeps listening. A flood of alerts for unknown client names no longer grows EVE-O's memory or its log: it notes at most 256 such names.
- **Security:** **Character name lookup tightened**: *Look up character names from CCP's public API* follows no redirects and reads at most 1 MB of answer.
- **Security:** **Profile names stay inside the Profiles folder**: a profile name that is a full or network path, holds `..` or a folder separator, ends in a dot or a space, or is a name Windows reserves (`CON`, `NUL`, `COM1` and the like) is refused for a new profile, a switch, a delete or a profile hotkey. Such a profile file isn't listed, and an imported file with such a name comes in as *Imported*. If the remembered active profile has such a name, EVE-O starts with the default profile and doesn't touch the file it named.
- **Diagnostics:** **Logs keep one row per line**: a window title with a line break no longer splits a row of the CSV logs, and an ESI entry in the EVE launcher's log longer than 256 KB is skipped from its first line on.

---

## 8.0.2.79-pre
*2026-10-14* | Commit: [`ffd73f653`](https://github.com/lemonpies/eve-o-preview/commit/ffd73f653)

Build 8.0.2.79 covers every change on `develop` since 8.0.2.78.

### Fixed
- **Bounce:** **Cycle key past a busy client no longer bounces**: when switching to a minimized client that hitches during restore, switching away before the restore completes no longer minimizes the client behind its own pending restore. Previously, the queued minimize executed once the client thawed in the foreground, leaving it minimized in front and causing focus desynchronization and bounce on the next key (lab r112: hitch bounces cut from 36 of 80 to 0 of 80).
- **Bounce:** **Busy client's late restore foreground steal handed back**: when a superseded switch's late restore steals the foreground and Windows refuses to hand it back, EVE-O declines the steal and reminimizes the stealing client or restores the front client instead of accepting the stolen client; foreground following is held until the intended client's restore lands (evidence is unit tests only, as a refused switch cannot be provoked on the lab PC).
- **Control:** **Hotkeys keep working during profile switches and reloads**: when switching profiles or reloading settings after a configuration file edit, unchanged hotkeys are kept registered and re-bound rather than torn down and re-registered, so keystrokes (such as cycle keys or profile switch hotkeys) pressed during a switch or reload are no longer lost or leaked to client windows (lab r110, r113).
- **Latency & Control:** **Priority clients count as prepared in stack order**: when *Unminimize next in cycle* is on, prepared clients along the cycle are stacked directly beneath the front window in prewarm chain order, so clicks right after a switch cannot strike a hitching background priority client; priority clients in the prewarm chain count toward prewarm depth as prepared (neither restored nor minimized) and switches to them count as prewarm hits; priority clients not in the chain go beneath prepared clients.

---

## 8.0.2.78-pre
*2026-10-14* | Commit: [`8530d6c0a`](https://github.com/lemonpies/eve-o-preview/commit/8530d6c0a)

Build 8.0.2.78 covers every change on `develop` since 8.0.2.77 (review findings P1-02, P2-02, P2-03, P2-04, P2-08, P3-01, P3-03, P4-01, P7-01, and P8-03).

### Changed
- **Latency:** **Prewarm post-miss settle time cut to 100 ms**: after a switch that had to restore a minimized client (a prewarm miss), the next client is restored 600 ms after the switch (500 ms first-frame allowance + 100 ms settle) instead of 900 ms, allowing prewarm hits to follow a miss even in dense cycling (0.5–0.7 s per key); settle after a hit remains 50 ms. Configurable via new profile setting `UnminimizeNextInCycleSettleMs` (alias `PrewarmSettleMs`, default 100 ms, range 0–2000 ms, profile file only) (review P3-01).
- **Latency:** **Prewarm and priority boost prepare client hotkey targets**: with *Clients to prepare ahead* set to 2 or 3 (`UnminimizeNextInCycleDepth >= 2`), the client most recently picked by its hotkey or preview is also prepared ahead in the background and boosted to Above Normal CPU priority as Next (after the cycle keys' likely next client, displacing the cycle's second step at depth 2). At depth 2, the client left after a hotkey switch followed by a cycle key away stays restored. Switches to this client count as prewarm hits. Priority clients and clients excluded from prewarm are left out of the chain (review P3-03).
- **Control:** **Active preview border flashes on notices**: when a notice fires (a cycle key has nowhere to go because all open group members are excluded, or a profile switch failed), the active preview's border flashes with 3 quick blinks (~750 ms total), alerting players during full-screen games where Windows "Do not disturb" / Focus Assist suppresses tray balloon notifications (review P8-03).
- **Latency:** **Client hotkey and preview click activate inline on Windows**: client hotkeys and preview clicks activate the client directly on the UI thread (`SwitchActiveClient`), eliminating duplicate `SetForegroundWindow` calls, redundant `ShowWindowAsync` restores, and thread-pool dispatch hopping (review P2-02).
- **Responsiveness:** **Switches made outside EVE-O followed within 25 ms**: switches made directly by clicking into another client window or via Alt+Tab are followed on the 25 ms stack tick (`KeepStackOrder`) instead of waiting up to 500 ms for the thumbnail refresh tick; active client highlight, priority boost, and stack order update within 25 ms, with guards against following clients with pending minimizes (review P2-04).
- **Responsiveness:** **UI timers run at Normal priority**: all UI timers run at `DispatcherPriority.Normal` instead of WPF's default `Background` priority, eliminating the dispatcher's input-pending deferral and its 10 ms-clamped background timer during user input, without changing `WM_TIMER` behaviour (review P2-03).
- **Performance:** **Single window enumeration and process snapshot per scan**: the process monitor walks top-level desktop windows once (`EnumWindows`) and takes a single `Process.GetProcesses()` snapshot per 500 ms scan tick across all monitored executables, eliminating 20 to 40+ full desktop window walks per tick previously caused by `Process.MainWindowHandle` calls (review P4-01).
- **Performance:** **System-wide animation toggles removed around async window operations**: removed redundant `SPI_SETANIMATION` off/on toggles around asynchronous `ShowWindowAsync` calls in `MinimizeWindowNoActivate` and `ActivateWindow`, eliminating two unnecessary `SystemParametersInfo` calls per client per switch (review P2-08).
- **Performance:** **Settings window rebuild deferred during profile switch**: profile hotkey switches defer rebuilding the settings window UI while the window is hidden in the tray or minimized, and skip theme and localization updates when dark mode or language did not change, avoiding UI thread stutter mid-fight (review P7-01).
- **Diagnostics:** **Cycle log records queuing delay, switch duration, and target**: `EVE-O-Preview-cycle.csv` gains three new columns at the end: `queued_ms` (hotkey message queuing delay before EVE-O handles the press), `switch_ms` (elapsed switch execution duration), and `target` (intended target client title, preserved even on refused or dropped switches) (review P1-02).

---

## 8.0.2.77-pre
*2026-10-13* | Commit: [`91dbca577`](https://github.com/lemonpies/eve-o-preview/commit/91dbca577)

Build 8.0.2.77 covers every change on `develop` across versions 8.0.2.76 and 8.0.2.77 (the October 2026 review, `reviews/2026-10-review.md`, and lab r094).

### Fixed
- **Bounce:** **Refused key switch no longer leaves keyboard on wrong client**: keyboard hotkeys and cycle keys now use the same minimize-and-restore fallback as mouse hotkeys when Windows refuses `SetForegroundWindow` on a switch; in-flight refusal holds prevent following the wrong client while the target restores, and the client left is raised again if the fallback fails (review P2-01).
- **Control:** **Hotkeys keep working while a settings dialog is open**: keyboard hotkeys are received by a dedicated message-only window (`HotkeyMessageWindow`), so they continue firing even when modal dialogs (color picker, settings, file dialogs, message boxes) run their own message loop (review P8-01).
- **Latency:** **Switches faster**: switching clients or clicking a preview no longer re-registers DWM thumbnails or repaints overlays synchronously; the active client's highlight moves immediately, bringing the target client to the front 15 to 17 ms sooner in the lab (review P5-01).
- **Control:** **Key to a client that just closed advances to the next live client**: when an EVE window closes between scans or during a switch, `FindNextClient` skips destroyed window handles and advances to the next live member instead of dropping the key press (lab r100).
- **Reliability:** **"Always on top" switched back on works again**: toggling "always on top" back on at runtime sets the owner preview form topmost before its owned overlay form, ensuring Windows 11 applies `WS_EX_TOPMOST` reliably (lab r094).
- **Privacy:** **Login tokens never kept**: the launcher log's command line, with the login token, is skipped while reading and never kept, stored or logged (review P9-03).
- **Control:** A hotkey that Windows `RegisterHotKey` refuses while hotkeys are on (held by another application) is retried on state changes and every 2 seconds until registered, and every registration clash is logged to `EVE-O-Preview-hotkeys.csv` (review P1-01).
- **Control:** A cycle key with nowhere to go (only one client open in the group, and already in front) no longer calls `SetActive` or resets prewarm handover state (review P1-03).
- **Reliability:** A prewarm steal that Windows refuses to hand back is declined and minimized with the bounded minimize message instead of being accepted, keeping the intended client active (review P3-02).
- **Reliability:** Window coordinates down to -30,000 are accepted so clients placed far left of the primary monitor across multiple displays are not incorrectly treated as minimized (review P4-02).
- **Bounce:** With *Use Lazy Minimize* off, switching clients no longer sleeps 20 ms or waits synchronously up to 1 s for the client left behind to minimize; the minimize is posted asynchronously with `PlaceBelowNoActivate` (review P2-05).
- **Reliability:** Client transitions flag restore skips windows that have already closed, avoiding `E_HANDLE` error logs (review P2-06); removed dead cross-thread `SetFocus` call (review P2-07).
- **Reliability:** Crash dumps (`EVE-O-Preview.log`) on unhandled exceptions are written next to the executable (`AppContext.BaseDirectory`) instead of the working directory, logged to `CycleLog`, and exit cleanly without showing a modal message box behind game windows (review P8-02).
- **Performance:** Pipe alerts are dispatched directly to the thumbnail view on the UI thread without a redundant `BeginInvoke`, and alerts for unknown clients are logged once to `CycleLog` (review P8-05).
- **Reliability:** LightInject container factory overloads compile factory expressions to register the proper service type (review P8-04).
- **Performance:** Launcher route store writes are serialized on the UI thread and written to disk on a background worker thread, flushed synchronously on exit (review P9-01).
- **Reliability:** Window identity tracks first-character-title per window handle, preventing resolution races from mis-teaching the launcher route (review P9-04).
- **Performance:** Client layout moves on discovery and login are posted asynchronously rather than blocking the UI thread (review P6-01).
- **Performance:** `PriorityLedger` disk saves are debounced by 100 ms, coalescing bursts of client priority changes into a single disk write while preserving immediate saves on exit (review P6-02).
- **Reliability:** Removed forbidden DWM source-rectangle names from thumbnail property structures (review P5-03).
- **Performance:** Periodic fallback thumbnail re-registration interval raised from 10 s to 60 s, reducing background overhead while keeping event-driven refreshes immediate (review P5-02).

---

## 8.0.2.75-pre
*2026-10-10* | Commit: [`ec967dcf6`](https://github.com/lemonpies/eve-o-preview/commit/ec967dcf6)

Build 8.0.2.75 covers every change on `develop` from 8.0.2.69 through 8.0.2.75 (PRs #390, #391, #393, #395, #396, #400, #416, #418 and #422).

### Changed
- **Latency:** **GPU priority boost off by default and primary monitor only** (`PriorityBoostFrontGpu`, General tab): on setups with multiple monitors, raising the GPU scheduling priority of a client on a second monitor caused it to freeze for 1 to 5 seconds. The GPU boost is now off by default with a checkbox on the General tab (*GPU priority boost for the client in front*), and when enabled applies only to clients on the primary monitor. CPU priority boosting (front and next client) is unchanged (#422).
- Internal: Split `ThumbnailManager.cs` into 10 partial-class files by subsystem; no behaviour changed.

### Added
- **Control:** **Tell login screens apart by the EVE launcher's log** (`TellLoginScreensApartByLauncherLog`, General tab, off by default, app-wide): EVE-O reads the EVE launcher's log files (read only) and process start times to identify which account, and which character, a client was started for before login. A login screen started for a character is labelled **EVE (Name)**; one started for an account goes by that account's character preset in the active profile (*Login screens…* dialog), or **EVE (Name's account)**. Each profile acts as a preset that switches with profile hotkeys. Includes a one-time backfill of past launcher logs and an optional public ESI character name lookup (*Look up character names from CCP's public API*, off by default, sends only character IDs to ESI) (#393).
- **Control:** **Tray notice when all cycle group members are excluded**: when a cycle key finds no client to switch to because every open member of the group was left out via Shift+click, a tray balloon notice warns the player, and a note row is written to `EVE-O-Preview-cycle.csv` (#400).
- **Diagnostics:** **Exclusions log** (`EVE-O-Preview-exclusions.csv`): records every Shift+click exclusion toggle, initial exclusions from the profile at startup, and previews opened in an excluded state (#416).

### Fixed
- **Control:** Previews excluded from cycling by the profile show their cycle group indicator mark from startup, not only after an in-session Shift+click (#418).
- **Reliability:** **Vanish grace**: an EVE window that drops out of a process scan while its process is still running (such as during a display mode or resolution change) keeps its character, cycle place, hotkey, and group assignments for 3 seconds while its preview is hidden, restoring them without layout reset when the window reappears (`EVE-O-Preview-windows.csv`) (#395, #396).
- **Bounce:** When switching to a client that hitches during activation, Windows may hand foreground focus to the next window down; EVE-O now holds the pending activation for up to 3 seconds (or until user input) rather than following the transient window and minimizing the target client (#390).
- **Reliability:** The refresh-minimized hotkey skips clients that are active in their thread even with *Unminimize next in cycle* disabled, preventing background clients from taking foreground focus unexpectedly (#391).

---

## 8.0.2.68-pre
*2026-10-07* | Commit: [`e622bfa2f`](https://github.com/lemonpies/eve-o-preview/commit/e622bfa2f)

The commit is the merge of PR #360, the first on `develop` with version 8.0.2.68. The merges that followed on the same day (PRs #378 to #381) are part of this version too: its last commit is [`db8d146ee`](https://github.com/lemonpies/eve-o-preview/commit/db8d146ee). Build 8.0.2.68 from that one.

### Added
- **Control:** Mouse buttons as hotkeys: every hotkey (a client's own, the cycle group keys, minimize all, refresh minimized, toggle previews, toggle hotkeys) can be the middle button, a side button (`XButton1`, `XButton2`) or the wheel (tilted left or right, turned up or down), alone or with Ctrl, Shift and Alt, set in the settings (click the hotkey box with the button, or turn the wheel over it) or in the profile (`"XButton1"`, `"Ctrl+XButton2"`, `"Ctrl+WheelUp"`). A button that fires a hotkey doesn't reach the window in front; every other button goes on as usual. Left and right can't be hotkeys. EVE-O watches the mouse with one low-level mouse hook in its own process, installed only while a mouse button is a hotkey; it sends no input (#360).
- **Control:** **Clients keep their character after logging off** (`KeepCharacterAfterLogOff`, General tab, default on): a client window that logs off keeps its character's place in the cycle groups (and Keep place's), own hotkey, priority client, core affinity, preview place and size, colours and alias until the window closes. Its preview reads `EVE (Pilot)`, or `EVE (<alias>)`. After a restart a window still logged off gets its character back from `Profiles\EVE-O-Preview.client-record`. Off: as before (#361).

### Changed
- **Performance:** The stack order's 25 ms timer looks at the z-order once per tick for all clients, and doesn't repeat a tick when nothing moved (#378).
- **Performance:** The previews' new DWM thumbnails and overlay repaints are forced every 10 s instead of every 1.5 s, and at once on resume from sleep, a display change, a DWM composition change and a session unlock, logon or connect. A client that comes up from minimized or changes its size forces only its own preview at once (#378, #379).
- **Performance:** EVE-O looks for the processes by the names in `ExecutablesToPreview` instead of listing every process of the PC at each refresh (#378).
- **Performance:** The mouse-release poll looks every 4 ms instead of every 1 ms; the wait for a release itself still looks every 1 ms (#378).
- **Reliability:** A preview shows the opacity set in the settings: 90% to 99% no longer show as 100%, and a step of 1% shows (#375).

### Fixed
- **Control:** When Windows refuses a mouse-hotkey switch (the last input went to a client, after a click or Ctrl in it, and a mouse button EVE-O took isn't input it got), EVE-O minimizes the client it switches to and restores it, which brings it to the front; a target that was minimized is restored. Priority clients, other programs' windows and hidden or unresponsive clients are not switched to this way. Key hotkeys are unchanged (#380).
- **Bounce:** A key back to a client whose lazy minimize is still waiting (the client hitches) restores it, so it no longer ends minimized while EVE-O takes it for the client in front (#369, #349).
- **Control:** A hotkey another program owns is reported in `EVE-O-Preview-hotkeys.csv` also while hotkeys are held back, and works if the other program lets go; a lone modifier no longer stays in the hotkey box after it loses the focus (#370, #365).
- **Reliability:** A malformed or empty line on the alert pipe is answered or skipped and the connection stays; alerts are no longer lost to a race with a preview being added or removed; the pipe keeps listening after an error (#371, #363, #350).
- **Reliability:** One **Minimize all** waits 1 s in all for hung clients instead of 1 s for each; the priority boost stops asking for a process Windows refuses; a CSV log whose write failed tries again after a minute (#372, #364).
- **Reliability:** An empty or unwritable profile no longer ends EVE-O or blocks saves, and profiles are written through a temporary file; a hand-edited value an enum doesn't define, a broken locale file or a translation that can't be formatted no longer crash EVE-O; a second launch tells only the running EVE-O instead of every window; a rejected hand edit shows a notice (#373, #362).
- **Reliability:** A client that spans several monitors is no longer shrunk when its place is restored; a new preview with its own size is placed for that size; snapping uses each preview's own size and only shown previews (#374, #366).
- **Reliability:** The overlay's cycle-group X and aggression dot follow a resized preview; aliases show again after a profile switch or a profile reload; clicking the preview of the client in front keeps its highlight; Wine mode drops the picture of a closed client (#375, #367).
- **Reliability:** A client that hasn't moved yet after a profile switch (it hitches) is no longer recorded at its old place into the new profile (#381, #364).

---

## 8.0.2.67-pre
*2026-10-04* | Commit: [`74a96f414`](https://github.com/lemonpies/eve-o-preview/commit/74a96f414)

### Fixed
- **Bounce:** A Ctrl+click on the front client's preview minimizes it and hands the foreground to the priority client behind it again; 8.0.2.66 broke this when a preview click stopped activating EVE-O (#345).

---

## 8.0.2.66-pre
*2026-10-03* | Commit: [`986bdb1d3`](https://github.com/lemonpies/eve-o-preview/commit/986bdb1d3)

### Changed
- **Reliability:** A profile is no longer written to disk when nothing in it changed, so a hand edit isn't overwritten by an idle save (#302).

### Fixed
- **Control:** When Windows refuses a cycle switch, EVE-O keeps its place, its active client and the minimize state as they were, so the next key targets the refused client again (#317).
- **Bounce:** A Shift+click on a preview no longer takes the foreground from the client in front, and a cycle key right after it switches as usual (#320).
- **Reliability:** A failed profile write rolls back, so the next save repairs the file (#302).

---

## 8.0.2.65-pre
*2026-10-03* | Commit: [`75a56a120`](https://github.com/lemonpies/eve-o-preview/commit/75a56a120)

### Changed
- **Latency:** Under `NoAnimationEve` only EVE clients lose the minimize/restore animation: other programs' windows with a preview keep it, and a window that leaves the list gets its animation back (#303).
- The prewarm log (`EVE-O-Preview-prewarm.csv`) tells a switch by a client's own hotkey (`via=hotkey`) from a preview click (#287).

---

## 8.0.2.64-pre
*2026-10-02* | Commit: [`7dbafc6e1`](https://github.com/lemonpies/eve-o-preview/commit/7dbafc6e1)

### Added
- **Control:** **Exclude login screens together** on the **Overlay** tab (`ExcludeLoginScreensTogether`, default off). When on, a Shift+click on one login screen excludes or includes every login screen, kept across restarts. When off, a Shift+click on a login screen excludes only that window, for the session (#207).

### Fixed
- **Reliability:** With "always on top" off, previews no longer start topmost (#207).

---

## 8.0.2.63-pre
*2026-10-02* | Commit: [`841f8545e`](https://github.com/lemonpies/eve-o-preview/commit/841f8545e)

### Fixed
- **Bounce:** With **Use Lazy Minimize** enabled, a client left during a cycle switch is moved directly behind the new active client immediately so rapid mouse clicks cannot land on the old client (#249).
- **Bounce:** A lazy minimize that has to wait retries every 50 ms for up to 250 ms, instead of waiting for the next preview refresh (500 ms) (#183).

---

## 8.0.2.62-pre
*2026-10-02* | Commit: [`a8b870d34`](https://github.com/lemonpies/eve-o-preview/commit/a8b870d34)

### Changed
- **Performance:** A preview refresh no longer saves the profile (8.0.2.61 rewrote it mid-session with the same values) (#236).

### Fixed
- **Reliability:** EVE-O Preview no longer crashes when writing to an unwritable log folder (#203).
- **Reliability:** A save no longer overwrites a hand edit that was rejected or is still pending (#203).
- **Reliability:** **Minimize to system tray** allows Windows shutdown to proceed cleanly while saving active settings (#203).
- **Reliability:** Saves work again once a profile that was locked at start has been reloaded, and a profile read mid-write is retried (#203).
- Four pure rules moved out for the unit tests; no behaviour changed (#185).
- **Control:** **Keep place: resume after this group's last client** retains member position even if a client logs off while in front (#188).
- **Performance:** Stack ordering timer stops recomputing cycle predictions when client stack z-order is unchanged (#191).
- **Reliability:** With the Original animation style and Windows' animation off, a minimize is bounded at 1 s like the others, so a hung client no longer freezes EVE-O (#254).
- **Latency:** A switch back from another program no longer counts as one to a minimized client, so the prewarm after it no longer waits about 900 ms (#256).

---

## 8.0.2.61-pre
*2026-10-02* | Commit: [`36abca50c`](https://github.com/lemonpies/eve-o-preview/commit/36abca50c)

### Fixed
- **Performance:** EVE-O's own icon is applied only when it changes, so a profile switch no longer reloads it and updates the tray (since 8.0.2.59) (#189).
- **Reliability:** Saved thumbnail positions, client layouts, and zoomed thumbnails are automatically clamped to the nearest monitor work area if display resolution or monitor layout changes (#163).

---

## 8.0.2.60-pre
*2026-10-02* | Commit: [`ec1953ad0`](https://github.com/lemonpies/eve-o-preview/commit/ec1953ad0)

### Fixed
- **Reliability:** Changing highlight color now updates existing active preview borders immediately (#154).
- **Reliability:** Preventing a client's preview drops its live DWM thumbnail (#154).
- **Reliability:** **CaptionBar Style** changes redraw thumbnail window borders immediately (#154).
- **Reliability:** Unbound (`None`) hotkeys or empty hotkey lists no longer prevent remaining configured hotkeys from registering (#152).
- **Reliability:** An unknown alert type on the pipe is ignored instead of crashing EVE-O (#152).
- **Reliability:** Invalid or zero CPU core affinity masks fall back to using all available logical cores (#152).
- **Reliability:** A malformed profile at start is moved aside as `.bad`, and a locked one is never overwritten (#152).

---

## 8.0.2.59-pre
*2026-10-02* | Commit: [`6fc52032a`](https://github.com/lemonpies/eve-o-preview/commit/6fc52032a)

### Fixed
- **Reliability:** Switching profiles correctly resets application language to `en-US` unless specified (#156).
- **Reliability:** An unknown icon name in configuration falls back to the default icon without modifying the saved profile on launch (#156).
- **Reliability:** Launching a second EVE-O Preview instance brings the existing instance window to the front (#156).

---

## 8.0.2.58-pre
*2026-10-01* | Commit: [`787b2f2c2`](https://github.com/lemonpies/eve-o-preview/commit/787b2f2c2)

### Fixed
- **Reliability:** Settings no longer lost on restart: a dragged preview size, client positions after any change of front (with **Track client locations** on), and Shift+click exclusions (#155).

---

## 8.0.2.57-pre
*2026-10-01* | Commit: [`8fa7da439`](https://github.com/lemonpies/eve-o-preview/commit/8fa7da439)

### Changed
- **Performance:** The pick history keeps only clients with their own hotkey, so it stays bounded (#119).
- **Control:** Cycle Groups member lists automatically update when entries on the **Other programs** tab are added, removed, or renamed (#119).

---

## 8.0.2.56-pre
*2026-10-01* | Commit: [`d19ddfb90`](https://github.com/lemonpies/eve-o-preview/commit/d19ddfb90)

### Changed
- **Reliability:** The priority boost resets only clients EVE-O raised itself, from a ledger of process ID and start time (#132).
- Monitor queries, process priority and affinity go through the platform layer for the L1 tests; no behaviour changed (#120).

---

## 8.0.2.55-pre
*2026-10-01* | Commit: [`4062f5903`](https://github.com/lemonpies/eve-o-preview/commit/4062f5903)

### Changed
- Win32 imports, clock, timers and UI posts moved behind one platform interface for the L1 tests; no behaviour changed (#88).

---

## 8.0.2.54-pre
*2026-10-01* | Commit: [`920ea53d3`](https://github.com/lemonpies/eve-o-preview/commit/920ea53d3)

### Added
- **Reliability:** Confirmation dialog when clicking **Remove program** on the **Other programs** tab (#105).

### Fixed
- **Control:** Renaming an entry in **Other programs** propagates the new name to configured **Cycle Groups** lists (#105).
- **Reliability:** Character `&` displays correctly in hotkey labels on the **Hotkeys** tab (#105).
- **Reliability:** Other program entry names are capped at 256 characters (#105).

---

## 8.0.2.53-pre
*2026-10-01* | Commit: [`3665ef905`](https://github.com/lemonpies/eve-o-preview/commit/3665ef905)

### Fixed
- **Reliability:** The process objects EVE-O lists are disposed, and a closed preview's DWM thumbnail is unregistered, so nothing grows over hours (#89).
- **Reliability:** heavy's CSV diagnostic logs over 10 MB are moved aside at start as `<name>.old.csv` (#89).

---

## 8.0.2.52-pre
*2026-10-01* | Commit: [`35879fa32`](https://github.com/lemonpies/eve-o-preview/commit/35879fa32)

### Fixed
- **Bounce:** A client switched back to before its lazy minimize ran is no longer minimized later (#62).
- **Control:** The refresh-minimized hotkey minimizes its clients again with *Use Lazy Minimize* off (#62).
- **Control:** A key right after a click or Alt+Tab goes on from the client in front (#62).
- **Bounce:** A later key wins over the late activation of a client that was already up (#62).
- **Reliability:** A busy or hung client no longer blocks EVE-O's minimize: EVE-O waits for it 1 s at most (#62).
- **Control:** Other programs' windows are left as they are by EVE-O's minimizes too (#62).

---

## 8.0.2.51-pre
*2026-09-30* | Commit: [`6749cc45e`](https://github.com/lemonpies/eve-o-preview/commit/6749cc45e)

### Fixed
- **Control:** A group's key keeps working after the client in front logs off (#52).

---

## 8.0.2.50-pre
*2026-09-30* | Commit: [`06c3ed313`](https://github.com/lemonpies/eve-o-preview/commit/06c3ed313)

### Fixed
- **Bounce:** A new preview or its overlay never takes the foreground when it appears (#53).

---

## 8.0.2.49-pre
*2026-09-30* | Commit: [`0d0f7642`](https://github.com/lemonpies/eve-o-preview/commit/0d0f7642)

### Added
- **Control:** **Other programs** tab: windows of other programs (such as a browser in `ExecutablesToPreview`) are known by an entry name, matched by title rules or by an installed web app's AppUserModelID, so their settings no longer follow the page title (#41).

### Fixed
- **Bounce:** Ctrl+click handover fix (#41).

---

## 8.0.2.48-pre
*2026-09-29* | Commit: [`45b946d4`](https://github.com/lemonpies/eve-o-preview/commit/45b946d4)

The label of the merge of PR #40. It is the first `heavy` build with the play build (PR #38, merged just before it on the same day).

### Added
- **Latency:** **Unminimize the next client in the cycle** (`UnminimizeNextInCycle`, General tab, default off, only with *Minimize inactive EVE clients*): the client the key will most likely switch to next is restored ahead of time without activating it. **Clients to prepare ahead** (`UnminimizeNextInCycleDepth`, 1 to 3) keeps more clients ready along the key's chain (#38).
- **Bounce:** A Ctrl+click on the front client's preview hands the foreground to the priority client behind it at once (#38).
- **Control:** **Keep place: resume after this group's last client** per cycle group on the **Hotkeys** tab (`CycleGroups[].KeepPlace`, default off) (#38).
- **Control:** Profile hotkeys: a key per profile, set on the **Profiles** tab, switches to that profile while playing (#38).

### Fixed
- **Reliability:** Switching profiles or *Reset to Defaults* no longer writes the previous profile's values into the profile switched to (#38).
- **Control:** Other programs' windows in `ExecutablesToPreview` are left as they are: no EVE core mask on a browser's process, no caption bar restyling, and no client location tracking that could move or maximize a browser at a tab switch (#38).
- **Control:** The client in front follows a log-in, so a priority client that logs in while in front is no longer minimized once at the next switch (#38).
- **Reliability:** Settings window fixes, such as a hotkey box no longer deleting the other keys of its list (#38).
- **Bounce:** A later key wins over the late restore of the client the key before it switched to (#40).

---

## 8.0.2.42-pre
*2026-09-24* | Commit: [`0a364bd1`](https://github.com/lemonpies/eve-o-preview/commit/0a364bd1) (tag)

### Changed
- **Bounce:** A client's own hotkey is prepared in the client stack only once it has been used.

---

## 8.0.2.41-pre
*2026-09-24* | Commit: [`3674894f0`](https://github.com/lemonpies/eve-o-preview/commit/3674894f0) (tag)

### Changed
- **Bounce:** The client stack is prepared for every cycle group's key and for the clients' own hotkeys (such as an FC's), not only the last key used. Each monitor's stack is kept on its own, with 4 places per stack, and a key uncovers its client however deep it is.

---

## 8.0.2.39-pre
*2026-09-24* | Commit: [`cbe4f28b9`](https://github.com/lemonpies/eve-o-preview/commit/cbe4f28b9) (tag)

### Changed
- **Latency:** Three separate animation styles: `OriginalAnimation` (EVE-O does nothing about the animation), `NoAnimationGlobal` (8.0.2.36's NoAnimation, the system-wide switch around each minimize and restore) and `NoAnimationEve` (no animation for EVE client windows only). While no style was picked and a feature that minimizes clients in the background is on, `NoAnimationEve` is used.

---

## 8.0.2.38-pre
*2026-09-24* | Commit: [`19371a16d`](https://github.com/lemonpies/eve-o-preview/commit/19371a16d) (tag)

### Added
- **Latency:** No minimize/restore animation per EVE client window, set through the compositor's per-window transition flag instead of the system-wide animation setting.

---

## 8.0.2.37-pre
*2026-09-24* | Commit: [`287926de9`](https://github.com/lemonpies/eve-o-preview/commit/287926de9) (tag)

### Added
- **Bounce:** The cycle key waits for the mouse release (`CycleWaitForMouseRelease`, default on): pressed while the left or right button is down or just released, it switches only after the release and a short settle, so EVE handles the click first.
- **Bounce:** The client stack is kept in cycle order (`CycleKeepStackOrder`, default on): the client the key switches to next waits directly behind the client in front.
- **Latency:** Built-in priority boost (`PriorityBoostEnabled`, `PriorityBoostFrontGpu`, `PriorityBoostNextInCycle`, default on): CPU priority for the client in front and the likely next client, GPU priority for the client in front.
