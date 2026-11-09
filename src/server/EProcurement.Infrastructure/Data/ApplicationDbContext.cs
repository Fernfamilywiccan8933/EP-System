using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Data;

/// <summary>
/// EF Core context shell for Phase 1.1 connectivity. Application entities are added in later sub-phases.
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
}
