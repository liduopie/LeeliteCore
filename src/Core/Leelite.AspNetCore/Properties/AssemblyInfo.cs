using System.Runtime.CompilerServices;

// 从 UseLeeliteWebCore 抽出的可单测装配方法（健康探针端点映射 / 生产异常
// 处理器）供框架单测在最小管道里直接调用（UseLeeliteWebCore 整体依赖
// HostManager.Context 与模块管线，无法整体挂载）
[assembly: InternalsVisibleTo("Leelite.Framework.XUnitTest")]
