using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserEnrollment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                GRANT INSERT ON TABLE "Suppliers" TO eprocurement_app;
                ALTER TABLE "Suppliers" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "Suppliers" FORCE ROW LEVEL SECURITY;
                CREATE POLICY suppliers_read ON "Suppliers" FOR SELECT USING (true);
                CREATE POLICY suppliers_platform_insert ON "Suppliers" FOR INSERT
                    WITH CHECK (current_setting('app.platform_access', true) = 'true');

                CREATE POLICY audit_user_enrollment_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    current_setting('app.platform_access', true) = 'true'
                    AND "GovernmentEntityId" IS NULL AND "ActorUserId" IS NOT NULL
                    AND "Action" IN ('platform.account.invited', 'platform.supplier.created')
                );
                CREATE POLICY audit_user_enrollment_read ON "AuditLogs" FOR SELECT USING (
                    current_setting('app.platform_access', true) = 'true'
                    AND "GovernmentEntityId" IS NULL
                    AND "Action" IN ('platform.account.invited', 'platform.supplier.created')
                );
                """);
            migrationBuilder.InsertData(
                table: "PermissionDefinitions",
                columns: new[] { "Id", "Name", "RequiredScope" },
                values: new object[] { new Guid("1bcdcd7d-8d0f-506a-a31a-f33fe560dc68"), "platform.users.invite", "Platform" });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                values: new object[] { new Guid("1bcdcd7d-8d0f-506a-a31a-f33fe560dc68"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY audit_user_enrollment_read ON "AuditLogs";
                DROP POLICY audit_user_enrollment_insert ON "AuditLogs";
                DROP POLICY suppliers_platform_insert ON "Suppliers";
                DROP POLICY suppliers_read ON "Suppliers";
                ALTER TABLE "Suppliers" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "Suppliers" DISABLE ROW LEVEL SECURITY;
                REVOKE INSERT ON TABLE "Suppliers" FROM eprocurement_app;
                """);
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("1bcdcd7d-8d0f-506a-a31a-f33fe560dc68"), new Guid("205db726-a7b2-5da7-9650-572c71a11f26") });

            migrationBuilder.DeleteData(
                table: "PermissionDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("1bcdcd7d-8d0f-506a-a31a-f33fe560dc68"));
        }
    }
}
