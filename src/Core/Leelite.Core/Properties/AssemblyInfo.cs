using System.Runtime.CompilerServices;

// 切面内部辅助成员（脱敏序列化 / 延迟求值）供框架单测直接验证——
// 切面本体由 AspectInjector 织入，单测不触发其 advice
[assembly: InternalsVisibleTo("Leelite.Framework.XUnitTest")]
