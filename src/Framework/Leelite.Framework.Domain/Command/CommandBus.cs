using System.Threading;
using System.Threading.Tasks;

using Leelite.Core.Messaging;

namespace Leelite.Framework.Domain.Command
{
    public class CommandBus : ICommandBus
    {
        private readonly IMessageDispatcher _dispatcher;

        public CommandBus(IMessageDispatcher dispatcher)
        {
            _dispatcher = dispatcher;
        }

        public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
        {
            return _dispatcher.Send(command, cancellationToken);
        }
    }
}
