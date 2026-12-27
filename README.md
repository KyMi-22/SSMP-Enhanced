# Silksong Coop｜丝之歌合作联机增强

[English](README.en.md) · 简体中文

给《空洞骑士：丝之歌》小队游玩用的合作增强包。SSMP 负责联机，Coop Assist 在其上提供进度共享、借款与记账、成茧观战、队友传送、外观设置和断线恢复。

## 当前版本

| 项目 | 版本 |
| --- | --- |
| 游戏 | **1.1.33502**（Sea of Sorrow / 悲恸之海 DLC）· Unity 6000.0.61f1 |
| Coop Assist | **0.4.0-standard** · `20261227-sea-of-sorrow` |
| SSMP | **0.5.38.1**（官方 0.5.38 + 随包补丁） |
| 随包 DebugMod | **1.2.4** |

> 联机前确认所有玩家使用同一版本。0.3.3 及更早版本、官方 SSMP 0.5.38 / 0.4.142 会被握手拒绝。**只换 Coop Assist 一个 DLL 不能升级。**

## 快速安装

1. 确认游戏为 **1.1.33502** 并退出游戏。
2. 从 [Releases](https://github.com/KyMi-22/SSMP-Enhanced/releases) 下载 `SSMP-Enhanced-0.4.0-standard.zip`。
3. 把包内的 `BepInEx`、`.doorstop_version`、`doorstop_config.ini`、`winhttp.dll` 放到游戏根目录（与 `Hollow Knight Silksong.exe` 同级），覆盖旧文件。
4. 启动后模组列表应显示 `Silksong Coop Assist (Standard): 0.4.0`、`SSMP 0.5.38.1`、`DebugMod 1.2.4`。

**从 0.3.3 升级**：用 `Silksong-Coop-0.4.0-standard-update.zip` 覆盖游戏根目录；它会一起更新 SSMP、Coop Assist、BouncyCastle 和 DebugMod。完整包同样可覆盖安装，且包含全部运行时文件。

包内已含 BepInEx 5.4.23.4、ModMenu 0.8.0 与中文化、I18N 1.1.1、Modlist 0.3.1、UnityHelper 1.2.0、WavLib 1.1.9、皮肤加载器和 Aa轩辕体。SSMP 的 `cert.cer`、`key.pem` 与授权名单在首次开房时生成，不随包分发。安装细节和回滚方法见 [安装说明](hotreload-docs/Install.md)。

## 常用操作

| 按键 | 功能 |
| --- | --- |
| **F1** | 开合念珠记账本（存活时） |
| **F5** | 成茧后返回长椅（保留原手柄绑定） |
| **F6** | 选择队友传送 |
| **F7** | 联机体验面板：快捷键、皮肤、HUD、名字样式、借款开关 |
| **F8** | 安全脱困（存活时） |
| **F9** | 客机坐长椅，按房主快照对齐资源 |
| **F10 / F11 / F12** | 设置 / 前往 / 删除个人传送点 |
| 快捷地图键（按住） | 成茧时查看；**↑／↓** 在自己和同场景存活队友之间切换 |

除 Esc、F2、F7 与当前脱困键外，这些操作可在 F7 或游戏原生“联机体验”设置中改绑。队友传送、传送点和存档恢复结果走游戏自带发言记录；底部提示只保留同步说明。

## 功能

- **共享进度**：入房同步剧情、祈愿、地图和装备解锁，在线继续共享进展；客机坐长椅按 **F9** 可按房主对齐资源。个人念珠、念珠串、记账本和纹章配装各自保留。
- **借款购买**：念珠不足时从商品界面向队友借差额，借款窗口用 **↑／↓ 选人、Enter 确认、Esc 返回**。队友同意后立即转账并记账，自动继续原购买；拒绝或余额不足会提示原因。
- **念珠记账本**：每笔欠款可单条还款；**10 分钟**到期，只有双方同时在线才计时，逾期每 **10 分钟**加 **3 念珠**，自动优先用散装念珠还款，并支持断线冻结与重连对账。
- **成茧与剧情**：成茧后按住快捷地图，**↑／↓** 只在自己和同场景存活队友间切换；倒地等待期间整个场景提亮，救援或离开后恢复。沿用原生过场，并保留触发边缘容错。
- **队伍功能**：F6 队友传送、F5 成茧返回长椅、F8 安全脱困、F10～F12 个人传送点；设置和结果都在游戏发言记录里。
- **外观与体验**：F7 可调名字颜色、中英文字体、HUD/皮肤；低延迟选项只限制高延迟时原生平滑的修正时长，不再替换 SSMP 0.5.38 自带的位置预测与载体跟随。

## 0.4.0 适配要点

- **Sea of Sorrow**：进度目录从 1.1.33502 资产重建，包含 **662 个场景、5,124 条持久记录、101 个祈愿、244 个拾取、112 个玩家字段**；新增 Reelbug 收集板与相关祈愿依赖。
- **地图与资源**：共享地图扩为 **34 张区域图 + hasQuill**，使用 64 位标志，包含六张 Pharloom Bay 新图；补充 Reelbugs / Mementos 收藏板进度。
- **新的 SSMP 扩展通道**：上游 0.5.37 已删除 `SSMP.Api.*` Addon API。随包 SSMP 0.5.38.1 使用补丁追加 8 个独立扩展槽，不重新暴露公共接口；旧版与官方 0.5.38 在握手时即被隔离。
- **缓存与碎片**：每槽最多 32 KiB / 128 帧，每对端发件箱 8 MiB；状态消息合并为最新值、集合 FIFO，槽满自动背压重试。大存档不再补齐到 64 KiB，而是按约 16 KiB 的有界帧发送。
- **旧代码清理**：退役与上游冲突的玩家专用插值替换和 hit-feedback 重试；保留 60 Hz 位置采样修正及原生 250 ms 静止心跳。DebugMod 同步到 1.2.4。

## 皮肤

发布包**不含皮肤**（11 套皮肤约 2.44 GiB，超过 GitHub 单文件上限）。使用 **Customizer 类皮肤包**：放到 `Hollow Knight Silksong_Data/Mods/Customizer/<皮肤名>`，随包加载器可从主菜单或 F7 面板选择。

## 从源码构建

- 游戏 **1.1.33502**，默认目录 `D:\Game\Hollow Knight Silksong`（用 `tools/Build.ps1 -GameRoot` 指定其他位置）
- 游戏目录中已安装 **SSMP 0.5.38.1**（官方 0.5.38 + [补丁](patches/ssmp-0.5.38.1-coopassist.patch)）与 **ModMenu 0.8.0**
- .NET SDK 9.0.315；64 位 Python 3.8+（回归）；重建进度目录需 UnityPy 1.25.4
- 字体 `assets/Fonts/AaXuanYuanTi-2.ttf`，或使用游戏目录中随合作版提供的字体；详见 [assets/Fonts/README.md](assets/Fonts/README.md)

```powershell
tools/Build.ps1       # 编译 Coop Assist
tools/Test.ps1        # 全量回归
tools/Audit.ps1       # 原生接口/哈希钉审计
tools/Export-Release.ps1
```

SSMP 补丁只追加 8 个有界槽、Coop Assist 所需的内部访问桥和版本第四位；补丁说明与重建步骤见 [patches/README.md](patches/README.md) 和 `tools/Build-SSMP.ps1`。进度目录用 `tools/Export-ProgressCatalog.ps1` 生成。`build/`、`dist/`、`downloads/` 与上游第三方快照不进仓库，发布包在 [Releases](https://github.com/KyMi-22/SSMP-Enhanced/releases)。

## 文档

| 文档 | 内容 |
| --- | --- |
| [安装说明](hotreload-docs/Install.md) | 安装、升级、回滚和完整操作说明 |
| [0.4.0 迭代简报](Iteration-Brief-0.4.0-standard.md) | 本轮版本迁移、DLC 适配、维护和网络缓存 |
| [验证记录](hotreload-docs/Validation-0.4.0-standard.md) | 自动测试、主菜单冒烟、产物哈希和待实机验收清单 |
| [第三方组件](THIRD-PARTY.md) | 依赖版本、来源、补丁与授权 |

构建、全量回归和原生接口审计已通过，并完成了主菜单启动冒烟；**双人实机联机验收仍待完成**。

## 授权

本仓库的源码、测试、工具与文档使用 [MIT 许可](LICENSE)。随包第三方组件保留各自授权；SSMP 0.5.38.1 为 LGPL-2.1 源码加本仓库补丁的构建版。
