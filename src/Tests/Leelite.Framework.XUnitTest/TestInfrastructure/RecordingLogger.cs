#nullable enable
using System;
using System.Collections.Generic;

using Microsoft.Extensions.Logging;

namespace Leelite.Framework.XUnitTest.TestInfrastructure
{
    /// <summary>
    /// 捕获日志的测试替身（共享版；UnitOfWorkExecuteTests 内另有一份私有副本）：
    /// 记录级别、格式化消息与异常对象——LogError(ex, msg) 的异常不进格式化消息，
    /// 断言须单独检查 Exception 字段。
    /// </summary>
    internal sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

        public IDisposable BeginScope<TState>(TState state)
            where TState : notnull
            => new NullScope();

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));

        private sealed class NullScope : IDisposable
        {
            public void Dispose() { }
        }
    }
}
