using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leelite.Modules.Identity.Migrations.PostgreSQL
{
    /// <summary>
    /// 对齐 UserLogins/UserTokens 复合键列名：
    /// Configuration 已将 shadow key 列映射为 LoginProvider/ProviderKey/Name，
    /// 但建库迁移（InitialIdentity）使用的是 shadow 属性原名列，两者脱节——
    /// 运行时查询引用 LoginProvider 等列时报 42703 column does not exist。
    /// </summary>
    public partial class AlignUserLoginTokenColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "_loginProvider",
                table: "Identity_UserLogins",
                newName: "LoginProvider");

            migrationBuilder.RenameColumn(
                name: "_providerKey",
                table: "Identity_UserLogins",
                newName: "ProviderKey");

            migrationBuilder.RenameColumn(
                name: "_loginProvider",
                table: "Identity_UserTokens",
                newName: "LoginProvider");

            migrationBuilder.RenameColumn(
                name: "_name",
                table: "Identity_UserTokens",
                newName: "Name");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Name",
                table: "Identity_UserTokens",
                newName: "_name");

            migrationBuilder.RenameColumn(
                name: "LoginProvider",
                table: "Identity_UserTokens",
                newName: "_loginProvider");

            migrationBuilder.RenameColumn(
                name: "ProviderKey",
                table: "Identity_UserLogins",
                newName: "_providerKey");

            migrationBuilder.RenameColumn(
                name: "LoginProvider",
                table: "Identity_UserLogins",
                newName: "_loginProvider");
        }
    }
}
