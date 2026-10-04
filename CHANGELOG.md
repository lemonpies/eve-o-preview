# EVE-O Preview (heavy branch) Changelog

EVE-O Preview `heavy` is a specialized fork developed for large multibox setups (such as 14+ stacked full-screen clients), focusing on client z-order stability, cycle hotkey responsiveness, CPU/GPU priority scheduling, profile hotkeys, and robust window management. Base version: release 8.0.2.36.


To build any specific version listed below from its commit SHA:
```powershell
git checkout <commit-sha>
dotnet build src\Eve-O-Preview\Eve-O-Preview.csproj --configuration Release -p:EVEOTARGET="Windows" -p:AssemblyVersion="<version>"
```

---

## 8.0.2.67-pre
*2026-10-04* | Commit: [`74a96f414`](https://github.com/lemonpies/eve-o-preview/commit/74a96f414)

### Fixed
- A Ctrl+click on the front client's thumbnail minimizes it and correctly hands keyboard focus to the priority client directly behind it (#345).

---

## 8.0.2.66-pre
*2026-10-03* | Commit: [`986bdb1d3`](https://github.com/lemonpies/eve-o-preview/commit/986bdb1d3)

### Changed
- Profiles are no longer saved to disk when no settings have changed, avoiding unnecessary disk writes (#302).

### Fixed
- When Windows refuses a cycle window activation, EVE-O Preview retains its active client state and cycle group position so the next cycle key retries the target client (#317).
- Shift+click on a thumbnail no longer takes foreground focus away from the active client in front (#320).
- Fixed profile saving so a failed file write safely rolls back without corrupting configuration files (#302).

---

## 8.0.2.65-pre
*2026-10-03* | Commit: [`75a56a120`](https://github.com/lemonpies/eve-o-preview/commit/75a56a120)

### Changed
- The diagnostic prewarm log now distinguishes client switches triggered via direct hotkey (`via=hotkey`) from thumbnail clicks (#287).
- With **No animation (EVE clients only)** enabled, windows of non-EVE programs listed in **ExecutablesToPreview** retain their standard Windows minimize/restore animations (#303).

---

## 8.0.2.64-pre
*2026-10-02* | Commit: [`7dbafc6e1`](https://github.com/lemonpies/eve-o-preview/commit/7dbafc6e1)

### Added
- **Exclude login screens together** option on the **Overlay** tab (`ExcludeLoginScreensTogether`, default off). When enabled, Shift+clicking one login screen thumbnail excludes/includes all login screens together across application restarts (#207).

### Fixed
- Thumbnails no longer force-start topmost on launch unless **Previews always on top** is checked (#207).

---

## 8.0.2.63-pre
*2026-10-02* | Commit: [`841f8545e`](https://github.com/lemonpies/eve-o-preview/commit/841f8545e)

### Fixed
- With **Use Lazy Minimize** enabled, a client left during a cycle switch is moved directly behind the new active client immediately so rapid mouse clicks cannot land on the old client (#249).
- A lazy minimize operation that is deferred retries every 50 ms (up to 250 ms) instead of waiting for the full thumbnail refresh cycle (#183).

---

## 8.0.2.62-pre
*2026-10-02* | Commit: [`a8b870d34`](https://github.com/lemonpies/eve-o-preview/commit/a8b870d34)

### Changed
- Thumbnail refresh ticks no longer redundantly rewrite profile configuration files to disk (#236).

### Fixed
- EVE-O Preview no longer crashes when writing to an unwritable log folder (#203).
- Saving configuration no longer overwrites pending hand edits in active profile files (#203).
- **Minimize to system tray** allows Windows shutdown to proceed cleanly while saving active settings (#203).
- Fixed profile loading so re-locking or re-reading a profile locked at startup succeeds without losing settings (#203).
- **Keep place: resume after this group's last client** retains member position even if a client logs off while in front (#188).
- Stack ordering timer stops recomputing cycle predictions when client stack z-order is unchanged (#191).
- With **Original animation** selected and system animations disabled, window minimize operations are capped at 1 second to prevent hung clients from freezing EVE-O Preview (#254).
- Switching back from another program to EVE-O Preview no longer triggers an unnecessary prewarm delay (#256).

---

## 8.0.2.61-pre
*2026-10-02* | Commit: [`36abca50c`](https://github.com/lemonpies/eve-o-preview/commit/36abca50c)

### Fixed
- Application icon is updated only when changed, eliminating unnecessary system tray refreshes and icon reloads on profile switch (#189).
- Saved thumbnail positions, client layouts, and zoomed thumbnails are automatically clamped to the nearest monitor work area if display resolution or monitor layout changes (#163).

---

## 8.0.2.60-pre
*2026-10-02* | Commit: [`ec1953ad0`](https://github.com/lemonpies/eve-o-preview/commit/ec1953ad0)

### Fixed
- Changing highlight color now updates existing active preview borders immediately (#154).
- **Do not display previews** reliably clears live DWM thumbnail frames (#154).
- **CaptionBar Style** changes redraw thumbnail window borders immediately (#154).
- Unbound (`None`) hotkeys or empty hotkey lists no longer prevent remaining configured hotkeys from registering (#152).
- Unknown IPC pipe alert message types are safely ignored without crashing (#152).
- Invalid or zero CPU core affinity masks fall back to using all available logical cores (#152).
- Malformed profile files on startup are moved aside to `.bad` while locked profiles are preserved (#152).

---

## 8.0.2.59-pre
*2026-10-02* | Commit: [`6fc52032a`](https://github.com/lemonpies/eve-o-preview/commit/6fc52032a)

### Fixed
- Switching profiles correctly resets application language to `en-US` unless specified (#156).
- An unknown icon name in configuration falls back to the default icon without modifying the saved profile on launch (#156).
- Launching a second EVE-O Preview instance brings the existing instance window to the front (#156).

---

## 8.0.2.58-pre
*2026-10-01* | Commit: [`787b2f2c2`](https://github.com/lemonpies/eve-o-preview/commit/787b2f2c2)

### Fixed
- Saved settings (dragged thumbnail sizes, client window positions with **Track client locations** enabled, and Shift+click exclusions) are reliably preserved across application restarts (#155).

---

## 8.0.2.57-pre
*2026-10-01* | Commit: [`8fa7da439`](https://github.com/lemonpies/eve-o-preview/commit/8fa7da439)

### Changed
- Recent client selection history tracks only clients configured with dedicated switch hotkeys (#119).
- Cycle Groups member lists automatically update when entries on the **Other programs** tab are added, removed, or renamed (#119).

---

## 8.0.2.56-pre
*2026-10-01* | Commit: [`d19ddfb90`](https://github.com/lemonpies/eve-o-preview/commit/d19ddfb90)

### Changed
- Process priority boosting tracks process ID and creation time in `EVE-O-Preview-priority.ledger`, ensuring EVE-O Preview resets priority only for clients it boosted itself (#120, #132).

---

## 8.0.2.55-pre
*2026-10-01* | Commit: [`4062f5903`](https://github.com/lemonpies/eve-o-preview/commit/4062f5903)

### Changed
- Internal architecture refactoring for cross-platform support and testability (platform abstraction layer). No user-visible behavior changes (#88).

---

## 8.0.2.54-pre
*2026-10-01* | Commit: [`920ea53d3`](https://github.com/lemonpies/eve-o-preview/commit/920ea53d3)

### Added
- Confirmation dialog when clicking **Remove program** on the **Other programs** tab (#105).

### Fixed
- Renaming an entry in **Other programs** propagates the new name to configured **Cycle Groups** lists (#105).
- Character `&` displays correctly in hotkey labels on the **Hotkeys** tab (#105).
- Other program entry names are capped at 256 characters (#105).

---

## 8.0.2.53-pre
*2026-10-01* | Commit: [`3665ef905`](https://github.com/lemonpies/eve-o-preview/commit/3665ef905)

### Fixed
- Properly disposes process handle objects and unregisters DWM thumbnails for closed client windows to prevent resource leaks (#89).
- CSV diagnostic log files exceeding 10 MB are automatically moved aside at startup to `<name>.old.csv` (#89).

---

## 8.0.2.52-pre
*2026-10-01* | Commit: [`35879fa32`](https://github.com/lemonpies/eve-o-preview/commit/35879fa32)

### Fixed
- Lazy minimize now triggers cleanly after switching focus back from non-EVE windows (#62).
- **Refresh all clients** hotkey properly restores minimized clients (#62).
- Pressing a cycle key immediately after a mouse click or Alt+Tab correctly determines the next client from the current front client (#62).
- Prevents late activation of a busy client from overriding a subsequent cycle keypress (#62).
- Hung client minimize calls are bounded to prevent application freezes (#62).

---

## 8.0.2.51-pre
*2026-09-30* | Commit: [`6749cc45e`](https://github.com/lemonpies/eve-o-preview/commit/6749cc45e)

### Fixed
- Cycle group hotkeys continue working correctly when the frontmost client logs off or closes (#52).

---

## 8.0.2.50-pre
*2026-09-30* | Commit: [`06c3ed313`](https://github.com/lemonpies/eve-o-preview/commit/06c3ed313)

### Fixed
- Newly created thumbnails and overlays never steal foreground window focus when appearing (#50).

---

## 8.0.2.49-pre
*2026-09-30* | Commit: [`0d0f7642`](https://github.com/lemonpies/eve-o-preview/commit/0d0f7642)

### Added
- **Other programs** tab: configure non-EVE windows (e.g. web browsers listed in `ExecutablesToPreview`) by entry name, title matching rules, or AppUserModelID (#41).

### Fixed
- Handover focus handling on Ctrl+click thumbnail minimize (#41).

---

## 8.0.2.48-pre
*2026-09-30* | Commit: [`45b946d4`](https://github.com/lemonpies/eve-o-preview/commit/45b946d4)

### Fixed
- Mitigated late client activation steals during rapid cycle switching (#40).

---

## 8.0.2.42-pre
*2026-09-24* | Commit: [`0a364bd1`](https://github.com/lemonpies/eve-o-preview/commit/0a364bd1)

### Added
- Integrated **Keep place: resume after this group's last client** option per cycle group in the **Hotkeys** tab.
- Integrated profile switching hotkeys (**Profiles** tab).

---

## 8.0.2.41-pre
*2026-09-24* | Commit: [`3674894f0`](https://github.com/lemonpies/eve-o-preview/commit/3674894f0)

### Changed
- Extended stack pre-stacking and z-order sorting to handle multiple cycle groups and dedicated FC/client hotkeys simultaneously.

---

## 8.0.2.39-pre
*2026-09-24* | Commit: [`cbe4f28b9`](https://github.com/lemonpies/eve-o-preview/commit/cbe4f28b9)

### Added
- Added **No animation (EVE clients only)** (`NoAnimationEve`) setting to disable window minimize/restore transition animations specifically for EVE client windows using DWM per-window attributes.

---

## 8.0.2.38-pre
*2026-09-24* | Commit: [`19371a16d`](https://github.com/lemonpies/eve-o-preview/commit/19371a16d)

### Added
- Added **Unminimize the next client in the cycle** (`UnminimizeNextInCycle`) option on the **General** tab to pre-restore predicted cycle target clients in the background.

---

## 8.0.2.37-pre
*2026-09-24* | Commit: [`287926de9`](https://github.com/lemonpies/eve-o-preview/commit/287926de9)

### Added
- Initial implementation of mouse release gating (`CycleWaitForMouseRelease`) to prevent lost mouse clicks during client switching.
- Initial implementation of built-in CPU and GPU process priority boosting (`PriorityBoostEnabled`) for active and next-in-cycle clients.
