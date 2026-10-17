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
            // Npgsql 6+ 时间戳行为变更：现有库的 timestamp without time zone 列
            // 与新默认 timestamptz 不兼容，启用兼容开关保持迁移前后行为一致
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            // 强制加载编译引用的模块程序集（.NET 惰性加载下未被调用的程序集
            // 不会出现在 Default AssemblyLoadContext，模块扫描会漏掉它们）
            _ = typeof(Leelite.Modules.Identity.IdentityModule).Assembly;
            _ = typeof(Leelite.Modules.Identity.UI.IdentityUIModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.IdentityServerModule).Assembly;
            _ = typeof(Leelite.Modules.IdentityServer.STS.IdentityServerSTSModule).Assembly;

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
                Console.WriteLine(ex.Message);
            }
        }
    }
}
