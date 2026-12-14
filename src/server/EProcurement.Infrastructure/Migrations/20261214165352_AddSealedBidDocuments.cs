using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSealedBidDocuments : Migration
    {
        private const string OwnDocument = """
            "SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
            """;

        private const string WritableDraft = """
            "SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
            AND EXISTS (
                SELECT 1 FROM "Tenders" AS tender
                JOIN "GovernmentEntities" AS entity ON entity."Id" = tender."GovernmentEntityId"
                JOIN "EntitySupplierRegistrations" AS registration
                    ON registration."GovernmentEntityId" = tender."GovernmentEntityId"
                    AND registration."SupplierId" = "BidDocuments"."SupplierId"
                WHERE tender."Id" = "BidDocuments"."TenderId"
                    AND tender."GovernmentEntityId" = "BidDocuments"."GovernmentEntityId"
                    AND tender."Status" = 'Published' AND entity."Status" = 'Active'
                    AND registration."IsActive"
                    AND (registration."ValidUntilUtc" IS NULL OR registration."ValidUntilUtc" > statement_timestamp())
                    AND statement_timestamp() < tender."SubmissionDeadlineUtc"
                    AND "BidDocuments"."UploadedAtUtc" < tender."SubmissionDeadlineUtc"
            )
            AND NOT EXISTS (
                SELECT 1 FROM "Bids" AS bid
                WHERE bid."SupplierId" = "BidDocuments"."SupplierId" AND bid."TenderId" = "BidDocuments"."TenderId"
            )
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BidDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Envelope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EncryptedContent = table.Column<byte[]>(type: "bytea", nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BidDocuments", x => x.Id);
                    table.CheckConstraint("CK_BidDocuments_ContentLength", "octet_length(\"EncryptedContent\") BETWEEN 33 AND 5242908");
                    table.CheckConstraint("CK_BidDocuments_Envelope", "\"Envelope\" IN ('Technical', 'Financial')");
                    table.ForeignKey(
                        name: "FK_BidDocuments_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BidDocuments_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BidDocuments_GovernmentEntityId_TenderId",
                table: "BidDocuments",
                columns: new[] { "GovernmentEntityId", "TenderId" });

            migrationBuilder.CreateIndex(
                name: "IX_BidDocuments_SupplierId_TenderId_Envelope",
                table: "BidDocuments",
                columns: new[] { "SupplierId", "TenderId", "Envelope" },
                unique: true);

            migrationBuilder.Sql(
                $"""
                GRANT SELECT, INSERT ON TABLE "BidDocuments" TO eprocurement_app;
                GRANT UPDATE ("EncryptedContent", "UploadedAtUtc") ON TABLE "BidDocuments" TO eprocurement_app;
                ALTER TABLE "BidDocuments" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "BidDocuments" FORCE ROW LEVEL SECURITY;

                CREATE POLICY bid_documents_supplier_read ON "BidDocuments" FOR SELECT USING ({OwnDocument});
                CREATE POLICY bid_documents_supplier_insert ON "BidDocuments" FOR INSERT WITH CHECK ({WritableDraft});
                CREATE POLICY bid_documents_supplier_update ON "BidDocuments" FOR UPDATE
                    USING ({OwnDocument}) WITH CHECK ({WritableDraft});

                CREATE POLICY bids_require_envelopes ON "Bids" AS RESTRICTIVE FOR INSERT WITH CHECK (
                    (SELECT count(*) FROM "BidDocuments" AS document
                        WHERE document."SupplierId" = "Bids"."SupplierId"
                            AND document."TenderId" = "Bids"."TenderId"
                            AND document."GovernmentEntityId" = "Bids"."GovernmentEntityId"
                            AND document."UploadedAtUtc" <= "Bids"."SubmittedAtUtc") = 2
                );

                CREATE POLICY audit_bid_document_access_insert ON "AuditLogs" FOR INSERT WITH CHECK (
                    "Action" IN ('supplier.bid_document.uploaded', 'supplier.bid_document.downloaded')
                    AND "ResourceType" = 'BidDocument'
                    AND "ActorUserId" IS NOT NULL
                    AND EXISTS (
                        SELECT 1 FROM "BidDocuments" AS document
                        WHERE document."Id"::text = "AuditLogs"."ResourceId"
                            AND document."GovernmentEntityId" = "AuditLogs"."GovernmentEntityId"
                            AND document."SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
                    )
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY audit_bid_document_access_insert ON "AuditLogs";
                DROP POLICY bids_require_envelopes ON "Bids";
                """);

            migrationBuilder.DropTable(
                name: "BidDocuments");
        }
    }
}
