using System.Reflection;
using Leelite.Commons.Convention;
using Leelite.Commons.Host;
using MediatR;
using MediatR.Registration;
using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Framework.Conventions
{
    public class MediatRConvention : IConventionRegistrar
    {
        public void RegisterAssembly(Assembly assembly)
        {
            var serviceConfig = new MediatRServiceConfiguration();

            serviceConfig.RegisterServicesFromAssembly(assembly);

            ServiceRegistrar.AddRequiredServices(HostManager.Context.ServiceDescriptors, serviceConfig);
        }
    }
}
