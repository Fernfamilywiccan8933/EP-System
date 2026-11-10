namespace EProcurement.Application.Suppliers;

public sealed record CreateSupplierMembershipRequest(string Email, IReadOnlyList<string>? Roles);

public sealed record SupplierMembershipResponse(
    Guid Id,
    Guid UserId,
    string Email,
    string Status,
    IReadOnlyList<string> Roles,
    DateTimeOffset CreatedAtUtc);

public interface ISupplierMembershipService
{
    Task<IReadOnlyList<SupplierMembershipResponse>> ListAsync(
        Guid supplierOrganizationId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SupplierMembershipResponse> CreateAsync(
        Guid supplierOrganizationId,
        CreateSupplierMembershipRequest request,
        CancellationToken cancellationToken = default);
}
