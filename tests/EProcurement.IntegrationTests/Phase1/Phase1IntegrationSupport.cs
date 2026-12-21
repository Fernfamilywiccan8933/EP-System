using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EProcurement.Api.Auth;
using EProcurement.Application.Rbac;
using EProcurement.Domain.Membership;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using EProcurement.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EProcurement.IntegrationTests.Phase1;

internal static class Phase1IntegrationSupport
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static async Task<Guid> CreateUserAsync(PostgreSqlRoleTestsFixture fixture, string email)
    {
        var factory = await CreateFactoryAsync(fixture);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
        };
        var result = await users.CreateAsync(user, "Password1");
        Xunit.Assert.True(result.Succeeded, string.Join(",", result.Errors.Select(error => error.Code)));
        return user.Id;
    }

    internal static async Task AssignPlatformAdminAsync(PostgreSqlRoleTestsFixture fixture, Guid userId)
    {
        var factory = await CreateFactoryAsync(fixture);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role = await db.RoleDefinitions.SingleAsync(item => item.Name == RoleNames.PlatformAdministrator);
        db.PlatformUserRoles.Add(new PlatformUserRole
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleDefinitionId = role.Id,
        });
        await db.SaveChangesAsync();
    }

    internal static async Task<ApiSession> CreateSessionAsync(PostgreSqlRoleTestsFixture fixture)
    {
        var factory = await CreateFactoryAsync(fixture);
        return new ApiSession(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
    }

    internal static async Task<WebApplicationFactory<Program>> CreateFactoryAsync(PostgreSqlRoleTestsFixture fixture)
    {
        await fixture.EnsureMigratedAsync();
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:App", fixture.AppConnectionString);
            builder.UseSetting("ConnectionStrings:Migrate", "Host=127.0.0.1;Port=1;Database=invalid;Username=invalid;Password=invalid;");
            builder.UseSetting("Auth:SigningKey", "integration-test-signing-key-32b!");
            builder.UseSetting("Auth:Issuer", "eprocurement-test");
            builder.UseSetting("Auth:Audience", "eprocurement-test");
            builder.UseSetting("Auth:LoginPermitLimit", "100");
            builder.UseSetting("Auth:LoginWindowSeconds", "120");
        });
    }
}

internal sealed class ApiSession(HttpClient client, string? language = null)
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    public async Task LoginAsync(string email)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new { email, password = "Password1" }, bearer: false);
        Xunit.Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await ReadTokenAsync(response);
    }

    public async Task ReadTokenAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<TokenBody>(Phase1IntegrationSupport.JsonOptions);
        if (body?.AccessToken is not null)
        {
            AccessToken = body.AccessToken;
        }

        if (body?.CsrfToken is not null)
        {
            Csrf = body.CsrfToken;
        }
    }

    public string? AccessToken { get; private set; }

    public string? Csrf { get; private set; }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, bool bearer = true, bool csrf = false)
    {
        using var request = new HttpRequestMessage(method, url);
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (bearer && AccessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
        }

        if (csrf && Csrf is not null)
        {
            request.Headers.TryAddWithoutValidation(AuthCookies.CsrfHeader, Csrf);
        }

        if (_cookies.Count > 0)
        {
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
        }

        var response = await client.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            foreach (var value in values)
            {
                var pair = value.Split(';', 2)[0];
                var separator = pair.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                var name = pair[..separator].Trim();
                var cookieValue = pair[(separator + 1)..].Trim();
                if (cookieValue.Length == 0)
                {
                    _cookies.Remove(name);
                }
                else
                {
                    _cookies[name] = cookieValue;
                }
            }
        }

        return response;
    }

    private sealed record TokenBody(string AccessToken, DateTimeOffset ExpiresAtUtc, string CsrfToken);
}
