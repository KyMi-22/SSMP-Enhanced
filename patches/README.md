# SSMP 0.5.38.1（Coop Assist 随包版）补丁

上游：`Candy-649/SSMP` 标签 `v0.5.38`（2026-12-26）。补丁只做三件事：

1. 给 SSMP 自己的 `ClientUpdatePacketId` / `ServerUpdatePacketId` 尾部追加 8 个 `CoopAssist*` 扩展槽（仍是 1 个 `uint` 位图），并增加 `CoopAssistPacketData` 有界槽与每方向 `QueueCoopAssist`；
2. 给同版本随包的 Coop Assist 程序集 `InternalsVisibleTo`，补回它原先通过公开 Addon API 使用的玩家、服务器、地图和 UI 访问器；
3. 将程序集版本设为 **0.5.38.1**，`ModVersion.Short` 带第四位。这样官方 0.5.38 的握手（`0.5.38`）与本版不相等，双方会在发送任何扩展封包前明确拒绝，而不是在收到无法解析的槽位后断线。

**不复用任何上游已删除的 Addon API 类型。** 上游 0.5.37 已移除 `SSMP.Api.*`、addon 协商和 `AddonPacketData`；Coop Assist 0.4.0 已改为直接注册这 8 个槽位。

## 重建

先在本地准备官方源码（仓库的 `downloads/`、`upstream-source/` 不进版本管理）：

```powershell
Expand-Archive downloads/SSMP-source-v0.5.38.zip -DestinationPath upstream-source/ssmp-0.5.38
# 解压结果是 upstream-source/ssmp-0.5.38/SSMP-0.5.38/SSMP；整理到：
#   upstream-source/Candy-649-SSMP-0.5.38/SSMP
```

进入源码根目录应用补丁（该目录下应能看到 `SSMP\SSMP.csproj`；`git apply` 默认剥掉 `a/` 或 `b/` 前缀）：

```powershell
Push-Location upstream-source/Candy-649-SSMP-0.5.38
git apply ../../patches/ssmp-0.5.38.1-coopassist.patch
Pop-Location
```

然后在仓库根运行：

```powershell
tools/Build-SSMP.ps1 -Install
```

脚本用官方 `Silksong.GameLibs` 引用包构建 .NET Standard 2.1 的 `SSMP.dll`，把产物放进 `upstream-release/silksong-coop-mod-0.5.38.1/SSMP/`，`-Install` 时再覆盖到游戏目录。DLL 的 SHA-256 必须为：

`8AB9C811CF4FC2592031ED59AAB813BED5910B21DB8B327241E3AE94852670F9`

（本仓库 2026-12-27 用同一份源码和 .NET SDK 9.0.315 构建的确定性产物。）若上游源码或构建工具变化导致哈希不同，必须同步更新 `src/CoopAssist.cs` 的 `ExpectedSsmp` 再重建插件，`tools/Audit.ps1` 与 `tools/Test-FeedbackBindings.ps1` 会核对它。
