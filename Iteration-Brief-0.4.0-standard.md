# Silksong Coop 迭代简报（0.4.0-standard）

截至 **2026-12-27（Asia/Shanghai）**。本文是本轮版本迁移的交付说明；上一版 [0.3.3 简报](Iteration-Brief-0.3.0-standard.md) 保留为历史快照。

## 当前状态

| 项目 | 已核实状态 |
| --- | --- |
| 项目定位 | 《空洞骑士：丝之歌》小队合作联机增强；SSMP 负责基础联机，Coop Assist 扩展队伍协作、个人设置和故障恢复。工作区 `D:/Game/Hollow Knight Silksong-Mod`。 |
| 基线 | 游戏 **1.1.33502**（Sea of Sorrow / 悲恸之海 DLC，Unity 6000.0.61f1）；随包 **SSMP 0.5.38.1**（官方 0.5.38 + 扩展槽补丁）；Coop Assist **0.4.0-standard**，修订 **20261227-sea-of-sorrow**。 |
| 交付包 | `dist/SSMP-Enhanced-0.4.0-standard.zip` **14,701,340 字节**，SHA-256 `D6A4A3B4…5F4572AC0`（仅含 BepInEx 与 doorstop 四个文件；不含游戏本体与皮肤）；`dist/Silksong-Coop-0.4.0-standard-update.zip` **13,570,099 字节**，SHA-256 `E2AA00CB…9BB89F07`（覆盖升级：SSMP、Coop Assist、BouncyCastle、DebugMod 1.2.4、字体、文档）。**全员必须一起换版**。 |
| 联机版本 | SSMP `ModVersion.Short` 变为 **0.5.38.1**。官方 0.5.38（`0.5.38`）、旧 SSMP 0.4.142、Coop Assist 0.3.3 及更早版本都在握手阶段被拒绝；Coop Assist 自身再用 `ExpectedSsmp` SHA-256 钉住补丁 DLL。 |
| 验证结论 | `tools/Build.ps1` → `tools/Test.ps1` → `tools/Audit.ps1` 全部通过（见 [验证记录](hotreload-docs/Validation-0.4.0-standard.md)）；2026-12-27 在本机 1.1.33502 启动至主菜单，日志确认 SSMP 0.5.38.1、DebugMod 1.2.4 与 Coop Assist 0.4.0 加载并绑定 SSMP。**尚未进行双人实机联机验收**，`GameTested` 仅指启动冒烟。 |
| 附属 Mod 检查（2026-12-27） | SSMP 最新正式版 0.5.38（12-26）；DebugMod 从 1.1.2 升到 **1.2.4**（12-15，DLC 新物品与新 Boss 支持）。ModMenu 0.8.0、I18N 1.1.1、Modlist 0.3.1、UnityHelper 1.2.0、WavLib 1.1.9、SilksongCustomizer 1.0.0 均已是检查时的最新版本，不升级。 |

## 本轮修改明细

| 模块 | 当前行为 | 为何这样改 |
| --- | --- | --- |
| 版本握手与随包 SSMP | 官方 0.5.37 起删除了 `SSMP.Api.*` Addon API。本版用 `patches/ssmp-0.5.38.1-coopassist.patch` 从 0.5.38 重建 `SSMP 0.5.38.1`：在客户端/服务端 `ClientUpdatePacketId`、`ServerUpdatePacketId` 尾部各追加 8 个 `CoopAssist*` 槽，增加有界 `CoopAssistPacketData` 与 `QueueCoopAssist`；`ModVersion.Short` 带第四位，官方 0.5.38 与旧版不会混入。 | 不再依赖已删除的公开扩展接口，同时保留官方 0.5.38 对 DLC 的修复、传输重写和新的 0.5.38.1 版本隔离。 |
| 新版联机封包 | 8 个 `AssistPacket` 顺序固定为 HostAnchor、Appearance、TeamTravel、HostSnapshot、NameStyle、SharedMaps、Rosaries、Equipment；每方向枚举仍只有 31 / 27 个值，标志位仍是 1 个 `uint`。槽上限 32 KiB / 128 帧、单帧 ≤32 KiB；每方向 `QueueCoopAssist` 失败只表示“当前槽放不下”，由发件箱下一帧重试。 | 枚举与 `uint` 位图都保持原宽度；用 SSMP 自己的可靠重发、顺序和拥塞控制，无需第二套 UDP/分片协议。 |
| 网络缓存 / 背压 | `AssistSender` 每个对端维护有界发件箱（8 MiB）：`SendSingleData` 合并为最新一条（按对端+kind），集合按 FIFO；块满时保留队列并在下一 tick 重试；超过上限先丢可重建的状态类数据，再计数丢弃。`Reset()` 随断线释放。`AssistReceiver` 每端最多 4 个未完成传输、45 秒过期，完整后才交给业务 handler。 | 避免旧做法把大结构塞进同一个更新包、或反复重发过期心跳；把缓存占用、重复数据与“不必要碎片”都限制在上界内。 |
| 大存档 / 碎片 | `HostSnapshotMessage.FromJson` 去掉“小存档补齐到 64 KiB”；普通消息单帧，大存档按约 16 KiB 有界帧拆分（最多 600 帧），每槽可放 2 帧，4 MiB 上限。`AssistSender.SendChunkData` 现在走同一套有界帧，不再调用被上游删除的 `ChunkAddonPacketBuilder`。 | 小存档不再无故多出几十个网络片；大存档仍能在 30 秒期限内完整送达，单包两字节长度永不溢出。 |
| Sea of Sorrow 进度目录 | `tools/Export-ProgressCatalog.ps1/.py` 从当前游戏重新生成目录：662 个场景、5,124 条持久记录、101 个祈愿、244 个拾取、112 个 `PlayerDataFields`（含 ReelbugsDeposited、BelltownCouriersOpenedBay、UnlockedBaySubmersible 等新字段）。新增 `ReelbugListQuestTarget` 计数映射到 `ReelbugsDeposited` + `Collectables`；游戏版本/Unity 版本/Assembly SHA 改为从游戏现读。`ProgressSyncCatalog.Parse` 锁定 1.1.33502。 | 1.1.33502 新增 72 个场景和 19 个 Bay / Sea 相关祈愿；旧硬编码版本号会把新存档判成不兼容。 |
| DLC 地图与资源 | `SharedMapProgress.Flags` 扩为 64 位（34 个区域地图 + hasQuill；新增 HasBayTownMap、HasBaySeaMap、HasBayFortMap、HasBlueIslandMap、HasBayGalleonMap、HasBayKelpForestMap）。`SharedMapMessage` 用 `ulong`；`NativeMapBridge.Owned/Grant/Flags/Apply` 全部按 35 位；`HostResourceSync.Resources` 增加 `ReelbugsDeposited`、`MementosDeposited`。进度/存档原生 Merge 使用 1.1.33502 且从 `SaveDataUtility.MANUAL_REVISION_BREAK` 读取 revision 32850。 | 旧 32 位掩码装不下 6 张新图，旧 1.0.30000 / 28104 也会误导原生兼容性合并。 |
| 上游内部接口迁移 | `SsmClient` / `SsmServer` 小适配层替换 `IClientApi` / `IServerApi`；玩家数据改用新 `ClientPlayerData`，服务器玩家用新 `IServerPlayer`，`ClientManager` 恢复本插件所需的 Players/GetPlayer/ModSettings/MapManager 访问器和玩家断开/进出场景事件（随包 SSMP 内部可见）；地图查询改 `GetMapObject` / `TryGetMapEntry`，聊天框改 `ChatBox`。 | 上游把多数管理器改成 internal 且删了公开 wrappers；只给随包 friend 程序集开放所需成员，不重新公开整个 API。 |
| 旧逻辑清理与稳定性 | 删除 `HitFeedbackRepairs`（0.5.38 已改为单次发送，旧 `0.1s` 重试补丁与字段不再存在）；退役覆盖原生预测的 `PlayerMotionFilter` 安装，只保留首处 16 ms 采样门修成 60 Hz、并保留原生 250 ms 静止心跳；`ReleaseHold` 改为无参调用；移除 `_noHostSlot` 无效重置；剧情触发参数改成新 `(triggers, ClientPlayerData)`；场景切换沿用 SSMP 新 `HostTransfer` 并修复子场景名；场景/Boss 的事件调用随新签名对齐；`TryAttachToSsm` 有失败保护，不把异常刷屏。 | 避免旧补丁在 0.5.38 上抛 `MissingMethod/field` 导致整个插件加载失败，减少与上游预测/载体/剧情逻辑的双重控制，并保留原有效能修复。 |
| 构建 / 校验 / 文档 | `tools/Build.ps1`、`Test.ps1`、`Audit.ps1` 改用 0.5.38.1；`Audit.ps1` 增加 0.5.38.1 版本、ExpectedSsmp、扩展槽枚举/类型/Queue 入口和六个 Bay 地图字段检查（3,434 项引用）。测试脚本与断言同步到新协议；新增 460 项 wire/分片/有界槽/发件箱/DLC 地图/念珠检查及原生 UpdatePacket 双向往返。`Build-SSMP.ps1`、`patches/` 记录可复现的 SSMP 补丁。 | 让构建、回归、审计仍可一键复现，并防止未来再引入已被删除的 `SSMP.Api.*`。 |

## 已知边界与下一轮验收

1. 本轮完成构建、全量自动回归、原生绑定审计和主菜单启动冒烟，**没有双人实机联机日志**；0.4.0 的 8 槽收发、大存档拆分/重组、可靠重发以及原有借款/记账/传送/成茧功能需两台机器逐项复测。
2. Sea of Sorrow 的新祈愿、新区域地图已进入目录/共享地图范围；对新增 DLC 的全部非祈愿字段仍以原生合并和 F9 快照为主，未逐一做全量资产穷举。ReelbugListQuestTarget 的映射与 Collectables/ReelbugsDeposited 目录依赖已生成并测试。
3. 官方 SSMP 0.5.39 尚未发布；出现后应在 0.5.38.1 补丁基础上重新对齐而非直接换 DLL。若上游重命名 `_rescue`、`_checkedMembers` 等私有成员，`Audit.ps1` 会先失败。
4. 旧 `HitFeedbackRepairs` 已退役（新上游改为单次发送，未保留原重试）；`PlayerMotionFilter` 旧替换已退役，原生 0.5.38 插值始终生效。F7 中同一开关现在只控制高延迟时的修正时长上限。

## 迭代沿革

| 版本 | 摘要 |
| --- | --- |
| 0.2.4 → 0.3.3 | 见 [0.3.3 简报](Iteration-Brief-0.3.0-standard.md)：皮肤/HUD、队友名字、借款与记账本、共享进度与地图、成茧观战与提亮、任意键位与传送、UDP/DTLS 生命周期修复。 |
| **0.4.0-standard · `20261227-sea-of-sorrow`** | 游戏 1.1.33502（Sea of Sorrow DLC）+ SSMP 0.5.38.1；移除对 Addon API 的依赖，改为 8 个有界扩展槽；发件箱/收件箱/大存档分片重做；DLC 进度目录与 34 张地图；DebugMod 1.2.4；清理旧预测/hit-feedback 补丁；联机握手版本升到 SSMP 0.5.38.1。 |
