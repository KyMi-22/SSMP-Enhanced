# Silksong Coop · Coop Assist for Hollow Knight: Silksong

English · [简体中文](README.md)

A co-op enhancement package for small-group play in *Hollow Knight: Silksong*. SSMP provides the networking; Coop Assist adds progress sharing, borrowing and a rosary ledger, cocoon spectating, teammate travel, appearance settings and reconnect recovery.

## Current version

| Item | Version |
| --- | --- |
| Game | **1.1.33502** (Sea of Sorrow DLC) |
| Coop Assist | **0.4.0-standard** |
| Bundled SSMP | **0.5.38.1** |
| Bundled DebugMod | **1.2.4** |

Every player must use the same package. **0.4.0 cannot connect to 0.3.3 or older.**

## Quick install

1. Make sure the game is **1.1.33502**, then close it.
2. Download `SSMP-Enhanced-0.4.0-standard.zip` from [Releases](https://github.com/KyMi-22/SSMP-Enhanced/releases).
3. Copy `BepInEx/`, `.doorstop_version`, `doorstop_config.ini` and `winhttp.dll` from the archive into the game root, next to `Hollow Knight Silksong.exe`, overwriting old files.
4. After starting the game, the mod list should show `Silksong Coop Assist (Standard): 0.4.0`, `SSMP 0.5.38.1` and `DebugMod 1.2.4`.

**Updating from 0.3.3:** overlay `Silksong-Coop-0.4.0-standard-update.zip` on the game root. It updates SSMP, Coop Assist, BouncyCastle and DebugMod together. The full release also works as an overlay.

The archive already includes BepInEx 5.4.23.4, ModMenu 0.8.0 with Chinese localization, I18N 1.1.1, Modlist 0.3.1, UnityHelper 1.2.0, WavLib 1.1.9, the skin loader and the AaXuanYuanTi font. See the [install guide](hotreload-docs/Install.md) (Chinese) for details and rollback.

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

Most bindings can be changed in F7 or the native co-op menu; Esc, F2, F7 and the active escape key stay reserved.

## Features

- **Shared progress:** joining aligns story, wishes, maps and equipment unlocks, then keeps wishes, maps and equipment in sync. Guests can press **F9** at a bench for the host's resources. Personal rosaries, rosary strings, ledger and crest loadout stay yours.
- **Borrowing:** when short on rosaries, borrow the difference from a teammate at the shop. Pick with **↑ / ↓**, confirm with **Enter**, leave with **Esc**. The lender gets the same prompt; on approval funds move immediately and the purchase resumes when the original item and prompt are still active.
- **Rosary ledger:** every debt can be repaid individually. Loans fall overdue after **10 minutes** of shared online time, add **3 rosaries** for every further **10 minutes**, and use loose rosaries first. Clocks freeze offline and reconcile after reconnect.
- **Cocoon and story:** hold the quick-map key while cocooned; **↑ / ↓** cycles only you and living teammates in the same scene. The whole room is lit while waiting and restored after rescue. Native cutscenes are kept.
- **Team tools:** F6 teammate travel, F5 cocoon-to-bench, F8 safe escape and F10–F12 personal waypoints. Travel and waypoint results use the game's chat.
- **Look and feel:** F7 edits name colour, Chinese/Latin name fonts, HUD and skins. The low-latency option caps smooth correction at high latency.

## What changed in 0.4.0

- Adapted to **Hollow Knight: Silksong 1.1.33502 (Sea of Sorrow)**: progress sync and shared maps cover the new areas, wishes and Reelbug collection board.
- Bundled **SSMP 0.5.38.1** reduces sync caches and unnecessary fragmentation, and improves large-save transfer.
- Bundled **DebugMod 1.2.4** adds support for the new content and fixes compatibility issues.

## Skins

Use **Customizer-style skin packs**. Put a pack under `Hollow Knight Silksong_Data/Mods/Customizer/<pack name>`, then choose it from the main menu or the F7 panel.

Each player chooses their own skin and UI; teammates see a character using that player's choice. **Both players need the same skin resources installed** to see the chosen look. Your own HUD does not follow a teammate's skin.

## More information

- [Install guide](hotreload-docs/Install.md): install, update, rollback and full operations (Chinese)
- [0.4.0 change notes](Iteration-Brief-0.4.0-standard.md): migration, adaptation and changes (Chinese)
- [Third-party notices](THIRD-PARTY.md): bundled versions, sources and licenses
- Developers: see [DEVELOPING.md](DEVELOPING.md) for build and patch notes

## License

The Coop Assist source, tests, tools and documentation are [MIT licensed](LICENSE). Bundled third-party components keep their own licenses.
