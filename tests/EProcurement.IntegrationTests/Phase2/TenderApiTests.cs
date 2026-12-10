using System.Net;
using System.Net.Http.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using EProcurement.IntegrationTests.Database;
using EProcurement.IntegrationTests.Phase1;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EProcurement.IntegrationTests.Phase2;

[Collection(nameof(PostgreSqlCollection))]
public sealed class TenderApiTests(PostgreSqlRoleTestsFixture fixture)
{
    private static readonly TenderTranslationInput English = new("en", "Original title", "English description");
    private static readonly TenderTranslationInput Arabic = new("ar", "مناقصة", "وصف المناقصة");

    [Fact]
    public async Task CreateEditAndPublish_PreservesTranslationsAndAuditsChanges()
    {
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        var entity = await CreateEntityAsync(factory);
        var creator = await CreateActorAsync(factory, entity, RoleNames.TenderCreator);
        var publisher = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        var deadline = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddHours(2).ToUnixTimeSeconds())
            .AddTicks(3).ToOffset(TimeSpan.FromHours(3));
        using var created = await creator.Session.SendAsync(HttpMethod.Post, Tenders(entity), new TenderDraftRequest(deadline, [English]));
        var draft = await ReadTenderAsync(created, HttpStatusCode.Created);
        var url = $"{Tenders(entity)}/{draft.Id}";
        Assert.EndsWith(url, created.Headers.Location?.ToString());
        Assert.Equal(entity, draft.GovernmentEntityId);
        Assert.Equal("Draft", draft.Status);
        Assert.Equal(English, Assert.Single(draft.Translations));
        Assert.Equal(TimeSpan.Zero, draft.SubmissionDeadlineUtc.Offset);
        Assert.Equal(deadline.AddTicks(-3), draft.SubmissionDeadlineUtc);

        using var creatorPublish = await creator.Session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Forbidden, creatorPublish.StatusCode);
        using var incomplete = await publisher.Session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Conflict, incomplete.StatusCode);

        using var updated = await creator.Session.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(null, [Arabic]));
        var bilingual = await ReadTenderAsync(updated, HttpStatusCode.OK);
        Assert.Equal(new[] { Arabic, English }, bilingual.Translations);
        Assert.Equal(draft.SubmissionDeadlineUtc, bilingual.SubmissionDeadlineUtc);

        using var review = await publisher.Session.SendAsync(HttpMethod.Get, url);
        Assert.Equal(new[] { Arabic, English }, (await ReadTenderAsync(review, HttpStatusCode.OK)).Translations);
        var finalDeadline = bilingual.SubmissionDeadlineUtc.AddHours(1);
        using var published = await publisher.Session.SendAsync(HttpMethod.Post, $"{url}/publish", new PublishTenderRequest(finalDeadline));
        var result = await ReadTenderAsync(published, HttpStatusCode.OK);
        Assert.Equal("Published", result.Status);
        Assert.NotNull(result.PublishedAtUtc);
        Assert.Equal(finalDeadline, result.SubmissionDeadlineUtc);

        using var lateEdit = await creator.Session.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(null, [Arabic]));
        Assert.Equal(HttpStatusCode.Conflict, lateEdit.StatusCode);
        using var republish = await publisher.Session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Conflict, republish.StatusCode);

        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(fixture.BootstrapConnectionString).Options;
        await using var db = new ApplicationDbContext(options);
        var audit = await db.AuditLogs.Where(entry => entry.ResourceType == "Tender" && entry.ResourceId == draft.Id.ToString("D"))
            .ToDictionaryAsync(entry => entry.Action, entry => entry.ActorUserId);
        Assert.Equal(3, audit.Count);
        Assert.Equal(creator.UserId, audit[AuditActions.Entity.TenderCreated]);
        Assert.Equal(creator.UserId, audit[AuditActions.Entity.TenderUpdated]);
        Assert.Equal(publisher.UserId, audit[AuditActions.Entity.TenderPublished]);
    }

    [Fact]
    public async Task TenderAccess_RequiresAnActiveTenantAndTenderAssignmentForEditing()
    {
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        var entity = await CreateEntityAsync(factory);
        var otherEntity = await CreateEntityAsync(factory);
        var owner = await CreateActorAsync(factory, entity, RoleNames.TenderCreator);
        var peer = await CreateActorAsync(factory, entity, RoleNames.TenderCreator);
        var outsider = await CreateActorAsync(factory, otherEntity, RoleNames.ProcurementOfficer);
        var draftRequest = new TenderDraftRequest(DateTimeOffset.UtcNow.AddHours(2), [English, Arabic]);
        using var created = await owner.Session.SendAsync(HttpMethod.Post, Tenders(entity), draftRequest);
        var draft = await ReadTenderAsync(created, HttpStatusCode.Created);
        var url = $"{Tenders(entity)}/{draft.Id}";

        using var anonymous = await owner.Session.SendAsync(HttpMethod.Post, Tenders(entity), draftRequest, bearer: false);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var peerEdit = await peer.Session.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(null, [English]));
        Assert.Equal(HttpStatusCode.Forbidden, peerEdit.StatusCode);
        using var otherTenant = await outsider.Session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Forbidden, otherTenant.StatusCode);
        using var wrongTender = await outsider.Session.SendAsync(HttpMethod.Post, $"{Tenders(otherEntity)}/{draft.Id}/publish");
        Assert.Equal(HttpStatusCode.NotFound, wrongTender.StatusCode);
    }

    [Fact]
    public async Task DraftValidation_RejectsInvalidTranslationsAndPublicationAtDeadline()
    {
        var now = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        var clock = new TestClock(now);
        using var baseFactory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var entity = await CreateEntityAsync(factory);
        var (session, _) = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        var deadline = now.AddHours(2);

        TenderDraftRequest[] invalidDrafts =
        [
            new(null, [English]),
            new(now, [English]),
            new(deadline, []),
            new(deadline, [English, English with { Language = " EN " }]),
            new(deadline, [English with { Language = "fr" }]),
            new(deadline, [null!]),
        ];
        foreach (var invalidDraft in invalidDrafts)
        {
            using var invalid = await session.SendAsync(HttpMethod.Post, Tenders(entity), invalidDraft);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var created = await session.SendAsync(HttpMethod.Post, Tenders(entity), new TenderDraftRequest(deadline, [English, Arabic]));
        var draft = await ReadTenderAsync(created, HttpStatusCode.Created);
        var url = $"{Tenders(entity)}/{draft.Id}";
        clock.UtcNow = deadline;
        using var expired = await session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Conflict, expired.StatusCode);

        using var edited = await session.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(deadline.AddHours(2), null));
        var extended = await ReadTenderAsync(edited, HttpStatusCode.OK);
        Assert.Equal(deadline.AddHours(2), extended.SubmissionDeadlineUtc);
        Assert.Equal(new[] { Arabic, English }, extended.Translations);
    }

    [Fact]
    public async Task ConcurrentPublication_AllowsOnlyOneTransition()
    {
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        var entity = await CreateEntityAsync(factory);
        var (session, _) = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        using var created = await session.SendAsync(HttpMethod.Post, Tenders(entity),
            new TenderDraftRequest(DateTimeOffset.UtcNow.AddHours(2), [English, Arabic]));
        var draft = await ReadTenderAsync(created, HttpStatusCode.Created);
        var publishUrl = $"{Tenders(entity)}/{draft.Id}/publish";

        var responses = await Task.WhenAll(session.SendAsync(HttpMethod.Post, publishUrl), session.SendAsync(HttpMethod.Post, publishUrl));
        using var first = responses[0];
        using var second = responses[1];
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(response => response.StatusCode).Order());
    }

    private static async Task<Guid> CreateEntityAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = Guid.NewGuid();
        db.GovernmentEntities.Add(new GovernmentEntity
        {
            Id = id,
            Code = $"TENDER-API-{id:N}",
            NameEn = "Government entity",
            NameAr = "جهة حكومية",
            Status = GovernmentEntityStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static async Task<(ApiSession Session, Guid UserId)> CreateActorAsync(
        WebApplicationFactory<Program> factory, Guid entityId, string roleName)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"tender-{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, "Password1")).Succeeded);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await uow.BeginEntityTransactionAsync(entityId);
        var membership = new EntityMembership
        {
            Id = Guid.NewGuid(), UserId = user.Id, GovernmentEntityId = entityId,
            Status = MembershipStatus.Active, CreatedAtUtc = DateTimeOffset.UtcNow,
        };
        db.EntityMemberships.Add(membership);
        db.EntityMembershipRoles.Add(new EntityMembershipRole
        {
            Id = Guid.NewGuid(), EntityMembershipId = membership.Id, GovernmentEntityId = entityId,
            RoleDefinitionId = RbacCatalog.GetRole(roleName).Id,
        });
        await db.SaveChangesAsync();
        await uow.CommitAsync();

        var session = new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
        await session.LoginAsync(email);
        using var active = await session.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entityId });
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        await session.ReadTokenAsync(active);
        return (session, user.Id);
    }

    private static string Tenders(Guid entityId) => $"/api/entities/{entityId}/tenders";

    private static async Task<TenderResponse> ReadTenderAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        var tender = await response.Content.ReadFromJsonAsync<TenderResponse>();
        Assert.NotNull(tender);
        return tender;
    }

    private sealed class TestClock(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
