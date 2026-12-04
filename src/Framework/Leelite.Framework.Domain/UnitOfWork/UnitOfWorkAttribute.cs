using System;

namespace Leelite.Framework.Domain.UnitOfWork
{
    /// <summary>
    /// 工作单元事务标注。语义约束：方法执行时，同一作用域内、进入方法前必须已有
    /// 仓储被解析——IUnitOfWork 的 context 只在 EFRepository 构造时 Register
    /// （常见形状是所在类经构造注入仓储），直接注入 DbContext 的服务没有注册
    /// 路径，方法入口 Begin() 会抛 InvalidOperationException（无已注册的 DbContext）。
    /// 织入前提：本特性自身没有 [Injection] 注册，不会独立触发织入；方法只有
    /// 在其所在类带已注册 [Injection] 的触发特性（本仓即 [ServiceAspects]）时
    /// 才被织入，切面在运行时按本特性过滤。（触发特性能否直接标在方法上触发，
    /// 本仓未验证过，不要依赖。）触发特性不沿继承链传递：子类 override 会
    /// 覆盖被织入的基类方法，派生类自己声明的方法要生效须在派生类上另标触发
    /// 特性——仅在 override 方法上标本特性不会生效。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
    public class UnitOfWorkAttribute : Attribute
    {
    }
}
