using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBackgroundJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BackgroundJobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GovernmentEntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    JobType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackgroundJobs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BackgroundJobs_GovernmentEntities_GovernmentEntityId",
                        column: x => x.GovernmentEntityId,
                        principalTable: "GovernmentEntities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundJobs_GovernmentEntityId",
                table: "BackgroundJobs",
                column: "GovernmentEntityId");

            migrationBuilder.Sql(
                """
                GRANT SELECT, INSERT, UPDATE, DELETE ON TABLE "BackgroundJobs" TO eprocurement_app;
                ALTER TABLE "BackgroundJobs" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "BackgroundJobs" FORCE ROW LEVEL SECURITY;
                CREATE POLICY background_jobs_tenant ON "BackgroundJobs"
                    FOR ALL
                    USING ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid)
                    WITH CHECK ("GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP POLICY IF EXISTS background_jobs_tenant ON "BackgroundJobs";
                ALTER TABLE "BackgroundJobs" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "BackgroundJobs" DISABLE ROW LEVEL SECURITY;
                REVOKE ALL ON TABLE "BackgroundJobs" FROM eprocurement_app;
                """);

            migrationBuilder.DropTable(
                name: "BackgroundJobs");
        }
    }
}
