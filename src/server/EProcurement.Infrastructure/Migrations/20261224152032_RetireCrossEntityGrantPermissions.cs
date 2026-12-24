using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RetireCrossEntityGrantPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("42da6459-52a7-589a-a145-c996a0440726"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("7f71826d-53e9-5074-9499-2836758d8784"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") });

            migrationBuilder.DeleteData(
                table: "PermissionDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("42da6459-52a7-589a-a145-c996a0440726"));

            migrationBuilder.DeleteData(
                table: "PermissionDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("7f71826d-53e9-5074-9499-2836758d8784"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "PermissionDefinitions",
                columns: new[] { "Id", "Name", "RequiredScope" },
                values: new object[,]
                {
                    { new Guid("42da6459-52a7-589a-a145-c996a0440726"), "platform.cross_entity_grant.manage", "Platform" },
                    { new Guid("7f71826d-53e9-5074-9499-2836758d8784"), "platform.reports.cross_entity", "Platform" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                values: new object[,]
                {
                    { new Guid("42da6459-52a7-589a-a145-c996a0440726"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") },
                    { new Guid("7f71826d-53e9-5074-9499-2836758d8784"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") }
                });
        }
    }
}
