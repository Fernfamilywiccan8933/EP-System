using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EProcurement.Api.Controllers;
using EProcurement.Application.Auditing;
using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Suppliers;
using EProcurement.Domain.Tenancy;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using EProcurement.Infrastructure.Tenancy;
using EProcurement.IntegrationTests.Database;
using EProcurement.IntegrationTests.Phase1;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EProcurement.IntegrationTests.Phase2;

[Collection(nameof(PostgreSqlCollection))]
public sealed class TenderApiTests(PostgreSqlRoleTestsFixture fixture)
{
    private sealed class AdvisoryRecorder : HttpMessageHandler
    {
        public const string Key = "test-key-for-the-local-advisory-service";
        public List<AdvisoryEvidence> Requests { get; } = [];
        public List<BidAdvisoryController.ComparisonRequest> ComparisonRequests { get; } = [];
        public int BidRequests => Requests.Count + ComparisonRequests.Count;
        public List<TenderPdfAdvisoryController.ExtractRequest> ChecklistRequests { get; } = [];
        public List<TenderPdfAdvisoryController.ExtractRequest> ItemRequests { get; } = [];
        public HttpStatusCode NextResponse { get; set; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var timestamp = Assert.Single(request.Headers.GetValues("X-Advisory-Timestamp"));
            byte[] signedPayload = [.. Encoding.UTF8.GetBytes(timestamp + "."), .. bytes];
            var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(Key), signedPayload);
            Assert.Equal(Convert.ToHexStringLower(expected), Assert.Single(request.Headers.GetValues("X-Advisory-Signature")));
            if (request.RequestUri?.AbsolutePath == "/extract-requirements")
            {
                ChecklistRequests.Add(JsonSerializer.Deserialize<TenderPdfAdvisoryController.ExtractRequest>(bytes,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new TenderPdfAdvisoryController.LocalExtraction("stub", 1, 2, true,
                        [new("Minimum warranty of 24 months", 1, "Warranty: 24 months.", "The document sets the minimum warranty.")])),
                };
            }
            if (request.RequestUri?.AbsolutePath == "/extract-items")
            {
                ItemRequests.Add(JsonSerializer.Deserialize<TenderPdfAdvisoryController.ExtractRequest>(bytes,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new TenderPdfAdvisoryController.ItemExtraction("stub", 1, 2, true,
                        [new("Chairs", null, "50", null, null, null, null, 1, "Supply 50 Chairs.", "This line requests chairs.")])),
                };
            }
            if (request.RequestUri?.AbsolutePath == "/compare-technical")
            {
                ComparisonRequests.Add(JsonSerializer.Deserialize<BidAdvisoryController.ComparisonRequest>(bytes,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new BidAdvisoryController.ComparisonResponse("stub", 1, 2, true,
                        [new(1, "possible_mismatch", "The bid offers 24 months; the checklist requires 36 months.", 2, "Warranty: 24 months."),
                         new(2, "not_found", "No supporting evidence in the sampled bid text.", null, null)])),
                };
            }
            Requests.Add(JsonSerializer.Deserialize<AdvisoryEvidence>(bytes, new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
            var status = NextResponse;
            NextResponse = HttpStatusCode.OK;
            return new HttpResponseMessage(status)
            {
                Content = JsonContent.Create(new { model = "stub", summary = "Review note", reviewPoints = new[] { "Check the PDF" } }),
            };
        }
    }

    private static readonly TenderTranslationInput English = new("en", "Original title", "English description");
    private static readonly TenderTranslationInput Arabic = new("ar", "مناقصة", "وصف المناقصة");

    [Fact]
    public async Task TechnicalChecklist_RequiresConfirmationForTheCurrentPdf_AndLocksOnPublication()
    {
        using var baseFactory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        using var advisory = new AdvisoryRecorder();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Advisory:SigningKey"] = AdvisoryRecorder.Key,
            }));
            builder.ConfigureTestServices(services => services.AddHttpClient(BidAdvisoryController.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => advisory));
        });
        var entity = await CreateEntityAsync(factory);
        var (publisher, _) = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        var (admin, _) = await CreateActorAsync(factory, entity, RoleNames.EntityAdministrator);
        var original = "%PDF-1.7 original"u8.ToArray();
        var replacement = "%PDF-1.7 replacement"u8.ToArray();
        var extractPath = $"{Tenders(entity)}/technical-checklist/extract";
        using var denied = await admin.SendAsync(HttpMethod.Post, extractPath, new { document = original });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var invalid = await publisher.SendAsync(HttpMethod.Post, extractPath, new { document = "plain text"u8.ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Empty(advisory.ChecklistRequests);

        using var extracted = await publisher.SendAsync(HttpMethod.Post, extractPath, new { document = original });
        Assert.Equal(HttpStatusCode.OK, extracted.StatusCode);
        var result = (await extracted.Content.ReadFromJsonAsync<TenderPdfAdvisoryController.ChecklistExtraction>())!;
        var suggestion = Assert.Single(result.Suggestions);
        Assert.Equal(original, Assert.Single(advisory.ChecklistRequests).Document);
        Assert.Equal("The document sets the minimum warranty.", suggestion.Reason);
        Assert.True(result.Partial);
        var itemsPath = $"{Tenders(entity)}/items/extract";
        using var itemDenied = await admin.SendAsync(HttpMethod.Post, itemsPath, new { document = original });
        Assert.Equal(HttpStatusCode.Forbidden, itemDenied.StatusCode);
        using var itemBadPdf = await publisher.SendAsync(HttpMethod.Post, itemsPath, new { document = "plain text"u8.ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, itemBadPdf.StatusCode);
        Assert.Empty(advisory.ItemRequests);
        using var items = await publisher.SendAsync(HttpMethod.Post, itemsPath, new { document = original });
        Assert.Equal(HttpStatusCode.OK, items.StatusCode);
        Assert.True(items.Headers.CacheControl?.NoStore);
        var itemResult = (await items.Content.ReadFromJsonAsync<TenderPdfAdvisoryController.ItemExtraction>())!;
        var suggestedItem = Assert.Single(itemResult.Suggestions);
        Assert.Equal("50", suggestedItem.Quantity);
        Assert.Null(suggestedItem.UnitEn);
        Assert.Null(suggestedItem.NameAr);
        Assert.Equal(1, suggestedItem.Page);
        Assert.Equal("This line requests chairs.", suggestedItem.Reason);
        Assert.Equal(original, Assert.Single(advisory.ItemRequests).Document);
        var confirmed = new TechnicalRequirement("Warranty of 24 months or longer", suggestion.Page, suggestion.Quote);
        var confirmation = new ConfirmTechnicalChecklist(result.PdfVersion, [confirmed]);
        using var created = await publisher.SendAsync(HttpMethod.Post, Tenders(entity),
            new TenderDraftRequest(DateTimeOffset.UtcNow.AddHours(2), [English, Arabic], RequirementsPdf: original,
                ConfirmTechnicalChecklist: confirmation));
        var draft = await ReadTenderAsync(created, HttpStatusCode.Created);
        Assert.Equal(confirmed, Assert.Single(draft.TechnicalChecklist!));
        var url = $"{Tenders(entity)}/{draft.Id}";

        using var changed = await publisher.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(null, null, RequirementsPdf: replacement));
        var updated = await ReadTenderAsync(changed, HttpStatusCode.OK);
        Assert.True(updated.TechnicalChecklistNeedsReview);
        Assert.Null(updated.TechnicalChecklist);
        using var stale = await publisher.SendAsync(HttpMethod.Patch, url, new TenderDraftRequest(null, null, ConfirmTechnicalChecklist: confirmation));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var premature = await publisher.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Conflict, premature.StatusCode);

        var manual = new TechnicalRequirement("Warranty of 36 months or longer");
        using var edited = await publisher.SendAsync(HttpMethod.Patch, url,
            new TenderDraftRequest(null, null, ConfirmTechnicalChecklist: new(updated.RequirementsPdfVersion, [manual])));
        Assert.False((await ReadTenderAsync(edited, HttpStatusCode.OK)).TechnicalChecklistNeedsReview);
        using var published = await publisher.SendAsync(HttpMethod.Post, $"{url}/publish");
        var saved = await ReadTenderAsync(published, HttpStatusCode.OK);
        Assert.Equal(manual, Assert.Single(saved.TechnicalChecklist!));
        Assert.Null(saved.RequirementsPdfVersion);
        using var locked = await publisher.SendAsync(HttpMethod.Patch, url,
            new TenderDraftRequest(null, null, ConfirmTechnicalChecklist: new(updated.RequirementsPdfVersion, [confirmed])));
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
    }

    [Fact]
    public async Task CreateEditAndPublish_PreservesTranslationsAndAuditsChanges()
    {
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        var entity = await CreateEntityAsync(factory);
        var creator = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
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

        var entityAdmin = await CreateActorAsync(factory, entity, RoleNames.EntityAdministrator);
        using var adminPublish = await entityAdmin.Session.SendAsync(HttpMethod.Post, $"{url}/publish");
        Assert.Equal(HttpStatusCode.Forbidden, adminPublish.StatusCode);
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
        var owner = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        var peer = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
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

        using var ownList = await owner.Session.SendAsync(HttpMethod.Get, Tenders(entity));
        Assert.Equal(HttpStatusCode.OK, ownList.StatusCode);
        var page = await ownList.Content.ReadFromJsonAsync<TenderPage<TenderListItem>>();
        Assert.Equal(draft.Id, Assert.Single(page!.Items).Id);
        Assert.False(page.HasNextPage);
        using var ownerDetail = await owner.Session.SendAsync(HttpMethod.Get, url);
        Assert.True((await ReadTenderAsync(ownerDetail, HttpStatusCode.OK)).CanEdit);
        using var peerList = await peer.Session.SendAsync(HttpMethod.Get, Tenders(entity));
        Assert.Equal(HttpStatusCode.OK, peerList.StatusCode);
        Assert.Equal(draft.Id, Assert.Single((await peerList.Content.ReadFromJsonAsync<TenderPage<TenderListItem>>())!.Items).Id);
    }

    [Fact]
    public async Task GovernmentStatusFilter_AppliesBeforePagination_AndPreservesAssignmentScope()
    {
        using var factory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        var entity = await CreateEntityAsync(factory);
        var otherEntity = await CreateEntityAsync(factory);
        var publisher = await CreateActorAsync(factory, entity, RoleNames.ProcurementOfficer);
        var unassigned = await CreateActorAsync(factory, entity, RoleNames.EntityAdministrator);
        var now = DateTimeOffset.UtcNow;
        var olderPublished = BuildTender(entity, now.AddMinutes(-2), published: true);
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            db.Tenders.AddRange(olderPublished, BuildTender(otherEntity, now, published: true));
            db.Tenders.AddRange(Enumerable.Range(1, 26).Select(_ => BuildTender(entity, now, published: false)));
            await db.SaveChangesAsync();
        }

        var path = Tenders(entity);
        var first = await ReadTenderPageAsync<TenderListItem>(publisher.Session, path);
        Assert.Equal(25, first.Items.Count);
        Assert.True(first.HasNextPage);
        Assert.DoesNotContain(first.Items, item => item.Id == olderPublished.Id);

        var published = await ReadTenderPageAsync<TenderListItem>(publisher.Session, $"{path}?status=Published");
        Assert.Equal(olderPublished.Id, Assert.Single(published.Items).Id);
        Assert.False(published.HasNextPage);
        var drafts = await ReadTenderPageAsync<TenderListItem>(publisher.Session, $"{path}?status=Draft&page=2");
        Assert.Equal("Draft", Assert.Single(drafts.Items).Status);
        Assert.False(drafts.HasNextPage);
        var unassignedPublished = await ReadTenderPageAsync<TenderListItem>(unassigned.Session, $"{path}?status=Published");
        Assert.Empty(unassignedPublished.Items);
    }

    [Fact]
    public async Task SupplierCatalog_RequiresPublishedTenderAndCurrentRegistration()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds());
        var clock = new TestClock(now.AddMinutes(10));
        using var baseFactory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        using var factory = baseFactory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["BidDocuments:EncryptionKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) }))
                .ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));
        var eligibleEntity = await CreateEntityAsync(factory);
        var unregisteredEntity = await CreateEntityAsync(factory);
        var expiredEntity = await CreateEntityAsync(factory);
        var inactiveEntity = await CreateEntityAsync(factory);
        var suspendedEntity = await CreateEntityAsync(factory, GovernmentEntityStatus.Suspended);
        var allowed = BuildTender(eligibleEntity, now, published: true);
        var hidden = new[]
        {
            BuildTender(eligibleEntity, now, published: false),
            BuildTender(unregisteredEntity, now, published: true),
            BuildTender(expiredEntity, now, published: true),
            BuildTender(inactiveEntity, now, published: true),
            BuildTender(suspendedEntity, now, published: true),
        };

        var supplierId = Guid.NewGuid();
        var otherSupplierId = Guid.NewGuid();
        var email = await CreateUserAsync(factory);
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            var userId = await db.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync();
            var membershipId = Guid.NewGuid();
            db.Suppliers.AddRange(
                new Supplier { Id = supplierId, Code = $"SUP-{supplierId:N}", LegalName = "Supplier", CreatedAtUtc = now },
                new Supplier { Id = otherSupplierId, Code = $"SUP-{otherSupplierId:N}", LegalName = "Other supplier", CreatedAtUtc = now });
            db.SupplierMemberships.Add(new SupplierMembership
            {
                Id = membershipId, SupplierId = supplierId, UserId = userId, Status = MembershipStatus.Active, CreatedAtUtc = now,
            });
            db.SupplierMembershipRoles.Add(new SupplierMembershipRole
            {
                Id = Guid.NewGuid(), SupplierMembershipId = membershipId, RoleDefinitionId = RbacCatalog.GetRole(RoleNames.SupplierRepresentative).Id,
            });
            db.EntitySupplierRegistrations.AddRange(
                new EntitySupplierRegistration { GovernmentEntityId = eligibleEntity, SupplierId = supplierId, IsActive = true, ValidUntilUtc = now.AddDays(1) },
                new EntitySupplierRegistration { GovernmentEntityId = unregisteredEntity, SupplierId = otherSupplierId, IsActive = true },
                new EntitySupplierRegistration { GovernmentEntityId = expiredEntity, SupplierId = supplierId, IsActive = true, ValidUntilUtc = now.AddDays(-1) },
                new EntitySupplierRegistration { GovernmentEntityId = inactiveEntity, SupplierId = supplierId, IsActive = false },
                new EntitySupplierRegistration { GovernmentEntityId = suspendedEntity, SupplierId = supplierId, IsActive = true });
            db.Tenders.Add(allowed);
            db.Tenders.AddRange(hidden);
            await db.SaveChangesAsync();
        }

        var session = new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
        await session.LoginAsync(email);
        using var context = await session.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId });
        Assert.Equal(HttpStatusCode.OK, context.StatusCode);
        await session.ReadTokenAsync(context);
        var path = $"/api/supplier/organizations/{supplierId}/tenders";
        using var anonymous = await session.SendAsync(HttpMethod.Get, path, bearer: false);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var wrongOrganization = await session.SendAsync(HttpMethod.Get, $"/api/supplier/organizations/{otherSupplierId}/tenders");
        Assert.Equal(HttpStatusCode.Forbidden, wrongOrganization.StatusCode);

        var bidPath = $"{path}/{allowed.Id}/bid";
        var wrongBidPath = $"/api/supplier/organizations/{otherSupplierId}/tenders/{allowed.Id}/bid";
        using var anonymousBid = await session.SendAsync(HttpMethod.Post, bidPath, bearer: false);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousBid.StatusCode);
        using var wrongBid = await session.SendAsync(HttpMethod.Post, wrongBidPath);
        Assert.Equal(HttpStatusCode.Forbidden, wrongBid.StatusCode);
        using var wrongReceipt = await session.SendAsync(HttpMethod.Get, wrongBidPath);
        Assert.Equal(HttpStatusCode.Forbidden, wrongReceipt.StatusCode);

        using var fileClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        fileClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        var technical = "%PDF-1.7 technical test"u8.ToArray();
        var financial = "%PDF-1.7 financial test"u8.ToArray();
        var technicalPath = $"{bidPath}/documents/technical";
        var financialPath = $"{bidPath}/documents/financial";
        using var missingDocuments = await session.SendAsync(HttpMethod.Post, bidPath);
        Assert.Equal(HttpStatusCode.Conflict, missingDocuments.StatusCode);
        Assert.Contains("both technical and financial", await missingDocuments.Content.ReadAsStringAsync());
        using var wrongType = await UploadPdfAsync(fileClient, technicalPath, technical, "text/plain");
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.StatusCode);
        using var invalidPdf = await UploadPdfAsync(fileClient, technicalPath, "not a PDF"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, invalidPdf.StatusCode);
        using var unknownEnvelope = await UploadPdfAsync(fileClient, $"{bidPath}/documents/2", technical);
        Assert.Equal(HttpStatusCode.NotFound, unknownEnvelope.StatusCode);
        using var tooLarge = await UploadPdfAsync(fileClient, technicalPath, new byte[IBidDocumentService.MaxBytes + 1]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        using var firstUpload = await UploadPdfAsync(fileClient, technicalPath, "%PDF-1.7 old technical draft"u8.ToArray());
        Assert.Equal(HttpStatusCode.OK, firstUpload.StatusCode);
        using var missingFinancial = await session.SendAsync(HttpMethod.Post, bidPath);
        Assert.Equal(HttpStatusCode.Conflict, missingFinancial.StatusCode);
        using var replaced = await UploadPdfAsync(fileClient, technicalPath, technical);
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var technicalReceipt = await replaced.Content.ReadFromJsonAsync<BidDocumentReceipt>();
        Assert.NotNull(technicalReceipt);
        Assert.Equal((await firstUpload.Content.ReadFromJsonAsync<BidDocumentReceipt>())!.Id, technicalReceipt.Id);
        using var financialUpload = await UploadPdfAsync(fileClient, financialPath, financial);
        Assert.Equal(HttpStatusCode.OK, financialUpload.StatusCode);
        using var crossSupplierFile = await fileClient.GetAsync($"{wrongBidPath}/documents/financial");
        Assert.Equal(HttpStatusCode.Forbidden, crossSupplierFile.StatusCode);
        var (officer, _) = await CreateActorAsync(factory, eligibleEntity, RoleNames.BidOpeningOfficer);
        using var preOpeningDownload = await officer.SendAsync(HttpMethod.Get, financialPath);
        Assert.Equal(HttpStatusCode.Forbidden, preOpeningDownload.StatusCode);

        var attempts = await Task.WhenAll(
            session.SendAsync(HttpMethod.Post, bidPath), session.SendAsync(HttpMethod.Post, bidPath));
        using var submitted = Assert.Single(attempts, result => result.StatusCode == HttpStatusCode.Created);
        using var duplicate = Assert.Single(attempts, result => result.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains("already submitted a final bid", await duplicate.Content.ReadAsStringAsync());
        Assert.EndsWith(bidPath, submitted.Headers.Location?.ToString());
        var receipt = await submitted.Content.ReadFromJsonAsync<BidReceipt>();
        Assert.NotNull(receipt);
        Assert.Equal(allowed.Id, receipt.TenderId);
        Assert.Equal(supplierId, receipt.SupplierId);
        using var ownBid = await session.SendAsync(HttpMethod.Get, bidPath);
        Assert.Equal(HttpStatusCode.OK, ownBid.StatusCode);
        Assert.Equal(receipt, await ownBid.Content.ReadFromJsonAsync<BidReceipt>());

        using var lockedUpload = await UploadPdfAsync(fileClient, financialPath, technical);
        Assert.Equal(HttpStatusCode.Conflict, lockedUpload.StatusCode);
        using var technicalDownload = await fileClient.GetAsync(technicalPath);
        Assert.Equal(HttpStatusCode.OK, technicalDownload.StatusCode);
        Assert.True(technicalDownload.Headers.CacheControl?.NoStore);
        Assert.Equal("attachment", technicalDownload.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(technical, await technicalDownload.Content.ReadAsByteArrayAsync());
        using var financialDownload = await fileClient.GetAsync(financialPath);
        Assert.Equal(HttpStatusCode.OK, financialDownload.StatusCode);
        Assert.Equal(financial, await financialDownload.Content.ReadAsByteArrayAsync());
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            var encrypted = await db.BidDocuments.Where(document => document.TenderId == allowed.Id).ToListAsync();
            Assert.Equal(2, encrypted.Count);
            Assert.All(encrypted, entry => Assert.False(entry.EncryptedContent.AsSpan().StartsWith("%PDF-"u8)));
            var events = await db.AuditLogs.Where(entry => entry.ResourceId == technicalReceipt.Id.ToString("D")).ToListAsync();
            Assert.Equal(2, events.Count(entry => entry.Action == AuditActions.Supplier.BidDocumentUploaded));
            var download = Assert.Single(events, entry => entry.Action == AuditActions.Supplier.BidDocumentDownloaded);
            Assert.Equal(eligibleEntity, download.GovernmentEntityId);
            Assert.NotNull(download.ActorUserId);
            using var metadata = JsonDocument.Parse(download.MetadataJson!);
            Assert.Equal(receipt.Id, metadata.RootElement.GetProperty("bidId").GetGuid());
            Assert.Equal("Technical", metadata.RootElement.GetProperty("envelope").GetString());
        }

        using var listed = await session.SendAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var page = await listed.Content.ReadFromJsonAsync<TenderPage<PublishedTenderListItem>>();
        Assert.Equal(allowed.Id, Assert.Single(page!.Items).Id);
        using var detail = await session.SendAsync(HttpMethod.Get, $"{path}/{allowed.Id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var published = await detail.Content.ReadFromJsonAsync<PublishedTenderResponse>();
        Assert.Equal(new[] { Arabic, English }, published!.Translations);
        foreach (var tender in hidden)
        {
            using var unavailable = await session.SendAsync(HttpMethod.Get, $"{path}/{tender.Id}");
            Assert.Equal(HttpStatusCode.NotFound, unavailable.StatusCode);
            using var ineligibleBid = await session.SendAsync(HttpMethod.Post, $"{path}/{tender.Id}/bid");
            Assert.Equal(HttpStatusCode.NotFound, ineligibleBid.StatusCode);
        }

        var tenant = new TenantContext();
        await using var runtime = CreateDb(fixture.AppConnectionString, tenant);
        var uow = new UnitOfWork(runtime, tenant);
        await uow.BeginSupplierTransactionAsync(supplierId);
        Assert.Equal(allowed.Id, await runtime.Tenders.IgnoreQueryFilters().Select(tender => tender.Id).SingleAsync());
        var translationIds = await runtime.TenderTranslations.IgnoreQueryFilters().Select(translation => translation.TenderId).ToListAsync();
        Assert.Equal(new[] { allowed.Id, allowed.Id }, translationIds);
        Assert.Equal(receipt.Id, Assert.Single(await runtime.Bids.AsNoTracking().ToListAsync()).Id);
        await uow.CommitAsync();
        await uow.BeginSupplierTransactionAsync(otherSupplierId);
        Assert.Empty(await runtime.Bids.AsNoTracking().ToListAsync());
        Assert.Empty(await runtime.BidDocuments.AsNoTracking().ToListAsync());
        await uow.CommitAsync();
        await uow.BeginSupplierTransactionAsync(supplierId);
        var sealedUpdate = await Assert.ThrowsAsync<PostgresException>(() => runtime.BidDocuments
            .Where(document => document.Id == technicalReceipt.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(document => document.UploadedAtUtc, clock.UtcNow)));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, sealedUpdate.SqlState);
        await uow.RollbackAsync();

        var laterIssuer = await CreateEntityAsync(factory);
        var atUpperBound = BuildTender(eligibleEntity, now.AddMinutes(1), published: true);
        var sameDateOtherIssuer = BuildTender(laterIssuer, now.AddMinutes(2), published: true, allowed.SubmissionDeadlineUtc);
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            db.EntitySupplierRegistrations.Add(new EntitySupplierRegistration
            {
                GovernmentEntityId = laterIssuer, SupplierId = supplierId, IsActive = true,
            });
            db.Tenders.AddRange(atUpperBound, sameDateOtherIssuer);
            db.Tenders.AddRange(Enumerable.Range(1, 25)
                .Select(_ => BuildTender(laterIssuer, now.AddMinutes(3), published: true)));
            await db.SaveChangesAsync();
        }

        var unfiltered = await ReadTenderPageAsync<PublishedTenderListItem>(session, path);
        Assert.Equal(25, unfiltered.Items.Count);
        Assert.True(unfiltered.HasNextPage);
        Assert.DoesNotContain(unfiltered.Items, item => item.Id == allowed.Id);
        var issuerOnly = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?issuingEntityId={eligibleEntity}");
        Assert.Equal(new[] { atUpperBound.Id, allowed.Id }, issuerOnly.Items.Select(item => item.Id));

        var closingFrom = Uri.EscapeDataString(allowed.SubmissionDeadlineUtc.ToOffset(TimeSpan.FromHours(3)).ToString("O"));
        var closingBefore = Uri.EscapeDataString(atUpperBound.SubmissionDeadlineUtc.ToString("O"));
        var dates = $"closingFromUtc={closingFrom}&closingBeforeUtc={closingBefore}";
        var dateOnly = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?{dates}");
        Assert.Equal(new[] { sameDateOtherIssuer.Id, allowed.Id }, dateOnly.Items.Select(item => item.Id));
        var combined = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?issuingEntityId={eligibleEntity}&{dates}");
        Assert.Equal(allowed.Id, Assert.Single(combined.Items).Id);
        Assert.False(combined.HasNextPage);
        var ineligible = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?issuingEntityId={unregisteredEntity}");
        Assert.Empty(ineligible.Items);

        using var issuersResponse = await session.SendAsync(HttpMethod.Get, $"{path}/issuers");
        Assert.Equal(HttpStatusCode.OK, issuersResponse.StatusCode);
        var issuers = await issuersResponse.Content.ReadFromJsonAsync<TenderIssuer[]>();
        Assert.NotNull(issuers);
        Assert.Equal(new[] { eligibleEntity, laterIssuer }.Order(), issuers.Select(issuer => issuer.Id).Order());

        var expired = BuildTender(eligibleEntity, now.AddDays(-1), published: true);
        var urgent = BuildTender(eligibleEntity, now.AddMinutes(-1), published: true, now.AddMinutes(30));
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            db.Tenders.AddRange(expired, urgent);
            await db.SaveChangesAsync();
        }

        var all = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?availability=All");
        Assert.DoesNotContain(all.Items, item => item.Id == expired.Id || item.Id == urgent.Id);
        var closed = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?availability=Closed");
        Assert.Equal(expired.Id, Assert.Single(closed.Items).Id);
        var open = await ReadTenderPageAsync<PublishedTenderListItem>(session, $"{path}?availability=Open&sort=ClosingSoonest");
        Assert.Equal(25, open.Items.Count);
        Assert.True(open.HasNextPage);
        Assert.Equal(urgent.Id, open.Items[0].Id);
        Assert.All(open.Items, item => Assert.True(item.SubmissionDeadlineUtc > now.AddMinutes(10)));

        using var lateBid = await session.SendAsync(HttpMethod.Post, $"{path}/{expired.Id}/bid");
        Assert.Equal(HttpStatusCode.Conflict, lateBid.StatusCode);
        Assert.Contains("deadline has passed", await lateBid.Content.ReadAsStringAsync());
        var urgentBidPath = $"{path}/{urgent.Id}/bid";
        using var urgentTechnical = await UploadPdfAsync(fileClient, $"{urgentBidPath}/documents/technical", technical);
        using var urgentFinancial = await UploadPdfAsync(fileClient, $"{urgentBidPath}/documents/financial", financial);
        Assert.Equal(HttpStatusCode.OK, urgentTechnical.StatusCode);
        Assert.Equal(HttpStatusCode.OK, urgentFinancial.StatusCode);
        clock.UtcNow = urgent.SubmissionDeadlineUtc;
        using var deadlineUpload = await UploadPdfAsync(fileClient, $"{urgentBidPath}/documents/technical", technical);
        Assert.Equal(HttpStatusCode.Conflict, deadlineUpload.StatusCode);
        using var unopenedAfterClose = await officer.SendAsync(HttpMethod.Get, $"{urgentBidPath}/documents/technical");
        Assert.Equal(HttpStatusCode.Forbidden, unopenedAfterClose.StatusCode);
        using var boundaryBid = await session.SendAsync(HttpMethod.Post, $"{path}/{urgent.Id}/bid");
        Assert.Equal(HttpStatusCode.Conflict, boundaryBid.StatusCode);
        Assert.Contains("deadline has passed", await boundaryBid.Content.ReadAsStringAsync());
        clock.UtcNow = urgent.SubmissionDeadlineUtc.AddTicks(-1);
        using var lastInstant = await session.SendAsync(HttpMethod.Post, $"{path}/{urgent.Id}/bid");
        Assert.Equal(HttpStatusCode.Created, lastInstant.StatusCode);
        using var receiptAfterClose = await session.SendAsync(HttpMethod.Get, bidPath);
        Assert.Equal(HttpStatusCode.OK, receiptAfterClose.StatusCode);

        // Even a backdated INSERT through the runtime database role must fail after closing.
        await uow.BeginSupplierTransactionAsync(supplierId);
        var submittedBy = await runtime.Bids.Where(bid => bid.Id == receipt.Id).Select(bid => bid.SubmittedByUserId).SingleAsync();
        runtime.Bids.Add(new Bid
        {
            Id = Guid.NewGuid(), GovernmentEntityId = eligibleEntity, TenderId = expired.Id,
            SupplierId = supplierId, SubmittedByUserId = submittedBy,
            SubmittedAtUtc = expired.SubmissionDeadlineUtc.AddMinutes(-1),
        });
        var rejected = await Assert.ThrowsAsync<DbUpdateException>(() => runtime.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(rejected.InnerException).SqlState);
        await uow.RollbackAsync();
    }

    [Theory]
    [InlineData("en", false, false)]
    [InlineData("en", true, false)]
    [InlineData("ar", true, false)]
    [InlineData("ar", false, true)]
    public async Task TwoEntitiesAndSuppliers_KeepReleasedEvidenceAndAwardScoped(string language, bool itemized, bool tied)
    {
        using var advisory = new AdvisoryRecorder();
        using var baseFactory = await Phase1IntegrationSupport.CreateFactoryAsync(fixture);
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BidDocuments:EncryptionKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
                ["Advisory:SigningKey"] = AdvisoryRecorder.Key,
            }));
            builder.ConfigureTestServices(services => services.AddHttpClient(BidAdvisoryController.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => advisory));
        });
        var entityId = await CreateEntityAsync(factory);
        var (publisher, publisherId) = await CreateActorAsync(factory, entityId, RoleNames.ProcurementOfficer, language);
        var outsideEntity = await CreateEntityAsync(factory);
        var (outside, outsideId) = await CreateActorAsync(factory, outsideEntity, RoleNames.ProcurementOfficer, language);
        var tenders = Tenders(entityId);
        var requirements = itemized ? new TenderRequirements("USD", 72.25m,
            [new("Desks", "طاولات", 2.5m, "Unit", "وحدة", null, null), new("Chairs", "كراسٍ", 3, "Unit", "وحدة", null, null)]) : null;
        var pdf = itemized ? "%PDF-1.7 supporting requirements"u8.ToArray() : null;
        TechnicalRequirement[] checklist =
        [
            new("Warranty of at least 36 months", 1, "Warranty minimum is 36 months."),
            new("Document the product safety standard"),
        ];
        using var created = await publisher.SendAsync(HttpMethod.Post, tenders,
            new TenderDraftRequest(DateTimeOffset.UtcNow.AddHours(2), [English, Arabic], RequireItemizedQuote: itemized,
                TechnicalWeight: requirements?.TechnicalWeight));
        var draftResponse = await ReadTenderAsync(created, HttpStatusCode.Created);
        if (itemized)
        {
            Assert.Equal(72.25m, draftResponse.TechnicalWeight);
            Assert.Null(draftResponse.Requirements);
            using var invalidWeight = await publisher.SendAsync(HttpMethod.Patch, $"{tenders}/{draftResponse.Id}",
                new TenderDraftRequest(null, null, TechnicalWeight: 100.01m));
            Assert.Equal(HttpStatusCode.BadRequest, invalidWeight.StatusCode);
            using var missingItems = await publisher.SendAsync(HttpMethod.Post, $"{tenders}/{draftResponse.Id}/publish");
            Assert.Equal(HttpStatusCode.BadRequest, missingItems.StatusCode);
            using var updated = await publisher.SendAsync(HttpMethod.Patch, $"{tenders}/{draftResponse.Id}",
                new TenderDraftRequest(null, null, requirements, RequirementsPdf: pdf,
                    ConfirmTechnicalChecklist: new(null, checklist)));
            Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        }
        var tender = draftResponse;
        using var published = await publisher.SendAsync(HttpMethod.Post, $"{tenders}/{tender.Id}/publish");
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);

        var alpha = await RegisterSupplierSessionAsync();
        var beta = await RegisterSupplierSessionAsync(alsoRegisteredAtSecondEntity: true);
        var outsideTenders = Tenders(outsideEntity);
        using var createOutside = await outside.SendAsync(HttpMethod.Post, outsideTenders, new TenderDraftRequest(
            DateTimeOffset.UtcNow.AddHours(2), [English with { Title = "Second entity tender" }, Arabic with { Title = "مناقصة الجهة الثانية" }]));
        var outsideTender = await ReadTenderAsync(createOutside, HttpStatusCode.Created);
        using var publishOutside = await outside.SendAsync(HttpMethod.Post, $"{outsideTenders}/{outsideTender.Id}/publish");
        Assert.Equal(HttpStatusCode.OK, publishOutside.StatusCode);
        Assert.Equal(tender.Id, Assert.Single((await ReadTenderPageAsync<TenderListItem>(publisher, tenders)).Items).Id);
        Assert.Equal(outsideTender.Id, Assert.Single((await ReadTenderPageAsync<TenderListItem>(outside, outsideTenders)).Items).Id);
        var alphaCatalog = $"/api/supplier/organizations/{alpha.Id}/tenders";
        var betaCatalog = $"/api/supplier/organizations/{beta.Id}/tenders";
        Assert.Equal(tender.Id, Assert.Single((await ReadTenderPageAsync<PublishedTenderListItem>(alpha.Session, alphaCatalog)).Items).Id);
        var betaCatalogItems = (await ReadTenderPageAsync<PublishedTenderListItem>(beta.Session, betaCatalog)).Items;
        Assert.Equal(new[] { tender.Id, outsideTender.Id }.Order(), betaCatalogItems.Select(item => item.Id).Order());
        using var ineligibleDetail = await alpha.Session.SendAsync(HttpMethod.Get, $"{alphaCatalog}/{outsideTender.Id}");
        using var ineligibleBid = await alpha.Session.SendAsync(HttpMethod.Post, $"{alphaCatalog}/{outsideTender.Id}/bid");
        Assert.Equal(HttpStatusCode.NotFound, ineligibleDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ineligibleBid.StatusCode);
        if (itemized)
        {
            var catalog = alpha.Path[..^4];
            using var supplierDetail = await alpha.Session.SendAsync(HttpMethod.Get, catalog);
            var available = await supplierDetail.Content.ReadFromJsonAsync<PublishedTenderResponse>();
            Assert.Equal(requirements!.Items, available!.Requirements!.Items);
            Assert.Equal(72.25m, available.TechnicalWeight);
            Assert.True(available.HasRequirementsPdf);
            using var downloadedRequirements = await alpha.Session.SendAsync(HttpMethod.Get, $"{catalog}/requirements-pdf");
            Assert.Equal(pdf, await downloadedRequirements.Content.ReadAsByteArrayAsync());
            using var frozen = await publisher.SendAsync(HttpMethod.Patch, $"{tenders}/{draftResponse.Id}",
                new TenderDraftRequest(null, null, TechnicalWeight: 40m));
            Assert.Equal(HttpStatusCode.Conflict, frozen.StatusCode);
        }
        var alphaReceipt = await SubmitAsync(alpha, "alpha");
        using var betaDraft = await beta.Session.SendAsync(HttpMethod.Get, $"{beta.Path}/documents");
        var betaWorkspace = await betaDraft.Content.ReadFromJsonAsync<BidWorkspace>();
        Assert.NotNull(betaWorkspace);
        Assert.Empty(betaWorkspace.Documents);
        Assert.Null(betaWorkspace.Receipt);
        using var denied = await beta.Session.SendAsync(HttpMethod.Get, $"{alpha.Path}/documents/financial");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var betaReceipt = await SubmitAsync(beta, "beta");
        Assert.NotEqual(alphaReceipt.Id, betaReceipt.Id);
        Assert.Equal(alpha.Id, alphaReceipt.SupplierId);
        Assert.Equal(beta.Id, betaReceipt.SupplierId);

        var draftOnly = await RegisterSupplierSessionAsync();
        using (var draftFiles = factory.CreateClient())
        {
            draftFiles.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", draftOnly.Session.AccessToken);
            using var staged = await UploadPdfAsync(draftFiles, $"{draftOnly.Path}/documents/technical", "%PDF-1.7 draft only"u8.ToArray());
            Assert.Equal(HttpStatusCode.OK, staged.StatusCode);
        }

        var (reviewer, reviewerId) = await CreateActorAsync(factory, entityId, RoleNames.AwardOfficer, language);
        var (openingOfficer, officerId) = await CreateActorAsync(factory, entityId, RoleNames.BidOpeningOfficer, language);
        var (scoringOfficer, scoringOfficerId) = await CreateActorAsync(factory, entityId, RoleNames.AwardOfficer, language);
        var scoringPath = $"{tenders}/{tender.Id}/official-scoring";
        var awardPath = $"{tenders}/{tender.Id}/award";
        var (approver, approverId) = (scoringOfficer, scoringOfficerId);
        var alphaInbox = $"/api/supplier/organizations/{alpha.Id}/award-notifications";
        var betaInbox = $"/api/supplier/organizations/{beta.Id}/award-notifications";
        using var earlyAward = await approver.SendAsync(HttpMethod.Post, awardPath, new AwardRequest(Guid.NewGuid(), "Before scoring"));
        Assert.Equal(HttpStatusCode.Conflict, earlyAward.StatusCode);
        using var unauthorizedScoring = await publisher.SendAsync(HttpMethod.Post, scoringPath);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorizedScoring.StatusCode);
        using var prematureScoring = await scoringOfficer.SendAsync(HttpMethod.Post, scoringPath);
        Assert.Equal(HttpStatusCode.Conflict, prematureScoring.StatusCode);
        var openingPath = $"{tenders}/{tender.Id}/opening/technical";
        var committeePath = $"{tenders}/{tender.Id}/committee";
        string reviewerEmail;
        string outsiderEmail;
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            reviewerEmail = (await db.Users.SingleAsync(user => user.Id == reviewerId)).Email!;
            outsiderEmail = (await db.Users.SingleAsync(user => user.Id == outsideId)).Email!;
        }

        using var outsideAssignment = await publisher.SendAsync(HttpMethod.Post, committeePath, new { email = outsiderEmail, canReviewTechnical = true });
        Assert.Equal(HttpStatusCode.NotFound, outsideAssignment.StatusCode);
        using var officerCannotAssign = await openingOfficer.SendAsync(HttpMethod.Post, committeePath, new { email = reviewerEmail, canReviewTechnical = true, canReviewFinancial = true });
        Assert.Equal(HttpStatusCode.Forbidden, officerCannotAssign.StatusCode);
        using var assignment = await publisher.SendAsync(HttpMethod.Post, committeePath, new { email = reviewerEmail, canReviewTechnical = true, canReviewFinancial = true });
        Assert.Equal(HttpStatusCode.OK, assignment.StatusCode);
        var committeeMember = await assignment.Content.ReadFromJsonAsync<TenderCommitteeMemberResponse>();
        Assert.NotNull(committeeMember);
        using var committee = await publisher.SendAsync(HttpMethod.Get, committeePath);
        Assert.Equal(committeeMember, Assert.Single((await committee.Content.ReadFromJsonAsync<TenderCommitteeMemberResponse[]>())!));

        var alphaDocument = $"{openingPath}/bids/{alphaReceipt.Id}/document";
        var alphaTechnicalReview = $"{openingPath}/bids/{alphaReceipt.Id}/evaluation";
        var betaTechnicalReview = $"{openingPath}/bids/{betaReceipt.Id}/evaluation";
        var financialPath = $"{tenders}/{tender.Id}/opening/financial";
        var alphaTechnicalAdvisory = $"{openingPath}/bids/{alphaReceipt.Id}/advisory";
        var alphaFinancialAdvisory = $"{financialPath}/bids/{alphaReceipt.Id}/advisory";
        using var sealedAdvisory = await reviewer.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        using var sealedFinancialAdvisory = await reviewer.SendAsync(HttpMethod.Post, alphaFinancialAdvisory);
        using var outsiderAdvisory = await outside.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        Assert.Equal(HttpStatusCode.Conflict, sealedAdvisory.StatusCode);
        var sealedProblem = await sealedAdvisory.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(language == "ar" ? "المغلف الفني مختوم حتى فتحه رسمياً." : "The technical envelope stays sealed until it is formally opened.",
            sealedProblem.GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.Conflict, sealedFinancialAdvisory.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderAdvisory.StatusCode);
        Assert.Equal(0, advisory.BidRequests);
        using var prematureEvaluation = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = 85 });
        Assert.Equal(HttpStatusCode.Conflict, prematureEvaluation.StatusCode);
        using var sealedDownload = await reviewer.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.Conflict, sealedDownload.StatusCode);
        using var earlyOpen = await openingOfficer.SendAsync(HttpMethod.Post, openingPath);
        Assert.Equal(HttpStatusCode.Conflict, earlyOpen.StatusCode);
        using var crossTenant = await outside.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.Forbidden, crossTenant.StatusCode);

        // Advance the local fixture's closing instant without waiting on the wall clock.
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "Tenders" SET "SubmissionDeadlineUtc" = statement_timestamp() WHERE "Id" = {tender.Id}
                """);
        }
        using var stillSealed = await reviewer.SendAsync(HttpMethod.Get, $"{openingPath}/bids");
        Assert.Equal(HttpStatusCode.Conflict, stillSealed.StatusCode);
        using var reviewerCannotOpen = await reviewer.SendAsync(HttpMethod.Post, openingPath);
        Assert.Equal(HttpStatusCode.Forbidden, reviewerCannotOpen.StatusCode);

        var attempts = await Task.WhenAll(openingOfficer.SendAsync(HttpMethod.Post, openingPath),
            openingOfficer.SendAsync(HttpMethod.Post, openingPath));
        using var opened = attempts[0];
        using var repeated = attempts[1];
        Assert.All(attempts, attempt => Assert.Equal(HttpStatusCode.OK, attempt.StatusCode));
        var release = await opened.Content.ReadFromJsonAsync<TechnicalOpeningResponse>();
        Assert.NotNull(release?.OpenedAtUtc);
        Assert.Equal(release, await repeated.Content.ReadFromJsonAsync<TechnicalOpeningResponse>());
        using var officerCannotReview = await openingOfficer.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.Forbidden, officerCannotReview.StatusCode);
        using var listed = await reviewer.SendAsync(HttpMethod.Get, $"{openingPath}/bids");
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var technicalBids = await listed.Content.ReadFromJsonAsync<TenderPage<TechnicalBidResponse>>();
        Assert.NotNull(technicalBids);
        Assert.Equal(2, technicalBids.Items.Count);
        Assert.All(technicalBids.Items, item => Assert.True(item.HasTechnicalDocument));
        using var downloaded = await reviewer.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.True(downloaded.Headers.CacheControl?.NoStore);
        Assert.Equal("%PDF-1.7 alpha technical", await downloaded.Content.ReadAsStringAsync());
        using var technicalNotes = await reviewer.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        using var stillSealedFinancialNotes = await reviewer.SendAsync(HttpMethod.Post, alphaFinancialAdvisory);
        using var officerNotes = await openingOfficer.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        Assert.Equal(HttpStatusCode.OK, technicalNotes.StatusCode);
        Assert.True(technicalNotes.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.Conflict, stillSealedFinancialNotes.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, officerNotes.StatusCode);
        if (itemized)
        {
            Assert.Empty(advisory.Requests);
            var sent = Assert.Single(advisory.ComparisonRequests);
            Assert.Equal(language, sent.Language);
            Assert.Equal(checklist.Select(entry => entry.Requirement), sent.Requirements);
            Assert.Equal("%PDF-1.7 alpha technical", Encoding.UTF8.GetString(sent.Document));
            var advice = await technicalNotes.Content.ReadFromJsonAsync<BidAdvisoryController.AdvisoryResult>();
            Assert.NotNull(advice?.Comparison);
            Assert.Equal(checklist, advice.Comparison.Findings.Select(row => row.Requirement));
            Assert.Equal("possible_mismatch", advice.Comparison.Findings[0].Finding.Status);
            Assert.Equal(2, advice.Comparison.Findings[0].Finding.Page);
            Assert.Equal("Warranty: 24 months.", advice.Comparison.Findings[0].Finding.Quote);
            Assert.Contains("36 months", advice.Comparison.Findings[0].Finding.Reason);
            Assert.Null(advice.Comparison.Findings[1].Finding.Quote);
            Assert.True(advice.Comparison.Partial);
        }
        else
        {
            var sent = Assert.Single(advisory.Requests);
            Assert.Equal("technical", sent.Envelope);
            Assert.Equal(language, sent.Language);
            Assert.Equal("%PDF-1.7 alpha technical", Encoding.UTF8.GetString(sent.Document));
            Assert.Contains(language == "ar" ? Arabic.Description : English.Description, sent.Requirements);
            Assert.Empty(advisory.ComparisonRequests);
        }
        using var noFinancialAccess = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids");
        Assert.Equal(HttpStatusCode.Conflict, noFinancialAccess.StatusCode);

        var tenant = new TenantContext();
        await using (var runtime = CreateDb(fixture.AppConnectionString, tenant))
        {
            var uow = new UnitOfWork(runtime, tenant);
            await uow.BeginEntityTransactionAsync(entityId);
            await runtime.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.current_bid_reviewer', {reviewerId.ToString("D")}, true)");
            var files = await runtime.BidDocuments.Where(file => file.TenderId == tender.Id)
                .Select(file => new { file.Envelope, file.SupplierId }).ToListAsync();
            Assert.Equal(2, files.Count);
            Assert.All(files, file => Assert.Equal(BidEnvelope.Technical, file.Envelope));
            Assert.Empty(await runtime.BidPriceQuotes.Where(quote => quote.TenderId == tender.Id).ToListAsync());
            Assert.DoesNotContain(files, file => file.SupplierId == draftOnly.Id);
            await uow.CommitAsync();
        }

        using var officerCannotEvaluate = await openingOfficer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = 85 });
        Assert.Equal(HttpStatusCode.Forbidden, officerCannotEvaluate.StatusCode);
        using var invalidQuality = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = 101 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuality.StatusCode);
        using var invalidPrecision = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = 70.001m });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPrecision.StatusCode);
        var alphaScore = !itemized && !tied ? 70m : 85.25m;
        using var pass = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = alphaScore, notes = "Compliant" });
        Assert.Equal(HttpStatusCode.OK, pass.StatusCode);
        var savedPass = (await pass.Content.ReadFromJsonAsync<TechnicalEvaluationResponse>())!;
        Assert.True(savedPass.Passed);
        Assert.Equal(alphaScore, savedPass.QualityScore);
        using var partialOpen = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, new { currency = "USD" });
        Assert.Equal(HttpStatusCode.Conflict, partialOpen.StatusCode);
        if (tied)
        {
            using var secondPass = await reviewer.SendAsync(HttpMethod.Put, betaTechnicalReview, new { qualityScore = alphaScore });
            Assert.Equal(HttpStatusCode.OK, secondPass.StatusCode);
            using var released = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, new { currency = "USD" });
            Assert.Equal(HttpStatusCode.OK, released.StatusCode);
            foreach (var id in new[] { alphaReceipt.Id, betaReceipt.Id })
            {
                using var recorded = await reviewer.SendAsync(HttpMethod.Put, $"{financialPath}/bids/{id}/evaluation", new { price = 100m });
                Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
            }
            using var rankedTie = await scoringOfficer.SendAsync(HttpMethod.Post, scoringPath);
            Assert.Equal(HttpStatusCode.OK, rankedTie.StatusCode);
            var tiedRun = (await rankedTie.Content.ReadFromJsonAsync<OfficialScores>())!;
            Assert.Equal(new[] { 1, 1 }, tiedRun.Ranking.Select(row => row.Rank));
            using var held = await approver.SendAsync(HttpMethod.Post, awardPath, new AwardRequest(tiedRun.Id, "Tied"));
            Assert.Equal(HttpStatusCode.Conflict, held.StatusCode);
            using var tieWorkspace = await approver.SendAsync(HttpMethod.Get, awardPath);
            var tiedAward = (await tieWorkspace.Content.ReadFromJsonAsync<AwardWorkspace>())!;
            Assert.Null(tiedAward.Candidate);
            Assert.Null(tiedAward.Decision);
            Assert.Empty((await ReadTenderPageAsync<AwardNotification>(alpha.Session, alphaInbox)).Items);
            return;
        }
        using var fail = await reviewer.SendAsync(HttpMethod.Put, betaTechnicalReview, new { passed = true, qualityScore = 69.99m, notes = "Below the passing mark" });
        Assert.Equal(HttpStatusCode.OK, fail.StatusCode);
        var savedFail = (await fail.Content.ReadFromJsonAsync<TechnicalEvaluationResponse>())!;
        Assert.False(savedFail.Passed);
        Assert.Equal(69.99m, savedFail.QualityScore);
        if (!itemized)
        {
            using var bothFailed = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = 0 });
            Assert.Equal(HttpStatusCode.OK, bothFailed.StatusCode);
            using var financialStillSealed = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, new { currency = "USD" });
            Assert.Equal(HttpStatusCode.Conflict, financialStillSealed.StatusCode);
            using var restoredPass = await reviewer.SendAsync(HttpMethod.Put, alphaTechnicalReview, new { qualityScore = alphaScore });
            Assert.Equal(HttpStatusCode.OK, restoredPass.StatusCode);
        }
        using var forbiddenFinancialRelease = await reviewer.SendAsync(HttpMethod.Post, financialPath, new { currency = "USD" });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenFinancialRelease.StatusCode);
        if (itemized)
        {
            using var wrongCurrency = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, new { currency = "EUR" });
            Assert.Equal(HttpStatusCode.BadRequest, wrongCurrency.StatusCode);
        }
        using var financialRelease = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, itemized ? new { } : new { currency = "USD" });
        Assert.Equal(HttpStatusCode.OK, financialRelease.StatusCode);
        var financialStatus = await financialRelease.Content.ReadFromJsonAsync<EvaluationWorkspaceResponse>();
        Assert.NotNull(financialStatus?.FinancialOpenedAtUtc);
        Assert.Equal("USD", financialStatus.Currency);
        using var technicalOnly = await publisher.SendAsync(HttpMethod.Post, committeePath,
            new { email = reviewerEmail, canReviewTechnical = true });
        Assert.Equal(HttpStatusCode.OK, technicalOnly.StatusCode);
        using var financialDenied = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids/{alphaReceipt.Id}/document");
        Assert.Equal(HttpStatusCode.Forbidden, financialDenied.StatusCode);
        using var financialOnly = await publisher.SendAsync(HttpMethod.Post, committeePath,
            new { email = reviewerEmail, canReviewFinancial = true });
        Assert.Equal(HttpStatusCode.OK, financialOnly.StatusCode);
        using var technicalDenied = await reviewer.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.Forbidden, technicalDenied.StatusCode);
        using var restoreRoles = await publisher.SendAsync(HttpMethod.Post, committeePath,
            new { email = reviewerEmail, canReviewTechnical = true, canReviewFinancial = true });
        Assert.Equal(HttpStatusCode.OK, restoreRoles.StatusCode);

        using var changePassedAfterRelease = await reviewer.SendAsync(HttpMethod.Put, betaTechnicalReview,
            new { qualityScore = 90 });
        Assert.Equal(HttpStatusCode.Conflict, changePassedAfterRelease.StatusCode);
        using var reopenFinancial = await openingOfficer.SendAsync(HttpMethod.Post, financialPath, new { currency = "EUR" });
        Assert.Equal(financialStatus, await reopenFinancial.Content.ReadFromJsonAsync<EvaluationWorkspaceResponse>());

        using var financialList = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids");
        Assert.Equal(HttpStatusCode.OK, financialList.StatusCode);
        var financialBids = await financialList.Content.ReadFromJsonAsync<TenderPage<FinancialBidResponse>>();
        Assert.NotNull(financialBids);
        var passingBid = Assert.Single(financialBids.Items);
        Assert.Equal(alphaReceipt.Id, passingBid.Id);
        Assert.Equal(itemized ? 28.75m : null, passingBid.Quote?.Total);
        using var incompleteScoring = await scoringOfficer.SendAsync(HttpMethod.Post, scoringPath);
        Assert.Equal(HttpStatusCode.Conflict, incompleteScoring.StatusCode);
        using var betaSealed = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids/{betaReceipt.Id}/document");
        Assert.Equal(HttpStatusCode.NotFound, betaSealed.StatusCode);
        using var failedBidFinancialReview = await reviewer.SendAsync(HttpMethod.Put,
            $"{financialPath}/bids/{betaReceipt.Id}/evaluation", new { price = 100m });
        Assert.Equal(HttpStatusCode.NotFound, failedBidFinancialReview.StatusCode);
        using var alphaFinancial = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids/{alphaReceipt.Id}/document");
        Assert.Equal(HttpStatusCode.OK, alphaFinancial.StatusCode);
        Assert.Equal("%PDF-1.7 alpha financial", await alphaFinancial.Content.ReadAsStringAsync());
        using var failedBidNotes = await reviewer.SendAsync(HttpMethod.Post, $"{financialPath}/bids/{betaReceipt.Id}/advisory");
        Assert.Equal(HttpStatusCode.NotFound, failedBidNotes.StatusCode);
        Assert.Equal(1, advisory.BidRequests);
        advisory.NextResponse = HttpStatusCode.ServiceUnavailable;
        using var unavailableNotes = await reviewer.SendAsync(HttpMethod.Post, alphaFinancialAdvisory);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailableNotes.StatusCode);
        using var financialNotes = await reviewer.SendAsync(HttpMethod.Post, alphaFinancialAdvisory);
        Assert.Equal(HttpStatusCode.OK, financialNotes.StatusCode);
        Assert.Equal(3, advisory.BidRequests);
        Assert.All(advisory.Requests.Skip(itemized ? 0 : 1), request =>
        {
            Assert.Equal("financial", request.Envelope);
            Assert.Equal("%PDF-1.7 alpha financial", Encoding.UTF8.GetString(request.Document));
        });
        using var invalidPrice = await reviewer.SendAsync(HttpMethod.Put, $"{financialPath}/bids/{alphaReceipt.Id}/evaluation", new { price = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPrice.StatusCode);
        using var priced = await reviewer.SendAsync(HttpMethod.Put, $"{financialPath}/bids/{alphaReceipt.Id}/evaluation",
            new { price = itemized ? (decimal?)null : 1250.25m, notes = "Quoted total" });
        Assert.Equal(HttpStatusCode.OK, priced.StatusCode);
        using var persisted = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids");
        var pricedBids = await persisted.Content.ReadFromJsonAsync<TenderPage<FinancialBidResponse>>();
        var total = itemized ? 28.75m : 1250.25m;
        Assert.Equal(total, Assert.Single(pricedBids!.Items).Evaluation!.Price);
        var concurrent = await Task.WhenAll(scoringOfficer.SendAsync(HttpMethod.Post, scoringPath),
            scoringOfficer.SendAsync(HttpMethod.Post, scoringPath));
        using var ranked = concurrent[0];
        using var repeatedScoring = concurrent[1];
        Assert.All(concurrent, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var score = await ranked.Content.ReadFromJsonAsync<OfficialScores>();
        Assert.Equal(score!.Id, (await repeatedScoring.Content.ReadFromJsonAsync<OfficialScores>())!.Id);
        Assert.Equal(itemized ? 72.25m : 60m, score.TechnicalWeight);
        Assert.Equal(itemized ? 27.75m : 40m, score.PriceWeight);
        Assert.Equal(betaReceipt.Id, Assert.Single(score.ExcludedBids));
        var winner = Assert.Single(score.Ranking);
        Assert.Equal(alphaReceipt.Id, winner.BidId);
        Assert.Equal(total, winner.Price);
        Assert.Equal(100m, winner.PriceScore);
        Assert.Equal(itemized ? 89.3431m : 82m, winner.TotalScore);
        using var lookup = await scoringOfficer.SendAsync(HttpMethod.Get, scoringPath);
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        using var afterScoring = await reviewer.SendAsync(HttpMethod.Put, $"{financialPath}/bids/{alphaReceipt.Id}/evaluation",
            new { price = total, notes = "Locked" });
        Assert.Equal(HttpStatusCode.Conflict, afterScoring.StatusCode);

        using var workspace = await approver.SendAsync(HttpMethod.Get, awardPath);
        Assert.Equal(HttpStatusCode.OK, workspace.StatusCode);
        var awardWorkspace = (await workspace.Content.ReadFromJsonAsync<AwardWorkspace>())!;
        Assert.Equal(score.Id, awardWorkspace.Run!.Id);
        Assert.Equal(alphaReceipt.Id, awardWorkspace.Candidate!.BidId);
        Assert.Null(awardWorkspace.Decision);
        var decision = new AwardRequest(score.Id, "Highest-ranked eligible bid");
        using var unauthorized = await publisher.SendAsync(HttpMethod.Post, awardPath, decision);
        Assert.Equal(HttpStatusCode.Forbidden, unauthorized.StatusCode);
        using var removeReviewerBeforeAward = await publisher.SendAsync(HttpMethod.Delete, $"{committeePath}/{committeeMember.MembershipId}");
        Assert.Equal(HttpStatusCode.NoContent, removeReviewerBeforeAward.StatusCode);
        using var reviewerAward = await reviewer.SendAsync(HttpMethod.Post, awardPath, decision);
        Assert.Equal(HttpStatusCode.Forbidden, reviewerAward.StatusCode);
        using var reviewerAwardWorkspace = await reviewer.SendAsync(HttpMethod.Get, awardPath);
        Assert.True((await reviewerAwardWorkspace.Content.ReadFromJsonAsync<AwardWorkspace>())!.ReviewerConflict);
        using var reassignReviewer = await publisher.SendAsync(HttpMethod.Post, committeePath,
            new { email = reviewerEmail, canReviewTechnical = true, canReviewFinancial = true });
        Assert.Equal(HttpStatusCode.OK, reassignReviewer.StatusCode);
        using var supplierCannotAward = await alpha.Session.SendAsync(HttpMethod.Get, awardPath);
        Assert.Equal(HttpStatusCode.Forbidden, supplierCannotAward.StatusCode);
        using var stale = await approver.SendAsync(HttpMethod.Post, awardPath, decision with { ScoringRunId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Empty((await ReadTenderPageAsync<AwardNotification>(alpha.Session, alphaInbox)).Items);

        var awardAttempts = await Task.WhenAll(approver.SendAsync(HttpMethod.Post, awardPath, decision),
            approver.SendAsync(HttpMethod.Post, awardPath, decision));
        foreach (var response in awardAttempts)
        {
            using (response)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var award = (await response.Content.ReadFromJsonAsync<AwardDecision>())!;
                Assert.Equal(alphaReceipt.Id, award.Winner.BidId);
                Assert.Equal(score.Id, award.ScoringRunId);
                Assert.Equal(decision.Reason, award.Reason);
            }
        }
        using var differentReason = await approver.SendAsync(HttpMethod.Post, awardPath, decision with { Reason = "Different reason" });
        Assert.Equal(HttpStatusCode.Conflict, differentReason.StatusCode);
        var notification = Assert.Single((await ReadTenderPageAsync<AwardNotification>(alpha.Session, alphaInbox)).Items);
        Assert.Equal(tender.Id, notification.TenderId);
        Assert.Equal(Arabic.Title, notification.TenderTitleAr);
        Assert.Empty((await ReadTenderPageAsync<AwardNotification>(beta.Session, betaInbox)).Items);
        using var crossInbox = await beta.Session.SendAsync(HttpMethod.Get, alphaInbox);
        Assert.Equal(HttpStatusCode.Forbidden, crossInbox.StatusCode);
        using var postAwardNotes = await reviewer.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        Assert.Equal(HttpStatusCode.OK, postAwardNotes.StatusCode);
        using var finalWorkspace = await approver.SendAsync(HttpMethod.Get, awardPath);
        var finalAward = (await finalWorkspace.Content.ReadFromJsonAsync<AwardWorkspace>())!;
        Assert.Equal(score.Id, finalAward.Run!.Id);
        Assert.Equal(winner, Assert.Single(finalAward.Run.Ranking));
        Assert.Equal(score.Id, finalAward.Decision!.ScoringRunId);
        Assert.Equal(decision.Reason, finalAward.Decision.Reason);
        await using (var runtime = CreateDb(fixture.AppConnectionString, tenant))
        {
            var uow = new UnitOfWork(runtime, tenant);
            await uow.BeginEntityTransactionAsync(entityId);
            await runtime.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT set_config('app.current_bid_reviewer', {reviewerId.ToString("D")}, true)");
            var financialFiles = await runtime.BidDocuments.Where(file => file.TenderId == tender.Id && file.Envelope == BidEnvelope.Financial)
                .Select(file => file.SupplierId).ToListAsync();
            Assert.Equal(alpha.Id, Assert.Single(financialFiles));
            var visibleQuotes = await runtime.BidPriceQuotes.Where(quote => quote.TenderId == tender.Id)
                .Select(quote => quote.BidId).ToListAsync();
            if (itemized) Assert.Equal(alphaReceipt.Id, Assert.Single(visibleQuotes));
            else Assert.Empty(visibleQuotes);
            await uow.CommitAsync();
        }

        using var removed = await publisher.SendAsync(HttpMethod.Delete, $"{committeePath}/{committeeMember.MembershipId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        using var afterRemoval = await reviewer.SendAsync(HttpMethod.Get, alphaDocument);
        Assert.Equal(HttpStatusCode.Forbidden, afterRemoval.StatusCode);
        using var financialAfterRemoval = await reviewer.SendAsync(HttpMethod.Get, $"{financialPath}/bids/{alphaReceipt.Id}/document");
        Assert.Equal(HttpStatusCode.Forbidden, financialAfterRemoval.StatusCode);
        using var advisoryAfterRemoval = await reviewer.SendAsync(HttpMethod.Post, alphaTechnicalAdvisory);
        Assert.Equal(HttpStatusCode.Forbidden, advisoryAfterRemoval.StatusCode);
        Assert.Equal(4, advisory.BidRequests);
        await using (var db = CreateDb(fixture.BootstrapConnectionString))
        {
            var publication = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == tender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.TenderPublished);
            Assert.Equal(publisherId, publication.ActorUserId);
            Assert.Equal(entityId, publication.GovernmentEntityId);
            var outsidePublication = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == outsideTender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.TenderPublished);
            Assert.Equal(outsideId, outsidePublication.ActorUserId);
            Assert.Equal(outsideEntity, outsidePublication.GovernmentEntityId);
            var scoringAudit = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == tender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.OfficialScoringCompleted);
            Assert.Equal(scoringOfficerId, scoringAudit.ActorUserId);
            var awardedAudit = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == tender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.TenderAwarded);
            Assert.Equal(approverId, awardedAudit.ActorUserId);
            var openedAudit = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == tender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.TechnicalOpeningReleased);
            Assert.Equal(officerId, openedAudit.ActorUserId);
            var technicalAudit = await db.AuditLogs.Where(entry => entry.Action == AuditActions.Entity.TechnicalDocumentDownloaded
                && entry.ActorUserId == reviewerId).ToListAsync();
            Assert.Equal(3, technicalAudit.Count);
            Assert.Equal(2, technicalAudit.Count(entry => entry.MetadataJson!.Contains("\"advisory\"")));
            foreach (var entry in technicalAudit)
            {
                Assert.Equal(entityId, entry.GovernmentEntityId);
                using var metadata = JsonDocument.Parse(entry.MetadataJson!);
                Assert.Equal(alphaReceipt.Id, metadata.RootElement.GetProperty("bidId").GetGuid());
            }
            var financialOpening = await db.AuditLogs.SingleAsync(entry => entry.ResourceId == tender.Id.ToString("D")
                && entry.Action == AuditActions.Entity.FinancialOpeningReleased);
            Assert.Equal(officerId, financialOpening.ActorUserId);
            Assert.Equal(entityId, financialOpening.GovernmentEntityId);
            var financialAudit = await db.AuditLogs.Where(entry => entry.Action == AuditActions.Entity.FinancialDocumentDownloaded
                && entry.ActorUserId == reviewerId).ToListAsync();
            Assert.Equal(3, financialAudit.Count);
            Assert.Equal(2, financialAudit.Count(entry => entry.MetadataJson!.Contains("\"advisory\"")));
        }

        async Task<(Guid Id, ApiSession Session, string Path)> RegisterSupplierSessionAsync(bool alsoRegisteredAtSecondEntity = false)
        {
            var id = Guid.NewGuid();
            var email = await CreateUserAsync(factory);
            await using var db = CreateDb(fixture.BootstrapConnectionString);
            var userId = await db.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync();
            var memberId = Guid.NewGuid();
            db.Suppliers.Add(new Supplier
            {
                Id = id, Code = $"SUP-{id:N}", LegalName = $"Supplier {id:N}", CreatedAtUtc = DateTimeOffset.UtcNow,
            });
            db.SupplierMemberships.Add(new SupplierMembership
            {
                Id = memberId, SupplierId = id, UserId = userId, Status = MembershipStatus.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow,
            });
            db.SupplierMembershipRoles.Add(new SupplierMembershipRole
            {
                Id = Guid.NewGuid(), SupplierMembershipId = memberId,
                RoleDefinitionId = RbacCatalog.GetRole(RoleNames.SupplierRepresentative).Id,
            });
            db.EntitySupplierRegistrations.Add(new EntitySupplierRegistration
            {
                GovernmentEntityId = entityId, SupplierId = id, IsActive = true,
            });
            if (alsoRegisteredAtSecondEntity)
                db.EntitySupplierRegistrations.Add(new EntitySupplierRegistration
                {
                    GovernmentEntityId = outsideEntity, SupplierId = id, IsActive = true,
                });
            await db.SaveChangesAsync();
            var session = new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }), language);
            await session.LoginAsync(email);
            using var active = await session.SendAsync(HttpMethod.Post, "/api/auth/context/supplier", new { supplierId = id });
            Assert.Equal(HttpStatusCode.OK, active.StatusCode);
            await session.ReadTokenAsync(active);
            return (id, session, $"/api/supplier/organizations/{id}/tenders/{tender.Id}/bid");
        }

        async Task<BidReceipt> SubmitAsync((Guid Id, ApiSession Session, string Path) supplier, string marker)
        {
            using var files = factory.CreateClient();
            files.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", supplier.Session.AccessToken);
            files.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
            var documents = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var envelope in new[] { "technical", "financial" })
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes($"%PDF-1.7 {marker} {envelope}");
                documents.Add(envelope, bytes);
                using var uploaded = await UploadPdfAsync(files, $"{supplier.Path}/documents/{envelope}", bytes);
                Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
            }

            if (itemized)
            {
                using var partial = await supplier.Session.SendAsync(HttpMethod.Post, supplier.Path, new SubmitBidRequest([10m]));
                Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
            }
            using var final = await supplier.Session.SendAsync(HttpMethod.Post, supplier.Path,
                itemized ? new SubmitBidRequest(marker == "alpha" ? [10m, 1.25m] : [5m, 1m]) : null);
            Assert.Equal(HttpStatusCode.Created, final.StatusCode);
            var receipt = await final.Content.ReadFromJsonAsync<BidReceipt>();
            Assert.NotNull(receipt);
            using var workspaceResponse = await files.GetAsync($"{supplier.Path}/documents");
            var workspace = await workspaceResponse.Content.ReadFromJsonAsync<BidWorkspace>();
            Assert.NotNull(workspace);
            Assert.Equal(receipt with { Quote = null }, workspace.Receipt! with { Quote = null });
            Assert.Equal(receipt.Quote?.Total, workspace.Receipt!.Quote?.Total);
            Assert.Equal(2, workspace.Documents.Count);
            foreach (var (envelope, bytes) in documents)
            {
                using var file = await files.GetAsync($"{supplier.Path}/documents/{envelope}");
                Assert.Equal(HttpStatusCode.OK, file.StatusCode);
                Assert.Equal(bytes, await file.Content.ReadAsByteArrayAsync());
            }

            return receipt;
        }
    }

    private static async Task<HttpResponseMessage> UploadPdfAsync(HttpClient client, string path, byte[] bytes,
        string contentType = "application/pdf")
    {
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return await client.PutAsync(path, content);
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

    private static Tender BuildTender(Guid entityId, DateTimeOffset now, bool published, DateTimeOffset? deadline = null)
    {
        var tender = new Tender(entityId, now, deadline ?? now.AddHours(2));
        tender.SetTranslation(English.Language, English.Title, English.Description);
        tender.SetTranslation(Arabic.Language, Arabic.Title, Arabic.Description);
        if (published) tender.Publish(now);
        return tender;
    }

    private static ApplicationDbContext CreateDb(string connection, TenantContext? tenant = null) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options, tenant);

    private static async Task<Guid> CreateEntityAsync(WebApplicationFactory<Program> factory, GovernmentEntityStatus status = GovernmentEntityStatus.Active)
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
            Status = status,
            CreatedAtUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static async Task<string> CreateUserAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"supplier-{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, "Password1")).Succeeded);
        return email;
    }

    private static async Task<(ApiSession Session, Guid UserId)> CreateActorAsync(
        WebApplicationFactory<Program> factory, Guid entityId, string roleName, string language = "en")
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

        var session = new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }), language);
        await session.LoginAsync(email);
        using var active = await session.SendAsync(HttpMethod.Post, "/api/auth/context/entity", new { governmentEntityId = entityId });
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        await session.ReadTokenAsync(active);
        return (session, user.Id);
    }

    private static string Tenders(Guid entityId) => $"/api/entities/{entityId}/tenders";

    private static async Task<TenderPage<T>> ReadTenderPageAsync<T>(ApiSession session, string path)
    {
        using var response = await session.SendAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<TenderPage<T>>();
        Assert.NotNull(page);
        return page;
    }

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
