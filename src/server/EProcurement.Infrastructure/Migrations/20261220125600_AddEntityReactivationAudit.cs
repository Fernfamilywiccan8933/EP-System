using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EProcurement.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261220125600_AddEntityReactivationAudit")]
public sealed class AddEntityReactivationAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE POLICY audit_entity_reactivation_insert ON "AuditLogs"
            FOR INSERT WITH CHECK (
                current_setting('app.platform_access', true) = 'true'
                AND "GovernmentEntityId" IS NULL
                AND "Action" = 'platform.entity.reactivated');

        CREATE POLICY audit_entity_reactivation_select ON "AuditLogs"
            FOR SELECT USING (
                current_setting('app.platform_access', true) = 'true'
                AND "GovernmentEntityId" IS NULL
                AND "Action" = 'platform.entity.reactivated');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP POLICY audit_entity_reactivation_select ON "AuditLogs";
        DROP POLICY audit_entity_reactivation_insert ON "AuditLogs";
        """);
}
