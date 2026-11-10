using System.IdentityModel.Tokens.Jwt;
using EProcurement.Application.Common;

namespace EProcurement.Api.Http;

public sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public Guid? UserId => ReadGuid(JwtRegisteredClaimNames.Sub) ?? ReadGuid("nameid");

    public Guid? ActiveGovernmentEntityId => ReadGuid("active_entity_id");

    public Guid? SupplierOrganizationId => ReadGuid("supplier_org_id");

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string CorrelationId => accessor.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("D");

    private Guid? ReadGuid(string claimType)
    {
        var value = accessor.HttpContext?.User.FindFirst(claimType)?.Value;
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }
}
