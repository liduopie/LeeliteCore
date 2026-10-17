using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Leelite.Modules.Identity.Migrations.PostgreSQL
{
    /// <inheritdoc />
    public partial class AlignTimestamptz : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Identity_UserRoles_Identity_Users_UserRole_UserId",
                table: "Identity_UserRoles");

            migrationBuilder.DropForeignKey(
                name: "FK_Identity_UserTokens_Identity_Users_UserToken_UserId",
                table: "Identity_UserTokens");

            migrationBuilder.RenameColumn(
                name: "UserToken_UserId",
                table: "Identity_UserTokens",
                newName: "UserId1");

            migrationBuilder.RenameIndex(
                name: "IX_Identity_UserTokens_UserToken_UserId",
                table: "Identity_UserTokens",
                newName: "IX_Identity_UserTokens_UserId1");

            migrationBuilder.RenameColumn(
                name: "UserRole_UserId",
                table: "Identity_UserRoles",
                newName: "UserId1");

            migrationBuilder.RenameIndex(
                name: "IX_Identity_UserRoles_UserRole_UserId",
                table: "Identity_UserRoles",
                newName: "IX_Identity_UserRoles_UserId1");

            migrationBuilder.AlterColumn<string>(
                name: "UserName",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RealName",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedUserName",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NickName",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Modifier",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "LastModificationTime",
                table: "Identity_Users",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Creator",
                table: "Identity_Users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreationTime",
                table: "Identity_Users",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp without time zone",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Identity_UserRoles_Identity_Users_UserId1",
                table: "Identity_UserRoles",
                column: "UserId1",
                principalTable: "Identity_Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Identity_UserTokens_Identity_Users_UserId1",
                table: "Identity_UserTokens",
                column: "UserId1",
                principalTable: "Identity_Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Identity_UserRoles_Identity_Users_UserId1",
                table: "Identity_UserRoles");

            migrationBuilder.DropForeignKey(
                name: "FK_Identity_UserTokens_Identity_Users_UserId1",
                table: "Identity_UserTokens");

            migrationBuilder.RenameColumn(
                name: "UserId1",
                table: "Identity_UserTokens",
                newName: "UserToken_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_Identity_UserTokens_UserId1",
                table: "Identity_UserTokens",
                newName: "IX_Identity_UserTokens_UserToken_UserId");

            migrationBuilder.RenameColumn(
                name: "UserId1",
                table: "Identity_UserRoles",
                newName: "UserRole_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_Identity_UserRoles_UserId1",
                table: "Identity_UserRoles",
                newName: "IX_Identity_UserRoles_UserRole_UserId");

            migrationBuilder.AlterColumn<string>(
                name: "UserName",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RealName",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedUserName",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedEmail",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NickName",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Modifier",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "LastModificationTime",
                table: "Identity_Users",
                type: "timestamp without time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Creator",
                table: "Identity_Users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreationTime",
                table: "Identity_Users",
                type: "timestamp without time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Identity_UserRoles_Identity_Users_UserRole_UserId",
                table: "Identity_UserRoles",
                column: "UserRole_UserId",
                principalTable: "Identity_Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Identity_UserTokens_Identity_Users_UserToken_UserId",
                table: "Identity_UserTokens",
                column: "UserToken_UserId",
                principalTable: "Identity_Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
