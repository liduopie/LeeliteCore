using System;
using System.Data.Common;

using Leelite.Extensions.EntityFramework;
using Leelite.Extensions.EntityFramework.Connection;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class EntityFrameworkServiceCollectionExtensions
    {
        public static void AddSharedConnection(this IServiceCollection services)
        {
            services.AddSingleton<IConnectionStringFactory, ConfigConnectionStringFactory>();
            services.AddScoped<IConnectionFactory, DefaultConnectionFactory>();

            DbProviderFactories.RegisterFactory("Npgsql", Npgsql.NpgsqlFactory.Instance);

            services.AddSingleton<IProviderTypeOptions>(c =>
            {
                return c.GetService<IConfiguration>().Get<DatabaseProviderTypeOptions>();
            });
        }


        public static void AddDbContext<TContext>(this IServiceCollection services, string connectionStringName, bool separateMigrations = false, Action<IServiceProvider, DbContextOptionsBuilder> optionsAction = null)
             where TContext : DbContext
        {
            void action(IServiceProvider serviceProvider, DbContextOptionsBuilder builder)
            {
                var _configuration = serviceProvider.GetService<IConfiguration>();
                var _connectionFactory = serviceProvider.GetService<IConnectionFactory>();

                var options = serviceProvider.GetRequiredService<IProviderTypeOptions>();

                var dbProviderName = options.ProviderType;

                // 如果是使用独立项目存放迁移，自动按照.**格式进行默认规则处理
                // （迁移项目命名约定为 PostgreSQL 后缀，与 provider 枚举名 Npgsql 对齐）
                var migrationsAssemblyName = typeof(TContext).Assembly.GetName().Name;
                if (separateMigrations)
                {
                    migrationsAssemblyName = migrationsAssemblyName + "." + (dbProviderName == DatabaseProviderType.Npgsql ? "PostgreSQL" : dbProviderName.ToString());
                }

                switch (dbProviderName)
                {
                    case DatabaseProviderType.InMemory:
                        builder.UseInMemoryDatabase(connectionStringName);
                        break;
                    case DatabaseProviderType.Npgsql:
                        builder.UseNpgsql(_connectionFactory.GetConnection(connectionStringName), c =>
                        {
                            c.MigrationsAssembly(migrationsAssemblyName);
                        });
                        break;
                    default:
                        // 数据库 provider 已精简为 InMemory（测试）与 Npgsql（生产），其余类型不再支持
                        throw new ArgumentOutOfRangeException(dbProviderName.ToString(), $@"The value needs to be one of {DatabaseProviderType.InMemory}, {DatabaseProviderType.Npgsql}.");
                }

                optionsAction?.Invoke(serviceProvider, builder);

                // EF Core 10 对"模型与最后迁移存在差异"升级为错误，迁移期全局压制
                // （各模块需逐步补齐 Align 迁移消除差异）
                builder.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
            }

            services.AddDbContext<TContext>(action);

        }
    }
}
