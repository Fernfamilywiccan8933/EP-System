using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Tenders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SubmissionDeadlineUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tenders", x => x.Id);
                    table.UniqueConstraint("AK_Tenders_GovernmentEntityId_Id", x => new { x.GovernmentEntityId, x.Id });
                    table.CheckConstraint("CK_Tenders_PublicationState", "(\"Status\" = 'Draft' AND \"PublishedAtUtc\" IS NULL)\nOR (\"Status\" = 'Published' AND \"PublishedAtUtc\" IS NOT NULL\n    AND \"PublishedAtUtc\" >= \"CreatedAtUtc\" AND \"PublishedAtUtc\" < \"SubmissionDeadlineUtc\")");
                    table.CheckConstraint("CK_Tenders_SubmissionDeadline", "\"SubmissionDeadlineUtc\" > \"CreatedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_Tenders_GovernmentEntities_GovernmentEntityId",
                        column: x => x.GovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenderTranslations",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenderTranslations", x => new { x.GovernmentEntityId, x.TenderId, x.Language });
                    table.CheckConstraint("CK_TenderTranslations_Language", "\"Language\" IN ('ar', 'en')");
                    table.ForeignKey(
                        name: "FK_TenderTranslations_Tenders_GovernmentEntityId_TenderId",
                        columns: x => new { x.GovernmentEntityId, x.TenderId },
                        principalTable: "Tenders",
                        principalColumns: new[] { "GovernmentEntityId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(
                """
                GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE "Tenders", "TenderTranslations" TO eprocurement_app;

                ALTER TABLE "Tenders" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "Tenders" FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenders_tenant ON "Tenders"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);

                ALTER TABLE "TenderTranslations" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "TenderTranslations" FORCE ROW LEVEL SECURITY;
                CREATE POLICY tender_translations_tenant ON "TenderTranslations"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenderTranslations");

            migrationBuilder.DropTable(
                name: "Tenders");
        }
    }
}
