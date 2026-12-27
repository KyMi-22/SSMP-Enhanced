# 0.4.0-standard 验证记录

修订 `20261227-sea-of-sorrow`。基线：游戏 **1.1.33502**（Sea of Sorrow / 悲恸之海 DLC，Unity **6000.0.61f1**）、随包 **SSMP 0.5.38.1**（官方 0.5.38 源码 + [扩展槽补丁](../patches/ssmp-0.5.38.1-coopassist.patch)）。Coop Assist 的 BepInEx 版本为 **0.4.0**。核对日期：2026-12-27（Asia/Shanghai）。

## 执行的操作

```powershell
tools/Build.ps1
tools/Test.ps1
tools/Audit.ps1
tools/Export-Release.ps1
tools/Export-Update.ps1
```

重建 SSMP：`tools/Build-SSMP.ps1`（源码 `upstream-source/Candy-649-SSMP-0.5.38`，由官方 `v0.5.38` 源码加补丁）。重建进度目录：`tools/Export-ProgressCatalog.ps1`（Python 3.13 + UnityPy 1.25.4 + .NET SDK 9.0.315 的 Roslyn）。

## 自动检查结果

- 构建：`build/Silksong.CoopAssist.dll` **515,584 字节**，SHA-256 `E87D3444878F8DB856D21AEF16EDD11FA6EEA426681F31F2F40B291AE409527B`。BepInEx 版本 `0.4.0`，Revision `20261227-sea-of-sorrow`。
- 随包 SSMP：`SSMP.dll` **4,247,552 字节**，程序集版本 **0.5.38.1**，SHA-256 `8AB9C811CF4FC2592031ED59AAB813BED5910B21DB8B327241E3AE94852670F9`。`ExpectedSsmp` 与 `tools/Audit.ps1` 的钉值一致；补丁产物可复现。
- 进度目录：`assets/ProgressSyncCatalog.json` **226,156 字节**，SHA-256 `32DA672D1C109E318CC5481510BA861234398595F1552E32607CFAFE82F53851`。`GameVersion=1.1.33502`，`UnityVersion=6000.0.61f1`，`AssemblySha256=38B721584AC2B205BF0771A55DEF07F93C1E6270E1CC2927EAB078DE803A2139`；662 场景、5,124 条持久记录、101 个祈愿、244 个拾取、112 个 `PlayerDataFields`、个人来源 145 条 bool / 133 条 int。新增依赖包含 `ReelbugsDeposited`、`BelltownCouriersOpenedBay`、`BelltownCouriersMet`、`UnlockedBaySubmersible`、`bayIntroSequenceCompleted`、`collectedBayKelpPsalmCylinder`、`defeatedBayTownAssault`、`smeebugSentQuest`、`visitedAbyss`。
- 全量回归：通过。重点分组：460 项 Coop Assist wire / 分片 / 有界槽 / 发件箱 / DLC 地图 / 念珠检查（含原生 `ClientUpdatePacket` 与 `ServerUpdatePacket` 的 8 个扩展槽双向往返）；571 项传送路由/编解码、1,120 项祈愿/物品/纹章/巨门与原生 JSON merge、372 项共享地图/三机生产 tick、2,017 项接收缓冲、真实 Mono DTLS 连断与超大 UDP 包、500 项 HostAnchor、21,013 项增强功能等。
- 原生接口审计：**3,434 项**静态引用通过；包括 SSMP 版本、`ExpectedSsmp`、新 8 个扩展槽枚举（客户端 26..33、服务端 22..29）、`CoopAssistPacketData`、两端 `QueueCoopAssist`、34 个地图字段（新增六个 Bay 字段）、`Constants.GAME_VERSION=1.1.33502` 与 `MANUAL_REVISION_BREAK=32850`。
- 编译期/测试脚本的旧 `SSMP.Api.*` 引用检查为零；旧 `AssistClient` / `AssistServer` 类型不再存在。

## 2026-12-27 主菜单启动冒烟（不是联机验收）

在本机游戏目录以最终 `build/Silksong.CoopAssist.dll`（SHA `E87D…527B`）和随包 SSMP 0.5.38.1 启动游戏并等待到主菜单，`BepInEx/LogOutput.log` 观察到：

- `Loading [SSMP 0.5.38.1]`、`Game version 1.1.33502 ... the mod is built for 1.1.33339`（版本号新于构建基线，允许）；
- `Loading [DebugMod 1.2.4]`、`[DebugMod] Initialized`、`[DebugMod] Creating new GUIController`；
- `Loading [Silksong Coop Assist (Standard) 0.4.0]`、`Coop Assist 0.4.0-standard [20261227-sea-of-sorrow] loaded.`；
- `Coop Assist: SSMP 0.5.38.1 extension slots and rescue status bound.`；
- 无 Coop Assist 初始化异常、无缺失 Harmony 目标。SSMP 日志中仍有一条其自身 `CustomizerT2D` 兼容探测警告（`GetTexturePackDirsToScan`），不影响加载；不是 Coop Assist 的补丁。

启动前已确认 `BepInEx/plugins/SSMP/SSMP.dll` 与暂存 SSMP 哈希相同，并确认插件 `ExpectedSsmp` 相符；启动后进程强制关闭，没有写存档或进行主机/客机连接。**`MultiplayerTested=false`，双人实机联机仍未验证。**

## 产物

- 完整运行时发布包：`dist/SSMP-Enhanced-0.4.0-standard.zip`，**14,701,340 字节**，SHA-256 `D6A4A3B4C4447ADFE3427F7EE0F5B7D46091FA9FC0E350C590F79DB5F4572AC0`，64 个条目；包含 BepInEx 5.4.23.4、SSMP 0.5.38.1、Coop Assist 0.4.0、DebugMod **1.2.4**、ModMenu 0.8.0 及中文化、I18N 1.1.1、Modlist 0.3.1、UnityHelper 1.2.0、WavLib 1.1.9、皮肤加载器与 Aa轩辕体；不含游戏本体、个人 `BepInEx/config`、缓存、日志、SSMP `cert.cer`/`key.pem`/授权名单和皮肤。
- 覆盖升级包：`dist/Silksong-Coop-0.4.0-standard-update.zip`（生成后哈希与条目见 manifest；包含 `BepInEx/plugins/SSMP/SSMP.dll`、`Silksong.CoopAssist.dll`、`BouncyCastle.Cryptography.dll`、`BepInEx/plugins/DebugMod/*`、字体、`Install.md`、`THIRD-PARTY.md` 与本验证记录）。从 0.3.3 升级时只换 Coop Assist 一个文件不能工作。
- 回滚：建议整包保留 `dist/rollback-before-v0.3.3-standard` 或先备份旧 `BepInEx/plugins/SSMP` 与 `DebugMod`；旧版 `SSMP-Enhanced-0.3.3-standard.zip` 仍在 `dist/`。回滚必须各端一起恢复旧 SSMP、DebugMod 和 Coop Assist。

## 需要实机逐项验收

1. 两端更新到 0.4.0-standard（日志/模组列表为 SSMP 0.5.38.1、Coop Assist 0.4.0、DebugMod 1.2.4）；用官方 SSMP 0.5.38 或 0.3.3 的端尝试加入，应收到版本不一致而拒绝，不发生解析异常或断开整个房间。
2. 房主开房与客机入房握手、等待大厅准备、选档和双人存档校验；确认 8 个扩展槽上的 HostAnchor、TeamTravel、Rosary、SharedMaps、Equipment、Appearance、NameStyle、HostSnapshot 消息都有收发。
3. 在 Pharloom Bay / Sea of Sorrow 新区域验证：六张新地图的共享/保存、Reelbugs / Mementos 收藏板、Bay 相关祈愿、F9 快照与正常重载（新进度目录 112 个字段）；关注 `[CoopWire]` 是否有 invalid frame 日志。
4. 大存档（接近 4 MiB）的请求、分片、重传、重组与超时：传输在 30 秒内完成，接收端不残留未完成传输；普通小存档不再出现 64 KiB 填充；弱网下操作不因缓存无界增长或一个槽溢出而连坐整包。
5. 回归旧玩法：借款/还款与断线对账、F1 账本、F6 传送、F10-12 传送点、成茧同场景观战/提亮、F5 返回长椅、F8 脱困、F7 面板与快捷键；特别验证原 `PlayerMotionRepairs` 替换退役后位置预测/载体跟随仍由 SSMP 0.5.38 自带逻辑工作。
6. 关注日志中 SSMP 0.5.38.1 的 `CustomizerT2D` 探测警告（上游自身问题）；若需要皮肤相关功能，另行记录。

## 与上一版的区别摘要

- 游戏 1.0.30000 → 1.1.33502；SSMP 0.4.142 → 0.5.38.1（附补丁）；DebugMod 1.1.2 → 1.2.4；进度目录与共享地图重新生成/扩位。
- `SSMP.Api.*` 与 `AddonPacketData` 已从 Coop Assist 的依赖中完全移除；扩展槽和 `CoopAssistPacketData` 由随包 SSMP 0.5.38.1 提供。
- 旧的玩家专用插值替换与 hit-feedback 重试补丁已退役；现代码只保留首处 60 Hz 采样门和高延迟修正时长上限，原生 250 ms 静止心跳与预测/载体逻辑不再被覆盖。
- 网络缓存改为有界槽 + 有界发件箱 + 最多 4 个未完成重组的接收器；大存档不再补齐到 64 KiB。
