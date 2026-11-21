using Leelite.Modules.Identity.Models.UserRoleAgg;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leelite.Modules.Identity.Contexts.Configurations
{
    public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
    {
        public void Configure(EntityTypeBuilder<UserRole> builder)
        {
            builder.Ignore("Id");
            // Identity 约定的 "UserId" 属性绑定到聚合的真实 CLR 属性（UserRole.UserId），
            // 写入时必须与主键 _userId 同值（映射 FK 列 UserId1）
            builder.HasKey("_userId", "_roleId");
            builder.ToTable(TableConsts.IdentityUserRoles);

            builder.Property("_userId").HasColumnName("UserId");
            builder.Property("_roleId").HasColumnName("RoleId");
        }
    }
}
