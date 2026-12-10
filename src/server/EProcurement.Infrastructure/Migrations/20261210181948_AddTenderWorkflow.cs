using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenderRoleAssignments",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityMembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleDefinitionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenderRoleAssignments", x => new { x.GovernmentEntityId, x.TenderId, x.EntityMembershipId, x.RoleDefinitionId });
                    table.ForeignKey(
                        name: "FK_TenderRoleAssignments_EntityMemberships_EntityMembershipId_~",
                        columns: x => new { x.EntityMembershipId, x.GovernmentEntityId },
                        principalTable: "EntityMemberships",
                        principalColumns: new[] { "Id", "GovernmentEntityId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TenderRoleAssignments_RoleDefinitions_RoleDefinitionId",
                        column: x => x.RoleDefinitionId,
                        principalTable: "RoleDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenderRoleAssignments_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenderRoleAssignments_EntityMembershipId_GovernmentEntityId",
                table: "TenderRoleAssignments",
                columns: new[] { "EntityMembershipId", "GovernmentEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_TenderRoleAssignments_RoleDefinitionId",
                table: "TenderRoleAssignments",
                column: "RoleDefinitionId");

            migrationBuilder.Sql(
                """
                GRANT SELECT, INSERT ON TABLE "TenderRoleAssignments" TO eprocurement_app;
                ALTER TABLE "TenderRoleAssignments" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TenderRoleAssignments" FORCE ROW LEVEL SECURITY;
                CREATE POLICY tender_role_assignments_tenant ON "TenderRoleAssignments"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);

                CREATE POLICY audit_tender_mutations_insert ON "AuditLogs"
                    FOR INSERT
                    WITH CHECK (
                        "GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
                        AND "Action" IN ('entity.tender.created', 'entity.tender.updated', 'entity.tender.published')
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP POLICY audit_tender_mutations_insert ON "AuditLogs";""");

            migrationBuilder.DropTable(
                name: "TenderRoleAssignments");
        }
    }
}
