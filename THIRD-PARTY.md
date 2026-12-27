# 第三方组件与资产

本仓库只包含 Coop Assist 自己的源码、测试、工具和文档。运行时依赖的第三方组件**不随仓库分发**，需要按下面的版本自行安装；发布包里的二进制由这些项目再分发而来，各自保留原授权。

| 组件 | 版本 | 授权 | 来源 | 仓库内是否有 |
| --- | --- | --- | --- | --- |
| SSMP（Silksong Multiplayer） | **0.5.38.1**（官方 0.5.38 + `patches/ssmp-0.5.38.1-coopassist.patch`；SHA-256 钉在 `ExpectedSsmp`） | LGPL-2.1 | [Candy-649/SSMP](https://github.com/Candy-649/SSMP) `v0.5.38` + [本仓库补丁](patches/README.md) | 补丁与重建说明有，完整上游源码/二进制否 |
| ModMenu | 0.8.0（2026-12-27 检查为最新） | 见上游仓库 | [silksong-modding/Silksong.ModMenu](https://github.com/silksong-modding/Silksong.ModMenu) | 否 |
| BepInEx | 5.4.23.4 | LGPL-2.1 | BepInEx 官方发布 | 否 |
| Harmony（0Harmony） | 随 BepInEx 5 | MIT | BepInEx / HarmonyX | 否 |
| BouncyCastle.Cryptography | 随 SSMP 0.5.38.1 发布 | MIT | BouncyCastle | 否 |
| UnityDoorstop | 4.4.1 | LGPL-2.1 | [NeighTools/UnityDoorstop](https://github.com/NeighTools/UnityDoorstop) | 否 |
| DebugMod | **1.2.4**（2026-12-15，已从 1.1.2 升级） | 见上游仓库 | [hk-speedrunning/Silksong.DebugMod](https://github.com/hk-speedrunning/Silksong.DebugMod) | 否 |
| I18N | 1.1.1（2026-12-27 检查为最新） | 见上游仓库 | [silksong-modding/Silksong.I18N](https://github.com/silksong-modding/Silksong.I18N) | 否 |
| Modlist | 0.3.1（2026-12-27 检查为最新） | 见上游仓库 | [silksong-modding/Silksong.ModList](https://github.com/silksong-modding/Silksong.ModList) | 否 |
| UnityHelper | 1.2.0（2026-12-27 检查为最新） | 见上游仓库 | silksong-modding | 否 |
| WavLib | 1.1.9（2026-12-27 检查为最新） | 见上游仓库 | SFGrenade | 否 |
| SkinLoader / Customizer | 随旧整合包沿用（加载日志显示 `Customizer 0.1.0`、`CustomizerT2DOnly 2.0.0`）；Thunderstore 的 SilksongCustomizer 最新为 1.0.0 | 各自作者授权 | RatherChaotic 等 | 否 |
| Aa轩辕体（AaXuanYuanTi-2.ttf） | 2 | 需单独确认再分发授权 | Aa 字库 | 源码仓库不含，随 Releases 的发布包分发 |
| 皮肤与 FieryHornet 过场资源 | 11 套 | 各自作者授权 | 随完整包分发，不在仓库 | 否 |

## 2026-12-27 依赖检查

- **SSMP**：GitHub 最新正式版为 `v0.5.38`（2026-12-26）；上游已有未发布的 `0.5.39` 提交，未采用未发布代码。0.5.37 已移除 `SSMP.Api.*` Addon API 与 `/addon`，本版随包 SSMP 0.5.38.1 只保留本仓库补丁的有界扩展槽，版本第四位使官方 0.5.38 / 旧 0.4.142 在握手阶段失败。
- **DebugMod**：已从 1.1.2 同步到 `1.2.4`（2026-12-15）；1.2.4 修复了 1.1 奖励和 DLC 物品/新 Boss 支持。
- **ModMenu 0.8.0、I18N 1.1.1、Modlist 0.3.1、UnityHelper 1.2.0、WavLib 1.1.9**：检查时均为最新，不升级。
- **SilksongCustomizer**：Thunderstore 最新 1.0.0；随包皮肤加载器保持现有可运行版本，未随 DLC 迁移重打。

## 发布时要注意

- **完整包不再上传 GitHub。** 它含 11 套皮肤（`Hollow Knight Silksong_Data/Mods/Customizer`，约 2.44 GiB），超过 GitHub Release 单文件 2 GiB 的上限；需要的话拆成多个分卷或另找托管。主发布包 `SSMP-Enhanced-<版本>.zip` 约 24 MiB。
- 发布包内已含 SSMP/ModMenu/DebugMod 等二进制，按各自授权随包分发；仓库里保留了授权说明与上游来源。SSMP 0.5.38.1 是修改版，补丁、适用源码版本与重建脚本见 [patches/README.md](patches/README.md)；分发时请一并提供补丁和上游对应源码的获取方式。
- 皮肤、WebM 等素材需要在发布说明里标明来源与授权，或只随本地整合包分发。

## 本项目的游戏基线

- 游戏：**1.1.33502**（Sea of Sorrow / 悲恸之海 DLC；Unity 6000.0.61f1）
- SSMP：**0.5.38.1**（补丁版；`ExpectedSsmp` 校验的是二进制哈希，换版本必须先改这个常量并重跑 `tools/Audit.ps1`）
- 进度目录：`assets/ProgressSyncCatalog.json`，Assembly-CSharp SHA-256 `38B721584AC2B205BF0771A55DEF07F93C1E6270E1CC2927EAB078DE803A2139`
- 联机握手标识：SSMP `ModVersion.Short` = `0.5.38.1`；Coop Assist BepInEx 版本 `0.4.0`
