using Leelite.Commons.Host;
using Leelite.Core.Module;
using Leelite.Core.Module.Dependency;
using Leelite.Modules.MessageCenter.SMS;

using Microsoft.Extensions.DependencyInjection;

namespace Leelite.Modules.MessageCenter.SMS.Ali
{
    [DependsOn(typeof(MessageCenterModule))]
    public class SMSAliPushModule : ModuleBase
    {
        public override void ConfigureServices(HostContext context)
        {
            var services = context.ServiceDescriptors;

            services.AddSingleton<IPushProvider, SMSAliPushProvider>();

            // 短信发送门面（验证码/通知的真实通道）：配置读 appsettings 的
            // SMSAli 节（与推送通道的运行时 SetConfig 注入是两条配置链）
            services.AddSingleton<ISmsSender, AliSmsSender>();
        }
    }
}
