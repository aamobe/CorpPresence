# 官方 Mod 接口跟踪

## 1.0.1.2 开放测试版（2026-12-08）

此次适配对照 Steam 正式版 Build `26525552` 和 `open_beta` Build `27211094`。测试版的 `Assembly-CSharp.dll` SHA-256 为 `A9C1024E12FD1D37B8BFF7308564A613D15B5074943BEB1FB9355AA67ED9B2D6`。两版使用同一玩家 DLL 和物品 ID。[官方中文 API 变更记录](https://github.com/dragonpan2/probably-stolen-modding/blob/main/APIChanges.zh-CN.md)

测试版会拒绝 `reflection-external`、`native`、`dynamic-code` 和 `threads`。玩家包保持零权限。验证时对同一份工业线 DLL 分别运行两版游戏自带的扫描器，私用测试工具单独扫描。[官方模组指南](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md)

开发分支默认编入新版工业线。清单列出 `1.0.1.2`、`1.0.0.13` 以及旧正式版 Unity 在模组菜单使用的标识 `0.46D`。最后一项用于正式版 Build `26525552` 的显示兼容，试玩版未纳入验证。

### 游戏内验收

1. 在 Beta 给未改装的破碎机装一只空接粉盒、一包 4 份的废金属和至少 12 点电。过一夜应加工 3 份，包内余 1 份，耗电 12 点。存档重进后应保留余包和既有粉量。用杂物压包在给料机复测，每晚处理量按给料机自身的配置计算。
2. 分别让电量不足、粉盒已满，再过夜。记录的原料单位、粉量和电量应保持原值。最后一个原料单位用完后，检查进料槽是否清空。
3. 在同一台公司机器上分别用自己的螺丝刀和零件整理器检修，更换零件后重开确认。用整理器操作原版废弃机器时，应继续显示原版操作。切回正式版后复查散料加工和螺丝刀换件。

## 100-Rev14 文档基线（2026-11-11）

核对日期为 2026-11-11，官方文档提交为 3541332ad755a07e423077659863268256ccd233。最新条目标注 100-Rev14（1.0.0.14）beta branch。实际接入前须核对目标游戏程序集及对应签名。[官方更新记录](https://github.com/dragonpan2/probably-stolen-modding/blob/3541332ad755a07e423077659863268256ccd233/APIChanges.md)

| 官方变化 | 公司增强的处理 |
| --- | --- |
| 撤回 files/network 的强制开发者验证要求，玩家授权提示仍保留 | 修正发布指南；继续以实际扫描结果核对能力 |
| GameVersions 使用点分版本及前缀匹配，新增 GetGameVersion 等查询 | 当前清单为空；下一次兼容性发布时根据实测版本填写范围 |
| 新增 AddDebugPanel 等自定义 F9 面板接口 | 后续维护入口的候选，需要开发工具开启及对应游戏版本支持 |
| 新增 AddEnding、TriggerEnding 和 OnGameOver | 涉及结局时按需求评估，现有剧情需独立回归 |
| 扩展第三方库扫描范围，明确部分控制台和工具库调用的权限归类 | 游戏升级后用新版官方扫描器重新检查正式 DLL |
| 补充文本动画库的免权限目标、音频解码及窗口控制接口 | 对应功能有需求时查阅具体契约 |

以上为官方文档变化及本项目的评估安排。[固定版本接口指南](https://github.com/dragonpan2/probably-stolen-modding/blob/3541332ad755a07e423077659863268256ccd233/ModdingGuide.md)

### 该次验证基线

公司接口版源码为 2500a6e，最近本地扫描基于 Assembly-CSharp.dll 的 SHA256 725CB999D019DFF1FF31BED353C7F9BB8D81A7605A15DE1F80F5A3A6CF7B1D05。该哈希下的扫描通过只覆盖当时的安装程序集。新增 API 在该程序集中的可用性、beta 分支运行时兼容性均待核实。

保存、开店、换档和付款的已有本地契约见[原生契约记录](../changes/archive/add-maintenance-interfaces/native-contracts.md)。正式接口版的游戏验收见[M1–M6](../changes/archive/add-maintenance-interfaces/verify.md)。

## 后续核对入口

从官方更新记录定位变化，核对本地版本与程序集哈希，再核对涉及的方法签名及调用时机。更新目标游戏后重新执行本地检查和官方权限扫描，并完成受影响场景的游戏验收。将结果附到当期变更证据中。

## 本机核对（2026-11-11）

Steam buildid 26525552 的本地程序集缺少 Rev14 的版本查询、自定义 F9 面板和结局接口。既有 IMod、物品目录及顾客/夜间服务事件存在。详细签名、哈希与工具环境见[F0 · 第零期现场证据](../changes/archive/organize-internal-lifecycle/phase-zero-evidence.md)。
