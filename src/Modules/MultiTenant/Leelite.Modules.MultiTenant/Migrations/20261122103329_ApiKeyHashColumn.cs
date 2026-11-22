using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leelite.Modules.MultiTenant.Migrations
{
    /// <inheritdoc />
    public partial class ApiKeyHashColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApiKeyHash",
                table: "MultiTenant_Tenants",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // 存量明文 Key 原地哈希转换（SHA-256 hex，与 ApiKeyHasher 一致）后再删明文列
            migrationBuilder.Sql(
                @"UPDATE ""MultiTenant_Tenants""
                  SET ""ApiKeyHash"" = encode(sha256(convert_to(""ApiKey"", 'UTF8')), 'hex')
                  WHERE ""ApiKey"" IS NOT NULL");

            migrationBuilder.DropIndex(
                name: "IX_MultiTenant_Tenants_ApiKey",
                table: "MultiTenant_Tenants");

            migrationBuilder.DropColumn(
                name: "ApiKey",
                table: "MultiTenant_Tenants");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_ApiKeyHash",
                table: "MultiTenant_Tenants",
                column: "ApiKeyHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MultiTenant_Tenants_ApiKeyHash",
                table: "MultiTenant_Tenants");

            migrationBuilder.DropColumn(
                name: "ApiKeyHash",
                table: "MultiTenant_Tenants");

            migrationBuilder.AddColumn<string>(
                name: "ApiKey",
                table: "MultiTenant_Tenants",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_ApiKey",
                table: "MultiTenant_Tenants",
                column: "ApiKey");
        }
    }
}
