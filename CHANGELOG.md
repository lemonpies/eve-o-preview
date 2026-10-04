# EVE-O Preview (heavy branch) Changelog

EVE-O Preview `heavy` is a specialized fork developed for large multibox setups (such as 14+ stacked full-screen clients), focusing on client z-order stability, cycle hotkey responsiveness, CPU/GPU priority scheduling, profile hotkeys, and robust window management. Base version: release 8.0.2.36.

> **Note on Version Numbering & Gaps:** Version numbers from `8.0.2.49-pre` onward are incremented on every merge into `heavy`. Earlier builds were tagged (`8.0.2.37-pre` through `8.0.2.42-pre`) while the `.csproj` remained at `8.0.1.9`. Missing version numbers reflect internal test builds: `8.0.2.40` was an untagged fleet harness test build replaced the same day by `8.0.2.41`, and `8.0.2.43` through `8.0.2.47` were experimental lab branch builds (e.g. `8.0.2.45-play`).


To build any specific version listed below from its commit SHA:
```powershell
git checkout <commit-sha>
dotnet publish src\Eve-O-Preview\Eve-O-Preview.csproj -c Release -r win-x64 --self-contained false -p:EVEOTARGET=Windows -p:AssemblyVersion=<version> -p:FileVersion=<version>
```

---

## How 8.0.2.67 is tested

Automated testing for `heavy` relies on three distinct layers to ensure stability and correctness:

* **Unit tests (`tests/unit`):** Tests pure domain rules and window logic functions in isolation without Win32 UI calls.
* **L1 Desktop Simulation:** Runs EVE-O Preview's actual application code on a simulated Windows desktop model. Every code change must pass a 1,000-seed randomized test gate (`test-gate`), and nightlies run a 2,400-seed soak (`test-nightly`).
* **The Lab Suite:** Executes multi-client scenarios on the test PC using standalone test client executables (`test clients`) in place of real EVE Online clients. Scenario families cover cycle keys and the client stack, prewarm, priority, release-wait, profiles, login screens, other programs and windows, previews, the pipe (alerts), plus the soak for long sessions. Every scenario run measures click/key targeting (counting target hits, bounces, third-window lands, and wrong-client activations) and compares outcomes against verified baseline YAML files.
* **8.0.2.67 Test Results:** Verified Ctrl+click thumbnail handover (3 of 3 runs pass) and 20 of 20 scenarios across pipe alert, login screen, and other-programs scenario families. The last full pass across all scenario families was r066 on version 8.0.2.66.

### Testing Gaps & Known Open Findings
* **No preconfigured display emulator plugs:** Monitor layouts use only the physical multi-monitor display configurations available on the test machine (Blueprint decision D22, §5.6). Custom resolution/scaling topologies outside these physical monitors are not automatically tested.
* **Real EVE Online clients are never automated:** Per EULA requirements, automated tests interact only with synthetic test clients that replicate EVE windowing behavior. Real-client rendering stalls and system load are simulated via scripted delays rather than live client execution.
* **Environment dependency:** Execution timing and OS window manager scheduling are measured on a single test hardware configuration (Ryzen 9 9900X, RX 6700 XT, Windows 10).
* **Known open findings on 8.0.2.67:**
  - A client hitching during a switch may remain minimized after a mouse click (#349).
  - A malformed or empty line on the IPC pipe drops the connection (#350).
  - Two L1 seeds are retained as documented known failure repros.
  - The L1 verification oracle cannot evaluate invariants I7–I9 on a subset of gate seeds (#341).
  - One Ctrl+click run under heavy client load left EVE-O's settings window in front for ~1 second before completing focus handover.

---

## Bounce mitigations (what heavy adds to EVE-O 8.0.2.36)

These mechanisms prevent **bounces**—where a click or hotkey meant for a newly activated client lands on the client just left (or a third window) because the window switch or activation has not completed.

| Mechanism | Description | Setting / Details | Arrived | Later Fixes & Enhancements |
|---|---|---|---|---|
| **Mouse Release Gating** | Waits for mouse release + settle time before switching clients if a mouse button is down | `CycleWaitForMouseRelease` (Default: ON) | 8.0.2.37-pre | Extended to right-click in 8.0.2.42 |
| **Stack Order Maintenance** | Pre-stacks cycle target clients directly behind the active client in z-order | `CycleKeepStackOrder` (Default: ON) | 8.0.2.37-pre | Multi-group/FC support (8.0.2.41); stack timer churn fix (8.0.2.62, #191) |
| **Late Activation Protection** | Prevents late background activations of busy clients from stealing focus from rapid keypresses | Automated focus guard | 8.0.2.48-pre (#40) | Later key wins (8.0.2.52 #62, 8.0.2.66 #317) |
| **No-Focus Thumbnail Creation** | Prevents newly created thumbnails and overlays from stealing foreground focus on creation | Automated window creation guard | 8.0.2.50-pre (#53) | Topmost start fix (8.0.2.64, #207) |
| **Immediate Switch-Back Sinking** | Places left client directly under new active client instantly under lazy minimize | `UseLazyMinimize` (Default: ON) | 8.0.2.63-pre (#249) | Deferred retry every 50ms (8.0.2.63, #183) |
| **Ctrl+Click Focus Handover** | Hands foreground focus directly to priority client behind when minimizing front client | Ctrl+Click gesture | 8.0.2.49-pre (#41) | Handover state fix (8.0.2.67, #345) |
| **Shift+Click Focus Protection** | Prevents Shift+click thumbnail exclusions from stealing active client focus | Shift+Click gesture | 8.0.2.66-pre (#320) | Session vs persistent login screen (8.0.2.64, #207) |

---

## Faster switching (latency) (what heavy adds to EVE-O 8.0.2.36)

These mechanisms reduce the time required to bring the target client's window up and drawing.

| Mechanism | Description | Setting / Details | Arrived | Later Fixes & Enhancements |
|---|---|---|---|---|
| **Priority Boosting** | Raises CPU priority of front client & predicted next client, and GPU scheduling priority of front client | `PriorityBoostEnabled` (Default: ON), `PriorityBoostFrontGpu`, `PriorityBoostNextInCycle` | 8.0.2.37-pre | Ledger tracking (8.0.2.56, #120/#132) |
| **Per-Client Animation Disable** | Forces DWM transition animations off specifically for EVE clients | `WindowsAnimationStyle` = 2 (NoAnimationEve) | 8.0.2.39-pre | Preserves non-EVE animations (8.0.2.65, #303) |
| **Unminimize Target Client (Prewarm)** | Restores predicted target client in background without activation ahead of keypress | `UnminimizeNextInCycle` (Default: OFF) | 8.0.2.38-pre | Multi-client depth 1-3 (8.0.2.42) |

---

## Cycling and control (what heavy adds to EVE-O 8.0.2.36)

New application workflow capabilities for multibox management.

| Mechanism | Description | Setting / Details | Arrived | Later Fixes & Enhancements |
|---|---|---|---|---|
| **Keep Place per Group** | Resumes cycling from the member last active in front rather than resetting | `KeepPlace` (Default: OFF) | 8.0.2.42-pre | Preserves place on log-off (8.0.2.62, #188) |
| **Profile Hotkeys** | Direct hotkeys to switch active configuration profile without opening EVE-O settings window | **Profiles** tab | 8.0.2.42-pre | Hotkey mapping sync fixes (8.0.2.61, #189) |
| **Other Programs Window Matching** | Manages non-EVE windows (e.g. web browsers) by title rules or AppUserModelID | **Other programs** tab | 8.0.2.49-pre (#41) | Entry rename propagation (8.0.2.54, #105; 8.0.2.57, #119) |
| **Persistent Login-Screen Exclusion** | Excludes/includes all login screens together across application restarts | `ExcludeLoginScreensTogether` (Default: OFF) | 8.0.2.64-pre (#207) | Overlay tab toggle |

---

## Performance and reliability (what heavy adds to EVE-O 8.0.2.36)

Improvements relative to original EVE-O 8.0.2.36 (base commit 0c523daaa).

| Mechanism | Description | 8.0.2.36 Behavior | Arrived | Later Fixes & Enhancements |
|---|---|---|---|---|
| **Resource & Handle Leak Prevention** | Disposes process objects and unregisters DWM thumbnails for closed windows | 8.0.2.36 leaked process handle objects and DWM thumbnail registrations as clients closed | 8.0.2.53-pre (#89) | Rotates CSV logs > 10 MB at startup |
| **Persistent Settings Retention** | Preserves dragged preview sizes, client window positions, and Shift+click exclusions | 8.0.2.36 lost client layouts and thumbnail size overrides on restart or profile reload | 8.0.2.58-pre (#155) | Setting key: `EnableClientLayoutTracking` |
| **Multi-Monitor Layout Clamping** | Clamps saved thumbnail positions and client layouts to nearest monitor work area | 8.0.2.36 left thumbnails off-screen if monitor resolution or display layout changed | 8.0.2.61-pre (#163) | Clamps zoomed previews inside work area |
| **Atomic Profile Storage & Rollback** | Writes profile updates safely to temporary files and rolls back on failure | 8.0.2.36 performed direct file overwrites, risking corrupted profiles on unexpected exit | 8.0.2.60 (#152), 8.0.2.62 (#203) | Atomic save rollback (8.0.2.66, #302) |
| **Bounded Window Operations** | Enforces maximum 1s execution bound on window minimize calls | 8.0.2.36 blocked EVE-O main thread indefinitely if a client window hung during minimize | 8.0.2.62-pre (#254) | Bounded minimize under Original animation style |

---

## 8.0.2.67-pre
*2026-10-04* | Commit: [`74a96f414`](https://github.com/lemonpies/eve-o-preview/commit/74a96f414)

### Fixed
- **Bounce:** A Ctrl+click on the front client's thumbnail minimizes it and correctly hands keyboard focus to the priority client directly behind it (#345).

---

## 8.0.2.66-pre
*2026-10-03* | Commit: [`986bdb1d3`](https://github.com/lemonpies/eve-o-preview/commit/986bdb1d3)

### Changed
- **Performance:** Profiles are no longer saved to disk when no settings have changed, avoiding unnecessary disk writes (#302).

### Fixed
- **Bounce:** When Windows refuses a cycle window activation, EVE-O Preview retains its active client state and cycle group position so the next cycle key retries the target client (#317).
- **Bounce:** Shift+click on a thumbnail no longer takes foreground focus away from the active client in front (#320).
- **Reliability:** Fixed profile saving so a failed file write safely rolls back without corrupting configuration files (#302).

---

## 8.0.2.65-pre
*2026-10-03* | Commit: [`75a56a120`](https://github.com/lemonpies/eve-o-preview/commit/75a56a120)

### Changed
- **Performance:** The diagnostic prewarm log now distinguishes client switches triggered via direct hotkey (`via=hotkey`) from thumbnail clicks (#287).
- **Bounce:** With **No animation (EVE clients only)** enabled, windows of non-EVE programs listed in **ExecutablesToPreview** retain their standard Windows minimize/restore animations (#303).

---

## 8.0.2.64-pre
*2026-10-02* | Commit: [`7dbafc6e1`](https://github.com/lemonpies/eve-o-preview/commit/7dbafc6e1)

### Added
- **Control:** **Exclude login screens together** option on the **Overlay** tab (`ExcludeLoginScreensTogether`, default off). When enabled, Shift+clicking one login screen thumbnail excludes/includes all login screens together across application restarts (#207).

### Fixed
- **Bounce:** Thumbnails no longer force-start topmost on launch unless **Previews always on top** is checked (#207).

---

## 8.0.2.63-pre
*2026-10-02* | Commit: [`841f8545e`](https://github.com/lemonpies/eve-o-preview/commit/841f8545e)

### Fixed
- **Bounce:** With **Use Lazy Minimize** enabled, a client left during a cycle switch is moved directly behind the new active client immediately so rapid mouse clicks cannot land on the old client (#249).
- **Bounce:** A lazy minimize operation that is deferred retries every 50 ms (up to 250 ms) instead of waiting for the full thumbnail refresh cycle (#183).

---

## 8.0.2.62-pre
*2026-10-02* | Commit: [`a8b870d34`](https://github.com/lemonpies/eve-o-preview/commit/a8b870d34)

### Changed
- **Performance:** Thumbnail refresh ticks no longer redundantly rewrite profile configuration files to disk (#236).

### Fixed
- **Reliability:** EVE-O Preview no longer crashes when writing to an unwritable log folder (#203).
- **Reliability:** Saving configuration no longer overwrites pending hand edits in active profile files (#203).
- **Reliability:** **Minimize to system tray** allows Windows shutdown to proceed cleanly while saving active settings (#203).
- **Reliability:** Fixed profile loading so re-locking or re-reading a profile locked at startup succeeds without losing settings (#203).
- **Control:** **Keep place: resume after this group's last client** retains member position even if a client logs off while in front (#188).
- **Performance:** Stack ordering timer stops recomputing cycle predictions when client stack z-order is unchanged (#191).
- **Reliability:** With **Original animation** selected and system animations disabled, window minimize operations are capped at 1 second to prevent hung clients from freezing EVE-O Preview (#254).
- **Latency:** Switching back from another program to EVE-O Preview no longer triggers an unnecessary prewarm delay (#256).

---

## 8.0.2.61-pre
*2026-10-02* | Commit: [`36abca50c`](https://github.com/lemonpies/eve-o-preview/commit/36abca50c)

### Fixed
- **Performance:** Application icon is updated only when changed, eliminating unnecessary system tray refreshes and icon reloads on profile switch (#189).
- **Reliability:** Saved thumbnail positions, client layouts, and zoomed thumbnails are automatically clamped to the nearest monitor work area if display resolution or monitor layout changes (#163).

---

## 8.0.2.60-pre
*2026-10-02* | Commit: [`ec1953ad0`](https://github.com/lemonpies/eve-o-preview/commit/ec1953ad0)

### Fixed
- **Performance:** Changing highlight color now updates existing active preview borders immediately (#154).
- **Performance:** **Do not display previews** reliably clears live DWM thumbnail frames (#154).
- **Performance:** **CaptionBar Style** changes redraw thumbnail window borders immediately (#154).
- **Reliability:** Unbound (`None`) hotkeys or empty hotkey lists no longer prevent remaining configured hotkeys from registering (#152).
- **Reliability:** Unknown IPC pipe alert message types are safely ignored without crashing (#152).
- **Reliability:** Invalid or zero CPU core affinity masks fall back to using all available logical cores (#152).
- **Reliability:** Malformed profile files on startup are moved aside to `.bad` while locked profiles are preserved (#152).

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
- **Reliability:** Saved settings (dragged thumbnail sizes, client window positions with **Track client locations** enabled, and Shift+click exclusions) are reliably preserved across application restarts (#155).

---

## 8.0.2.57-pre
*2026-10-01* | Commit: [`8fa7da439`](https://github.com/lemonpies/eve-o-preview/commit/8fa7da439)

### Changed
- **Performance:** Recent client selection history tracks only clients configured with dedicated switch hotkeys (#119).
- **Control:** Cycle Groups member lists automatically update when entries on the **Other programs** tab are added, removed, or renamed (#119).

---

## 8.0.2.56-pre
*2026-10-01* | Commit: [`d19ddfb90`](https://github.com/lemonpies/eve-o-preview/commit/d19ddfb90)

### Changed
- **Latency:** Process priority boosting tracks process ID and creation time in `EVE-O-Preview-priority.ledger`, ensuring EVE-O Preview resets priority only for clients it boosted itself (#120, #132).

---

## 8.0.2.55-pre
*2026-10-01* | Commit: [`4062f5903`](https://github.com/lemonpies/eve-o-preview/commit/4062f5903)

### Changed
- Internal architecture refactoring for cross-platform support and testability (platform abstraction layer). No user-visible behavior changes (#88).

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
- **Reliability:** Properly disposes process handle objects and unregisters DWM thumbnails for closed client windows to prevent resource leaks (#89).
- **Reliability:** CSV diagnostic log files exceeding 10 MB are automatically moved aside at startup to `<name>.old.csv` (#89).

---

## 8.0.2.52-pre
*2026-10-01* | Commit: [`35879fa32`](https://github.com/lemonpies/eve-o-preview/commit/35879fa32)

### Fixed
- **Bounce:** Lazy minimize now triggers cleanly after switching focus back from non-EVE windows (#62).
- **Bounce:** **Refresh all clients** hotkey properly restores minimized clients (#62).
- **Bounce:** Pressing a cycle key immediately after a mouse click or Alt+Tab correctly determines the next client from the current front client (#62).
- **Bounce:** Prevents late activation of a busy client from overriding a subsequent cycle keypress (#62).
- **Reliability:** Hung client minimize calls are bounded to prevent application freezes (#62).

---

## 8.0.2.51-pre
*2026-09-30* | Commit: [`6749cc45e`](https://github.com/lemonpies/eve-o-preview/commit/6749cc45e)

### Fixed
- **Control:** Cycle group hotkeys continue working correctly when the frontmost client logs off or closes (#52).

---

## 8.0.2.50-pre
*2026-09-30* | Commit: [`06c3ed313`](https://github.com/lemonpies/eve-o-preview/commit/06c3ed313)

### Fixed
- **Bounce:** Newly created thumbnails and overlays never steal foreground window focus when appearing (#53).

---

## 8.0.2.49-pre
*2026-09-30* | Commit: [`0d0f7642`](https://github.com/lemonpies/eve-o-preview/commit/0d0f7642)

### Added
- **Control:** **Other programs** tab: configure non-EVE windows (e.g. web browsers listed in `ExecutablesToPreview`) by entry name, title matching rules, or AppUserModelID (#41).

### Fixed
- **Bounce:** Handover focus handling on Ctrl+click thumbnail minimize (#41).

---

## 8.0.2.48-pre
*2026-09-30* | Commit: [`45b946d4`](https://github.com/lemonpies/eve-o-preview/commit/45b946d4)

### Fixed
- **Bounce:** Mitigated late client activation steals during rapid cycle switching (#40).

---

## 8.0.2.42-pre
*2026-09-24* | Commit: [`0a364bd1`](https://github.com/lemonpies/eve-o-preview/commit/0a364bd1)

### Added
- **Control:** Integrated **Keep place: resume after this group's last client** option per cycle group in the **Hotkeys** tab.
- **Control:** Integrated profile switching hotkeys (**Profiles** tab).

---

## 8.0.2.41-pre
*2026-09-24* | Commit: [`3674894f0`](https://github.com/lemonpies/eve-o-preview/commit/3674894f0)

### Changed
- **Bounce:** Extended stack pre-stacking and z-order sorting to handle multiple cycle groups and dedicated FC/client hotkeys simultaneously.

---

## 8.0.2.39-pre
*2026-09-24* | Commit: [`cbe4f28b9`](https://github.com/lemonpies/eve-o-preview/commit/cbe4f28b9)

### Added
- **Latency:** Added **No animation (EVE clients only)** (`NoAnimationEve`) setting to disable window minimize/restore transition animations specifically for EVE client windows using DWM per-window attributes.

---

## 8.0.2.38-pre
*2026-09-24* | Commit: [`19371a16d`](https://github.com/lemonpies/eve-o-preview/commit/19371a16d)

### Added
- **Latency:** Added **Unminimize the next client in the cycle** (`UnminimizeNextInCycle`) option on the **General** tab to pre-restore predicted cycle target clients in the background.

---

## 8.0.2.37-pre
*2026-09-24* | Commit: [`287926de9`](https://github.com/lemonpies/eve-o-preview/commit/287926de9)

### Added
- **Bounce:** Initial implementation of mouse release gating (`CycleWaitForMouseRelease`) to prevent lost mouse clicks during client switching.
- **Latency:** Initial implementation of built-in CPU and GPU process priority boosting (`PriorityBoostEnabled`) for active and next-in-cycle clients.
