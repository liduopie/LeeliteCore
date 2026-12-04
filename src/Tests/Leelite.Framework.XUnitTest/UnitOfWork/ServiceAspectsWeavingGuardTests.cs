using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using Leelite.Framework.Domain.UnitOfWork;
using Leelite.Framework.Service;
using Leelite.Modules.MultiTenant.Services;

using Xunit;

namespace Leelite.Framework.XUnitTest.UnitOfWork
{
    /// <summary>
    /// 事务切面类级触发的全量守护（反射扫描）：程序集里每个非抽象类（排除编译器
    /// 生成的闭包/状态机类型），只要它自己声明的方法里有带 [UnitOfWork] 的，类上
    /// 就必须有自己声明的 [ServiceAspects]——AspectInjector 织入是类级触发，触发
    /// 特性不沿继承链传递，漏标时 [UnitOfWork] 静默失效（多步写入逐条独立提交）；
    /// 行为型守护（UnitOfWorkExecuteTests）只覆盖被显式测到的方法，这里做全量
    /// 兜底。反方向不检查：类标了 [ServiceAspects] 却没有 [UnitOfWork] 方法不是错
    /// （它还承载验证、缓存、日志切面）。
    /// 扫描范围：框架仓带 [UnitOfWork] 方法的两个程序集——Leelite.Framework.Service
    /// （CrudService）与 Leelite.Modules.MultiTenant（TenantService / TenantUserService）；
    /// 其余框架程序集（Domain / Data / EntityFramework / WebApi / Models）没有
    /// [UnitOfWork] 标注，扫描无对象，不纳入。
    /// </summary>
    public class ServiceAspectsWeavingGuardTests
    {
        [Fact]
        public void Declared_UnitOfWork_Methods_Require_ClassLevel_ServiceAspects()
        {
            // 程序集锚：CrudService 是泛型类不便 typeof，取同程序集的非泛型类型定位
            var violations =
                CollectViolations(typeof(ServiceAspectsAttribute).Assembly)
                    .Concat(CollectViolations(typeof(TenantService).Assembly))
                    .ToList();

            Assert.True(
                violations.Count == 0,
                "以下类自己声明了 [UnitOfWork] 方法但类上缺 [ServiceAspects]"
                + "（事务切面是类级触发，漏标则方法静默不织入）：\n"
                + string.Join(Environment.NewLine, violations));
        }

        /// <summary>
        /// 扫描程序集：非抽象类（排除编译器生成的类型）自己声明的方法带
        /// [UnitOfWork] 而类上没有自己声明的 [ServiceAspects] 时，记为违规
        /// （类名 + 方法名清单，一次看全）。
        /// </summary>
        private static List<string> CollectViolations(Assembly assembly)
        {
            var violations = new List<string>();

            foreach (var type in assembly.DefinedTypes)
            {
                if (type.IsInterface || type.IsValueType || type.IsAbstract
                    || type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
                {
                    continue;
                }

                // 方法与类都按「自己声明」判断（DeclaredOnly / inherit: false）
                var unitOfWorkMethods = type.AsType()
                    .GetMethods(BindingFlags.Instance | BindingFlags.Static
                        | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                    .Where(m => m.IsDefined(typeof(UnitOfWorkAttribute), inherit: false))
                    .ToList();

                if (unitOfWorkMethods.Count == 0
                    || type.IsDefined(typeof(ServiceAspectsAttribute), inherit: false))
                {
                    continue;
                }

                violations.Add($"{type.FullName}: "
                    + string.Join(", ", unitOfWorkMethods.Select(m => m.Name)));
            }

            return violations;
        }
    }
}
