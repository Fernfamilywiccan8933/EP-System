using System.ComponentModel.DataAnnotations;

namespace EProcurement.Application.Auth;

public sealed record InviteAccountRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(16)] string Kind,
    Guid OrganizationId,
    [StringLength(64)] string? Role,
    bool CanManageSupplierUsers = false);

public sealed record SetSupplierUserManagementRequest(
    [Required, EmailAddress, StringLength(254)] string Email, bool Enabled);

public sealed record InviteSupplierRepresentativeRequest([Required, EmailAddress, StringLength(254)] string Email);

public sealed record AcceptInvitationRequest(
    [Required, StringLength(4096)] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public sealed record CreateSupplierOrganizationRequest(
    [Required, StringLength(64)] string Code,
    [Required, StringLength(256)] string NameEn,
    [StringLength(256)] string? NameAr);

public sealed record EnrollmentOrganization(Guid Id, string Code, string NameEn, string? NameAr);

public sealed record EnrollmentOptions(
    IReadOnlyList<EnrollmentOrganization> Entities, IReadOnlyList<EnrollmentOrganization> Suppliers);

public sealed record AccountInvitation(Guid Id, Guid IssuerId, string Email, string Kind, Guid OrganizationId, string? Role,
    bool CanManageSupplierUsers = false, bool IssuedBySupplier = false);

public interface IAccountEnrollment
{
    Task<EnrollmentOptions> GetOptionsAsync(CancellationToken cancellationToken);
    Task<EnrollmentOrganization> CreateSupplierAsync(CreateSupplierOrganizationRequest request, CancellationToken cancellationToken);
    Task<AccountInvitation> IssueAsync(InviteAccountRequest request, CancellationToken cancellationToken);
    Task<AccountInvitation> IssueSupplierInvitationAsync(Guid supplierId, string email, CancellationToken cancellationToken);
    Task SetSupplierUserManagementAsync(Guid supplierId, SetSupplierUserManagementRequest request, CancellationToken cancellationToken);
    Task EnrollAsync(AccountInvitation invitation, string password, CancellationToken cancellationToken);
}
