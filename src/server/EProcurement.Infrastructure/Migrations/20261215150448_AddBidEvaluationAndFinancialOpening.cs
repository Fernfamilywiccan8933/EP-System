using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBidEvaluationAndFinancialOpening : Migration
    {
        private const string Entity = "NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid";
        private const string OpenerTender = "NULLIF(trim(current_setting('app.current_financial_opening_tender', true)), '')::uuid";
        private const string Reviewer = "NULLIF(trim(current_setting('app.current_bid_reviewer', true)), '')::uuid";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bids_GovernmentEntityId_TenderId",
                table: "Bids");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Bids_GovernmentEntityId_TenderId_Id",
                table: "Bids",
                columns: new[] { "GovernmentEntityId", "TenderId", "Id" });

            migrationBuilder.CreateTable(
                name: "FinancialOpenings",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialOpenings", x => new { x.GovernmentEntityId, x.TenderId });
                    table.CheckConstraint("CK_FinancialOpenings_Currency", "\"Currency\" ~ '^[A-Z]{3}$'");
                    table.ForeignKey(
                        name: "FK_FinancialOpenings_AspNetUsers_OpenedByUserId",
                        column: x => x.OpenedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialOpenings_TechnicalOpenings_GovernmentEntityId_Tend~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "TechnicalOpenings",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TechnicalBidEvaluations",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidId = table.Column<Guid>(type: "uuid", nullable: false),
                    Passed = table.Column<bool>(type: "boolean", nullable: false),
                    QualityScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicalBidEvaluations", x => new { x.GovernmentEntityId, x.TenderId, x.BidId });
                    table.CheckConstraint("CK_TechnicalBidEvaluations_Quality", "(\"Passed\" AND \"QualityScore\" IS NOT NULL AND \"QualityScore\" BETWEEN 0 AND 100) OR (NOT \"Passed\" AND \"QualityScore\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_TechnicalBidEvaluations_AspNetUsers_ReviewerUserId",
                        column: x => x.ReviewerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TechnicalBidEvaluations_Bids_GovernmentEntityId_TenderId_Bi~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId, x.BidId },
                        principalTable: "Bids",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinancialBidEvaluations",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    BidId = table.Column<Guid>(type: "uuid", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinancialBidEvaluations", x => new { x.GovernmentEntityId, x.TenderId, x.BidId });
                    table.CheckConstraint("CK_FinancialBidEvaluations_Price", "\"Price\" > 0");
                    table.ForeignKey(
                        name: "FK_FinancialBidEvaluations_AspNetUsers_ReviewerUserId",
                        column: x => x.ReviewerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinancialBidEvaluations_TechnicalBidEvaluations_GovernmentE~",
                        columns: x => new { x.GovernmentEntityId, x.TenderId, x.BidId },
                        principalTable: "TechnicalBidEvaluations",
                        principalColumns: new[] { "GovernmentEntityId", "TenderId", "BidId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinancialBidEvaluations_ReviewerUserId",
                table: "FinancialBidEvaluations",
                column: "ReviewerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FinancialOpenings_OpenedByUserId",
                table: "FinancialOpenings",
                column: "OpenedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnicalBidEvaluations_ReviewerUserId",
                table: "TechnicalBidEvaluations",
                column: "ReviewerUserId");

            migrationBuilder.Sql(
                $$"""
                GRANT SELECT, INSERT ON "FinancialOpenings" TO eprocurement_app;
                GRANT SELECT, INSERT ON "TechnicalBidEvaluations", "FinancialBidEvaluations" TO eprocurement_app;
                GRANT UPDATE ("Passed", "QualityScore", "Notes", "ReviewerUserId", "RecordedAtUtc")
                    ON "TechnicalBidEvaluations" TO eprocurement_app;
                GRANT UPDATE ("Price", "Notes", "ReviewerUserId", "RecordedAtUtc")
                    ON "FinancialBidEvaluations" TO eprocurement_app;

                ALTER TABLE "FinancialOpenings" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "FinancialOpenings" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TechnicalBidEvaluations" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TechnicalBidEvaluations" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "FinancialBidEvaluations" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "FinancialBidEvaluations" FORCE ROW LEVEL SECURITY;

                CREATE POLICY bids_opening_readiness ON "Bids" FOR SELECT
                    USING ("GovernmentEntityId" = {{Entity}} AND "TenderId" = {{OpenerTender}});
                CREATE POLICY financial_opening_entity_read ON "FinancialOpenings" FOR SELECT
                    USING ("GovernmentEntityId" = {{Entity}});
                CREATE POLICY financial_opening_entity_insert ON "FinancialOpenings" FOR INSERT WITH CHECK (
                    "GovernmentEntityId" = {{Entity}} AND "TenderId" = {{OpenerTender}}
                    AND EXISTS (
                        SELECT 1 FROM "TechnicalOpenings" AS opening
                        WHERE opening."GovernmentEntityId" = "FinancialOpenings"."GovernmentEntityId"
                            AND opening."TenderId" = "FinancialOpenings"."TenderId"
                            AND opening."OpenedAtUtc" <= "FinancialOpenings"."OpenedAtUtc"
                    )
                    AND EXISTS (
                        SELECT 1 FROM "TechnicalBidEvaluations" AS review
                        WHERE review."GovernmentEntityId" = "FinancialOpenings"."GovernmentEntityId"
                            AND review."TenderId" = "FinancialOpenings"."TenderId" AND review."Passed"
                    )
                    AND NOT EXISTS (
                        SELECT 1 FROM "Bids" AS bid
                        WHERE bid."GovernmentEntityId" = "FinancialOpenings"."GovernmentEntityId"
                            AND bid."TenderId" = "FinancialOpenings"."TenderId"
                            AND NOT EXISTS (
                                SELECT 1 FROM "TechnicalBidEvaluations" AS review
                                WHERE review."GovernmentEntityId" = bid."GovernmentEntityId"
                                    AND review."TenderId" = bid."TenderId" AND review."BidId" = bid."Id"
                            )
                    )
                );

                CREATE FUNCTION public.bid_evaluation_assigned(entity_id uuid, tender_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT entity_id = {{Entity}} AND EXISTS (
                            SELECT 1 FROM public."TechnicalOpenings" AS opening
                            JOIN public."TenderCommitteeMembers" AS member USING ("GovernmentEntityId", "TenderId")
                            JOIN public."EntityMemberships" AS membership
                                ON membership."GovernmentEntityId" = member."GovernmentEntityId"
                                AND membership."Id" = member."EntityMembershipId"
                            JOIN public."AspNetUsers" AS reviewer ON reviewer."Id" = membership."UserId"
                            WHERE opening."GovernmentEntityId" = entity_id AND opening."TenderId" = tender_id
                                AND membership."Status" = 'Active' AND NOT reviewer."IsDisabled"
                                AND membership."UserId" = {{Reviewer}}
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_evaluation_assigned(uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_evaluation_assigned(uuid, uuid) TO eprocurement_app;
                CREATE POLICY technical_evaluation_entity_read ON "TechnicalBidEvaluations" FOR SELECT USING (
                    "GovernmentEntityId" = {{Entity}} AND ("TenderId" = {{OpenerTender}}
                        OR public.bid_evaluation_assigned("GovernmentEntityId", "TenderId")));

                CREATE FUNCTION public.bid_technical_evaluation_writable(entity_id uuid, tender_id uuid, bid_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT public.bid_evaluation_assigned(entity_id, tender_id)
                            AND EXISTS (
                                SELECT 1 FROM public."Bids" AS bid
                                WHERE bid."GovernmentEntityId" = entity_id AND bid."TenderId" = tender_id AND bid."Id" = bid_id
                            )
                            AND NOT EXISTS (
                                SELECT 1 FROM public."FinancialOpenings" AS opening
                                WHERE opening."GovernmentEntityId" = entity_id AND opening."TenderId" = tender_id
                            )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_technical_evaluation_writable(uuid, uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_technical_evaluation_writable(uuid, uuid, uuid) TO eprocurement_app;
                CREATE POLICY technical_evaluation_insert ON "TechnicalBidEvaluations" FOR INSERT WITH CHECK (
                    "ReviewerUserId" = {{Reviewer}}
                    AND public.bid_technical_evaluation_writable("GovernmentEntityId", "TenderId", "BidId"));
                CREATE POLICY technical_evaluation_update ON "TechnicalBidEvaluations" FOR UPDATE
                    USING (public.bid_technical_evaluation_writable("GovernmentEntityId", "TenderId", "BidId"))
                    WITH CHECK ("ReviewerUserId" = {{Reviewer}}
                        AND public.bid_technical_evaluation_writable("GovernmentEntityId", "TenderId", "BidId"));

                CREATE FUNCTION public.bid_financial_access(entity_id uuid, tender_id uuid, bid_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT public.bid_evaluation_assigned(entity_id, tender_id)
                            AND EXISTS (
                                SELECT 1 FROM public."FinancialOpenings" AS opening
                                JOIN public."TechnicalBidEvaluations" AS review USING ("GovernmentEntityId", "TenderId")
                                WHERE opening."GovernmentEntityId" = entity_id AND opening."TenderId" = tender_id
                                    AND review."BidId" = bid_id AND review."Passed"
                            )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_financial_access(uuid, uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_financial_access(uuid, uuid, uuid) TO eprocurement_app;
                CREATE POLICY financial_evaluation_read ON "FinancialBidEvaluations" FOR SELECT
                    USING (public.bid_financial_access("GovernmentEntityId", "TenderId", "BidId"));
                CREATE POLICY financial_evaluation_insert ON "FinancialBidEvaluations" FOR INSERT WITH CHECK (
                    "ReviewerUserId" = {{Reviewer}} AND public.bid_financial_access("GovernmentEntityId", "TenderId", "BidId"));
                CREATE POLICY financial_evaluation_update ON "FinancialBidEvaluations" FOR UPDATE
                    USING (public.bid_financial_access("GovernmentEntityId", "TenderId", "BidId"))
                    WITH CHECK ("ReviewerUserId" = {{Reviewer}} AND public.bid_financial_access("GovernmentEntityId", "TenderId", "BidId"));

                -- Keep the lookup in a non-inlined invoker function. Bid INSERT policies also query documents.
                CREATE FUNCTION public.bid_financial_document_access(entity_id uuid, tender_id uuid, supplier_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT EXISTS (
                            SELECT 1 FROM public."Bids" AS bid
                            WHERE bid."GovernmentEntityId" = entity_id AND bid."TenderId" = tender_id
                                AND bid."SupplierId" = supplier_id AND public.bid_financial_access(entity_id, tender_id, bid."Id")
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_financial_document_access(uuid, uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_financial_document_access(uuid, uuid, uuid) TO eprocurement_app;
                CREATE POLICY bid_documents_committee_financial_read ON "BidDocuments" FOR SELECT USING (
                    "Envelope" = 'Financial' AND "GovernmentEntityId" = {{Entity}}
                    AND public.bid_financial_document_access("GovernmentEntityId", "TenderId", "SupplierId"));

                CREATE POLICY audit_bid_evaluation_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    "GovernmentEntityId" = {{Entity}}
                    AND "Action" IN ('entity.bid.technical_evaluated', 'entity.bid.financial_opened',
                        'entity.bid.financial_document_downloaded', 'entity.bid.financial_evaluated'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY audit_bid_evaluation_insert ON "AuditLogs";
                DROP POLICY bid_documents_committee_financial_read ON "BidDocuments";
                DROP POLICY bids_opening_readiness ON "Bids";
                DROP POLICY financial_evaluation_read ON "FinancialBidEvaluations";
                DROP POLICY financial_evaluation_insert ON "FinancialBidEvaluations";
                DROP POLICY financial_evaluation_update ON "FinancialBidEvaluations";
                DROP POLICY technical_evaluation_insert ON "TechnicalBidEvaluations";
                DROP POLICY technical_evaluation_update ON "TechnicalBidEvaluations";
                DROP POLICY technical_evaluation_entity_read ON "TechnicalBidEvaluations";
                DROP FUNCTION public.bid_financial_document_access(uuid, uuid, uuid);
                DROP FUNCTION public.bid_financial_access(uuid, uuid, uuid);
                DROP FUNCTION public.bid_technical_evaluation_writable(uuid, uuid, uuid);
                DROP FUNCTION public.bid_evaluation_assigned(uuid, uuid);
                """);
            migrationBuilder.DropTable(
                name: "FinancialBidEvaluations");

            migrationBuilder.DropTable(
                name: "FinancialOpenings");

            migrationBuilder.DropTable(
                name: "TechnicalBidEvaluations");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Bids_GovernmentEntityId_TenderId_Id",
                table: "Bids");

            migrationBuilder.CreateIndex(
                name: "IX_Bids_GovernmentEntityId_TenderId",
                table: "Bids",
                columns: new[] { "GovernmentEntityId", "TenderId" });
        }
    }
}
