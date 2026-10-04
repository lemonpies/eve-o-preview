# EVE-O Preview (heavy branch) Changelog

EVE-O Preview `heavy` is a fork for large multibox setups (such as 14+ stacked full-screen clients). It focuses on bounce-free switching, cycle key responsiveness, CPU/GPU priority, profile hotkeys and robust window management. Base version: release 8.0.2.36 (commit [`0c523daaa`](https://github.com/lemonpies/eve-o-preview/commit/0c523daaa), the merge base of `heavy` and `main`).

> **Note on version numbering and gaps:** From `8.0.2.49-pre` on, every merge into `heavy` raises the version in the `.csproj`. Earlier builds were tagged (`8.0.2.37-pre` to `8.0.2.42-pre`) while the `.csproj` stayed at `8.0.1.9`, and `8.0.2.48-pre` is the label of the merge of PR #40. Missing numbers were never `heavy` versions: `8.0.2.40` was an untagged test build replaced the same day by `8.0.2.41`, and `8.0.2.43` to `8.0.2.47` are lab labels of test builds (for example `8.0.2.43-prewarm`, `8.0.2.44-bfix` and `8.0.2.45-play`, builds of the play branch that reached `heavy` with PR #38).


To build any version listed below from its commit:
```powershell
git checkout <commit-sha>
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained false -p:EVEOTARGET=Windows -p:AssemblyVersion=<version> -p:FileVersion=<version>
```

---

## How 8.0.2.67 is tested

Testing for `heavy` has three layers:

* **Unit tests (`tests/unit`):** pure rules of EVE-O's code (cycle order, prewarm state, profile hotkeys, window identity, configuration storage), tested in isolation without Win32 calls.
* **L1 desktop simulation (`tests/unit/L1`):** runs EVE-O's real application code against a simulated Windows desktop, with no real window, hotkey, input or process access. Every change to `heavy` must pass the L1 gate in CircleCI: seeds 1 to 1,000 of randomized play plus the regression repros, checked against invariants such as "the key lands on the client it names" and "no bounce". A nightly or on-demand CircleCI run plays more seeds (2,400 by default).
* **The lab suite (`tests/suite`):** runs multi-client scenarios on the test PC, with test clients (`test clients`) in place of EVE clients and EVE-O suite builds that look for them. Scenario families cover cycle keys and the client stack, prewarm, priority, mouse-release wait, profiles, login screens, other programs' windows, previews, the pipe (alerts) and a long soak. Every run counts where each click and key landed (on target, bounce, third window, wrong client) and compares the outcome with a recorded baseline of an earlier version.
* **8.0.2.67 results (lab run r067):** the Ctrl+click handover passed 3 of 3 runs, and the pipe, login-screen and other-programs families passed 20 of 20 sessions against the 8.0.2.66 baselines. The last full pass over every family, with the soak, was r066 on 8.0.2.66: no outcome regressions apart from the Ctrl+click handover, which 8.0.2.67 fixes.

### Testing gaps and known open findings
* **No preconfigured display emulator plugs:** the lab tests only the test PC's monitor layout. Other resolutions, scalings and monitor arrangements, and monitors plugged or unplugged mid-session, are covered only by the L1 simulation, not on real displays (Blueprint decision D22, section 5.6).
* **Never against real EVE clients:** under EVE's EULA nothing automated runs against EVE. The test clients reproduce EVE's window behaviour, and EVE's stalls (such as the first frame after a restore) are simulated with scripted delays.
* **One machine:** timings are measured on one PC (Ryzen 9 9900X, RX 6700 XT, Windows 10 22H2).
* **Known open findings on 8.0.2.67:**
  - A client that hitches during a switch can end up minimized after a click (#349).
  - A malformed or empty line on the alert pipe drops the connection (#350).
  - Two L1 repros of written-up EVE-O defects that aren't fixed yet are kept in `tests/unit/L1/L1.Tests/Repros/known`.
  - The L1 oracle can't tell whether invariants I7 to I9 hold on part of the gate's seeds (#341).
  - In one Ctrl+click run under heavy client load, EVE-O's main window was in front for about 1 second before the handover completed (outcome still correct).

---

## Bounce mitigations (what heavy adds to EVE-O 8.0.2.36)

A **bounce** is a click or key meant for the client just switched to that lands on the client just left (or on a third window), because the switch hasn't completed. These mechanisms prevent it.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Cycle key waits for the mouse release** | A cycle key pressed while the left or right mouse button is down, or just released, waits for the release plus a short settle before switching, so EVE gets the click first | `CycleWaitForMouseRelease` (default on) | 8.0.2.37-pre | — |
| **Client stack kept in cycle order** | The clients a key will switch to next are kept directly behind the client in front, so a switch uncovers the right window | `CycleKeepStackOrder` (default on) | 8.0.2.37-pre | Every cycle group's key and the clients' own hotkeys, each monitor's stack on its own (8.0.2.41); a client's own hotkey prepared only once used (8.0.2.42); stack timer churn (8.0.2.62, #191) |
| **A later key wins** | A late restore or late activation of the client a previous key switched to can't override a later key | Automatic | 8.0.2.48-pre (#40, late restore) | Late activation of a client that was already up (8.0.2.52, #62) |
| **Previews never take the foreground** | A new preview or its overlay no longer takes the foreground when it appears; a Shift+click on a preview no longer takes it from the client in front | Automatic | 8.0.2.50-pre (#53) | Previews start topmost only with "always on top" on (8.0.2.64, #207); Shift+click (8.0.2.66, #320) |
| **Client left goes under the new client at once** | With 8.0.2.36's *Use Lazy Minimize* on, the client a switch leaves is placed under the new client immediately instead of waiting up to 500 ms for its minimize, and a minimize that has to wait retries every 50 ms | `UseLazyMinimize` (exists in 8.0.2.36) | 8.0.2.63-pre (#249, #183) | — |
| **Ctrl+click handover** | A Ctrl+click on the front client's preview minimizes it, and EVE-O follows the foreground to the priority client behind it at once | Ctrl+click on a preview | 8.0.2.48-pre (#38, with the prewarm) | Handover fix (8.0.2.49, #41); handover restored after 8.0.2.66 broke it (8.0.2.67, #345) |

---

## Faster switching (latency) (what heavy adds to EVE-O 8.0.2.36)

These mechanisms shorten the time until the client switched to is in front and drawing.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Priority boost** | Raises the CPU priority of the client in front and of the likely next client, and the GPU priority of the client in front | `PriorityBoostEnabled`, `PriorityBoostFrontGpu`, `PriorityBoostNextInCycle` (default on) | 8.0.2.37-pre | Resets only clients EVE-O raised itself, through a ledger of process ID and start time (8.0.2.56, #132) |
| **No minimize/restore animation per EVE client** | Turns the window animation off for EVE client windows only, instead of 8.0.2.36's system-wide switch around each minimize and restore | `WindowsAnimationStyle` NoAnimationEve; used automatically while no style was picked and a background minimize feature is on | 8.0.2.38-pre | Three styles to choose from: OriginalAnimation, NoAnimationGlobal (8.0.2.36's NoAnimation), NoAnimationEve (8.0.2.39); other programs' windows keep their animation (8.0.2.65, #303) |
| **Unminimize the next client in the cycle (prewarm)** | With *Minimize inactive EVE clients* on, restores the client the key will most likely switch to next ahead of time, without activating it, so the switch doesn't wait about 500 ms for EVE's first frame | `UnminimizeNextInCycle` (default off), `UnminimizeNextInCycleDepth` 1 to 3 (*Clients to prepare ahead*) | 8.0.2.48-pre (#38) | No 900 ms wait after a switch back from another program (8.0.2.62, #256) |

---

## Cycling and control (what heavy adds to EVE-O 8.0.2.36)

New ways to control many clients.

| Mechanism | Description | Setting / details | Arrived | Later fixes |
|---|---|---|---|---|
| **Keep place per cycle group** | A group's key resumes after the member last in front instead of starting again at the group's first member | *Keep place: resume after this group's last client* (`CycleGroups[].KeepPlace`, default off), Hotkeys tab | 8.0.2.48-pre (#38) | Place kept when a member logs off in front (8.0.2.62, #188) |
| **Profile hotkeys** | A key per profile switches to that profile while playing, without opening EVE-O's window | Profiles tab | 8.0.2.48-pre (#38) | — |
| **Other programs' windows by entry name** | Windows of other programs (such as a browser in `ExecutablesToPreview`) are known by an entry name, matched by title rules or by an installed web app's AppUserModelID, instead of by the page title, so their settings, hotkey and cycle group place stay put when the page changes | Other programs tab | 8.0.2.49-pre (#41) | Left as they are by EVE-O's minimizes (8.0.2.52, #62); tab fixes (8.0.2.54, #105); Cycle Groups list follows entries (8.0.2.57, #119) |
| **A key goes on from the client in front** | A cycle key right after a click or Alt+Tab continues from the client actually in front; a group's key keeps working after the client in front logs off; after Windows refuses a switch the next key targets the refused client again | Automatic | 8.0.2.51-pre (#52), 8.0.2.52-pre (#62) | Refused switch (8.0.2.66, #317) |
| **Login screen exclusions** | One Shift+click on a login screen can exclude every login screen and keep it across restarts; with the setting off, a Shift+click excludes only that login screen, for the session | `ExcludeLoginScreensTogether` (default off), Overlay tab | 8.0.2.64-pre (#207) | — |

---

## Performance and reliability (what heavy adds to EVE-O 8.0.2.36)

Fixes to behaviour that EVE-O 8.0.2.36 already had (base commit `0c523daaa`).

| Mechanism | Description | 8.0.2.36 behaviour | Arrived | Later fixes |
|---|---|---|---|---|
| **A hung client can't freeze EVE-O** | EVE-O waits at most 1 s for a client to carry out a minimize | The minimize was sent with `SendMessage`, so a Ctrl+click or a switch on a frozen client stopped EVE-O (previews, hotkeys, every other client) for as long as the client was frozen | 8.0.2.52-pre (#62) | Also with the Original animation style and Windows' animation off (8.0.2.62, #254) |
| **No growth over long sessions** | Process objects disposed after each scan, a closed preview's DWM thumbnail unregistered, a removed preview's handlers cleared | Process objects from each scan were left undisposed and a closed preview's DWM thumbnail stayed registered | 8.0.2.53-pre (#89) | heavy's own CSV logs moved aside at start above 10 MB (8.0.2.53, #89); an unwritable log folder no longer crashes EVE-O (8.0.2.62, #203) |
| **Profile switch keeps each profile's own settings** | Switching profiles or *Reset to Defaults* loads the profile without writing the window's old values into it | The profile switched to was saved with a mix of both profiles' settings | 8.0.2.48-pre (#38) | The new profile's language always applied, en-US when it has none (8.0.2.59, #156) |
| **Settings kept across restarts** | A dragged preview size, client positions after any change of front (with *Track client locations* on) and Shift+click exclusions are saved | These were lost on restart | 8.0.2.58-pre (#155) | Login screen exclusions per session unless `ExcludeLoginScreensTogether` is on (8.0.2.64, #207) |
| **Previews and clients kept on a monitor** | A saved preview position or client layout that a monitor change left off-screen goes to the nearest monitor's work area, and a zoomed preview stays inside its monitor | Previews and restored clients could land off-screen after a monitor or resolution change, and hover zoom pushed previews past the screen edge | 8.0.2.61-pre (#163) | A preview refresh no longer saves the profile (8.0.2.62, #236) |
| **Profile files protected** | A save never overwrites a hand edit not yet applied; a malformed profile at start is moved aside as `.bad` and a locked one is never overwritten; a profile read mid-write is retried; nothing is written when nothing changed; a failed write is retried at the next save | A malformed profile at start wasn't handled, every save rewrote the file and could overwrite a pending hand edit, and a failed write was silently dropped | 8.0.2.60-pre (#152), 8.0.2.62-pre (#203) | No save when nothing changed, failed write rolls back (8.0.2.66, #302) |
| **Crash and robustness fixes** | A `None` hotkey or a missing hotkey list no longer stops the other keys registering; an unknown pipe alert type is ignored; a bad or zero core affinity mask means all cores; *Minimize to tray* lets Windows shut down and saves first; a second instance brings the first to the front | A `None` key stopped the rest of its list registering, a missing list, an out-of-range alert type or a bad mask threw, *Minimize to tray* cancelled the close at Windows shutdown, and a second instance didn't show the first | 8.0.2.59-pre (#156), 8.0.2.60-pre (#152), 8.0.2.62-pre (#203) | Open: a malformed pipe line drops the connection (#350) |
| **Settings window changes apply at once** | A new highlight colour reaches the open previews, *Do not display previews* drops the live thumbnail, and a caption bar change redraws the frame | Open previews kept the old highlight colour, a prevented preview's live thumbnail stayed registered underneath, and a caption bar change showed only once the window moved | 8.0.2.60-pre (#154) | — |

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
