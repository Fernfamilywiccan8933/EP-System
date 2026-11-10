using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using EProcurement.Application.Auth;
using EProcurement.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EProcurement.Api.Auth;

public sealed class JwtAccessTokenFactory(IOptions<AuthOptions> options, JwtSigningKey signingKey) : IAccessTokenFactory
{
    public AccessTokenIssue Issue(
        Guid userId,
        string email,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        IReadOnlyCollection<string> permissions)
    {
        var minutes = options.Value.AccessTokenMinutes <= 0 ? 15 : options.Value.AccessTokenMinutes;
        var expires = DateTimeOffset.UtcNow.AddMinutes(minutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString("D")),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("D")),
        };

        if (governmentEntityId is Guid entityId)
        {
            claims.Add(new Claim("active_entity_id", entityId.ToString("D")));
        }

        if (supplierOrganizationId is Guid supplierId)
        {
            claims.Add(new Claim("supplier_org_id", supplierId.ToString("D")));
        }

        foreach (var permission in permissions.Distinct(StringComparer.Ordinal).OrderBy(item => item, StringComparer.Ordinal))
        {
            claims.Add(new Claim("permission", permission));
        }

        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer,
            audience: options.Value.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey.Value)),
                SecurityAlgorithms.HmacSha256));

        return new AccessTokenIssue(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
