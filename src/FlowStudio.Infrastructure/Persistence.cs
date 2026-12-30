using FlowStudio.Application;
using FlowStudio.Domain;
using Microsoft.EntityFrameworkCore;
namespace FlowStudio.Infrastructure;

public class FlowDbContext(DbContextOptions<FlowDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<Run> Runs => Set<Run>();
    public DbSet<Shot> Shots => Set<Shot>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Shot>().Ignore(s => s.FileStem);
        b.Entity<Shot>().Property(s => s.Status).HasConversion<string>();
        b.Entity<Shot>().Property(s => s.Type).HasConversion<string>();
        b.Entity<Run>().Property(r => r.Status).HasConversion<string>();
        b.Entity<Asset>().Property(a => a.Kind).HasConversion<string>();
        b.Entity<Asset>().HasIndex(a => new { a.ProjectId, a.Kind }).IsUnique();
    }
}

public class RunShotRepository(IDbContextFactory<FlowDbContext> factory, int runId) : IShotRepository
{
    public async Task<IReadOnlyList<Shot>> ListAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.Shots.AsNoTracking().Where(s => s.RunId == runId)
            .OrderBy(s => s.Start).ThenBy(s => s.Id).ToListAsync(ct);
    }
    public async Task UpdateAsync(Shot shot, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.Shots.Update(shot);
        await db.SaveChangesAsync(ct);
    }
}
