using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Bids;

internal static class BidWriteLock
{
    public static Task AcquireAsync(ApplicationDbContext db, Guid supplierId, Guid tenderId, CancellationToken cancellationToken)
    {
        // A transaction-scoped lock serializes envelope replacement and final submission for this supplier and tender.
        var key = $"bid:{supplierId:D}:{tenderId:D}";
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }
}
