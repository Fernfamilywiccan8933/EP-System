using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTenderTechnicalChecklist : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TechnicalChecklistJson",
                table: "Tenders",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                ALTER TABLE public."Tenders" ADD CONSTRAINT "CK_Tenders_TechnicalChecklist"
                    CHECK ("TechnicalChecklistJson" IS NULL OR ("RequirementsPdf" IS NOT NULL
                        AND ("Status" = 'Draft' OR "TechnicalChecklistJson" <> '[]')));

                CREATE FUNCTION public.prevent_published_checklist_change()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD."Status" <> 'Draft' AND NEW."TechnicalChecklistJson" IS DISTINCT FROM OLD."TechnicalChecklistJson" THEN
                        RAISE EXCEPTION 'Published tender checklists cannot change.' USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER tender_technical_checklist_immutable
                    BEFORE UPDATE OF "TechnicalChecklistJson" ON public."Tenders"
                    FOR EACH ROW EXECUTE FUNCTION public.prevent_published_checklist_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER tender_technical_checklist_immutable ON public."Tenders";
                DROP FUNCTION public.prevent_published_checklist_change();
                ALTER TABLE public."Tenders" DROP CONSTRAINT "CK_Tenders_TechnicalChecklist";
                """);
            migrationBuilder.DropColumn(
                name: "TechnicalChecklistJson",
                table: "Tenders");
        }
    }
}
