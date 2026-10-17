namespace Leelite.Core.Mapper
{
    /// <summary>
    /// 对象映射门面：业务代码面向本接口，映射内核（AutoMapper 等）可替换。
    /// 各模块的映射规则仍通过 MapperConfigurationContext 收集 Profile 声明。
    /// </summary>
    public interface IObjectMapper
    {
        /// <summary>
        /// 将源对象映射为目标类型（新建实例）。
        /// </summary>
        TDestination Map<TDestination>(object source);

        /// <summary>
        /// 将源对象映射为目标类型（新建实例），显式指定源类型以选择映射规则。
        /// </summary>
        TDestination Map<TSource, TDestination>(TSource source);

        /// <summary>
        /// 将源对象的值映射到既有目标实例上（原地更新）。
        /// </summary>
        TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
    }
}
