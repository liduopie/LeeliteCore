using System.Runtime.CompilerServices;

// 启动失败上报的内部路径（ReportStartFailure）供框架单测直接验证——
// Start 本身会真的构建宿主，不可在单测中运行
[assembly: InternalsVisibleTo("Leelite.Framework.XUnitTest")]
