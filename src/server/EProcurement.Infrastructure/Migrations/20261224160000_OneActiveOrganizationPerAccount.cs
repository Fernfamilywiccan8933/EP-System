using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EProcurement.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261224160000_OneActiveOrganizationPerAccount")]
public sealed class OneActiveOrganizationPerAccount : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        LOCK TABLE public."EntityMemberships", public."SupplierMemberships" IN SHARE ROW EXCLUSIVE MODE;
        CREATE TABLE public."ActiveOrganizationMemberships" (
            "UserId" uuid PRIMARY KEY REFERENCES public."AspNetUsers" ("Id") ON DELETE CASCADE
        );
        REVOKE ALL ON public."ActiveOrganizationMemberships" FROM PUBLIC, eprocurement_app;

        ALTER TABLE public."EntityMemberships" NO FORCE ROW LEVEL SECURITY;
        DO $$
        BEGIN
            INSERT INTO public."ActiveOrganizationMemberships" ("UserId")
                SELECT "UserId" FROM public."EntityMemberships" WHERE "Status" = 'Active'
                UNION ALL
                SELECT "UserId" FROM public."SupplierMemberships" WHERE "Status" = 'Active';
        EXCEPTION WHEN unique_violation THEN
            RAISE EXCEPTION 'Resolve accounts with multiple active organization memberships before applying this migration.';
        END $$;
        ALTER TABLE public."EntityMemberships" FORCE ROW LEVEL SECURITY;

        CREATE FUNCTION public.track_active_organization_membership() RETURNS trigger
            LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog
        AS $$
        BEGIN
            IF TG_OP = 'UPDATE' AND OLD."UserId" = NEW."UserId" AND OLD."Status" = NEW."Status" THEN
                RETURN NULL;
            END IF;

            IF TG_OP <> 'INSERT' AND OLD."Status" = 'Active' THEN
                DELETE FROM public."ActiveOrganizationMemberships" WHERE "UserId" = OLD."UserId";
            END IF;

            IF TG_OP <> 'DELETE' AND NEW."Status" = 'Active' THEN
                INSERT INTO public."ActiveOrganizationMemberships" ("UserId") VALUES (NEW."UserId");
            END IF;
            RETURN NULL;
        END $$;
        REVOKE ALL ON FUNCTION public.track_active_organization_membership() FROM PUBLIC;

        CREATE TRIGGER track_active_organization_membership
            AFTER INSERT OR UPDATE OF "Status", "UserId" OR DELETE ON public."EntityMemberships"
            FOR EACH ROW EXECUTE FUNCTION public.track_active_organization_membership();
        CREATE TRIGGER track_active_organization_membership
            AFTER INSERT OR UPDATE OF "Status", "UserId" OR DELETE ON public."SupplierMemberships"
            FOR EACH ROW EXECUTE FUNCTION public.track_active_organization_membership();
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TRIGGER track_active_organization_membership ON public."SupplierMemberships";
        DROP TRIGGER track_active_organization_membership ON public."EntityMemberships";
        DROP FUNCTION public.track_active_organization_membership();
        DROP TABLE public."ActiveOrganizationMemberships";
        """);
}
