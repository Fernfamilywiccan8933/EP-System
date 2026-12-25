using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EProcurement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceTechnicalPassingScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TechnicalBidEvaluations_Quality",
                table: "TechnicalBidEvaluations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TechnicalBidEvaluations_Quality",
                table: "TechnicalBidEvaluations",
                sql: "(\"QualityScore\" IS NOT NULL AND \"QualityScore\" BETWEEN 0 AND 100) OR (NOT \"Passed\" AND \"QualityScore\" IS NULL)");

            migrationBuilder.Sql("""
                -- Apply the threshold to reviews still awaiting financial opening.
                -- Released envelopes and the decisions that authorized them remain historical records.
                ALTER TABLE "TechnicalBidEvaluations" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "FinancialOpenings" NO FORCE ROW LEVEL SECURITY;
                UPDATE "TechnicalBidEvaluations" AS review
                SET "Passed" = false
                WHERE review."Passed" AND review."QualityScore" < 70 AND NOT EXISTS (
                    SELECT 1 FROM "FinancialOpenings" AS opening
                    WHERE opening."GovernmentEntityId" = review."GovernmentEntityId"
                      AND opening."TenderId" = review."TenderId"
                );
                ALTER TABLE "FinancialOpenings" FORCE ROW LEVEL SECURITY;
                ALTER TABLE "TechnicalBidEvaluations" FORCE ROW LEVEL SECURITY;

                CREATE FUNCTION public.enforce_technical_passing_score()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW."QualityScore" IS NULL OR NEW."Passed" IS DISTINCT FROM (NEW."QualityScore" >= 70) THEN
                        RAISE EXCEPTION 'Technical results must be based on a score of at least 70 to pass.'
                            USING ERRCODE = 'check_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                CREATE TRIGGER technical_evaluation_passing_score
                    BEFORE INSERT OR UPDATE OF "Passed", "QualityScore" ON public."TechnicalBidEvaluations"
                    FOR EACH ROW EXECUTE FUNCTION public.enforce_technical_passing_score();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER technical_evaluation_passing_score ON public."TechnicalBidEvaluations";
                DROP FUNCTION public.enforce_technical_passing_score();
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_TechnicalBidEvaluations_Quality",
                table: "TechnicalBidEvaluations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TechnicalBidEvaluations_Quality",
                table: "TechnicalBidEvaluations",
                sql: "(\"Passed\" AND \"QualityScore\" IS NOT NULL AND \"QualityScore\" BETWEEN 0 AND 100) OR (NOT \"Passed\" AND \"QualityScore\" IS NULL)");
        }
    }
}
