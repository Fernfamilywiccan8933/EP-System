using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMembershipsAndRoleAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EntityMemberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityMemberships", x => x.Id);
                    table.UniqueConstraint("AK_EntityMemberships_Id_GovernmentEntityId", x => new { x.Id, x.GovernmentEntityId });
                    table.ForeignKey(
                        name: "FK_EntityMemberships_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EntityMemberships_GovernmentEntities_GovernmentEntityId",
                        column: x => x.GovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlatformUserRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformUserRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlatformUserRoles_RoleDefinitions_RoleDefinitionId",
                        column: x => x.RoleDefinitionId,
                        principalTable: "RoleDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierMemberships",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierMemberships_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierMemberships_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EntityMembershipRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityMembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntityMembershipRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EntityMembershipRoles_EntityMemberships_EntityMembershipId_~",
                        columns: x => new { x.EntityMembershipId, x.GovernmentEntityId },
                        principalTable: "EntityMemberships",
                        principalColumns: new[] { "Id", "GovernmentEntityId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntityMembershipRoles_RoleDefinitions_RoleDefinitionId",
                        column: x => x.RoleDefinitionId,
                        principalTable: "RoleDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierMembershipRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierMembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierMembershipRoles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierMembershipRoles_RoleDefinitions_RoleDefinitionId",
                        column: x => x.RoleDefinitionId,
                        principalTable: "RoleDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplierMembershipRoles_SupplierMemberships_SupplierMembers~",
                        column: x => x.SupplierMembershipId,
                        principalTable: "SupplierMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityMembershipRoles_EntityMembershipId_GovernmentEntityId",
                table: "EntityMembershipRoles",
                columns: new[] { "EntityMembershipId", "GovernmentEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_EntityMembershipRoles_EntityMembershipId_RoleDefinitionId",
                table: "EntityMembershipRoles",
                columns: new[] { "EntityMembershipId", "RoleDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityMembershipRoles_GovernmentEntityId",
                table: "EntityMembershipRoles",
                column: "GovernmentEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityMembershipRoles_RoleDefinitionId",
                table: "EntityMembershipRoles",
                column: "RoleDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityMemberships_ActiveUserEntity",
                table: "EntityMemberships",
                columns: new[] { "UserId", "GovernmentEntityId" },
                unique: true,
                filter: "\"Status\" = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_EntityMemberships_GovernmentEntityId",
                table: "EntityMemberships",
                column: "GovernmentEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_EntityMemberships_Id_GovernmentEntityId",
                table: "EntityMemberships",
                columns: new[] { "Id", "GovernmentEntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformUserRoles_RoleDefinitionId",
                table: "PlatformUserRoles",
                column: "RoleDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformUserRoles_UserId_RoleDefinitionId",
                table: "PlatformUserRoles",
                columns: new[] { "UserId", "RoleDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierMembershipRoles_RoleDefinitionId",
                table: "SupplierMembershipRoles",
                column: "RoleDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierMembershipRoles_SupplierMembershipId_RoleDefinition~",
                table: "SupplierMembershipRoles",
                columns: new[] { "SupplierMembershipId", "RoleDefinitionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierMemberships_ActiveUserSupplier",
                table: "SupplierMemberships",
                columns: new[] { "UserId", "SupplierId" },
                unique: true,
                filter: "\"Status\" = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierMemberships_SupplierId",
                table: "SupplierMemberships",
                column: "SupplierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntityMembershipRoles");

            migrationBuilder.DropTable(
                name: "PlatformUserRoles");

            migrationBuilder.DropTable(
                name: "SupplierMembershipRoles");

            migrationBuilder.DropTable(
                name: "EntityMemberships");

            migrationBuilder.DropTable(
                name: "SupplierMemberships");
        }
    }
}
