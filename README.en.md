# Silksong Coop · Coop Assist for Hollow Knight: Silksong

English · [简体中文](README.md)

A co-op enhancement package for small-group play in *Hollow Knight: Silksong*. SSMP provides the networking; Coop Assist adds progress sharing, borrowing and a rosary ledger, cocoon spectating, teammate travel, appearance settings and reconnect recovery.

## Current version

| Item | Version |
| --- | --- |
| Game | **1.1.33502** (Sea of Sorrow DLC) · Unity 6000.0.61f1 |
| Coop Assist | **0.4.0-standard** · `20261227-sea-of-sorrow` |
| SSMP | **0.5.38.1** (official 0.5.38 + bundled patch) |
| Bundled DebugMod | **1.2.4** |

> Every player must use the same build. Coop Assist 0.3.3 and older, stock SSMP 0.5.38 and SSMP 0.4.142 are refused at the handshake. **Replacing only the Coop Assist DLL cannot upgrade this release.**

## Quick install

1. Make sure the game is **1.1.33502**, then close it.
2. Download `SSMP-Enhanced-0.4.0-standard.zip` from [Releases](https://github.com/KyMi-22/SSMP-Enhanced/releases).
3. Copy `BepInEx/`, `.doorstop_version`, `doorstop_config.ini` and `winhttp.dll` from the archive into the game root, next to `Hollow Knight Silksong.exe`, overwriting old files.
4. After starting the game, the mod list should show `Silksong Coop Assist (Standard): 0.4.0`, `SSMP 0.5.38.1` and `DebugMod 1.2.4`.

**Updating from 0.3.3:** overlay `Silksong-Coop-0.4.0-standard-update.zip` on the game root. It updates SSMP, Coop Assist, BouncyCastle and DebugMod together. The full release also works as an overlay and contains all runtime files.

The archive already includes BepInEx 5.4.23.4, ModMenu 0.8.0 with Chinese localization, I18N 1.1.1, Modlist 0.3.1, UnityHelper 1.2.0, WavLib 1.1.9, the skin loader and the AaXuanYuanTi font. SSMP's `cert.cer`, `key.pem` and authorization lists are generated on the first host start and are not shipped. See the [install guide](hotreload-docs/Install.md) (Chinese) for details and rollback.

## Controls

| Key | Action |
| --- | --- |
| **F1** | Open/close the rosary ledger while alive |
| **F5** | Return to the bench while cocooned (native controller binding kept) |
| **F6** | Choose a teammate to travel to |
| **F7** | Co-op panel: hotkeys, skins, HUD, name styles, borrowing switch |
| **F8** | Safe escape while alive |
| **F9** | Guest at a bench: align resources with the host snapshot |
| **F10 / F11 / F12** | Set / travel to / delete a personal waypoint |
| Quick-map key (hold) | View while cocooned; **↑ / ↓** cycles you and living teammates in the same scene |

Most bindings can be changed in F7 or the native co-op menu; Esc, F2, F7 and the active escape key stay reserved. Travel, waypoint and recovery results appear in the game's own chat. The bottom-left notice keeps sync instructions only.

## Features

- **Shared progress:** joining aligns story, wishes, maps and equipment unlocks, then keeps wishes, maps and equipment in sync. Guests can press **F9** at a bench for the host's resources. Personal rosaries, rosary strings, ledger and crest loadout stay yours.
- **Borrowing:** when short on rosaries, borrow the difference from a teammate at the shop. Pick with **↑ / ↓**, confirm with **Enter**, leave with **Esc**. The lender gets the same prompt; on approval funds move immediately and the purchase resumes when the original item and prompt are still active.
- **Rosary ledger:** every debt can be repaid individually. Loans fall overdue after **10 minutes** of shared online time, add **3 rosaries** for every further **10 minutes**, and use loose rosaries first. Clocks freeze offline and reconcile after reconnect.
- **Cocoon and story:** hold the quick-map key while cocooned; **↑ / ↓** cycles only you and living teammates in the same scene. The whole room is lit while waiting and restored after rescue. Native cutscenes are kept with trigger-edge tolerance.
- **Team tools:** F6 teammate travel, F5 cocoon-to-bench, F8 safe escape and F10–F12 personal waypoints. Travel and waypoint results use the game's chat.
- **Look and feel:** F7 edits name colour, Chinese/Latin name fonts, HUD and skins. The low-latency option now only caps native correction time at high RTT; SSMP 0.5.38's own prediction and carrier handling always remain in control.

## What changed in 0.4.0

- **Sea of Sorrow:** the progress catalog was rebuilt from the 1.1.33502 assets: **662 scenes, 5,124 persistent records, 101 wishes, 244 pickups and 112 player fields**, including the new Reelbug collection board and its quest dependencies.
- **Maps and resources:** shared maps now cover **34 regions + hasQuill** with 64-bit flags, including six Pharloom Bay maps; Reelbugs and Mementos board progress were added.
- **New SSMP extension channel:** upstream 0.5.37 removed the `SSMP.Api.*` addon API. The bundled SSMP 0.5.38.1 adds eight dedicated slots by patch without exposing a public API again; old builds and stock 0.5.38 are isolated at the handshake.
- **Less cache and fragmentation:** each slot holds at most 32 KiB / 128 frames and each peer gets an 8 MiB outbox. Single state values coalesce to the latest; collections keep FIFO order and retry on backpressure. Large saves are no longer padded to 64 KiB and are sent in bounded frames of about 16 KiB.
- **Cleanup:** retired the conflict-prone player-only interpolation replacement and hit-feedback retry; kept the 60 Hz sampling correction and the native 250 ms idle heartbeat. DebugMod was updated to 1.2.4.

## Skins

The release contains **no skins** (the 11 skin sets total about 2.44 GiB, above GitHub's per-file limit). Put a **Customizer-style pack** under `Hollow Knight Silksong_Data/Mods/Customizer/<pack name>`; the bundled loader can pick it from the main menu or F7.

## Build from source

- Game **1.1.33502**, default path `D:\Game\Hollow Knight Silksong` (use `tools/Build.ps1 -GameRoot` for another path)
- **SSMP 0.5.38.1** (official 0.5.38 plus the [patch](patches/ssmp-0.5.38.1-coopassist.patch)) and **ModMenu 0.8.0** installed in that game folder
- .NET SDK 9.0.315; 64-bit Python 3.8+ for regression; UnityPy 1.25.4 to regenerate the catalog
- The AaXuanYuanTi font at `assets/Fonts/AaXuanYuanTi-2.ttf`, or in the game folder's coop package; see [assets/Fonts/README.md](assets/Fonts/README.md)

```powershell
tools/Build.ps1       # build Coop Assist
tools/Test.ps1        # full regression
tools/Audit.ps1       # native binding and pin audit
tools/Export-Release.ps1
```

The SSMP patch adds only eight bounded slots, internal accessors needed by the bundled Coop Assist assembly and a fourth version component. See [patches/README.md](patches/README.md) and `tools/Build-SSMP.ps1`. Regenerate the catalog with `tools/Export-ProgressCatalog.ps1`. `build/`, `dist/`, `downloads/` and vendored upstream snapshots are git-ignored; release archives live under [Releases](https://github.com/KyMi-22/SSMP-Enhanced/releases).

## Documentation

| Document | Contents |
| --- | --- |
| [Install guide](hotreload-docs/Install.md) | Install, update, rollback and full operations (Chinese) |
| [0.4.0 iteration brief](Iteration-Brief-0.4.0-standard.md) | Migration, DLC adaptation, maintenance and network cache (Chinese) |
| [Validation record](hotreload-docs/Validation-0.4.0-standard.md) | Automated checks, startup smoke, hashes and remaining live tests |
| [Third-party notices](THIRD-PARTY.md) | Dependency versions, sources, patch and licenses |

Build, full regression and the native interface audit pass, and the main-menu startup smoke test passed. **Two-player live multiplayer acceptance is still pending.**

## License

The Coop Assist source, tests, tools and documentation are [MIT licensed](LICENSE). Bundled third-party components keep their own licenses; SSMP 0.5.38.1 is built from LGPL-2.1 upstream source with the patch in this repository.
