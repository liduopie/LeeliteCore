# 事件体系分层设计（讨论稿）

> 状态：**待讨论，未实施**。按"先讨论后实施"约定，本文只沉淀设计要点与决策问题。
> 背景：方向 C 内化第三批 —— 本地事件 → UoW 提交后发布 → Outbox → MessageCenter 分布式投递。

## 现状

- `IDomainEventBus.PublishAsync` → `MessageDispatcher.Publish`（进程内多播，同步 await，**发布即执行**）。
- 调用方：CRUD CommandHandler（Create/Update/BatchSave 均在保存实体后发布 `CreatedEvent<T>` 等）。
- 问题：**事件在 UoW/事务提交前发布** —— 若事务回滚，事件已扩散（读到未提交数据或脏事件）；反向问题：事件处理器抛异常会连累业务事务。
- `MessageCenter` 模块：多通道（SignalR/微信/短信/推送）的**通知投递**体系，与领域事件尚无集成。
- `DomainEventBus.Subscribe` 仍是空实现（显式订阅语义未定）。

## 目标架构（ABP 分层参考 + Leelite 裁剪）

```
业务命令 → CommandHandler
             │ SaveChanges（UoW 事务内）
             ▼
       收集领域事件（不发布）     ← 改动点 1：发布改为登记
             │ UoW 提交成功后
             ▼
       本地分发（MessageDispatcher，现状能力）
             │ 处理器中需要跨进程/通知的
             ▼
       Outbox 落库（同事务）      ← 改动点 2：新增
             │ 后台投递器（Hangfire 已有）
             ▼
       MessageCenter 多通道投递（SignalR/微信/短信/推送）
```

## 改动点与设计问题

### 1. 事件收集与延迟发布（必须先做）

- 语义：`PublishAsync` 从"立即执行"改为"登记到当前 UoW"，提交成功后统一分发；无 UoW 场景（如测试）退化为立即执行。
- 实现路径：`UnitOfWork`（EFUnitOfWork）增加 `List<IDomainEvent> Events` 与 `OnCommitted` 钩子；`DomainEventBus` 从 `IUnitOfWork`（可空）取收集器。
- **决策问题 A**：无事务上下文时的行为 —— 退化为立即分发（保持向后兼容）还是显式报错（强约束）？倾向：退化 + Debug 日志。

### 2. Outbox 模式（第二阶段）

- 新表 `EventOutbox`（Id/Type/Payload(jsonb)/CreatedTime/TryCount/Status）—— 放哪个 Context？
  - 方案 i：新建 `Leelite.Core` 层的 `MessagingContext`（事件是框架能力）—— 但 Core 不应有 DbContext（分层）；
  - 方案 ii：放 `Leelite.Framework.EntityFramework`（Domain 层的存储配套）—— **倾向**；
  - 方案 iii：独立模块 `Leelite.Modules.Outbox` —— 过重。
- 落库时机：与业务实体同事务（保证原子性）；投递器用 **Hangfire 现有基础设施**（RecurringJob 扫表重试）。
- Payload 序列化：System.Text.Json（已全局可用）。

### 3. 与 MessageCenter 的边界

- 领域事件（框架语义）vs 消息通知（业务投递）：**Outbox 投递器把事件转交 `MessageCenter` 的发送接口**，由它决定通道（SignalR 在线 / 短信离线等）。
- 事件类型 → 通道映射策略：约定（`INotificationChannel` 标记接口）或配置。**决策问题 B**。

### 4. Subscribe 空实现的处置

- 方案 i：删除（多播 handler 已覆盖订阅语义）—— **倾向**，避免两套订阅模型；
- 方案 ii：实现为 `IObservable<T>`（响应式）—— 过度设计。

## 实施批次建议（讨论通过后）

1. **第一步（小）**：UoW 事件收集 + 提交后本地分发（含退化行为）；补 DomainEventBus 行为测试。
2. **第二步（中）**：Outbox 表 + 迁移 + Hangfire 投递器；与 MessageCenter 的转发接口。
3. **第三步（可选）**：Subscribe 删除、事件→通道映射配置化。

## 风险与回归面

- CommandHandler 的发布行为变更（时序后移）—— 需复核现有 handler 是否依赖"发布即完成"（如处理器读库期望看到刚写的数据：提交后分发反而更正确）。
- 测试基线：Framework.XUnitTest 现有 18 个 + 新增事件时序测试。
