namespace EProcurement.Application.Common;

public interface IRequestContext
{
    Guid? UserId { get; }

    Guid? ActiveGovernmentEntityId { get; }

    Guid? SupplierOrganizationId { get; }

    string? IpAddress { get; }

    string CorrelationId { get; }
}
