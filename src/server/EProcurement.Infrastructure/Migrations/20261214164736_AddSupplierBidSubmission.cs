using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierBidSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bids",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bids", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bids_AspNetUsers_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bids_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bids_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bids_GovernmentEntityId_TenderId",
                table: "Bids",
                columns: new[] { "GovernmentEntityId", "TenderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Bids_SubmittedByUserId",
                table: "Bids",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_Bids_Supplier_Tender",
                table: "Bids",
                columns: new[] { "SupplierId", "TenderId" },
                unique: true);

            migrationBuilder.Sql(
                """
                GRANT SELECT, INSERT ON TABLE "Bids" TO eprocurement_app;
                ALTER TABLE "Bids" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "Bids" FORCE ROW LEVEL SECURITY;

                CREATE POLICY bids_supplier_read ON "Bids" FOR SELECT
                    USING ("SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid);

                CREATE POLICY bids_supplier_submit ON "Bids" FOR INSERT
                    WITH CHECK (
                        "SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
                        AND EXISTS (
                            SELECT 1 FROM "Tenders" AS tender
                            JOIN "GovernmentEntities" AS entity ON entity."Id" = tender."GovernmentEntityId"
                            JOIN "EntitySupplierRegistrations" AS registration
                                ON registration."GovernmentEntityId" = tender."GovernmentEntityId"
                                AND registration."SupplierId" = "Bids"."SupplierId"
                            WHERE tender."GovernmentEntityId" = "Bids"."GovernmentEntityId"
                                AND tender."Id" = "Bids"."TenderId"
                                AND tender."Status" = 'Published'
                                AND entity."Status" = 'Active'
                                AND registration."IsActive"
                                AND (registration."ValidUntilUtc" IS NULL OR registration."ValidUntilUtc" > statement_timestamp())
                                AND "Bids"."SubmittedAtUtc" >= tender."PublishedAtUtc"
                                AND "Bids"."SubmittedAtUtc" < tender."SubmissionDeadlineUtc"
                                AND statement_timestamp() < tender."SubmissionDeadlineUtc"
                        )
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bids");
        }
    }
}
