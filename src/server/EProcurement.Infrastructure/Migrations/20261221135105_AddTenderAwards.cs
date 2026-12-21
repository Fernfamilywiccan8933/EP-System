using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderAwards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_OfficialScoringRuns_GovernmentEntityId_TenderId_Id",
                table: "OfficialScoringRuns",
                columns: new[] { "GovernmentEntityId", "TenderId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Bids_GovernmentEntityId_TenderId_Id_SupplierId",
                table: "Bids",
                columns: new[] { "GovernmentEntityId", "TenderId", "Id", "SupplierId" });

            migrationBuilder.CreateTable(
                name: "TenderAwards",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScoringRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AwardedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SupplierNameEn = table.Column<string>(type: "text", nullable: false),
                    SupplierNameAr = table.Column<string>(type: "text", nullable: true),
                    TenderTitleEn = table.Column<string>(type: "text", nullable: false),
                    TenderTitleAr = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenderAwards", x => new { x.GovernmentEntityId, x.TenderId });
                    table.ForeignKey(
                        name: "FK_TenderAwards_Bids_GovernmentEntityId_TenderId_BidId_Supplie~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId, x.BidId, x.SupplierId },
                        principalTable: "Bids",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId", "Id", "SupplierId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenderAwards_OfficialScoringRuns_GovernmentEntityId_TenderI~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId, x.ScoringRunId },
                        principalTable: "OfficialScoringRuns",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenderAwards_GovernmentEntityId_TenderId_BidId_SupplierId",
                table: "TenderAwards",
                columns: new[] { "GovernmentEntityId", "TenderId", "BidId", "SupplierId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenderAwards_GovernmentEntityId_TenderId_ScoringRunId",
                table: "TenderAwards",
                columns: new[] { "GovernmentEntityId", "TenderId", "ScoringRunId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenderAwards_SupplierId_AwardedAtUtc_TenderId",
                table: "TenderAwards",
                columns: new[] { "SupplierId", "AwardedAtUtc", "TenderId" });
            migrationBuilder.Sql("""
                GRANT SELECT, INSERT ON "TenderAwards" TO eprocurement_app;
                ALTER TABLE "TenderAwards" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TenderAwards" FORCE ROW LEVEL SECURITY;

                CREATE FUNCTION public.award_approval_allowed(entity_id uuid, tender_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT entity_id = NULLIF(current_setting('app.current_tenant', true), '')::uuid
                            AND tender_id = NULLIF(current_setting('app.current_award_tender', true), '')::uuid
                            AND EXISTS (
                                SELECT 1 FROM public."EntityMemberships" AS membership
                                JOIN public."EntityMembershipRoles" AS assignment
                                    ON assignment."GovernmentEntityId" = membership."GovernmentEntityId"
                                    AND assignment."EntityMembershipId" = membership."Id"
                                JOIN public."RolePermissions" AS link ON link."RoleDefinitionId" = assignment."RoleDefinitionId"
                                JOIN public."PermissionDefinitions" AS permission ON permission."Id" = link."PermissionDefinitionId"
                                JOIN public."AspNetUsers" AS actor ON actor."Id" = membership."UserId"
                                WHERE membership."GovernmentEntityId" = entity_id AND membership."Status" = 'Active'
                                    AND membership."UserId" = NULLIF(current_setting('app.current_award_actor', true), '')::uuid
                                    AND NOT actor."IsDisabled" AND permission."Name" = 'entity.awards.decide'
                            )
                    $body$;
                REVOKE ALL ON FUNCTION public.award_approval_allowed(uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.award_approval_allowed(uuid, uuid) TO eprocurement_app;

                CREATE POLICY scoring_award_read ON "OfficialScoringRuns" FOR SELECT USING (
                    public.award_approval_allowed("GovernmentEntityId", "TenderId"));

                CREATE FUNCTION public.award_first_ranked_bid(entity_id uuid, tender_id uuid)
                    RETURNS uuid LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT CASE WHEN count(*) = 1 THEN min(entry->>'BidId')::uuid END
                        FROM public."OfficialScoringRuns" AS run
                        CROSS JOIN LATERAL jsonb_array_elements(run."SnapshotJson"::jsonb->'Ranking') AS ranked(entry)
                        WHERE run."GovernmentEntityId" = entity_id AND run."TenderId" = tender_id
                            AND entry->>'Rank' = '1' AND public.award_approval_allowed(entity_id, tender_id)
                    $body$;
                REVOKE ALL ON FUNCTION public.award_first_ranked_bid(uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.award_first_ranked_bid(uuid, uuid) TO eprocurement_app;

                CREATE POLICY bids_award_read ON "Bids" FOR SELECT USING (
                    "Id" = public.award_first_ranked_bid("GovernmentEntityId", "TenderId"));
                CREATE POLICY awards_approver_read ON "TenderAwards" FOR SELECT USING (
                    public.award_approval_allowed("GovernmentEntityId", "TenderId"));
                CREATE POLICY awards_supplier_read ON "TenderAwards" FOR SELECT USING (
                    "SupplierId" = NULLIF(current_setting('app.current_supplier', true), '')::uuid);
                CREATE POLICY awards_approver_insert ON "TenderAwards" FOR INSERT WITH CHECK (
                    "ApprovedByUserId" = NULLIF(current_setting('app.current_award_actor', true), '')::uuid
                    AND "BidId" = public.award_first_ranked_bid("GovernmentEntityId", "TenderId"));
                CREATE POLICY audit_award_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    "Action" = 'entity.tender.awarded'
                    AND "ResourceId" = current_setting('app.current_award_tender', true)
                    AND "ActorUserId" = NULLIF(current_setting('app.current_award_actor', true), '')::uuid
                    AND public.award_approval_allowed("GovernmentEntityId",
                        NULLIF(current_setting('app.current_award_tender', true), '')::uuid));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY audit_award_insert ON "AuditLogs";
                DROP POLICY awards_approver_insert ON "TenderAwards";
                DROP POLICY awards_approver_read ON "TenderAwards";
                DROP POLICY bids_award_read ON "Bids";
                DROP FUNCTION public.award_first_ranked_bid(uuid, uuid);
                DROP POLICY scoring_award_read ON "OfficialScoringRuns";
                DROP FUNCTION public.award_approval_allowed(uuid, uuid);
                """);
            migrationBuilder.DropTable(
                name: "TenderAwards");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_OfficialScoringRuns_GovernmentEntityId_TenderId_Id",
                table: "OfficialScoringRuns");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Bids_GovernmentEntityId_TenderId_Id_SupplierId",
                table: "Bids");
        }
    }
}
