using System.Security.Cryptography;
using System.Text;

namespace EProcurement.Application.Rbac;

/// <summary>
/// Deterministic identifiers for seeded RBAC rows. Do not change the prefix or algorithm after the seed migration.
/// </summary>
public static class RbacIds
{
    public static Guid For(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes("eprocurement-rbac-v1:" + key));
        var guidBytes = bytes.AsSpan(0, 16).ToArray();
        guidBytes[7] = (byte)((guidBytes[7] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}
