# 决策记录

记录“为什么这么定”。一条只讲一个决定；改主意时另写一条取代旧的，旧记录标明“已被取代”，不删除。写法见根目录 `总方案.md` 第五章“第 3 步”和附录 C。

改到某条决定覆盖的代码或文档之前，先读那条决定。

| 日期 | 决定 | 状态 | 覆盖范围 |
| --- | --- | --- | --- |
| 2026-12-23 | [日内保护沿用原版保存接口](native-intraday-saves.md) | 接受 | 手动与定时保存、读档保护、历史存档归属 |
| 2026-12-12 | [先验证交易链，再决定是否替换内部实现](verify-before-replacing-framework.md) | 首批试行 | 电话订购、付款保存、余单配送及后续重构条件 |
| 2026-11-10 | [以工坊订阅版为基准，并从反编译结果补回源码](restore-source-from-subscription-build.md) | 接受 | `src/CorpPresence/Production/RatWheel*.cs`、`UI/Theme.cs`、`UI/CompanyWindow.Pastel.cs`、发布流程 |
| 2026-11-11 | [按总方案的布局整理文档，只归位、不重写](adopt-plan-layout-for-docs.md) | 接受 | `docs/` 目录结构、`AGENTS.md` |
| 2026-11-11 | [先验证模块生命周期再抽取共性](pilot-internal-lifecycle-before-extraction.md) | 拟议 | Main、Malice 安装、原版事件接入 |
| 2026-11-12 | [按“一个顶层目录只放一类东西”重整仓库布局](reorganize-repository-layout.md) | 拟议 | 顶层目录、`tools/checks/`、`art/`、`share/`、`docs/changes/archive/` |

更早的取舍没有单独的记录，散见于 [问题复盘](../retrospective/README.md) 和 [版本记录](../releases/README.md)。
