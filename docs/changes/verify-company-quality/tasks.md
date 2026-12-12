# 验收清单 · 第一批电话交易对照

2026-12-13 · [首批离线记录](evidence.md)。下方勾选限于源码核对和离线任务。原版读写、阵营实付与页面交互待游戏内验收。

**目标**　用正式版已有实现建立从报价到余单配送的对照记录，交付可重复的检查及差异清单。第一批仅允许修改检查工程与证据文档。

**做法**　先锁定基线和现有覆盖，按价、款、货分别验证，再用同一份订单明细串联。每项保留实际命令、运行结果、替身范围和遗留项，完成一项再勾一项。

[提案](proposal.md) · [设计](design.md) · [规格](specs/behavior.md) · [现有检查](../../../tools/checks/README.md)

## 全局约束和审查重点

Unity Mono、官方 IMod、Harmony、netstandard2.1，检查工程使用 .NET 8、PowerShell 7 和 Python。正式主线 1.4.3 为行为基线。旧档键、原有物品 ID、槽位、默认设置和原版水逻辑受保护。无新权限、无新增运行时诊断、无真实档写入、无部署。游戏内验收由玩家执行。

最容易漏掉的五处分别交给下面的任务处理。A1 核对按件和按份，A2 核对实时委托与最后显示值，A3 核对付款中保存与过期会话，A4 核对部分落柜后的实收、钱包与盲盒抽取，A5 核对跨进程一致性和实机证据缺口。

### A0 · 从已发布版本开始

- [x] 核对 `git status -sb`、远端 main 实际引用、`git rev-parse 'v1.4.3^{}'` 和标签到候选的差异。当前仓库的默认获取范围可能仅含开发分支，以远端实际引用为准。记录正式版 Build、Managed 哈希和工具版本。若上游已改变运行代码，分开记录标签与新起点。
- [x] 在运行源码与发布记录匹配的起点执行 `./tools/Check-Repository.ps1 -CheckReleaseBaseline`。后续实现与基线不同时不能为消除差异重写发布快照。
- [x] 读 [OrderChecks 工程](../../../tools/checks/OrderChecks/Checks.csproj)、[恢复检查工程](../../../tools/checks/RestorationChecks/State/State.csproj)、[维护入口](../../../tools/Check-Maintenance.ps1)。按下方命令保存原有检查结果。对照已有断言，只补缺口。
- [x] 在本地忽略目录 `artifacts/company-quality/<批次>/` 下按 baseline、candidate 区分输出。形成[设计第 3 节](design.md)的记录表。仓库只写去标识化的结论，见本目录 [evidence.md](evidence.md)。

**完成判据**　明确可比较的版本、已链接的业务入口、模拟的原版行为和现有失败。基线失败原样记录，先定位再做差分。

### A1 · 单价、数量与估价样本

文件为 `tools/checks/RestorationChecks/State/Program.cs`、`tools/checks/OrderChecks/Program.cs` 和现有 `ReagentAndGrowthChecks.cs`。前者直接链接真实 CatalogEntry，后者链接真实 Company 与 Services，使用替代 CatalogEntry 和 StoreSession。

- [x] 在恢复检查中复用 `int BaseValue()`、`int ListValue()` 和 `int Quote(double rate)`。保留已有事件、标签、换日、同日许可和释放失败检查。补同一条目首次成功、跨日失效后工厂失败、当天重试成功的对照。确认失败未固化成低价，销毁次数与归属相符。
- [x] 用带 Bundle 的合成普通商品贯穿两侧。显式设置普通公司合作度 20、订购倍率设置 1.10、模式系数 1、单件值 100、每份 2 件、订购 3 份、无事件及额外标签。应得整份标价 200、展示每件 100、订购每份 220、合计 660、待送 6 件。此组是测试输入。正反例另覆盖取整临界值和数量越界。页面字段仍须实机核对。
- [x] 在订单检查中显式设置档位与倍率，不能依赖替身默认值。用 `int Company.OrderUnitPrice(CatalogEntry entry, CompanyState state)` 和 `bool OrderAmounts.TryAdd(ref int total, int unitPrice, int quantity, int bundle, out int itemCount)` 核对同一组数据。复用固定价香水、设备、纯试剂和达夫雷案例。独立记录替身没有覆盖的实际工厂、阵营和语言行为。

**完成判据**　同一输入的两个检查边界可以对接，每个金额均有单位和出处。替身中的标价用 A1 实际得到的整份值核对。不能只用两个相同的假公式自证正确。

### A2 · 显示与扣款之间的时间差

由 `tools/checks/OrderChecks/Program.cs` 调用同目录的 OrderQuoteChecks.cs，对读 `src/CorpPresence/UI/CompanyWindow.Meridian.cs` 和 `src/CorpPresence/Companies/Services.Orders.cs`。

- [x] 经 `string Services.PlaceOrder(Company c, Dictionary<CatalogEntry,int> cart, Func<CatalogEntry,int> unitPrice)` 建立正常、旧值、实时重算三支。固定输入只改变一次估价来源，记录先前显示、回调返回、业务端复算和钱包差。
- [x] 保留已有旧价拒绝检查。对实时委托分别在显示后、确认回调期间改变估值，核对是否能按新价成交。验证固定价设备的例外路径，避免把委托未调用误记为缺失报价。切换公司或回调重入不得写入另一档。
- [x] 逐项核对订单数、下单日、限额、合作度及现金。区分“展示后价格改变”和“提交两次计算不同”。把实际表现和希望达到的行为分别记录。若出现差异，先证明 UI 中能否触发，保留失败证据，不为测试改价。

**完成判据**　能区分过时报价被拒与两次重算一致两种情况。不能据此直接确认玩家报告的两个价格。

### A3 · 扣款、回调与保存请求

文件为 `tools/checks/OrderChecks/Program.cs`、同目录的 OrderSaveChecks.cs 和 Stubs.cs，以及 `tools/checks/RestorationChecks/State/Program.cs`。对照已有 `PaymentChecks`、`SolanaGiftChecks`、`SaveStateChecks`。

- [x] 普通测试公司与子午线使用同一笔合成订单。借现有付款回调在扣款后、返回前请求保存，调用真实 `bool CompanyTransaction.DeferSave(PlayerStore store, Action save)`。返回 false 时模拟原版立即采样，返回 true 时由实际 Exit 执行采样。快照复制数值与明细，禁止保留可变列表引用。
- [x] 分别采集无注入、同店连续请求、拒付、扣款后异常和切档。核对保存次数及时间、现金、下单日、订单、额度与合作度。普通拒绝不扣，已扣后异常不得追加扣款。异常上下文记录为未知。对照同店是否出现中间快照。
- [x] 在实际链接 StoreSession 的恢复检查里，单测延后回调在会话失效、原引用恢复、再次进入交易时的行为。OrderChecks 的简化会话不能证明真实切档。核对原版 PayMoney、付款扩展、保存前缀的来源及是否可达，未走实际保存链的案例标明“主动注入”。
- [x] 核对普通现金、巨企抵券及返券、反抗军助力点的源码入口和付款委托边界。通用替身只能证明调用及返回值处理。
- [x] 通过 [FactionPaymentChecks](../../../tools/checks/FactionPaymentChecks/Program.cs) 链接真实阵营结算逻辑，在隔离的原版钱包和内存记录中对账，覆盖订阅、自动留租、抵券、返券、当前与累计助力点。
- [ ] 分阵营核对订阅、抵券、返券与助力点实际流水。按下方人工验收卡记录。

**完成判据**　正常路径、注入风险、游戏可达性各自有结论。发现中间状态时保留现场，禁止先把所有交易改为延迟保存。

### A4 · 同一张单的次日配送和重试

文件为 `tools/checks/RestorationChecks/State/` 下的 `State.csproj`、`Program.cs` 和 `DeliveryStubs.cs`。该工程已经链接真实的配送、订单和箱体代码。原基线的返点替身只清零，盲盒替身不展开订单。本批在同目录的 DeliveryChecks.cs 中直接调用两项业务实现。

- [x] 先把 [CompanyMoney.cs](../../../src/CorpPresence/Companies/CompanyMoney.cs) 和 [OrderContents.cs](../../../src/CorpPresence/Companies/OrderContents.cs) 链入 State.csproj，移除检查工程中这两个同名业务替身。补齐游戏边界的 PayMoney、ModCash、可选音效与抽取回调。将 Program.cs 内的 `SpacerCo.RollModBox()` 替身从 string 改为 `List<string>`，每次调用计数。先重跑原有恢复检查，区分接线失败与业务失败。

- [x] 用 A1 的完整有序明细、到期日、种类和返点作为两侧交接数据。订单侧与配送侧各断言同一份明确输入输出。替身重建与原版序列化分列。
- [x] 经 `Action CompanyVisitors.Receipt(Company c, CompanyState s, List<Order> orders)` 进入真实收货回调。复用已有部分配送和缺箱检查，补“重复 ID 的部分落柜 → 恢复剩余明细 → 次日新回调 → 再次恢复”的缺口。核对累计实收、余单顺序、回调重放、无二次返点。
- [x] 分别注入柜台拒绝、货品工厂失败、放置成功后抛错、旧档回调过期。区分生成、入箱和实际落柜。断言交付失败后保留未送项，已转交物品不得再被清理。正常游戏时序未证实的异常单列。

- [x] 单独建立含非零返点的测试订单。记录 `void CompanyMoney.DeliverCash(PlayerStore store, Order order)` 调用前后的钱包、实际入账调用次数和余款。分别测试首笔成功、入账前失败再试、入账后音效异常及重复回调。成功后再读档，钱包净增等于原返点，成功入账仅一次。已入账后钱包接口本身抛错另作结果不确定案例，禁止以清零代替入账证据。
- [x] 单独建立含 `@modbox` 的订单，经 `void OrderContents.ExpandModBoxes(Order order, Func<List<string>> roll)` 注入一次含重复 ID 的固定结果。展开后只送一部分，复制余单、换日并重试。已展开部分的抽取次数不得增加。空结果保留未展开凭单，抽取抛错时保留原明细，分别验证。该测试只覆盖结果保存与重试，真实掉落分布另计。

**完成判据**　每种商品均能守恒，存在无法判断的归属时明确登记阻塞，不能因最终订单列表为空就判通过。

### A5 · 首批审核与后续选择

- [x] 相同输入在独立进程再跑一遍，比较环境、输入、原始观察、输出与异常。新增检查应能在受控错误输入下揭露差异。真实缺陷保留复现结果，不降低断言、不把失败登记成通过。
- [x] 输出每个案例的证据层、风险、可达性、影响和建议。分类为保留原实现、补证、性能试验或单独修复。需要修复时附最小受影响文件、失败检查、正常相邻场景和回退路径。
- [x] 仅在涉及对应场景时安排下面的人工检查。后续有运行代码候选时，先按[设计](design.md)做隔离差分，再在版本收口集中跑完整维护与权限扫描。禁止用上次发布结果抵扣本次验证。

## 复跑命令

使用 PowerShell 7，在项目根目录设置本机可执行文件路径 `$dotnet`、`$python`、`$managed`，并将 `$out` 设为当次独立输出目录。逐条核对退出码和实际断言，失败时保存原始输出。恢复检查脚本会在检查工程下生成 `RegisteredCrates.cs`，先核对忽略规则及现有文件，不并发运行同一工作树的恢复检查。

```powershell
./tools/Check-Repository.ps1 -CheckReleaseBaseline
& $dotnet build ./tools/checks/OrderChecks/Checks.csproj --artifacts-path "$out/orders"
& $dotnet "$out/orders/bin/Checks/debug/Checks.dll"
& $python ./tools/checks/RestorationChecks/State/run.py --dotnet $dotnet --artifacts-path "$out/restoration"
```

版本收口再执行。以当次实际检查项目、退出码、末尾汇总和扫描报告为准。

```powershell
./tools/Check-Maintenance.ps1 -GameManaged $managed -Dotnet $dotnet -Python $python -OutputRoot "$out/full"
```

## 人工验收卡

使用隔离的旧档副本与另一测试档，玩家操作。无需每步截图。先记录版本、档位、事件与设置，发生差异时记录对应页面和前后状态。

| 场景 | 操作 | 应看到 |
| --- | --- | --- |
| 普通订单 | 打开电话，选择成组商品，记标价、订购单价、份数、合计和余额，确认一次，重进 | 现金、订单与限额按本单登记，重进不重复扣款 |
| 特殊价格 | 同档分别查看固定价香水、满瓶试剂和动态商品，再换有事件的日期 | 固定价与固定倍率可区分，实际到账品相、数量和纯度能核对 |
| 恶意模式 | 分别用商人联盟和反抗军的合资格测试档下单，再测订阅受限状态 | 按各自资格和支付规则处理，拒绝时钱包和额度不变 |
| 配送 | 先让柜台装不下全部货，记录实收后保存重进，腾出空间等下一次配送，再重进 | 已送部分不重发，只补未送部分。有返点时核对钱包，已展开盲盒不重抽 |
| 跨档 | A 档下单后返回菜单，进入 B 档，再回 A 档 | 两档资金、额度和待送明细独立，旧预约不能写到新档 |

首批报告可以在缺少人工数据时交付，必须标明缺口。只有对应条件得到验证，才能把相关玩法写成已通过。
