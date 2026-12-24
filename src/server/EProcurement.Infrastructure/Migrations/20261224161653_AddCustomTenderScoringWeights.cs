using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomTenderScoringWeights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TechnicalWeight",
                table: "Tenders",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.Sql("""
                CREATE FUNCTION public.prevent_published_tender_weight_change()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD."Status" <> 'Draft' AND NEW."TechnicalWeight" IS DISTINCT FROM OLD."TechnicalWeight" THEN
                        RAISE EXCEPTION 'Published tender scoring weights cannot change.' USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER tender_scoring_weight_immutable
                    BEFORE UPDATE OF "TechnicalWeight" ON public."Tenders"
                    FOR EACH ROW EXECUTE FUNCTION public.prevent_published_tender_weight_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tender_scoring_weight_immutable ON public."Tenders";
                DROP FUNCTION public.prevent_published_tender_weight_change();
                """);
            migrationBuilder.DropColumn(
                name: "TechnicalWeight",
                table: "Tenders");
        }
    }
}
