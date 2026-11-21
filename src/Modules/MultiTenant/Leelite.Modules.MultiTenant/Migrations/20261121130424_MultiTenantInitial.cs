using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Leelite.Modules.MultiTenant.Migrations
{
    /// <inheritdoc />
    public partial class MultiTenantInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MultiTenant_TenantMemberships",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpireTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsTrial = table.Column<bool>(type: "boolean", nullable: false),
                    PaymentOrderId = table.Column<long>(type: "bigint", nullable: true),
                    AutoRenew = table.Column<bool>(type: "boolean", nullable: false),
                    Quotas = table.Column<string>(type: "jsonb", nullable: true),
                    Features = table.Column<string>(type: "jsonb", nullable: true),
                    CancelledTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Remark = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    CreatorId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Creator = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Modifier = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MultiTenant_TenantMemberships", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MultiTenant_Tenants",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Icon = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    WxAppId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    WxAppSecret = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    WxOriginalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    DefaultShareImageUrl = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    AppBundleId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ApiKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ApiKeyCreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ContactName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ContactPhone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatorId = table.Column<string>(type: "text", nullable: true),
                    Creator = table.Column<string>(type: "text", nullable: true),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<string>(type: "text", nullable: true),
                    Modifier = table.Column<string>(type: "text", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MultiTenant_Tenants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MultiTenant_TenantUsers",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    UserType = table.Column<int>(type: "integer", nullable: false),
                    NickName = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Avatar = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    WxOpenId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    WxUnionId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    WxBindTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastLoginTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatorId = table.Column<long>(type: "bigint", nullable: false),
                    Creator = table.Column<string>(type: "text", nullable: true),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<long>(type: "bigint", nullable: false),
                    Modifier = table.Column<string>(type: "text", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MultiTenant_TenantUsers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_TenantMemberships_PaymentOrderId",
                table: "MultiTenant_TenantMemberships",
                column: "PaymentOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_TenantMemberships_TenantId",
                table: "MultiTenant_TenantMemberships",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_ApiKey",
                table: "MultiTenant_Tenants",
                column: "ApiKey");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_Name",
                table: "MultiTenant_Tenants",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_TenantUsers_TenantId",
                table: "MultiTenant_TenantUsers",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_TenantUsers_TenantId_UserName",
                table: "MultiTenant_TenantUsers",
                columns: new[] { "TenantId", "UserName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_TenantUsers_TenantId_WxOpenId",
                table: "MultiTenant_TenantUsers",
                columns: new[] { "TenantId", "WxOpenId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MultiTenant_TenantMemberships");

            migrationBuilder.DropTable(
                name: "MultiTenant_Tenants");

            migrationBuilder.DropTable(
                name: "MultiTenant_TenantUsers");
        }
    }
}
