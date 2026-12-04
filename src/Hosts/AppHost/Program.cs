using System;

using Leelite.Commons.Host;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace AppHost
{
    public class Program
    {
        public static void Main(string[] args)
        {
            // 数据库时间列已统一为 timestamptz（UTC），无需 Npgsql legacy 兼容开关

            // 强制加载编译引用的模块程序集（.NET 惰性加载下未被调用的程序集
            // 不会出现在 Default AssemblyLoadContext，模块扫描会漏掉它们）
            _ = typeof(Leelite.Modules.Identity.IdentityModule).Assembly;
            _ = typeof(Leelite.Modules.Identity.UI.IdentityUIModule).Assembly;
            _ = typeof(Leelite.Modules.Identity.WebApi.IdentityWebApiModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.IdentityServerModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.STS.IdentityServerSTSModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.Admin.IdentityServerAdminModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.Admin.Api.IdentityServerAdminApiModule).Assembly;
            // 迁移程序集（宿主启动期统一迁移解析用；Marker 与具体迁移类解耦）
            _ = typeof(Leelite.Modules.MessageCenter.PostgreSQL.PostgreSQLMarker).Assembly;
            // 多租户模块（租户实体化 + Finbuckle 管线）
            _ = typeof(Leelite.Modules.MultiTenant.MultiTenantModule).Assembly;
            // MessageCenter 编译接入（MessageContext 与迁移 Designer 的类型身份一致性）
            _ = typeof(Leelite.Modules.MessageCenter.MessageCenterModule).Assembly;
            _ = typeof(Leelite.Modules.MessageCenter.Models.MessageAgg.WebApi.MessageController).Assembly;
            // FileStorage 编译接入（迁移身份一致 + Sqlite provider 进宿主输出）
            _ = typeof(Leelite.Modules.FileStorage.FileStorageModule).Assembly;
            _ = typeof(Leelite.Modules.Files.WebApi.FileItemController).Assembly;
            // Hub 应用编译接入（Hub 业务域：MasterData/Payment/Collection/Graph/Social）
            _ = typeof(Leelite.Apps.Hub.HubModule).Assembly;
            // Inquiry 应用编译接入（询价平台：Membership 认证 + 管理面 API）
            _ = typeof(Leelite.Apps.Inquiry.InquiryModule).Assembly;

            try
            {
                do
                {
                    HostManager.Start(args, builder =>
                    {
                        builder
                        .ConfigureLeeliteWebCore()
                        .ConfigureWebHostDefaults(webBuilder =>
                        {
                            webBuilder.UseStartup<Startup>();
                        });
                    });
                } while (HostManager.Restarting);

            }
            catch (Exception ex)
            {
                // 打印完整异常（含内层异常与堆栈）——只打 Message 会丢排障关键信息；
                // 进程退出码已由 HostManager.ReportStartFailure 置 1
                Console.WriteLine(ex);
            }
        }
    }
}
