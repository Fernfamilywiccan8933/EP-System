using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddItemizedTenderPricingAndOfficialScoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RequirementsJson",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RequirementsPdf",
                table: "Tenders",
                type: "bytea",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresItemizedQuote",
                table: "Tenders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "BidPriceQuotes",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidId = table.Column<Guid>(type: "uuid", nullable: false),
                    EncryptedContent = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BidPriceQuotes", x => new { x.GovernmentEntityId, x.TenderId, x.BidId });
                    table.ForeignKey(
                        name: "FK_BidPriceQuotes_Bids_GovernmentEntityId_TenderId_BidId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId, x.BidId },
                        principalTable: "Bids",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OfficialScoringRuns",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SnapshotJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OfficialScoringRuns", x => new { x.GovernmentEntityId, x.TenderId });
                    table.ForeignKey(
                        name: "FK_OfficialScoringRuns_FinancialOpenings_GovernmentEntityId_Te~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "FinancialOpenings",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "RoleDefinitions",
                columns: new[] { "Id", "AllowedAssignmentKinds", "Name" },
                values: new object[] { new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4"), 2, "ScoringOfficer" });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                values: new object[] { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4") });

            migrationBuilder.Sql("""
                GRANT SELECT, INSERT ON "BidPriceQuotes", "OfficialScoringRuns" TO eprocurement_app;
                ALTER TABLE "BidPriceQuotes" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "BidPriceQuotes" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "OfficialScoringRuns" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "OfficialScoringRuns" FORCE ROW LEVEL SECURITY;

                CREATE FUNCTION public.bid_quote_owned(entity_id uuid, tender_id uuid, bid_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT EXISTS (
                            SELECT 1 FROM public."Bids" AS bid
                            WHERE bid."GovernmentEntityId" = entity_id AND bid."TenderId" = tender_id AND bid."Id" = bid_id
                                AND bid."SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_quote_owned(uuid, uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_quote_owned(uuid, uuid, uuid) TO eprocurement_app;
                CREATE POLICY quote_owner_read ON "BidPriceQuotes" FOR SELECT
                    USING (public.bid_quote_owned("GovernmentEntityId", "TenderId", "BidId"));
                CREATE POLICY quote_owner_insert ON "BidPriceQuotes" FOR INSERT
                    WITH CHECK (public.bid_quote_owned("GovernmentEntityId", "TenderId", "BidId"));
                CREATE POLICY quote_released_read ON "BidPriceQuotes" FOR SELECT
                    USING (public.bid_financial_access("GovernmentEntityId", "TenderId", "BidId"));

                CREATE FUNCTION public.official_scoring_allowed(entity_id uuid, tender_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT entity_id = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
                            AND tender_id = NULLIF(trim(current_setting('app.current_scoring_tender', true)), '')::uuid
                            AND EXISTS (
                                SELECT 1 FROM public."EntityMemberships" AS membership
                                JOIN public."EntityMembershipRoles" AS assignment
                                    ON assignment."GovernmentEntityId" = membership."GovernmentEntityId"
                                    AND assignment."EntityMembershipId" = membership."Id"
                                JOIN public."RolePermissions" AS link ON link."RoleDefinitionId" = assignment."RoleDefinitionId"
                                JOIN public."PermissionDefinitions" AS permission ON permission."Id" = link."PermissionDefinitionId"
                                JOIN public."AspNetUsers" AS actor ON actor."Id" = membership."UserId"
                                WHERE membership."GovernmentEntityId" = entity_id AND membership."Status" = 'Active'
                                    AND membership."UserId" = NULLIF(trim(current_setting('app.current_scoring_actor', true)), '')::uuid
                                    AND NOT actor."IsDisabled" AND permission."Name" = 'entity.scoring.run_official'
                            )
                    $body$;
                REVOKE ALL ON FUNCTION public.official_scoring_allowed(uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.official_scoring_allowed(uuid, uuid) TO eprocurement_app;

                CREATE POLICY scoring_read ON "OfficialScoringRuns" FOR SELECT USING (
                    public.official_scoring_allowed("GovernmentEntityId", "TenderId")
                    OR public.bid_evaluation_assigned("GovernmentEntityId", "TenderId"));
                CREATE POLICY scoring_insert ON "OfficialScoringRuns" FOR INSERT WITH CHECK (
                    public.official_scoring_allowed("GovernmentEntityId", "TenderId")
                    AND "RunByUserId" = NULLIF(trim(current_setting('app.current_scoring_actor', true)), '')::uuid);
                CREATE POLICY technical_scoring_read ON "TechnicalBidEvaluations" FOR SELECT USING (
                    public.official_scoring_allowed("GovernmentEntityId", "TenderId") AND EXISTS (
                        SELECT 1 FROM "FinancialOpenings" AS opening
                        WHERE opening."GovernmentEntityId" = "TechnicalBidEvaluations"."GovernmentEntityId"
                            AND opening."TenderId" = "TechnicalBidEvaluations"."TenderId"));
                CREATE POLICY financial_scoring_read ON "FinancialBidEvaluations" FOR SELECT USING (
                    public.official_scoring_allowed("GovernmentEntityId", "TenderId") AND EXISTS (
                        SELECT 1 FROM "FinancialOpenings" AS opening
                        WHERE opening."GovernmentEntityId" = "FinancialBidEvaluations"."GovernmentEntityId"
                            AND opening."TenderId" = "FinancialBidEvaluations"."TenderId"));
                CREATE POLICY financial_scoring_update_lock ON "FinancialBidEvaluations" AS RESTRICTIVE FOR UPDATE USING (
                    NOT EXISTS (SELECT 1 FROM "OfficialScoringRuns" AS run
                        WHERE run."GovernmentEntityId" = "FinancialBidEvaluations"."GovernmentEntityId"
                            AND run."TenderId" = "FinancialBidEvaluations"."TenderId"));
                CREATE POLICY financial_scoring_insert_lock ON "FinancialBidEvaluations" AS RESTRICTIVE FOR INSERT WITH CHECK (
                    NOT EXISTS (SELECT 1 FROM "OfficialScoringRuns" AS run
                        WHERE run."GovernmentEntityId" = "FinancialBidEvaluations"."GovernmentEntityId"
                            AND run."TenderId" = "FinancialBidEvaluations"."TenderId"));

                CREATE POLICY audit_official_scoring_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    "Action" = 'entity.tender.official_scoring_completed'
                    AND "ResourceId" = current_setting('app.current_scoring_tender', true)
                    AND public.official_scoring_allowed("GovernmentEntityId",
                        NULLIF(trim(current_setting('app.current_scoring_tender', true)), '')::uuid));

                CREATE FUNCTION public.tender_requirements_immutable() RETURNS trigger
                    LANGUAGE plpgsql SET search_path TO pg_catalog, public AS $body$
                    BEGIN
                        IF OLD."Status" = 'Published' AND (
                            OLD."RequirementsJson" IS DISTINCT FROM NEW."RequirementsJson" OR
                            OLD."RequirementsPdf" IS DISTINCT FROM NEW."RequirementsPdf" OR
                            OLD."RequiresItemizedQuote" IS DISTINCT FROM NEW."RequiresItemizedQuote"
                        ) THEN
                            RAISE EXCEPTION 'Published tender requirements are immutable' USING ERRCODE = 'check_violation';
                        END IF;
                        RETURN NEW;
                    END;
                    $body$;
                CREATE TRIGGER tender_requirements_immutable BEFORE UPDATE ON "Tenders"
                    FOR EACH ROW EXECUTE FUNCTION public.tender_requirements_immutable();
                ALTER TABLE "Tenders" ADD CONSTRAINT "CK_Tenders_ItemizedPublication"
                    CHECK ("Status" <> 'Published' OR NOT "RequiresItemizedQuote" OR "RequirementsJson" IS NOT NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "Tenders" DROP CONSTRAINT "CK_Tenders_ItemizedPublication";
                DROP TRIGGER tender_requirements_immutable ON "Tenders";
                DROP FUNCTION public.tender_requirements_immutable();
                DROP POLICY financial_scoring_insert_lock ON "FinancialBidEvaluations";
                DROP POLICY financial_scoring_update_lock ON "FinancialBidEvaluations";
                DROP POLICY financial_scoring_read ON "FinancialBidEvaluations";
                DROP POLICY technical_scoring_read ON "TechnicalBidEvaluations";
                DROP POLICY audit_official_scoring_insert ON "AuditLogs";
                DROP POLICY scoring_insert ON "OfficialScoringRuns";
                DROP POLICY scoring_read ON "OfficialScoringRuns";
                DROP POLICY quote_owner_insert ON "BidPriceQuotes";
                DROP POLICY quote_owner_read ON "BidPriceQuotes";
                DROP FUNCTION public.official_scoring_allowed(uuid, uuid);
                DROP FUNCTION public.bid_quote_owned(uuid, uuid, uuid);
                """);
            migrationBuilder.DropTable(
                name: "BidPriceQuotes");

            migrationBuilder.DropTable(
                name: "OfficialScoringRuns");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionDefinitionId", "RoleDefinitionId" },
                keyValues: new object[] { new Guid("25a0074a-7e2f-59ef-8152-87e5cb93c1e2"), new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4") });

            migrationBuilder.DeleteData(
                table: "RoleDefinitions",
                keyColumn: "Id",
                keyValue: new Guid("ab0f7914-28a5-5d94-99e9-dff006d94db4"));

            migrationBuilder.DropColumn(
                name: "RequirementsJson",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "RequirementsPdf",
                table: "Tenders");

            migrationBuilder.DropColumn(
                name: "RequiresItemizedQuote",
                table: "Tenders");
        }
    }
}
