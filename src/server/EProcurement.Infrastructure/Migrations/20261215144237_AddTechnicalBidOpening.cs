using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTechnicalBidOpening : Migration
    {
        private const string CurrentEntity = "NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid";

        private static string ReleasedToReviewer(string table) =>
            $$"""
            "{{table}}"."GovernmentEntityId" = {{CurrentEntity}}
            AND EXISTS (
                SELECT 1 FROM "TechnicalOpenings" AS opening
                JOIN "TenderCommitteeMembers" AS member
                    ON member."GovernmentEntityId" = opening."GovernmentEntityId"
                    AND member."TenderId" = opening."TenderId"
                JOIN "EntityMemberships" AS membership
                    ON membership."Id" = member."EntityMembershipId"
                    AND membership."GovernmentEntityId" = member."GovernmentEntityId"
                JOIN "AspNetUsers" AS reviewer ON reviewer."Id" = membership."UserId"
                WHERE opening."GovernmentEntityId" = "{{table}}"."GovernmentEntityId"
                    AND opening."TenderId" = "{{table}}"."TenderId"
                    AND membership."Status" = 'Active' AND NOT reviewer."IsDisabled"
                    AND membership."UserId" = NULLIF(trim(current_setting('app.current_bid_reviewer', true)), '')::uuid
            )
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_EntityMemberships_GovernmentEntityId_Id",
                table: "EntityMemberships",
                columns: new[] { "GovernmentEntityId", "Id" });

            migrationBuilder.CreateTable(
                name: "TechnicalOpenings",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnicalOpenings", x => new { x.GovernmentEntityId, x.TenderId });
                    table.ForeignKey(
                        name: "FK_TechnicalOpenings_AspNetUsers_OpenedByUserId",
                        column: x => x.OpenedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TechnicalOpenings_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenderCommitteeMembers",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityMembershipId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenderCommitteeMembers", x => new { x.GovernmentEntityId, x.TenderId, x.EntityMembershipId });
                    table.ForeignKey(
                        name: "FK_TenderCommitteeMembers_EntityMemberships_GovernmentEntityId~",
                        columns: x => new { x.GovernmentEntityId, x.EntityMembershipId },
                        principalTable: "EntityMemberships",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenderCommitteeMembers_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TechnicalOpenings_OpenedByUserId",
                table: "TechnicalOpenings",
                column: "OpenedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TenderCommitteeMembers_GovernmentEntityId_EntityMembershipId",
                table: "TenderCommitteeMembers",
                columns: new[] { "GovernmentEntityId", "EntityMembershipId" });

            migrationBuilder.Sql(
                $"""
                GRANT SELECT, INSERT ON TABLE "TechnicalOpenings" TO eprocurement_app;
                ALTER TABLE "TechnicalOpenings" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TechnicalOpenings" FORCE ROW LEVEL SECURITY;
                CREATE POLICY technical_opening_entity_read ON "TechnicalOpenings" FOR SELECT
                    USING ("GovernmentEntityId" = {CurrentEntity});
                CREATE POLICY technical_opening_entity_insert ON "TechnicalOpenings" FOR INSERT WITH CHECK (
                    "GovernmentEntityId" = {CurrentEntity}
                    AND EXISTS (
                        SELECT 1 FROM "Tenders" AS tender
                        WHERE tender."GovernmentEntityId" = "TechnicalOpenings"."GovernmentEntityId"
                            AND tender."Id" = "TechnicalOpenings"."TenderId" AND tender."Status" = 'Published'
                            AND statement_timestamp() >= tender."SubmissionDeadlineUtc"
                            AND "TechnicalOpenings"."OpenedAtUtc" >= tender."SubmissionDeadlineUtc"
                    )
                );

                GRANT SELECT, INSERT, DELETE ON TABLE "TenderCommitteeMembers" TO eprocurement_app;
                ALTER TABLE "TenderCommitteeMembers" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TenderCommitteeMembers" FORCE ROW LEVEL SECURITY;
                CREATE POLICY tender_committee_entity ON "TenderCommitteeMembers" FOR ALL
                    USING ("GovernmentEntityId" = {CurrentEntity})
                    WITH CHECK ("GovernmentEntityId" = {CurrentEntity});

                CREATE POLICY bids_committee_technical_read ON "Bids" FOR SELECT
                    USING ({ReleasedToReviewer("Bids")});

                -- Keep the submitted-bid lookup separate from query rewriting. Bid INSERT already
                -- queries documents to require both envelopes. The lookup runs with the caller's RLS.
                CREATE FUNCTION public.bid_document_is_submitted(entity_id uuid, tender_id uuid, supplier_id uuid)
                    RETURNS boolean LANGUAGE sql STABLE SECURITY INVOKER SET search_path TO pg_catalog, public
                    AS $body$
                        SELECT EXISTS (
                            SELECT 1 FROM public."Bids" AS bid
                            WHERE bid."GovernmentEntityId" = entity_id AND bid."TenderId" = tender_id
                                AND bid."SupplierId" = supplier_id
                        )
                    $body$;
                REVOKE ALL ON FUNCTION public.bid_document_is_submitted(uuid, uuid, uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION public.bid_document_is_submitted(uuid, uuid, uuid) TO eprocurement_app;

                CREATE POLICY bid_documents_committee_technical_read ON "BidDocuments" FOR SELECT USING (
                    "Envelope" = 'Technical'
                    AND ({ReleasedToReviewer("BidDocuments")})
                    AND public.bid_document_is_submitted("GovernmentEntityId", "TenderId", "SupplierId")
                );

                CREATE POLICY audit_technical_opening_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    "GovernmentEntityId" = {CurrentEntity}
                    AND "Action" IN ('entity.committee.member_assigned', 'entity.committee.member_removed',
                        'entity.bid.technical_opened', 'entity.bid.technical_document_downloaded')
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY audit_technical_opening_insert ON "AuditLogs";
                DROP POLICY bid_documents_committee_technical_read ON "BidDocuments";
                DROP POLICY bids_committee_technical_read ON "Bids";
                DROP FUNCTION public.bid_document_is_submitted(uuid, uuid, uuid);
                """);
            migrationBuilder.DropTable(
                name: "TechnicalOpenings");

            migrationBuilder.DropTable(
                name: "TenderCommitteeMembers");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EntityMemberships_GovernmentEntityId_Id",
                table: "EntityMemberships");
        }
    }
}
