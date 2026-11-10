namespace EProcurement.Application.Entities;

public sealed record CreateEntityMembershipRequest(string Email, IReadOnlyList<string>? Roles);

public sealed record UpdateEntityMembershipRolesRequest(IReadOnlyList<string>? Roles);

public sealed record EntityMembershipResponse(
    Guid Id,
    Guid UserId,
    string Email,
    string Status,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAtUtc);

public interface IEntityMembershipService
{
    Task<IReadOnlyList<EntityMembershipResponse>> ListAsync(
        Guid governmentEntityId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<EntityMembershipResponse> CreateAsync(
        Guid governmentEntityId,
        CreateEntityMembershipRequest request,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(Guid governmentEntityId, Guid membershipId, CancellationToken cancellationToken = default);

    Task<EntityMembershipResponse> ReplaceRolesAsync(
        Guid governmentEntityId,
        Guid membershipId,
        UpdateEntityMembershipRolesRequest request,
        CancellationToken cancellationToken = default);
}
