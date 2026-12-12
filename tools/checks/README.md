# 回归检查工程

每个子目录是一个独立的检查程序，直接编译 `src/` 里的真实实现，只把游戏边界换成替身。它们不进正式模组，也不启动游戏。

日常不需要逐个运行，入口脚本在上一级：

| 入口 | 用途 |
| --- | --- |
| [Check-Maintenance.ps1](../Check-Maintenance.ps1) | 完整回归，需要本地游戏程序集 |
| [Check-Portable.ps1](../Check-Portable.ps1) | 不依赖游戏的部分，GitHub 工作流运行的就是它 |
| [Check-Localization.ps1](../Check-Localization.ps1) | 本地化专项 |
| [Check-ItemAuthoring.ps1](../Check-ItemAuthoring.ps1) | 开发端生成器、事务、示例与三模式液体拒绝；不运行游戏 |

各检查的覆盖范围和替身边界见[工具目录](../README.md)。

## 约定

- 一个目录一个工程，工程文件统一叫 `Checks.csproj`（少数历史目录例外）。
- 工程通过相对路径链接源码：本目录到仓库根是三层，即 `../../../src/...`。移动或拆分源文件后，要同步改这里的链接。
- 新增检查时，把它加进对应的入口脚本，否则不会被统一回归执行。
- 替身只模拟游戏边界，不复制业务逻辑；检查通过不等于游戏内验证通过。

液体分类检查：[ItemTagChecks](ItemTagChecks) 链接真实ItemTags，验证创建/读档时委托原版恢复动态分类；游戏边界为替身。已接入维护与便携入口。

- `SolanaGiftChecks`：索拉纳自动代领扣款、跨期、失败重试、手动互斥和存档往返检查。

- `FactionPaymentChecks` 需要本机 Managed，在独立进程中核对原版钱包、巨企订阅和返券、商人联盟与反抗军收支、自动续订和内存读档。详见[阵营对账](../../docs/changes/verify-company-quality/evidence.md)。
- `AutomationChecks` 覆盖手动、改装夜班、涡轮、备料、重复读档，以及金属锭多重拖放判定和电子元件回调移除。
- `IndustrialRetirementChecks` 使用待测 DLL 检查工业节点移除、普通内容保留、锻台槽位迁移及回收格只取限制。离线调用原版寻槽和网格恢复方法，不执行游戏完整解码或界面绘制。
