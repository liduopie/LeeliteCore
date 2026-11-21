using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Leelite.Commons.Host
{
    public class HostContext
    {
        /// <summary>
        /// 当前主机的依赖注入容器
        /// </summary>
        public IServiceProvider HostServices { get; set; }

        /// <summary>
        /// 当前作用域服务解析器：Web 装配层注入（返回 HttpContext.RequestServices），
        /// 供切面等无请求上下文的静态层解析作用域服务；未注册或无活动请求时返回 null
        /// </summary>
        public Func<IServiceProvider> ScopeServicesResolver { get; set; }

        /// <summary>
        /// 当前主机程序的依赖注入配置
        /// </summary>
        public IServiceCollection ServiceDescriptors { get; set; }

        /// <summary>
        /// 当前运行的主机
        /// </summary>
        public IHost Host { get; set; }
    }
}
