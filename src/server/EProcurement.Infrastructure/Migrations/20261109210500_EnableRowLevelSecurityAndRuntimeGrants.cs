using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnableRowLevelSecurityAndRuntimeGrants : Migration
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

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE
                    "AspNetUsers",
                    "AspNetRoles",
                    "AspNetRoleClaims",
                    "AspNetUserClaims",
                    "AspNetUserLogins",
                    "AspNetUserRoles",
                    "AspNetUserTokens",
                    "RefreshTokens",
                    "GovernmentEntities",
                    "EntityMemberships",
                    "EntityMembershipRoles",
                    "PlatformUserRoles",
                    "CrossEntityGrants"
                    TO eprocurement_app;

                GRANT SELECT ON TABLE
                    "Suppliers",
                    "SupplierMemberships",
                    "SupplierMembershipRoles",
                    "PermissionDefinitions",
                    "RoleDefinitions",
                    "RolePermissions"
                    TO eprocurement_app;

                REVOKE ALL ON TABLE "AuditLogs" FROM eprocurement_app;
                GRANT INSERT ON TABLE "AuditLogs" TO eprocurement_app;

                ALTER TABLE "EntityMemberships" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "EntityMemberships" FORCE ROW LEVEL SECURITY;
                CREATE POLICY entity_memberships_tenant ON "EntityMemberships"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);
                CREATE POLICY membership_self_read ON "EntityMemberships"
                    FOR SELECT
                    USING ("UserId" = NULLIF(trim(current_setting('app.current_user_id', true)), '')::uuid);

                ALTER TABLE "EntityMembershipRoles" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "EntityMembershipRoles" FORCE ROW LEVEL SECURITY;
                CREATE POLICY entity_membership_roles_tenant ON "EntityMembershipRoles"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);

                ALTER TABLE "CrossEntityGrants" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "CrossEntityGrants" FORCE ROW LEVEL SECURITY;
                CREATE POLICY cross_entity_grants_platform_all ON "CrossEntityGrants"
                    FOR ALL
                    USING (current_setting('app.platform_access', true) = 'true')
                    WITH CHECK (current_setting('app.platform_access', true) = 'true');

                ALTER TABLE "AuditLogs" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "AuditLogs" FORCE ROW LEVEL SECURITY;
                """);

            migrationBuilder.Sql(AuditInsertPolicy);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY IF EXISTS audit_logs_insert ON "AuditLogs";
                ALTER TABLE "AuditLogs" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "AuditLogs" DISABLE ROW LEVEL SECURITY;

                DROP POLICY IF EXISTS cross_entity_grants_platform_all ON "CrossEntityGrants";
                ALTER TABLE "CrossEntityGrants" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "CrossEntityGrants" DISABLE ROW LEVEL SECURITY;

                DROP POLICY IF EXISTS entity_membership_roles_tenant ON "EntityMembershipRoles";
                ALTER TABLE "EntityMembershipRoles" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "EntityMembershipRoles" DISABLE ROW LEVEL SECURITY;

                DROP POLICY IF EXISTS membership_self_read ON "EntityMemberships";
                DROP POLICY IF EXISTS entity_memberships_tenant ON "EntityMemberships";
                ALTER TABLE "EntityMemberships" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "EntityMemberships" DISABLE ROW LEVEL SECURITY;

                REVOKE ALL ON TABLE
                    "AspNetUsers",
                    "AspNetRoles",
                    "AspNetRoleClaims",
                    "AspNetUserClaims",
                    "AspNetUserLogins",
                    "AspNetUserRoles",
                    "AspNetUserTokens",
                    "RefreshTokens",
                    "GovernmentEntities",
                    "Suppliers",
                    "SupplierMemberships",
                    "SupplierMembershipRoles",
                    "PermissionDefinitions",
                    "RoleDefinitions",
                    "RolePermissions",
                    "EntityMemberships",
                    "EntityMembershipRoles",
                    "PlatformUserRoles",
                    "CrossEntityGrants",
                    "AuditLogs"
                    FROM eprocurement_app;
                """);
        }
    }
}
