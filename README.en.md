# Silksong Coop · Coop Assist for Hollow Knight: Silksong

English · [简体中文](README.md)

Silksong Coop is a co-op enhancement package for small-group play in *Hollow Knight: Silksong*. SSMP provides the networking; Coop Assist adds progress sharing, teammate help, cocoon spectating, teammate travel and appearance settings on top of the native flow. Target baseline: game **1.1.33502 (Sea of Sorrow DLC)**, Unity **6000.0.61f1**, and the bundled **SSMP 0.5.38.1**.

Current release: **`0.4.0-standard`**, revision **`20261227-sea-of-sorrow`**. The network handshake uses SSMP's `0.5.38.1` identity; the BepInEx version of Coop Assist is `0.4.0`. All players must run the same build: 0.3.3 and older, stock SSMP 0.5.38 and SSMP 0.4.142 are explicitly refused at the handshake. Download `SSMP-Enhanced-0.4.0-standard.zip` from [Releases](../../releases) and drop its contents into the game folder — see below.

## Install

1. Game must be version **1.1.33502**. Close the game.
2. Unzip `SSMP-Enhanced-0.4.0-standard.zip` and copy `BepInEx/`, `.doorstop_version`, `doorstop_config.ini` and `winhttp.dll` into the game root, next to `Hollow Knight Silksong.exe`.
3. Start the game. The mod list should show `Silksong Coop Assist (Standard): 0.4.0`, `SSMP 0.5.38.1`, and `DebugMod 1.2.4`.
4. Check that every player's version and revision match before joining.

The archive already contains BepInEx 5.4.23.4, the patched SSMP 0.5.38.1, ModMenu 0.8.0 with its Chinese localization, DebugMod 1.2.4, I18N 1.1.1, Modlist 0.3.1, UnityHelper 1.2.0, WavLib 1.1.9, the skin loader and the AaXuanYuanTi font. Nothing else to install, and no game files are included. SSMP's per-install security files (`cert.cer`, `key.pem`, `ban`/`whitelist` lists) are generated on first host start and are intentionally not shipped. See the [install guide](hotreload-docs/Install.md) for the Chinese update and rollback instructions.

## Features

- **Borrowing.** When you cannot afford an item, pressing buy opens a centered dialog: borrow the shortfall from a teammate, pick a lender with **↑ / ↓**, confirm with **Enter** or cancel with **Esc**. The dialog shows the price, your current rosaries and the amount to borrow. The lender sees the same dialog; on approval their rosaries drop, yours rise, and the debt is recorded in the ledger. The purchase can resume automatically while the original item and prompt are still active. Some shops and changed prompts require you to confirm again. If the lender declines or is short, you return to the item list with a notice. Hosts can turn borrowing off in **F7** (on by default); pooling the shortfall stays available. Paid benches only ever pool, never borrow. If the borrower goes offline before confirming receipt, the lender's funds stay reserved until the two players reconnect and reconcile the saved outcome.
- **Rosary ledger.** Opens with **F1** while alive (rebindable). Every debt row has a repay button. Loans fall overdue after **10 minutes**, and that clock only runs while **both players are online**: leaving the room or logging off freezes the remaining time and the overdue timer; every further **10 minutes** adds another **3 rosaries**. Once overdue, loose rosaries are handed back to the lender automatically, and rosaries picked up later repay first. Rosary strings are yours to break.
- **Shared progress, personal resources.** Joining aligns story, wishes, maps and equipment unlocks; wishes, maps and equipment keep syncing while online. Guests who want the host's normal resources can sit at a bench and press **F9**. Personal rosaries, strings, ledger and current crest loadout stay yours. The 0.4.0 catalog was regenerated from the 1.1.33502 assets: 662 scenes, 5,124 persistent records, and the Sea of Sorrow wishes, six new map regions and Reelbug collection board are included.
- **Cocoon and story.** While cocooned, use the game's own quick-map binding to hold the map open. **↑ / ↓** cycles between you and living teammates **in the same scene**. The whole room is lit during the wait (including your own cocoon view) and restored on rescue; cross-scene spectating was removed, and a teammate who leaves the scene returns you to your own view. Native cutscene flow is kept with trigger-edge tolerance.
- **Team conveniences.** **F5** cocoon-to-bench, **F6** teammate travel, **F8** safe escape, **F10 / F11 / F12** set, use and delete a personal waypoint. **F7** opens the coop panel for hotkeys, skins, HUD and name styles; any keyboard key can be bound as long as it does not collide. Teammate travel and waypoint messages are reported through the game's own chat. The low-latency option now only caps native visual correction time at high RTT; SSMP 0.5.38's own prediction and carrier handling always stay in control.
- **Bounded multiplayer queues.** Coop Assist appends eight dedicated slots to SSMP update packets (each direction still fits one `uint` flag). A slot holds at most 32 KiB / 128 frames; each peer has an 8 MiB outbox that coalesces single state values to the latest, keeps collections FIFO, and retries later on backpressure instead of overflowing the two-byte packet length. Large snapshots are no longer padded to 64 KiB; they are split into bounded frames, with four incomplete transfers per receiver and a 45 s timeout. See the [iteration brief](Iteration-Brief-0.4.0-standard.md) (Chinese).

## Skins

This release contains **no skins** (the 11 bundled skin sets are ~2.44 GiB, above GitHub's per-file limit, and are not published here). For a different look, **Customizer-style skin packs** work best: place a pack under `Hollow Knight Silksong_Data/Mods/Customizer/<pack name>`. The loader (`BepInEx/plugins/SkinLoader`) ships with the archive and can be used from the main menu or the F7 panel.

## Building from source

Requirements:

- Game **1.1.33502**, default path `D:\Game\Hollow Knight Silksong` (use `tools/Build.ps1 -GameRoot` for another location)
- **SSMP 0.5.38.1** (official 0.5.38 plus the tracked extension-slot [patch](patches/ssmp-0.5.38.1-coopassist.patch)) and **ModMenu 0.8.0** installed in that game folder
- .NET SDK 9.0.315 (the scripts use Roslyn's `csc`; rebuilding SSMP additionally needs the `Silksong.GameLibs` NuGet reference package)
- 64-bit Python 3.8 or later (the regression suite uses it for loopback DTLS tests in the game's Mono runtime; regenerating the catalog also needs UnityPy 1.25.4)
- The full regression suite also uses the pinned SSMP 0.5.38.1 snapshot in `upstream-release/` for native binding and packet checks
- AaXuanYuanTi font: put it at `assets/Fonts/AaXuanYuanTi-2.ttf`, or have the coop package installed in the game folder (it ships the font). See [assets/Fonts/README.md](assets/Fonts/README.md).

SSMP 0.5.38.1 is rebuilt from upstream `v0.5.38` with the [patch](patches/ssmp-0.5.38.1-coopassist.patch): it only appends the eight bounded Coop Assist slots, friend-assembly accessors and a fourth version component. It does **not** use the `SSMP.Api.*` addon API removed by upstream 0.5.37. See [patches/README.md](patches/README.md) and `tools/Build-SSMP.ps1`.

Pipeline: `tools/Build.ps1` → `tools/Test.ps1` → `tools/Audit.ps1` → `tools/Export-Update.ps1`. `tools/Export-Release.ps1` builds the full runtime zip from the clean `dist/Silksong-Coop-Enhanced-0.4.0-standard` template (or `-TemplateRoot`). `tools/Export-ProgressCatalog.ps1` regenerates the embedded catalog from the current game assets.

## Repository layout

**Tracked**: `src/` (mod source), `tests/`, `tools/` (build, regression, audit, catalog and packaging), `assets/ProgressSyncCatalog.json`, `patches/` (SSMP patch and rebuild notes), `hotreload-docs/`, `skins-docs/`, and the README/brief at the root.

**Local only, git-ignored**: `build/`, `dist/`, `downloads/`, and the vendored third-party snapshots `upstream-*`, `modmenu-*`, `debug-*`, `i18n-source/`, `modlist-source/`. The build scripts fall back to the installed game files when those are missing.

**Release artifacts**: `tools/Export-Release.ps1` produces `dist/SSMP-Enhanced-<version>.zip` (BepInEx plus the doorstop files, with the freshly built DLL and font verified inside) and that is what gets attached to a Release. `tools/Export-Update.ps1` produces `Silksong-Coop-0.4.0-standard-update.zip` containing the new SSMP, Coop Assist, DebugMod 1.2.4, font, third-party notice and validation record for players updating from 0.3.3.

## Development principles

**Quality**: purchases, rescues, story triggers, scene transitions and saves reuse the game's own flow. Charges, refunds, disconnects and reconnects are verified first; persistent state changes check item counts and acquisition flags, and every delivery stays rollback-capable.

**Efficiency**: reusable actions share one entry point; sync sends changes in batches; cross-scene camera frames are gone. Build, regression, native-interface audit and packaging all run through the existing scripts.

**Co-op experience**: teammates should be easy to work with while keeping their own wallet, loadout and habits. Explicit consent, confirmation and in-game feedback tell players what happens next.

## Testing and history

The [iteration brief](Iteration-Brief-0.4.0-standard.md) (Chinese) tracks the version migration, Sea of Sorrow adaptation, code maintenance and cache changes. The [validation record](hotreload-docs/Validation-0.4.0-standard.md) separates automated checks, the main-menu startup smoke test and the still-pending live multiplayer acceptance. The previous [0.3.3 brief](Iteration-Brief-0.3.0-standard.md) is kept as a historical snapshot. Build, full regression and native-interface audit pass; **two-player live play still needs item-by-item acceptance**.

Tooling: [build](tools/Build.ps1) · [rebuild SSMP](tools/Build-SSMP.ps1) · [full regression](tools/Test.ps1) · [native interface audit](tools/Audit.ps1) · [release package](tools/Export-Release.ps1) · [update package](tools/Export-Update.ps1) · [full package](tools/Export-Package.ps1) · [progress catalog](tools/Export-ProgressCatalog.ps1).

## License

The Coop Assist source code, tests, tools and documentation in this repository are [MIT licensed](LICENSE). Third-party components bundled in the release archive (SSMP, BepInEx, ModMenu, DebugMod, I18N, Modlist, UnityHelper, WavLib, UnityDoorstop, BouncyCastle, the AaXuanYuanTi font and any skin art) keep their own licenses; versions and sources are listed in [THIRD-PARTY.md](THIRD-PARTY.md). The bundled SSMP 0.5.38.1 is built from upstream LGPL-2.1 source with this repository's patch, which is provided alongside the rebuild instructions.
