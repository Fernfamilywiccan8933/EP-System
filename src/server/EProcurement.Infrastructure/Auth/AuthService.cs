using System.Security.Cryptography;
using System.Text;
using System.Data;
using EProcurement.Application.Auditing;
using EProcurement.Application.Auth;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenancy;
using EProcurement.Infrastructure.Configuration;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Identity;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace EProcurement.Infrastructure.Auth;

public sealed class AuthService(
    UserManager<ApplicationUser> users,
    ApplicationDbContext db,
    IAuditService audit,
    IRequestContext request,
    IAccessTokenFactory tokens,
    IPermissionEvaluator permissions,
    IValidator<LoginRequest> loginValidator,
    IOptions<AuthOptions> options,
    ITenantContext tenantContext,
    IEntityAccessGuard accessGuard) : IAuthService
{
    private static readonly PasswordHasher<ApplicationUser> TimingHasher = new();
    private static readonly string DummyHash = TimingHasher.HashPassword(new ApplicationUser(), "timing-placeholder");

    public async Task<AccessTokenResult> LoginAsync(LoginRequest requestModel, CancellationToken cancellationToken = default)
    {
        await EnsureValidAsync(loginValidator, requestModel, cancellationToken).ConfigureAwait(false);
        var email = requestModel.Email.Trim();
        var user = await users.FindByEmailAsync(email).ConfigureAwait(false);
        if (user is null)
        {
            TimingHasher.VerifyHashedPassword(new ApplicationUser(), DummyHash, requestModel.Password);
            await AuditAuthAsync(AuditActions.Auth.LoginFailure, null, IdentifierMetadata(email), cancellationToken).ConfigureAwait(false);
            throw InvalidCredentials();
        }

        if (await users.IsLockedOutAsync(user).ConfigureAwait(false) || user.IsDisabled)
        {
            await AuditAuthAsync(AuditActions.Auth.LoginFailure, user.Id, ReasonMetadata(user.IsDisabled ? "disabled" : "locked"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        if (!await users.CheckPasswordAsync(user, requestModel.Password).ConfigureAwait(false))
        {
            await users.AccessFailedAsync(user).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.LoginFailure, user.Id, ReasonMetadata("invalid_credentials"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        await users.ResetAccessFailedCountAsync(user).ConfigureAwait(false);
        AccessTokenResult issued;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            var (entityId, supplierId) = await ResolveOrganizationAsync(user.Id, cancellationToken).ConfigureAwait(false);
            issued = await IssueSessionAsync(user, entityId, supplierId, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        await AuditAuthAsync(AuditActions.Auth.LoginSuccess, user.Id, null, cancellationToken).ConfigureAwait(false);
        return issued;
    }

    public async Task<AccessTokenResult> RefreshAsync(string refreshToken, string csrfToken, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var hash = SecretHasher.Sha256(refreshToken);
        var csrfHash = SecretHasher.Sha256(csrfToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var existing = await db.RefreshTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.RefreshFailure, null, ReasonMetadata("invalid_credentials"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        if (!FixedEquals(existing.CsrfTokenHash, csrfHash))
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw new AppException(403, ErrorCodes.Csrf, "Request verification failed.");
        }

        if (existing.RevokedAtUtc is not null)
        {
            await RevokeFamilyAsync(existing.FamilyId, now, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.TokenReuseDetected, existing.UserId, ReasonMetadata("reuse"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        if (existing.ExpiresAtUtc <= now)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.RefreshFailure, existing.UserId, ReasonMetadata("expired"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        var user = await users.FindByIdAsync(existing.UserId.ToString()).ConfigureAwait(false);
        if (user is null || user.IsDisabled || await users.IsLockedOutAsync(user).ConfigureAwait(false))
        {
            await RevokeFamilyAsync(existing.FamilyId, now, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.RefreshFailure, existing.UserId, ReasonMetadata("disabled"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }

        try
        {
            var rotated = await RotateAsync(existing, user, now, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.RefreshSuccess, user.Id, null, cancellationToken).ConfigureAwait(false);
            return rotated;
        }
        catch (RefreshRaceException)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.TokenReuseDetected, user.Id, ReasonMetadata("reuse"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }
        catch (RefreshContextInvalidException)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            await AuditAuthAsync(AuditActions.Auth.RefreshFailure, user.Id, ReasonMetadata("invalid_context"), cancellationToken)
                .ConfigureAwait(false);
            throw InvalidCredentials();
        }
    }

    public async Task LogoutAsync(string? refreshToken, string csrfToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = SecretHasher.Sha256(refreshToken);
        var csrfHash = SecretHasher.Sha256(csrfToken);
        var existing = await db.RefreshTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(token => token.TokenHash == hash, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return;
        }

        if (!FixedEquals(existing.CsrfTokenHash, csrfHash))
        {
            throw new AppException(403, ErrorCodes.Csrf, "Request verification failed.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await RevokeFamilyAsync(existing.FamilyId, DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        await AuditAuthAsync(AuditActions.Auth.Logout, existing.UserId, null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CurrentUserResponse> GetMeAsync(CancellationToken cancellationToken = default)
    {
        var userId = request.UserId ?? throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");
        var user = await users.FindByIdAsync(userId.ToString()).ConfigureAwait(false);
        if (user is null || user.IsDisabled)
        {
            throw new AppException(401, ErrorCodes.Unauthorized, "Unauthorized.");
        }

        return new CurrentUserResponse(
            user.Id,
            user.Email ?? string.Empty,
            request.ActiveGovernmentEntityId,
            request.SupplierOrganizationId);
    }

    private async Task<AccessTokenResult> IssueSessionAsync(
        ApplicationUser user,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        CancellationToken cancellationToken)
    {
        var effective = await permissions
            .GetEffectivePermissionsAsync(new PermissionQuery(user.Id, governmentEntityId, supplierOrganizationId), cancellationToken)
            .ConfigureAwait(false);
        var access = tokens.Issue(user.Id, user.Email ?? string.Empty, governmentEntityId, supplierOrganizationId, effective);
        var refresh = SecretHasher.NewOpaqueToken();
        var csrf = SecretHasher.NewOpaqueToken();
        var now = DateTimeOffset.UtcNow;
        var refreshDays = options.Value.RefreshTokenDays <= 0 ? 7 : options.Value.RefreshTokenDays;

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = SecretHasher.Sha256(refresh),
            CsrfTokenHash = SecretHasher.Sha256(csrf),
            FamilyId = Guid.NewGuid(),
            ExpiresAtUtc = now.AddDays(refreshDays),
            CreatedAtUtc = now,
            CreatedByIp = request.IpAddress,
            ActiveGovernmentEntityId = governmentEntityId,
            ActiveSupplierOrganizationId = supplierOrganizationId,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new AccessTokenResult(access.Token, access.ExpiresAtUtc, refresh, csrf, now.AddDays(refreshDays));
    }

    private async Task<AccessTokenResult> RotateAsync(
        RefreshToken existing,
        ApplicationUser user,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var entityId = existing.ActiveGovernmentEntityId;
        var supplierId = entityId is null ? existing.ActiveSupplierOrganizationId : null;
        if (entityId is null && supplierId is null)
        {
            (entityId, supplierId) = await ResolveOrganizationAsync(user.Id, cancellationToken).ConfigureAwait(false);
        }
        if (entityId is Guid activeEntityId)
        {
            await SetConfigAsync("app.current_tenant", activeEntityId.ToString("D"), cancellationToken).ConfigureAwait(false);
            tenantContext.SetEntity(activeEntityId);
            if (!await accessGuard.CanAccessAsync(user.Id, activeEntityId, cancellationToken).ConfigureAwait(false))
            {
                await RevokeFamilyAsync(existing.FamilyId, now, cancellationToken).ConfigureAwait(false);
                throw new RefreshContextInvalidException();
            }
        }
        else if (supplierId is Guid activeSupplierId)
        {
            tenantContext.SetSupplier(activeSupplierId);
            if (!await HasActiveSupplierMembershipAsync(user.Id, activeSupplierId, cancellationToken).ConfigureAwait(false))
            {
                await RevokeFamilyAsync(existing.FamilyId, now, cancellationToken).ConfigureAwait(false);
                throw new RefreshContextInvalidException();
            }
        }

        var effective = await permissions
            .GetEffectivePermissionsAsync(new PermissionQuery(user.Id, entityId, supplierId), cancellationToken)
            .ConfigureAwait(false);
        var access = tokens.Issue(user.Id, user.Email ?? string.Empty, entityId, supplierId, effective);
        var refresh = SecretHasher.NewOpaqueToken();
        var csrf = SecretHasher.NewOpaqueToken();
        var newId = Guid.NewGuid();
        var refreshDays = options.Value.RefreshTokenDays <= 0 ? 7 : options.Value.RefreshTokenDays;

        var updated = await db.RefreshTokens
            .Where(token => token.Id == existing.Id && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(token => token.RevokedAtUtc, now)
                    .SetProperty(token => token.ReplacedByTokenId, newId),
                cancellationToken)
            .ConfigureAwait(false);
        if (updated == 0)
        {
            await RevokeFamilyAsync(existing.FamilyId, now, cancellationToken).ConfigureAwait(false);
            throw new RefreshRaceException();
        }

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = newId,
            UserId = user.Id,
            TokenHash = SecretHasher.Sha256(refresh),
            CsrfTokenHash = SecretHasher.Sha256(csrf),
            FamilyId = existing.FamilyId,
            ExpiresAtUtc = now.AddDays(refreshDays),
            CreatedAtUtc = now,
            CreatedByIp = request.IpAddress,
            ActiveGovernmentEntityId = entityId,
            ActiveSupplierOrganizationId = supplierId,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new AccessTokenResult(access.Token, access.ExpiresAtUtc, refresh, csrf, now.AddDays(refreshDays));
    }

    private async Task<(Guid? EntityId, Guid? SupplierId)> ResolveOrganizationAsync(Guid userId, CancellationToken cancellationToken)
    {
        // Discover only this account's memberships before applying its tenant context.
        await SetConfigAsync("app.current_user_id", userId.ToString("D"), cancellationToken).ConfigureAwait(false);
        var entityId = await (
                from membership in db.EntityMemberships.IgnoreQueryFilters().AsNoTracking()
                join entity in db.GovernmentEntities.AsNoTracking() on membership.GovernmentEntityId equals entity.Id
                where membership.UserId == userId && membership.Status == MembershipStatus.Active
                    && entity.Status == GovernmentEntityStatus.Active
                select (Guid?)entity.Id)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (entityId is Guid activeEntityId)
        {
            await SetConfigAsync("app.current_tenant", activeEntityId.ToString("D"), cancellationToken).ConfigureAwait(false);
            tenantContext.SetEntity(activeEntityId);
            if (await accessGuard.CanAccessAsync(userId, activeEntityId, cancellationToken).ConfigureAwait(false))
                return (entityId, null);
            return (null, null);
        }

        var supplierId = await db.SupplierMemberships.AsNoTracking()
            .Where(membership => membership.UserId == userId && membership.Status == MembershipStatus.Active)
            .Select(membership => (Guid?)membership.SupplierId)
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (supplierId is Guid activeSupplierId)
            tenantContext.SetSupplier(activeSupplierId);
        return (null, supplierId);
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.RefreshTokens
            .Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.RevokedAtUtc, now), cancellationToken);

    private Task AuditAuthAsync(string action, Guid? actorUserId, string? metadata, CancellationToken cancellationToken) =>
        audit.WriteAuthenticationAsync(
            new AuditEntry(action, "Authentication", actorUserId?.ToString("D"), actorUserId, null, metadata, request.IpAddress, request.CorrelationId),
            cancellationToken);

    private static AppException InvalidCredentials() =>
        new(401, ErrorCodes.InvalidCredentials, "Invalid email or password.");

    private static string IdentifierMetadata(string email)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToUpperInvariant())));
        return "{\"reason\":\"invalid_credentials\",\"identifier\":\"" + hash + "\"}";
    }

    private static string ReasonMetadata(string reason) =>
        reason switch
        {
            "disabled" => "{\"reason\":\"disabled\"}",
            "locked" => "{\"reason\":\"locked\"}",
            "expired" => "{\"reason\":\"expired\"}",
            "reuse" => "{\"reason\":\"reuse\"}",
            "invalid_context" => "{\"reason\":\"invalid_context\"}",
            _ => "{\"reason\":\"invalid_credentials\"}",
        };

    private async Task SetConfigAsync(string name, string value, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "SELECT set_config(@name, @value, true);";
        var nameParameter = command.CreateParameter();
        nameParameter.ParameterName = "name";
        nameParameter.Value = name;
        command.Parameters.Add(nameParameter);
        var valueParameter = command.CreateParameter();
        valueParameter.ParameterName = "value";
        valueParameter.Value = value;
        command.Parameters.Add(valueParameter);
        await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> HasActiveSupplierMembershipAsync(Guid userId, Guid supplierId, CancellationToken cancellationToken) =>
        db.SupplierMemberships
            .AsNoTracking()
            .AnyAsync(
                membership => membership.UserId == userId
                    && membership.SupplierId == supplierId
                    && membership.Status == MembershipStatus.Active,
                cancellationToken);

    private sealed class RefreshRaceException : Exception;

    private sealed class RefreshContextInvalidException : Exception;

    private static bool FixedEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    internal static async Task EnsureValidAsync<T>(IValidator<T> validator, T instance, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken).ConfigureAwait(false);
        if (result.IsValid)
        {
            return;
        }

        var errors = result.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());
        throw new RequestValidationException(errors);
    }
}
