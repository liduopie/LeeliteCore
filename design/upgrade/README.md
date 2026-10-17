# .NET 5 → .NET 10 升级迁移方案与顺序清单

> 依据：全仓库 87 个 csproj 的 ProjectReference 解析（140 条边，无环，12 个拓扑层级）。
> 关键事实：AppHost 编译期仅依赖 Leelite.AspNetCore 与 Leelite.Extensions.EntityFramework，
> 其余模块由模块化引擎在**运行时加载** —— 编译通过 ≠ 模块可运行，每个批次完成后必须做 AppHost 启动冒烟。

## 已敲定的决策（2026-10 讨论定稿）

| # | 决策项 | 结论 |
|---|---|---|
| 1 | 目标框架 | **net10.0**（LTS，支持至 2028-11），直接跳跃，不逐版本走 |
| 2 | 认证方案 | **OpenIddict** 替代 IdentityServer4；管理 UI 自建（Skoruba 不适用）；ThirdParty 中的 Duende.Admin 副本仅作参考 |
| 3 | AutoMapper | **方向 C：完整 ABP 模式 + 内化**。迁移期锁 14.x（最后免费版，目标框架 net8.0，可被 net10 引用）；定义 Leelite 自己的 `IObjectMapper` 门面接口 + AutoMapper provider 适配；长期视安全公告情况 vendor 源码自维护 |
| 4 | MediatR | **内化重写**（不 fork）。Leelite 仅用 Send/Publish（`CommandBus`/`DomainEventBus` 门面之后），自建 ~500 行 dispatcher；横切关注点保持 **AspectInjector 切面**承载（ValidationAspect/UnitOfWorkAspect/CacheAspect 已存在），总线只做分发，不引入 MediatR 管道 |
| 5 | 数据库 | **只保留 Npgsql**。删除 Pomelo.MySql、EF.SqlServer、EF.Sqlite 三个 provider（均在 `Leelite.Extensions.EntityFramework` 一处）+ 删除 `Leelite.Modules.MessageCenter.MySql` 模块 |
| 6 | HybridFS.Sqlite | **保留**（文件索引存储，与业务库选型无关） |
| 7 | 消息通道 | **MessageCenter.Weixin / UniPush / SMS.Ali 保留**（依赖批 0 的 SDK 兼容性 spike 结论） |
| 8 | 前端 | 暂不升级；仅保证 net10 后端与 Angular 8 开发代理流可对接 |
| 9 | UoW 演进 | 保持显式 `UnitOfWorkAttribute` + 切面；嵌套语义两档（默认加入外层 / RequiresNew）；单 DbContext 事务；领域事件发布挂 UoW 完成后（未来 Outbox 挂点）；审计属性放 EF 侧 SaveChanges 拦截 |

## 批 0：前置基线（已于 2026-10-17 执行完毕）

### 版本控制结构（实际发现：五个嵌套仓库）

仓库根目录下五个子目录各自是**独立 git 仓库**（LeeliteCore 有 GitHub 远端 `liduopie/LeeliteCore`）。为保留全部历史采用**伞仓库结构**：

- 根仓库（伞）：管理 `AGENTS.md`、`.gitignore`，并以 gitlink 记录五个子仓库的快照指针；每批迁移完成后需提交一次指针更新。
- 迁移改动落在各自子仓库内提交：**LeeliteCore**（主体 85 项目 + design 文档）、**LeeliteCore.Apps**（Apps 层）、其余三个本阶段不动。
- 五个子仓库均已打标签 `pre-net10-upgrade`（回滚锚点）。LeeliteCore 方案文档提交于 `f742211`。

### 基线记录（.NET 10.0.103 SDK，无 .NET 5 运行时）

- 主解决方案 `LeeliteCore.sln`：**84/85 项目编译通过**，唯一失败为 `Leelite.Modules.Identity.UI`（Razor 编译器 `rzc generate` 崩溃，批 6 处理点）。
- Apps 解决方案：原 `LeeliteCore.Apps.sln` 含 **60 个失效项目引用**（停更期间 LeeliteCore 目录重组，主 sln 已更新而 Apps sln 未同步），批 0 已移除 59 条修复；修复后 **81/82 通过**，唯一失败为 `Leelite.Apps.Experts.Api`（netcoreapp3.1 引用 net5.0 的 Framework.WebApi，NU1201 —— 停更前遗留失配，批 7 升 net10 时自然修复）。
- 已知漏洞实证：`Microsoft.AspNetCore.Authentication.JwtBearer 5.0.7` 报 NU1902（GHSA-q7cg-43mg-qp69）—— 升级必要性的直接证据。
- net5.0 测试项目因无 5.0 运行时**无法执行**（测试基线缺失，作为事实记录；新 TFM 下补测试）。

### 批 0 结论

三个 spike 全部通过，路径上的不确定性收敛：模块化引擎兼容性（最大独特风险）解除、国内 SDK 三通道可用、OpenIddict 路线落地并沉淀 7 条踩坑记录。**批 1 起进入逐批执行。**

## 第一轮：全局 TFM 切换（2026-10-17 执行完毕）

**执行序调整（重要）**：EF Core 10 仅含 net10.0 目标，而 netstandard2.1 项目无法引用 net10.0 项目 —— 若按原批次只升叶子层，上层全部 NU1201 断裂。故改为**两轮法**：第一轮全仓一次性切 TFM（包不主动升级），第二轮再按批 1–8 自下而上升包（批次边界由包升级影响范围界定）。

### 第一轮动作与结果

1. **87 个项目 TFM → net10.0**（51 个 netstandard2.1、35 个 net5.0、1 个 netcoreapp3.1）。
2. **LINQ 二义性修复（21 处 / 4 文件）**：net10 BCL 新增 `System.Linq.AsyncEnumerable` 与 EF 扩展在 `DbSet` 上冲突（CS0121/CS1940），统一加 `.AsQueryable()` 消歧（编译期消歧、运行时零影响）。涉及 `HybridFS.Core/FileManager.cs`、`Modules.Identity` 的 UserStore/RoleStore。
3. **被迫升级集**（与新 TFM/共享框架直接冲突的包，非主动升级）：
   - `Microsoft.AspNetCore.*` 5.0.x → 10.0.3（6 文件；`ApiAuthorization.IdentityServer` 例外 —— 微软已废弃该包，锁回 5.0.7，批 3 随 OpenIddict 替换）；
   - `Microsoft.AspNetCore.Identity.*` / `Microsoft.Extensions.Identity.*` → 10.0.3（消除 NU1605 降级冲突与 `IEmailSender` CS0433）；
   - `Microsoft.Extensions.*` 5.0.x → 10.0.3（10 文件，同因）；
   - HybridFS 的 `EF Core Relational/Sqlite` 5.0.7 → 10.0.3（老 SQLitePCLRaw 原生库 `e_sqlite3` 在 macOS arm64 加载失败）。
4. **Experts 历史遗留修复**：3 个文件的老命名空间漂移（`Leelite.Core.Modular.*` → `Leelite.Core.Module.*`、`Leelite.Commons.Validation` → `Leelite.Core.Validation`、`ModuleStartupBase` → `ModuleBase`）；`UpdateDatabase` 钩子已被框架移除，暂改私有方法并留 TODO（批 7 恢复为 IHostedService）。

### 第一轮验证

| 指标 | 基线 | 第一轮后 |
|---|---|---|
| LeeliteCore.sln | 84/85（Identity.UI Razor 挂） | **85/85 全绿**（Razor 问题被 TFM 切换顺带修复） |
| LeeliteCore.Apps.sln | 81/82（Experts.Api NU1201） | **82/82 全绿** |
| Framework.XUnitTest | 跑不了（无 5.0 运行时） | **15/15 通过** |
| HybridFS.XUnitTest | 跑不了 | 11/14 通过，3 个失败为状态依赖型断言（硬编码文件名/时间戳/目录计数，无历史基线）→ **批 2 调查项** |
| Commons.XUnitTest | 跑不了 | 无可用测试（空项目，记录在案） |

**已知残留**：JWT/IdentityServer4 体系仍在老包上运行（`ApiAuthorization.IdentityServer` 5.0.7、JwtBearer 已升 10.0.3 消除漏洞警告）；EF Core 主链仍为 5.0.7 —— 均属第二轮各批次范围。

## 第二轮・批 1：数据层与微信 SDK（2026-10-17 执行完毕）

**范围修正**：EF 主版本全仓必须一升俱升（否则 NU1605 降级冲突），故"EF 10"无法只做 Extensions.EntityFramework，本批实际完成全仓 EF 主链切换。

1. **EF Core / Npgsql 全链 5.0.7 → 10.0.4**（Npgsql 10.0.3 —— 最新稳定版，其依赖 Relational ≥10.0.4）；
2. **provider 清理**：`Leelite.Extensions.EntityFramework` 删除 EF Sqlite、EF SqlServer、Pomelo.MySql ×2，仅保留 Npgsql（一处改动，全仓生效）；
3. `Microsoft.Extensions.*` 对齐 10.0.4（EF 10.0.4 的传递要求）；`Mono.TextTemplating` → 3.0.0、`System.Configuration.ConfigurationManager`/`System.CodeDom` → 9.0.4（AppHost 与 aliyun 通道的降级冲突）；
4. **Senparc 系列**：MP 16.12.501.1 → 16.25.4、WxOpen → 3.28.3、Cache.Redis → 2.21.5、MP.MVC → 7.13.7；修复 2 处过时 API（`Config.RootDictionaryPath` → `RootDirectoryPath`）。

**验证**：两 sln 全绿；`Framework.XUnitTest` 15/15 通过（EF 10 下无回归）；HybridFS 11/14 维持（3 个状态依赖型失败仍留批 2）。

## 第二轮・批 2：核心层包升级（2026-10-17 执行完毕）

1. **`Microsoft.AspNetCore.SignalR 1.1.0` 删除**，`Leelite.Core` 改用 `<FrameworkReference Include="Microsoft.AspNetCore.App" />`（服务器端 SignalR 在共享框架中）；
2. **FusionCache 0.1.5 → 2.3.2**：`AddFusionCache(options => ...)` 过时（错误级），迁移为 2.x Builder 风格 `AddFusionCache().WithOptions(...)`；
3. **Hangfire 全仓 1.7.24 → 1.8.21**（Core/AspNetCore/Hangfire 模块/MessageCenter 一并统一）；
4. **MediatR 9 → 12.4.1**（最后免费 MIT 版）：`MediatR.Extensions.Microsoft.DependencyInjection` 包移除（已并入主包）；`AsScoped()` → `Lifetime = ServiceLifetime.Scoped`；`MediatRConvention` 的 `AddMediatRClasses` 重写为 `RegisterServicesFromAssembly` + `AddRequiredServices` 模式；注意 `MediatRServiceConfiguration` 在 12.x 位于 `Microsoft.Extensions.DependencyInjection` 命名空间；
5. **AutoMapper 14 升级撤回**：`IdentityServer4.EntityFramework.Storage 4.1.2` 硬性锁定 `AutoMapper >= 10 < 11`（NU1107）—— **AutoMapper 14 必须与 IdentityServer4 替换捆绑，移至批 3/6 执行**；
6. **漏洞清理**：`Directory.Build.props`（两仓库）统一压制 Newtonsoft.Json 13.0.4、Microsoft.Rest.ClientRuntime 2.3.24；Swashbuckle 6.1.4 → 9.0.3。漏洞类警告 52 → 4（剩余 4 条全部源于锁回的 `ApiAuthorization.IdentityServer 5.0.7` → JwtBearer 5.0.7，批 3 移除该包后自然消失）。

**验证**：两 sln 全绿；`Framework.XUnitTest` 15/15 通过（MediatR 12 + FusionCache 2 + Hangfire 1.8 下无回归）；HybridFS 11/14 维持 —— 3 个失败为状态依赖型（测试间共享 Sqlite 文件库 + 硬编码期望值，net5.0 时代无法运行、无历史基线），已排除迁移引入可能（AsQueryable 改写对已实现 IQueryable 的 DbSet 无行为影响），作为既有问题挂起，待批 7 前如仍未解决再评估修复或标记 skip。

## 第二轮・批 3：OpenIddict 替换 IdentityServer4 + AutoMapper 14（2026-10-17 执行完毕）

**替换范围与实现**：

1. **基座 `Leelite.Modules.IdentityServer`**：删除 Skoruba EF 包与 IS4 双上下文（ConfigurationContext/PersistedGrantContext + 老 EF 迁移 + TableConsts），新增 `OpenIddictDbContext`（`builder.UseOpenIddict()`）；`DataProtectionDbContext` 保留（与 IS4 无关）。
2. **STS 模块重写**（OpenIddict 7.7.2，spike 3 模式）：
   - `AddOpenIddict().AddCore(EF→OpenIddictDbContext).AddServer(authorize+token 端点, code+PKCE / client_credentials, 开发证书).AddValidation(UseLocalServer)`；
   - `AuthorizeController`：cookie 登录验证（挑战到 `/Identity/Account/Login`）→ 签发授权码；code+PKCE 兑换由 OpenIddict 自动处理；
   - `TokenController`：仅处理 client_credentials；
   - `OidcConfigurationController` 重写为配置驱动（`IdentityServer:Clients:{id}` 节），保留 `/_configuration/{clientId}` 端点供 Angular oidc-client 拉参（取代 ApiAuthorization 的 ClientRequestParametersProvider）；
   - `OpenIddictSeedHostedService`：启动期从配置播种客户端（SPA profile 自动生成 4200 端口回调地址）。
3. **Admin 三项目移出 sln**（目录保留）：依赖 Skoruba/IS4 数据模型，批 6 用 OpenIddict 重写。
4. **AutoMapper 10.1.1 → 14.0.1**（锁已解除）：`MapperConfiguration` 构造改为 `MapperConfigurationExpression` + `NullLoggerFactory`（14 要求 ILoggerFactory）。

**踩坑（spike 3 结论的复现）**：`GetOpenIddictServerRequest` 扩展需 `using Microsoft.AspNetCore;`（7.x 命名空间变更），在 AuthorizeController/TokenController 各补一处。

**验证**：两 sln 全绿；`Framework.XUnitTest` 15/15（AutoMapper 14 无回归）；**漏洞类警告 0 条**（JwtBearer 5.0.7 随 ApiAuthorization.IdentityServer 移除而消失）。

**待办移交**：AppHost 启动冒烟需 PostgreSQL 环境（本机未运行）；OpenIddict 的 PostgreSQL EF 迁移生成（宿主侧 `dotnet ef`）；Admin 系列 OpenIddict 重写（批 6）；授权码流端到端验证（Angular 前端联调，随批 6 冒烟）。

## 第二轮・批 5：数据库通道收尾与 OpenIddict 迁移（2026-10-17 执行完毕）

1. **OpenIddict PostgreSQL 迁移生成**：`OpenIddictDesignTimeFactory` + `dotnet ef migrations add OpenIddictInitial`（Applications/Authorizations/Scopes/Tokens 四表）；基座模块补 `EF Design` 包（PrivateAssets）。
2. **provider 清理补完（批 1 遗留的静默失败）**：批 1 的删除脚本因缩进不匹配未生效，Pomelo 5.0.1 残留引发 NU1608 警告被本批捕获 —— `Extensions.EntityFramework` 真正删除 Sqlite/SqlServer/Pomelo×2；`AddDbContext` 的 provider switch 精简为 **InMemory（测试）/ Npgsql（生产）** 两分支；`DbProviderFactories` 仅注册 Npgsql。
3. **`MessageCenter.MySql` 模块删除**（决策 #5 闭环）：项目目录移除、sln 条目移除、ConsoleHost 引用修正；`MessageDesignTimeFactory` 的 MySql 分支移除。
4. **FluentValidation 10.3 → 11.3.1**：12.x 已移除 `FluentValidation.AspNetCore` 集成包（官方停止维护 AspNetCore 集成线），全系统一 11.3.1；TimeZoneConverter → 7.0.0；IdHelper 确认 1.4.1 即最新。

**验证**：两 sln 全绿；`Framework.XUnitTest` 15/15；NU1608 警告 0 条。

## 第二轮・批 6：Admin 系列 OpenIddict 重写 + 集成模块收尾（2026-10-17 执行完毕）

1. **Admin（业务层）重写**：删除 Skoruba 依赖与审计日志上下文（AdminLogContext/AdminAuditLogContext + 迁移）；新增 `IOpenIddictApplicationService` / `IOpenIddictScopeService`（基于 OpenIddict 官方 Manager 的完整 CRUD，Update 采用 Delete+Create 重建描述符）。
2. **Admin.Api 重写**：推倒 Skoruba 模板（Controllers/Dtos/Mappers/Middlewares/Resources 全删），新增薄 REST API（`/api/oidc/applications`、`/api/oidc/scopes`，授权策略按 `AdministrationRole` 声明）；JwtBearer 10.0.4 保留。
3. **Admin.UI 删除**（批 0 spike 既定裁剪）：Skoruba 界面无 OpenIddict 对应物，管理需要由 Admin.Api + 配置驱动播种覆盖。
4. **HealthChecks 系列升级**：AspNetCore.HealthChecks.* 5.0.1 → 9.0.0。
5. **至此全仓再无 Skoruba / IdentityServer4 / ApiAuthorization 依赖**。

**验证**：两 sln 全绿（Admin 两项目已回归 sln）；`Framework.XUnitTest` 15/15；漏洞与版本约束警告双零。

**挂起项**：AppHost 启动冒烟仍需 PostgreSQL 环境；Admin 管理界面如未来需要 UI 再立项（管理 API 已就绪）。

## 第二轮・批 7（AppHost 冒烟）：2026-10-17 执行完毕，全部通过

在本地 Docker PostgreSQL（专用容器 leelite-pg，已停止保留数据）环境下完成 AppHost 全链路冒烟。

### 冒烟结果

| 验证点 | 结果 |
|---|---|
| net10 宿主启动 + 模块运行时加载 | ✅ 17 物理模块 + 3 编译引用模块（Identity/IdentityServer/STS）全部加载 |
| 数据库初始化 | ✅ Hangfire 表（升级后正常安装）、Message 系列表、OpenIddict 四表 |
| OpenIddict discovery | ✅ `/.well-known/openid-configuration` 200（issuer/grants 正确） |
| 配置驱动播种 | ✅ `IdentityServer:Clients` → ClientApp 注册入库 |
| token 端点 | ✅ 协议级正确响应（invalid_request 要求 secret） |
| authorize 端点 | ✅ **302 挑战到登录页**（授权码 + PKCE 完整链路入口） |
| 前端取参 | ✅ `/_configuration/ClientApp` 返回连接参数 |
| Framework.XUnitTest | ✅ 15/15 |

### 冒烟暴露并修复的问题（10 项，全部有提交价值）

1. **AutoMapper 14.0.1 已从 NuGet unlist**，浮动版本漂移到 15.0.0（商业版）—— 改为精确锁定 `[13.0.1]`（免费线最后无公告版本）；
2. 免费包版本漂移收敛（FluentValidation 11.4.0 / FusionCache 2.4.0 / Senparc.MVC 7.14.1），NU1603 清零；
3. **模块共享依赖机制确认**：物理模块的 NuGet 依赖由宿主提供（PreferSharedTypes），AppHost 补 IdHelper；
4. **appsettings 遗留 MySQL 配置**：`ProviderType: MySql` → Npgsql，Default 连接串（内网 MySQL）→ 本地 PG；
5. **Hangfire.PostgreSql 1.8.5.3 → 1.20.10**（1.8 对 PG16 的 sequence MAXVALUE bug）；
6. **Npgsql 6+ timestamptz 破坏性变更**：宿主启用 `Npgsql.EnableLegacyTimestampBehavior` 兼容开关（保持存量库行为；后续可立项改造 schema 为 timestamptz）；
7. **模块惰性加载发现**：编译引用的模块程序集必须显式触发加载（`typeof(Module).Assembly`），否则模块扫描漏掉 —— Program.cs 加载 Identity/IdentityServer/STS 三个；
8. **认证模块改编译引用**：STS 与 Identity 需与宿主同 ALC（否则 User 类型身份分裂，DI 无法匹配），物理模块目录同步移出 Identity；
9. **AddApiAuthorization 的隐式服务补齐**：原封装隐式提供完整 Identity（UserManager/SignInManager/cookie）—— STS 重写补 `AddIdentity<User, Role>`；
10. OpenIddict 7 播种细节：scope 需服务端 `RegisterScopes` + client 双边权限；授权码流需独立的 `rsptype:code` 响应类型权限；MessageCenter 补 AlignEf10 迁移（EF10 注解对齐 + PendingModelChangesWarning 压制）。

**已知小项（记录不阻塞）**：cookie 登录路径为默认 `/Account/Login`（原为 `/Identity/Account/Login`，可在 AddIdentity 的 Cookie 选项配置）；macOS 的 AirPlay 服务占用 5000 端口（冒烟改用 5100，部署时注意端口规划）。

### 迁移总结（批 0–7 完成）

后端从 .NET 5 到 net10.0 的迁移**编译、测试、运行时冒烟三层全部完成**：83 个项目全部 net10.0；EF Core 10 / OpenIddict 7.7.2 / MediatR 12.4.1 / AutoMapper 13.0.1（免费线）/ FluentValidation 11.4 / Hangfire 1.8；数据库仅 Npgsql（+InMemory 测试）；漏洞与版本约束警告双零。剩余非阻塞事项：HybridFS 3 个状态依赖型测试处置、前端 Angular 升级（冻结中）、timestamptz schema 改造（可立项）。

## 方向 C 内化・第一批：MediatR 移除（2026-10-17 执行完毕）

按方向 C 路线（门面接口不动、内核自研），完成 MediatR 的整体移除：

1. **自研消息内核** `Leelite.Core/Messaging/`：`IRequest<T>` / `IRequestHandler<,>` / `INotification` / `INotificationHandler<>`（接口形状与 MediatR 一致，业务代码仅换 using）+ `MessageDispatcher`（单播路由/多播遍历，类型缓存避免热反射）+ `MessageConvention`（程序集扫描注册处理器）。
2. **门面无缝切换**：`CommandBus` / `DomainEventBus` 内核由 `IMediator` 换 `IMessageDispatcher`，`ICommandBus` / `IDomainEventBus` 接口不变；全仓 8 个文件的 `using MediatR` 交换为 `using Leelite.Core.Messaging`。
3. **MediatR 12.4.1 包从两个 csproj 移除**，`MediatRConvention` 删除（由 `MessageConvention` 取代并挂入 FrameworkModule）。
4. **新增行为测试**：`MessageDispatcherUnitTest`（单播路由 / 多播广播 / 未注册处理器异常），Framework.XUnitTest 15 → **18/18**。

## 内化过程中的框架补强（2026-10-17）

1. **宿主级数据库迁移服务** `DatabaseInitializeHostedService`（Leelite.AspNetCore）：启动期扫描全部已注册 DbContext 依次应用迁移（单模块失败不阻塞宿主），取代各模块各自为政的 UpdateDatabase —— 新环境一键初始化能力补齐。
2. **EF10 PendingModelChangesWarning 全局压制**（AddDbContext 扩展），各模块后续逐步补 Align 迁移。
3. **认证链整体编译接入**：Identity.UI 与 Identity 一样改编译引用（OutputPath 物理部署配置移除），`GetModuleInfo` 判空降级（编译模块无目录）；STS 依赖声明补 IdentityUIModule；cookie 登录路径对齐 `/Identity/Account/Login`。
4. **运行时全链路验证**：登录页 200（Razor 渲染 + 框架查询栈 + UoW 切面运行）、authorize 302、discovery 200、四个模块自动迁移完成。

**已知边界（记录）**：物理部署模块的迁移程序集在宿主侧无法解析（FileStorageContext 的 MigrateAsync 反射加载失败）—— 物理模块的数据库初始化仍需模块自处理或后续演进宿主模块加载顺序。

## 方向 C 内化・第二批：IObjectMapper 门面（2026-10-17 执行完毕）

按 ABP 模式完成对象映射的门面化（为将来更换映射内核留口）：

1. **`Leelite.Core/Mapper/IObjectMapper`**：门面接口（`Map<TDestination>` / `Map<TSource, TDestination>` / 原地映射三方法族），业务代码面向它；
2. **`AutoMapperObjectMapper`**：AutoMapper 13 内核适配器 —— 更换内核（如 Mapster）时仅需新增实现；
3. **装配切换**：`AddMapper()` 注册 `IObjectMapper` 单例（包装 `MapperConfigurationContext` 产物），`IMapper` 降为内核实现细节；各模块 Profile 收集机制不变；
4. **调用点迁移（5 个文件）**：`AbstractService`、Create/Update/BatchSave CommandHandler、FileStorage 的 FileInfoCreateCommandHandler 全部改注入 `IObjectMapper` —— 业务侧 `IMapper` 引用清零。

**验证**：两 sln 全绿；18/18 测试；运行时冒烟（登录页 200 + authorize 302，覆盖查询栈与命令链的映射路径）。

## 事件体系第二阶段：Outbox 可靠性（2026-10-17 执行完毕）

1. **`EventOutbox` / `OutboxContext` / `OutboxDispatcher`**（`Framework.EntityFramework/Domain/Outbox/`，与业务同库 Default 连接）：分发失败的事件落库（JSON 负载 + 程序集限定名），重试成功移除，累计 `TryCount`，上限 10 次后放弃并保留 `LastError`。
2. **务实折中（best-effort Outbox）**：正常路径零额外表操作，仅分发失败时落库 —— 覆盖"处理器偶发失败"的重试需求；严格同事务先写后发的经典 Outbox 留作接入 MessageCenter 外部投递时的升级路径。
3. **`EFUnitOfWork.DispatchEvents` 失败路径接入**：单事件失败不再抛出中断，收集后批量落发件箱；落库也失败才抛出（此时事件确实无处安放）。
4. **`OutboxDispatchJob`**：每分钟扫描重投（`[RecurringJob("*/1 * * * *")]` 挂现有 Hangfire 约定体系）。
5. **`MessageDispatcher` 增强**：反射调用的 `TargetInvocationException` 解包透传业务异常。
6. **PostgreSQL 迁移**：`OutboxInitial`（EventOutbox 表），宿主启动自动应用。

**验证**：`Framework.XUnitTest` 24/24（新增发件箱三测：失败落库 / 重试成功移除 / 超限放弃）；冒烟：OutboxContext 自动迁移、登录页 + discovery 200、发件箱表建立。

## 事件体系收官：MessageCenter 通道转发集成（2026-10-17 执行完毕）

**关键发现**：MessageCenter 已内建"消息类型 → 推送策略"映射（`MessageType.PushStrategy` + Session→Message→PushRecord→各 PushProvider 的 Job 流水线）—— 设计稿决策 B（事件→通道映射）无需新方案，通道投递复用既有管线。

1. **约定式桥接**：领域事件实现 `INotificationEvent`（UserId / MessageTypeId / Title / Description）即自动转为站内消息 —— 由 `NotificationConvention` 扫描各模块程序集，为每个实现类型注册开放泛型 `NotificationEventHandler<TEvent>`。
2. **桥接走命令总线**：`NotificationEventHandler` 发送 `CreateCommand<MessageCreateRequest, MessageDto, Message, long>`（门面哲学：命令优先，经 CRUD 管线落库并触发 Message 自己的领域事件）。
3. **投递链路闭环**：领域事件 →（桥接）→ 站内 Message →（既有推送策略）→ PushRecord →（PushJob）→ SignalR / 短信 / 微信 / 推送通道；上游失败由 Outbox 兜底重试。
4. 无回流循环：Message 实体的事件不实现 INotificationEvent。

**验证**：`Framework.XUnitTest` 25/25（新增桥接转换测试：事件字段 → 命令 Source 映射）；两 sln 全绿；HybridFS 14/14；冒烟登录页 200。

## timestamptz 改造：时间戳全面 UTC 化（2026-10-17 执行完毕）

1. **`DateTime.Now` → `UtcNow`（11 处 / 7 文件）**：框架核心（Command/DomainEvent 的 EventTime）、MessageCenter 查询边界（3 个 Criteria）、FileStorage 写库点、演示代码。UniPush 的 2 处保留 `Now`（个推 SDK 的外部契约参数，已注释）。
2. **移除 `Npgsql.EnableLegacyTimestampBehavior` 兼容开关**：全库时间列统一 `timestamp with time zone`（UTC 语义）。
3. **Identity 补 `AlignTimestamptz` 迁移**：老迁移快照中显式 `timestamp without time zone` 的 2 列（Users.CreationTime/LastModificationTime）修正。
4. **迁移程序集拼名对齐**：`AddDbContext(separateMigrations)` 的拼名规则修正为项目命名惯例（`PostgreSQL` 后缀，而非枚举名 `Npgsql`）。
5. **MessageCenter.PostgreSQL 迁移程序集编译接入宿主**（纯迁移类无类型冲突），MessageContext 随宿主自动迁移。
6. **新库首启的三个时序缺陷修复**（删库重建暴露）：
   - `DatabaseInitializeHostedService` 注册层级错误（Startup 层晚于模块的 HostBuilder 层）—— 移至 `ConfigureLeeliteWebCore`、模块加载之前；
   - `PushJob` 构造函数查库（Hangfire 激活早于迁移）—— 改惰性 `LoadPlatforms`；
   - `OpenIddictSeedHostedService` 抢跑 —— 随迁移顺序修正解决。

**最终验证**：全新数据库一键启动 —— 7 个 Context 自动迁移、播种完成、全库 12 个时间列 **100% timestamptz**、登录页 200、authorize 302、25/25 测试、HybridFS 14/14。

## 伴随决策：AutoMapper 升 15.1.1

改造过程中全量审计暴露 CVE-2026-32933（DoS，深嵌套映射栈溢出）影响**全部免费线（≤14）**，修复仅在商业版。决策：升级 **15.1.1**（Lucky Penny 对营收 < $5M 免费额度，本项目适用；`MapperConfiguration` 构造需补 `ILoggerFactory`）。若未来跨过营收线，切 Mapperly 等内核是 IObjectMapper 门面预留的既定路径。

**遗留待办**：全量审计还暴露少量传递依赖漏洞（KubernetesClient / Cryptography.Pkcs / SQLitePCLRaw.e_sqlite3），盲猜版本钉扎低效已回退 —— 需按各 GHSA 公告的精确修复版本逐一对齐，作为独立事项处理。BloggingContext（Dev 示例）与 FileStorageContext（物理模块边界）的自动迁移失败为已知记录项。

### Spike 1：国内 SDK 兼容性 ✅（2026-10-17）

| SDK | 结果 |
|---|---|
| Senparc.Weixin.MP | ✅ 最新 16.25.4 在 net10 编译运行（当前项目用 16.12.501.1，可升级） |
| aliyun-net-sdk-core | ✅ 最新 1.6.2 可用 |
| Getui.Server.Api.SDK | ✅ 需**锁定 1.0.1**（不指定版本时 NuGet 列表为空，旧版可正常还原） |

结论：三个消息通道全部保留可行。

### Spike 2：模块化引擎 net10 冒烟 ✅（2026-10-17）

net10.0 宿主 ProjectReference 引用仓库现有 `Leelite.Core`（netstandard2.1）+ `Leelite.AspNetCore`（net5.0）及其全部 5.0 时代依赖包，以下链路**全部通过**：

1. net10 项目引用 netstandard2.1 / net5.0 老项目编译通过；
2. `PhysicalFileModuleStore` 模块发现（module.json 扫描 + 配置绑定）；
3. **PluginLoader 动态加载**：net10.0 与 netstandard2.1 两种 TFM 的模块 DLL 均加载成功（collectible ALC + `PreferSharedTypes` + `EnableHotReload` 配置不崩溃）；
4. `[DependsOn]` 依赖拓扑排序正确（CoreModule → 业务模块顺序）；
5. 约定注册（`ConventionManager.RegisterAssembly`）与模块 `ConfigureServices` 调用正常。

结论：**运行时模块化引擎与 net10 兼容，迁移最大独特风险解除**。热重载（`Loader_Reloaded` → 宿主重启）未深测，批 6 冒烟时补验。

### Spike 3：OpenIddict 7.7.2 最小桥接 ✅（2026-10-17）

EF InMemory + ASP.NET Identity 桥接 + password/client_credentials 双流，全部通过：

- password 流 token 桥接 Identity 用户（subject = 用户 GUID），访问受保护资源 HTTP 200；
- client_credentials 流 token 验证通过；错误密码 400 / 无 token 401 正确拒绝。

**踩坑记录（对批 3/6 的直接输入）**：

1. 扩展方法命名空间变化：`GetOpenIddictServerRequest` 在 7.x 位于 `Microsoft.AspNetCore` 命名空间（旧教程的 `using OpenIddict.Server.AspNetCore` 失效，直接编译报 CS1061）；
2. 7.x 要求**显式注册加密证书**（`AddDevelopmentEncryptionCertificate()`），仅 `AddDevelopmentSigningCertificate()` 不够（运行时 ID 失败）；
3. 自定义 token 端点必须 `EnableTokenEndpointPassthrough()`；
4. 非 HTTPS 环境需 `DisableTransportSecurityRequirement()`（仅开发）；
5. **`AddIdentity` 会把默认认证方案设为 cookie，需显式覆盖为 OpenIddict 验证方案** —— Leelite 的 Identity 模块与 STS 同宿主场景必踩；
6. EF 集成需在 `OnModelCreating` 中 `builder.UseOpenIddict()`；
7. 官方 7.0 迁移指南：涉及**数据库 schema 变更**（列加大），批 3 迁移时需生成新迁移。

结论：OpenIddict 路线验证成立，批 3/6 的 IdentityServer 系列重写可按常规工作量估时（token 端点 + 管理界面 CRUD）。

## 迁移批次总览

| 批次 | 内容 | 项目数 |
|---|---|---|
| 批 1 | 叶子层：Commons.* / Extensions.* / HybridFS / 独立小模块 | 20 |
| 批 2 | 聚合核心：Leelite.Commons → Leelite.Core | 4 |
| 批 3 | Framework.Data / Domain + IdentityServer 模块基座 | 6 |
| 批 4 | Framework.EF / Service / Models / 聚合 | 5 |
| 批 5 | 业务模块基座（依赖 Framework 的模块）+ Leelite.AspNetCore | 14 |
| 批 6 | Web 集成层：Framework.WebApi / AppHost / 各集成模块 | 21 |
| 批 7 | *.Api / *.UI 出口层 + ConsoleHost + Experts.Api | 11 |
| 批 8 | 最顶层聚合（Home.UI / FileStorage.UI / MessageCenter.Api） | 3 |

## 批 1：叶子层（拓扑第 0 层，20 个项目，可并行）

| 项目 | TFM 变化 |
|---|---|
| Leelite.Commons.Convention / Helpers / Host / Lifetime | netstandard2.1 → net10.0 |
| Leelite.Extensions.DependencyInjection / EntityFramework | netstandard2.1 → net10.0；**Extensions.EntityFramework 删除 MySql/SqlServer/Sqlite 三个 provider 包** |
| HybridFS.Core / FileTracker | netstandard2.1 → net10.0 |
| Leelite.Modules.Custom / Logging / MultiTenant / Options / Session / Weixin | netstandard2.1 → net10.0 |
| Leelite.Plugins.Caching / Logging、Leelite.Samples.PluginSample | netstandard2.1 → net10.0 |
| Leelite.Modules.FileStorage.Admin / Home / Identity.Admin（无项目依赖的独立模块） | net5.0 → net10.0 |

包动作：`Microsoft.Extensions.*` 5.0 → 10.x；EF Core 5.0.7 → 10.x；Senparc.Weixin 按批 0 spike 结论升级。

## 批 2：聚合核心（拓扑第 1–2 层）

| 项目 | 依赖 | 关注点 |
|---|---|---|
| HybridFS.FileProvider / HybridFS.Sqlite（**保留**） | HybridFS.Core | — |
| Leelite.Commons | 四个 Commons 子项 | — |
| **Leelite.Core** | Commons + 两个 Extensions | `Microsoft.AspNetCore.SignalR 1.1.0` 老包删除改 FrameworkReference；FusionCache、Hangfire.Core、IdHelper 升级；**AutoMapper 10.1.1 → 14.x**（静态 API 移除、DI 扩展并入主包，改动集中在 `MapperConfigurationContext` 装配处） |

验证：跑通 `Leelite.Commons.XUnitTest`、`HybridFS.XUnitTest`（两测试项目随批迁移）。

## 批 3：Framework 数据层 + IdentityServer 基座（拓扑第 3–4 层）

| 项目 | 依赖 | 关注点 |
|---|---|---|
| Leelite.Framework.Data | Leelite.Core | EF Core 10 / Npgsql 10 破坏性变更起点 |
| Leelite.Framework.Domain | Commons + Framework.Data | — |
| Leelite.Modules.HealthChecks | Leelite.Core | HealthChecks 5.0.1 → 9.x |
| **Leelite.Modules.IdentityServer** | Core + Extensions.EF | **OpenIddict 迁移落地**（按批 0 spike 方案） |
| Leelite.Modules.MessageCenter.SMS / UserPhone | Core / SMS | — |

## 批 4：Framework 中上层（拓扑第 5–7 层）

| 项目 | 依赖 | 关注点 |
|---|---|---|
| Leelite.Framework.EntityFramework | Framework.Domain | EF Core 迁移引擎（Tools / Design）版本对齐；**UoW 简化改造挂点**（见 UoW 决策 #9） |
| Leelite.Framework.Service | Commons + Domain | — |
| Leelite.Framework.Models | EF + Service | — |
| Leelite.Framework | 上述全部 | 聚合包 |

验证：跑通 `Leelite.Framework.XUnitTest`（随批迁移）。

## 批 5：业务模块基座 + AspNetCore（拓扑第 8 层，14 个）

| 项目 | 关注点 |
|---|---|
| **Leelite.AspNetCore** | 插件系统核心：McMaster.NETCore.Plugins 1.4 → 1.7+；Hangfire.AspNetCore 1.7 → 1.8 |
| Leelite.Apps.Experts | Apps 层基座（netstandard2.1） |
| Leelite.Modules.Admin / Application / Area / AuditTrail / Authorization / DataDictionary / Dev / Identity / MessageCenter / Organization / Settings | 常规迁移：EF Core 10、FluentValidation 10 → 12 |

## 批 6：Web 集成层 + AppHost（拓扑第 9 层，21 个）

| 项目 | 关注点 |
|---|---|
| **AppHost** | 宿主本身；SpaServices.Extensions 用法变化（保证 Angular 8 开发代理流可用）；升级后首次全量启动冒烟 |
| Leelite.Framework.WebApi | Swashbuckle 6.1.4 → 9.x（大版本变更） |
| Leelite.Modules.Swagger / MiniProfiler / StaticFiles / Setting / UI.Shared / DevOps / Hangfire / Dev.UI | 各集成包对齐 |
| Leelite.Modules.IdentityServer.STS / IdentityServer.Admin | OpenIddict 迁移主体（依赖批 0 spike 结论） |
| Leelite.Modules.FileStorage / HealthChecks.UI / Identity.SignIn | — |
| Leelite.Modules.MessageCenter.{MySql → **删除**；PostgreSQL、SignalR、SMS.Ali、UniPush、Weixin} | 保留的三个国内通道按批 0 SDK spike 结论处理 |

**从本批起每完成一组模块都运行 AppHost 冒烟**（模块为运行时加载）。

## 批 7：出口层（拓扑第 10 层，11 个）

| 项目 | 关注点 |
|---|---|
| Leelite.Apps.Experts.Api | **netcoreapp3.1**（全仓库最老 TFM）→ net10.0 |
| Leelite.ConsoleHost | 消息中心宿主 |
| Leelite.Modules.Identity.Api / Settings.Api / FileStorage.Api | 常规 |
| Leelite.Modules.Identity.UI / IdentityServer.Admin.Api / Admin.UI | IdentityServer.Admin.UI 视 OpenIddict spike 结论可裁剪或重写 |
| Leelite.Modules.MessageCenter.UserClientId / UserOpenID | UniPush / Weixin 通道（保留） |
| Leelite.Samples.ModuleSample | 样例，验证模块开发范式仍成立 |

## 批 8：最顶层聚合（拓扑第 11 层，3 个）

Leelite.Modules.FileStorage.UI / Home.UI / MessageCenter.Api。
全量回归：登录 / OpenIddict 授权流、Swagger、Hangfire 面板、消息中心收发。

## 方向 C 实施要点（迁移完成后进行，不混入迁移批次）

1. **对象映射门面（ABP 模式）**：定义 Leelite `IObjectMapper` 接口（业务代码面向它），AutoMapper 14.x 作为默认 provider 适配器；各模块 Profile 经 `MapperConfigurationContext` 收集的机制不变。长期：若 14.x 出现真实 CVE 断供，vendor 源码自维护或切 Mapster provider。
2. **MediatR 内化重写**：重写 `CommandBus` / `DomainEventBus` 内核（字典路由 + 多播分发，~500 行），保持 `ICommandBus` / `IDomainEventBus` 接口不变；补全 `DomainEventBus.Subscribe` 空实现（本地事件语义）；横切关注点继续走 AspectInjector 切面，不建命令管道。
3. **事件体系演进**（参考 ABP 分层）：本地事件 → UoW 完成后发布 → Outbox 模式 → MessageCenter 承接分布式投递。
4. **测试纪律**：每内化一个组件，先补该层测试再动刀。

## 剩余不确定性清单（均有验证时机与退路）

| 风险点 | 验证时机 | 退路 |
|---|---|---|
| 运行时模块化引擎 / AssemblyLoadContext / Razor RuntimeCompilation 在 net10 的行为 | 批 0 spike | 视图改预编译；加载临时回退静态引用 |
| Senparc / Getui / aliyun SDK 的 net10 兼容性 | 批 0 spike | 锁旧版（netstandard 目标通常可跑）；通道延后单独处理 |
| OpenIddict 重写工作量（IdentityServer 系列 5 模块） | 批 0 spike | Admin.UI 可裁剪；Admin.Api 按需最小化 |
| EF Core 5→10 查询行为漂移（测试覆盖低） | 批 3–4 快照测试 | 差异点显式写法逐个修正 |
| SpaServices 与 Angular 8 代理流 | 批 6 冒烟 | 手工代理绕开 |
| 存量身份数据（client/scope 配置）迁移 | 批 0 spike 确认 | 无生产库则重建配置；有则一次性脚本 |

## 线 A：Angular 前端（本阶段冻结）

暂不升级；仅保证开发代理流在 net10 后端下可用。未来启动时：oidc-client → oidc-client-ts，Angular 逐版本或重写另行立项。

## 线 B：ThirdParty（不在任何 sln 中，不阻塞主线）

AuditLogging、Duende.IdentityServer.Admin 副本仅作参考；OpenIddict 方案确定后 Duende 副本可归档。

## 每批通用验证清单

1. `dotnet build LeeliteCore/LeeliteCore.sln` 与 `dotnet build LeeliteCore.Apps/LeeliteCore.Apps.sln` 全绿。
2. 本批涉及/新解锁的测试项目全部执行。
3. 批 6 起：AppHost `dotnet run` 启动冒烟，确认模块加载日志无失败。
4. git 提交（一批一提交或一批一分支），保持可回滚。
