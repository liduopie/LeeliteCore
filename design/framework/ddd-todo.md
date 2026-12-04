# DDD 落地待办

> 来源：2026-11-21 全仓 DDD 落地盘点（框架层 + 业务模块双路扫描）；2026-12-04 逐项对着代码核对并更新状态。
> 总体结论：**分层与管线基建完备、质量高，业务模型贫血——「形式完备、内核空心」**——框架层仍然成立；Hub 应用层已经做过一轮领域化（见「已落地」）。
> 原则：薄内核、约定驱动；涉及设计哲学取舍的条目（P3）先讨论后实施。

## 已落地

- **审计字段自动填充**（原 P2）：`AuditSaveChangesInterceptor` 统一填充 `IAudit` 字段，业务代码不再手工赋 `CreationTime` / `Creator`（2026-11-22）。
- **`EFUnitOfWork` 调试输出清理**（原 P0）：`[UOW-DIAG]` 标记的调试输出已清零。
- **Hub 应用层的富模型实践**：SpiderScript 与悬赏需求的状态机、执行记录 `Finish`、数据源 `MarkNormal` / `MarkError`、树移动与图谱合并等领域服务——实体方法守护不变量并抛 `BusinessRuleException`，跨聚合联动走事件（悬赏响应的创建 / 采纳事件驱动计数与推进，工作单元提交后分发）。这验证了「实体方法 + 不变量守护」与泛型 CRUD 管线可以共存；框架层自己的试点仍是下面的第 6 项。

## P1 — 接通现成管道（性价比最高）

### 1. 领域事件订阅侧打通（框架层仍零流量）

- **现状**：发布侧每次写操作都发事件（通用 Command Handler）+ EventOutbox 兜底；订阅侧框架层只有 MessageCenter 的泛型桥接（`src/Modules/Message/Leelite.Modules.MessageCenter/Notifications/NotificationEventHandler.cs`），全库没有任何业务事件实现 `INotificationEvent`。候选 `RoleCreatedDomainEvent`（`src/Modules/Identity/Leelite.Modules.Identity/Events/Role/RoleCreatedDomainEvent.cs`）仍是死代码：无发布者、无订阅者。
- **做什么**：接上第一个框架层业务事件，走通「发布 → 桥接 → 站内消息」闭环；顺手决断 `RoleCreatedDomainEvent` 是接线还是删除。
- **验收**：至少 1 个业务事件端到端落地。
- **参考**：事件体系二阶段提交 `ae64d16`（Outbox）、`2fca5c9`（MessageCenter 桥接）。

### 2. 占位契约决断：IDomainEventStore / ICommandStore

- **现状**：`src/Framework/Leelite.Framework.Domain/Event/IDomainEventStore.cs` 与 `Command/ICommandStore.cs` 仍只是空占位契约。
- **做什么**：实现（对接 Outbox 落库查询）或删除（YAGNI）。二者选一，不留悬空接口。

## P2 — 数据层自动化（补基建缺口）

### 3. 软删除自动化

- **现状**：没有软删除的全局查询过滤器，软删靠显式 `entity.Delete()` + Service 层 Delete / Recover 换 Update；查询不会自动过滤已删数据。
- **约束（2026-12-04 核对）**：多租户基类 `MultiTenantDbContext` 已经给租户实体挂了查询过滤器，代码注释写明「同一实体不可再手工 `HasQueryFilter`（EF 限制单过滤器）」。EF Core 10 已支持每个实体多个查询过滤器——实施前先核实这条限制在当前版本是否仍成立，成立的话软删条件要并入同一个过滤器表达式。
- **注意**：与审计拦截器一并设计；存量查询语义需逐模块核对（原来能查到已删数据的点）。

### 4. 乐观锁生效

- **现状**：`IVersion`（`src/Framework/Leelite.Framework.Models/Version/IVersion.cs`）存在，但 `HasVersion()`（`src/Framework/Leelite.Framework.EntityFramework/Conventions/VersionModelBuilderExtensions.cs`）只配列、没有 `IsConcurrencyToken()`，框架层的并发标记形同虚设。
- **参照**：应用层各自处理——Inquiry 的询价单与积分账户在模块配置里显式把 `Version` 配成并发令牌，并发冲突返回「操作冲突，请刷新后重试」。
- **做什么**：`HasVersion()` 补 `IsConcurrencyToken()`；评估存量实体与 MessageCenter 高频写路径的影响；并发冲突在上层要有明确响应。
- **验收**：并发更新冲突抛 `DbUpdateConcurrencyException` 且上层有明确响应。

## P3 — 模型与设计转型（先讨论再动）

### 5. 聚合根事件集合

- **现状**：`AggregateRoot<TKey>` 纯标记基类（`src/Framework/Leelite.Framework.Domain/Aggregate/AggregateRoot.cs`）：无事件集合、无 `RegisterDomainEvent`；事件目前只能由 Handler / 服务经 `IDomainEventBus` 或工作单元 `AddEvent` 发，聚合自身不产事件。
- **讨论点**：聚合根加事件集合 + 提交时由工作单元自动收集分发（对齐现有 `TakeEvents` 机制）。涉及「薄内核 vs ABP 式聚合事件」的取舍。

### 6. 富模型试点（不变量进实体，框架层）

- **现状**：框架层的实体是纯 `get; set;` 属性袋，无一处聚合方法守护不变量；校验全在 DTO 字段级（FluentValidation NotEmpty / MaxLength），无跨字段业务规则。
- **讨论点**：挑 1–2 个核心聚合（User / Message）试点——行为方法 + 不变量守护，验证与泛型 CRUD 管线、AutoMapper 直映射的兼容性，再定推广节奏。涉及「可读性优先」的设计哲学，先定取舍标准；Hub 应用层的实践（见「已落地」）可作为参照。

### 7. 领域规则归位（消漏层）

- **现状**：领域服务为零（`IDomainService` 纯标记、业务零命中），真实规则寄居第三方与漏层：
  - `src/Modules/Identity/Leelite.Modules.Identity.Api/AccountController.cs` 控制器直通 ASP.NET Identity `UserManager`（完全绕过自家 Service / CommandBus / 事件管线）；
  - `src/Modules/Message/Leelite.Modules.MessageCenter/Repositories/MessageRepository.cs` 归属校验放在仓储。
- **讨论点**：定规则归属原则（第三方 Manager 之外的自有规则放哪层），逐点归位。

### 8. 按需项（薄内核原则，等真实痛点）

- 强类型 ID（TypedId）抽象、领域工厂、框架层种子数据设施（IdentityServer 已在模块层自实现可抽）。

## 观察项（暂不立项）

- CQRS 物化读模型 / 查询处理器抽象（查询现直走 EF IQueryable）。
- 进程间 / 异步事件拓扑（当前进程内同步多播 + Outbox 已够用）。
- MessageDispatcher pipeline behaviors。
- 切面对静态 `HostManager.Context.HostServices` 服务定位器的解耦（AspectInjector 注入上下文限制，动静大）。代价之一：测试里触发织入切面要先装配这个静态服务提供程序——框架测试项目为此有禁并行集合约定（`TestCollections.HostManagerStaticState`）。
- 骨架模块（Authorization / AuditTrail / Area / DataDictionary / Organization）按需补齐，维持架构预留定位。
