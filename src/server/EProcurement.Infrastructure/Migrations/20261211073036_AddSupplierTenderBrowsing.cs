using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierTenderBrowsing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EntitySupplierRegistrations",
                columns: table => new
                {
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    ValidUntilUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntitySupplierRegistrations", x => new { x.GovernmentEntityId, x.SupplierId });
                    table.ForeignKey(
                        name: "FK_EntitySupplierRegistrations_GovernmentEntities_GovernmentEn~",
                        column: x => x.GovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EntitySupplierRegistrations_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntitySupplierRegistrations_SupplierId",
                table: "EntitySupplierRegistrations",
                column: "SupplierId");

            migrationBuilder.Sql(
                """
                GRANT SELECT ON TABLE "EntitySupplierRegistrations" TO eprocurement_app;
                ALTER TABLE "EntitySupplierRegistrations" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "EntitySupplierRegistrations" FORCE ROW LEVEL SECURITY;
                CREATE POLICY supplier_registrations_read ON "EntitySupplierRegistrations" FOR SELECT
                    USING (
                        "GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
                        OR "SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
                    );

                CREATE POLICY tenders_supplier_read ON "Tenders" FOR SELECT
                    USING (
                        "Status" = 'Published' AND EXISTS (
                            SELECT 1 FROM "EntitySupplierRegistrations" AS registration
                            JOIN "GovernmentEntities" AS entity ON entity."Id" = registration."GovernmentEntityId"
                            WHERE registration."GovernmentEntityId" = "Tenders"."GovernmentEntityId"
                                AND registration."SupplierId" = NULLIF(trim(current_setting('app.current_supplier', true)), '')::uuid
                                AND registration."IsActive"
                                AND (registration."ValidUntilUtc" IS NULL OR registration."ValidUntilUtc" > CURRENT_TIMESTAMP)
                                AND entity."Status" = 'Active'
                        )
                    );

                CREATE POLICY tender_translations_supplier_read ON "TenderTranslations" FOR SELECT
                    USING (
                        NULLIF(trim(current_setting('app.current_supplier', true)), '') IS NOT NULL
                        AND EXISTS (
                            SELECT 1 FROM "Tenders" AS tender
                            WHERE tender."Id" = "TenderTranslations"."TenderId"
                                AND tender."GovernmentEntityId" = "TenderTranslations"."GovernmentEntityId"
                                AND tender."Status" = 'Published'
                        )
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY tender_translations_supplier_read ON "TenderTranslations";
                DROP POLICY tenders_supplier_read ON "Tenders";
                """);

            migrationBuilder.DropTable(
                name: "EntitySupplierRegistrations");
        }
    }
}
