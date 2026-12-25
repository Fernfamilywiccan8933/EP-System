using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EProcurement.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261225130000_AuditSupplierUserManagement")]
public sealed class AuditSupplierUserManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE POLICY audit_supplier_users_insert ON "AuditLogs" FOR INSERT WITH CHECK (
            "GovernmentEntityId" IS NULL AND "ActorUserId" IS NOT NULL
            AND "Action" IN ('supplier.account.invited', 'supplier.membership.revoked')
            AND "MetadataJson"::jsonb->>'supplierId' = NULLIF(current_setting('app.current_supplier', true), '')
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP POLICY audit_supplier_users_insert ON "AuditLogs";
        """);
}
