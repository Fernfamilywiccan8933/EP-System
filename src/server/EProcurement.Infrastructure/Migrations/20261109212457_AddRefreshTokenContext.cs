using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRefreshTokenContext : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActiveGovernmentEntityId",
                table: "RefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveSupplierOrganizationId",
                table: "RefreshTokens",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ActiveGovernmentEntityId",
                table: "RefreshTokens",
                column: "ActiveGovernmentEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ActiveSupplierOrganizationId",
                table: "RefreshTokens",
                column: "ActiveSupplierOrganizationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_ActiveGovernmentEntityId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_ActiveSupplierOrganizationId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "ActiveGovernmentEntityId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "ActiveSupplierOrganizationId",
                table: "RefreshTokens");
        }
    }
}
