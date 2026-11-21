using System;
using Microsoft.EntityFrameworkCore.Migrations;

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

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_ApiKey",
                table: "MultiTenant_Tenants",
                column: "ApiKey");

            migrationBuilder.CreateIndex(
                name: "IX_MultiTenant_Tenants_Name",
                table: "MultiTenant_Tenants",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MultiTenant_Tenants");
        }
    }
}
