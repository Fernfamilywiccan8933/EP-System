using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierGrantsAndPlatformAuditSelect : Migration
    {
        /// <summary>
        /// Action arrays must stay identical to <c>EProcurement.Application.Auditing.AuditActions</c>.
        /// </summary>
        private const string AuditInsertPolicy = """
            CREATE POLICY audit_logs_insert ON "AuditLogs"
                FOR INSERT
                WITH CHECK (
                    (
                        current_setting('app.platform_access', true) = 'true'
                        AND "Action" = ANY (ARRAY[
                            'platform.entity.created',
                            'platform.entity.suspended',
                            'platform.entity.updated',
                            'platform.cross_entity_grant.created',
                            'platform.cross_entity_grant.revoked'
                        ])
                    )
                    OR (
                        NULLIF(trim(current_setting('app.current_tenant', true)), '') IS NOT NULL
                        AND "GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
                        AND "Action" = ANY (ARRAY[
                            'entity.membership.created',
                            'entity.membership.deleted',
                            'entity.membership.roles_updated',
                            'entity.membership.reactivated',
                            'entity.settings.updated',
                            'entity.user.revoked'
                        ])
                    )
                    OR (
                        NULLIF(trim(current_setting('app.current_supplier', true)), '') IS NOT NULL
                        AND "GovernmentEntityId" IS NULL
                        AND "Action" = ANY (ARRAY[
                            'supplier.membership.created'
                        ])
                    )
                    OR (
                        COALESCE(current_setting('app.platform_access', true), '') <> 'true'
                        AND "GovernmentEntityId" IS NULL
                        AND "Action" = ANY (ARRAY[
                            'auth.login.success',
                            'auth.login.failure',
                            'auth.refresh.success',
                            'auth.refresh.failure',
                            'auth.logout',
                            'auth.token_reuse_detected'
                        ])
                    )
                );
            """;

        private const string AuditPlatformSelectPolicy = """
            CREATE POLICY audit_logs_platform_select ON "AuditLogs"
                FOR SELECT
                USING (
                    current_setting('app.platform_access', true) = 'true'
                    AND "GovernmentEntityId" IS NULL
                    AND "Action" = ANY (ARRAY[
                        'platform.entity.created',
                        'platform.entity.suspended',
                        'platform.entity.updated',
                        'platform.cross_entity_grant.created',
                        'platform.cross_entity_grant.revoked'
                    ])
                );
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                GRANT INSERT, UPDATE, DELETE ON TABLE
                    "SupplierMemberships",
                    "SupplierMembershipRoles"
                    TO eprocurement_app;

                GRANT SELECT ON TABLE "AuditLogs" TO eprocurement_app;

                DROP POLICY IF EXISTS audit_logs_insert ON "AuditLogs";
                """);

            migrationBuilder.Sql(AuditInsertPolicy);
            migrationBuilder.Sql(AuditPlatformSelectPolicy);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY IF EXISTS audit_logs_platform_select ON "AuditLogs";
                REVOKE SELECT ON TABLE "AuditLogs" FROM eprocurement_app;

                DROP POLICY IF EXISTS audit_logs_insert ON "AuditLogs";
                """);

            migrationBuilder.Sql(
                """
                CREATE POLICY audit_logs_insert ON "AuditLogs"
                    FOR INSERT
                    WITH CHECK (
                        (
                            current_setting('app.platform_access', true) = 'true'
                            AND "Action" = ANY (ARRAY[
                                'platform.entity.created',
                                'platform.entity.suspended',
                                'platform.entity.updated',
                                'platform.cross_entity_grant.created',
                                'platform.cross_entity_grant.revoked'
                            ])
                        )
                        OR (
                            NULLIF(trim(current_setting('app.current_tenant', true)), '') IS NOT NULL
                            AND "GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
                            AND "Action" = ANY (ARRAY[
                                'entity.membership.created',
                                'entity.membership.deleted',
                                'entity.membership.roles_updated',
                                'entity.membership.reactivated',
                                'entity.settings.updated',
                                'entity.user.revoked'
                            ])
                        )
                        OR (
                            COALESCE(current_setting('app.platform_access', true), '') <> 'true'
                            AND "GovernmentEntityId" IS NULL
                            AND "Action" = ANY (ARRAY[
                                'auth.login.success',
                                'auth.login.failure',
                                'auth.refresh.success',
                                'auth.refresh.failure',
                                'auth.logout',
                                'auth.token_reuse_detected'
                            ])
                        )
                    );
                """);

            migrationBuilder.Sql(
                """
                REVOKE INSERT, UPDATE, DELETE ON TABLE
                    "SupplierMemberships",
                    "SupplierMembershipRoles"
                    FROM eprocurement_app;
                """);
        }
    }
}
