# 开发与构建

面向维护者的说明。玩家安装与使用请看 [README](README.md) 或 [安装说明](hotreload-docs/Install.md)。

## 当前基线

| 项目 | 值 |
| --- | --- |
| 游戏 | **1.1.33502**（Sea of Sorrow / 悲恸之海 DLC）· Unity 6000.0.61f1 |
| Coop Assist | **0.4.0-standard**，修订 `20261227-sea-of-sorrow` |
| SSMP | **0.5.38.1**（官方 0.5.38 + [补丁](patches/ssmp-0.5.38.1-coopassist.patch)） |
| DebugMod | 1.2.4 |

Coop Assist 启动时会用 `ExpectedSsmp` 核对随包 `SSMP.dll` 的 SHA-256；`tools/Audit.ps1` 也核对版本、哈希和原生接口绑定。

## 从源码构建

前置条件：

- 游戏 **1.1.33502**，默认目录 `D:\Game\Hollow Knight Silksong`（其它位置用 `tools/Build.ps1 -GameRoot` 指定）
- 游戏目录中已安装 **SSMP 0.5.38.1** 与 **ModMenu 0.8.0**
- .NET SDK 9.0.315（脚本使用 Roslyn 的 `csc`；重建 SSMP 还需要 NuGet 的 `Silksong.GameLibs` 引用包）
- 64 位 Python 3.8+（回归测试用它启动游戏的 Mono，执行本机 DTLS 测试；重建进度目录还需要 UnityPy 1.25.4）
- 全量回归需要 `upstream-release/` 下的 SSMP 0.5.38.1 固定快照
- 字体：`assets/Fonts/AaXuanYuanTi-2.ttf`，或使用游戏目录中随合作版提供的字体；见 [assets/Fonts/README.md](assets/Fonts/README.md)

```powershell
tools/Build.ps1
tools/Test.ps1
tools/Audit.ps1
tools/Export-Release.ps1
tools/Export-Update.ps1
```

- 完整运行时包：`dist/SSMP-Enhanced-<版本>.zip`，由 `tools/Export-Release.ps1` 从 `dist/Silksong-Coop-Enhanced-0.4.0-standard` 模板重建。
- 覆盖升级包：`dist/Silksong-Coop-0.4.0-standard-update.zip`，包含 SSMP、Coop Assist、BouncyCastle、DebugMod 1.2.4、字体与文档。
- 进度目录：`tools/Export-ProgressCatalog.ps1` 从当前游戏资产生成 `assets/ProgressSyncCatalog.json`，构建时内嵌并校验哈希。

## SSMP 0.5.38.1 补丁

上游 0.5.37 已移除 `SSMP.Api.*` Addon API。补丁从官方 0.5.38 源码重建 SSMP 0.5.38.1：

- 在客户端和服务端的 `UpdatePacketId` 末尾各追加 8 个 `CoopAssist*` 扩展槽，增加有界 `CoopAssistPacketData` 与 `QueueCoopAssist`；
- 为同包 Coop Assist 程序集开放所需的 internal 访问器；
- 将程序集版本设为 0.5.38.1，使官方 0.5.38 与旧版在握手阶段被隔离；
- 不恢复已删除的 Addon API，不修改 UDP/DTLS、重传、拥塞控制等上游核心逻辑。

补丁、源码版本和重建步骤见 [patches/README.md](patches/README.md)，重建脚本为 `tools/Build-SSMP.ps1`。

## 进度目录与 DLC

`assets/ProgressSyncCatalog.json` 从 1.1.33502 资产生成（662 场景、5,124 条持久记录、101 个祈愿、244 个拾取、112 个玩家字段），包含 Sea of Sorrow 的新祈愿、地图和 Reelbug 收藏板。`tools/Export-ProgressCatalog.ps1/.py` 读取游戏实际的 `GAME_VERSION`、Unity 版本和 `Assembly-CSharp.dll` SHA-256；新祈愿计数类型需要先补充映射再生成。

## 验证与发布

- 当前验证结果、产物哈希和待实机验收项见 [Validation-0.4.0-standard.md](hotreload-docs/Validation-0.4.0-standard.md)。
- 变更、设计依据与边界见 [Iteration-Brief-0.4.0-standard.md](Iteration-Brief-0.4.0-standard.md)。
- 依赖版本与来源见 [THIRD-PARTY.md](THIRD-PARTY.md)。
- `build/`、`dist/`、`downloads/` 与 `upstream-*`、`debug-*`、`modmenu-*` 等第三方快照不进仓库。
