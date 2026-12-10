using EProcurement.Domain.Tenancy;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenancy;
using EProcurement.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.IntegrationTests.Phase2;

[Collection(nameof(PostgreSqlCollection))]
public sealed class TenderIsolationTests(PostgreSqlRoleTestsFixture fixture)
{
    [Fact]
    public async Task RuntimeRole_SeesOnlyItsCurrentTenantEvenWithoutEfFilters()
    {
        var tenderA = await SeedTenderAsync();
        var tenderB = await SeedTenderAsync();

        var tenant = new TenantContext();
        await using var db = CreateDb(fixture.AppConnectionString, tenant);
        var uow = new UnitOfWork(db, tenant);
        Assert.Empty(await db.Tenders.IgnoreQueryFilters().ToListAsync());
        Assert.Empty(await db.TenderTranslations.IgnoreQueryFilters().ToListAsync());

        await uow.BeginEntityTransactionAsync(tenderA.GovernmentEntityId);
        var visible = Assert.Single(await db.Tenders.IgnoreQueryFilters().AsNoTracking()
            .Include(tender => tender.Translations).ToListAsync());
        Assert.Equal(tenderA.Id, visible.Id);
        Assert.Equal(TenderStatus.Published, visible.Status);
        Assert.Equal(2, visible.Translations.Count);
        Assert.Contains(visible.Translations, translation => translation.Language == "ar" && translation.Title == "مناقصة");

        var translations = await db.TenderTranslations.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.Equal(2, translations.Count);
        Assert.All(translations, translation => Assert.Equal(tenderA.Id, translation.TenderId));
        Assert.False(await db.Tenders.IgnoreQueryFilters().AnyAsync(tender => tender.Id == tenderB.Id));
        await uow.CommitAsync();
    }

    [Fact]
    public async Task EfFilters_KeepBothTablesTenantScopedEvenWithPrivilegedConnection()
    {
        var tenderA = await SeedTenderAsync();
        await SeedTenderAsync();

        var tenant = new TenantContext();
        await using var db = CreateDb(fixture.BootstrapConnectionString, tenant);
        Assert.Empty(await db.Tenders.ToListAsync());
        Assert.Empty(await db.TenderTranslations.ToListAsync());

        tenant.SetEntity(tenderA.GovernmentEntityId);
        Assert.Equal(tenderA.Id, (await db.Tenders.SingleAsync()).Id);
        var translations = await db.TenderTranslations.ToListAsync();
        Assert.Equal(2, translations.Count);
        Assert.All(translations, translation => Assert.Equal(tenderA.GovernmentEntityId, translation.GovernmentEntityId));
    }

    [Theory]
    [InlineData(false, PostgresErrorCodes.InsufficientPrivilege)]
    [InlineData(true, PostgresErrorCodes.ForeignKeyViolation)]
    public async Task TranslationCannotCrossTenantBoundaries(bool useCurrentTenant, string expectedSqlState)
    {
        var tenderA = await SeedTenderAsync();
        var tenderB = await SeedTenderAsync();
        var translationTenant = useCurrentTenant ? tenderB.GovernmentEntityId : tenderA.GovernmentEntityId;

        var tenant = new TenantContext();
        await using var db = CreateDb(fixture.AppConnectionString, tenant);
        var uow = new UnitOfWork(db, tenant);
        await uow.BeginEntityTransactionAsync(tenderB.GovernmentEntityId);

        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "TenderTranslations" ("GovernmentEntityId", "TenderId", "Language", "Title", "Description")
            VALUES ({translationTenant}, {tenderA.Id}, 'en', 'Title', 'Description');
            """));

        Assert.Equal(expectedSqlState, error.SqlState);
        await uow.RollbackAsync();
    }

    private async Task<Tender> SeedTenderAsync()
    {
        await fixture.EnsureMigratedAsync();
        var now = DateTimeOffset.UtcNow;
        var entityId = Guid.NewGuid();
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            db.GovernmentEntities.Add(new GovernmentEntity
            {
                Id = entityId,
                Code = $"TENDER-{entityId:N}",
                NameEn = "Government entity",
                NameAr = "جهة حكومية",
                Status = GovernmentEntityStatus.Active,
                CreatedAtUtc = now,
            });
            await db.SaveChangesAsync();
        }

        var tenant = new TenantContext();
        await using var runtime = CreateDb(fixture.AppConnectionString, tenant);
        var uow = new UnitOfWork(runtime, tenant);
        await uow.BeginEntityTransactionAsync(entityId);

        var tender = new Tender(entityId, now, now.AddHours(2));
        tender.SetTranslation("en", "Tender", "English description");
        tender.SetTranslation("ar", "مناقصة", "وصف المناقصة");
        tender.Publish(now);
        runtime.Tenders.Add(tender);
        await runtime.SaveChangesAsync();
        await uow.CommitAsync();
        return tender;
    }

    private static ApplicationDbContext CreateDb(string connectionString, TenantContext? tenant = null) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options, tenant);
}
