using FlowStudio.Application;
using FlowStudio.Domain;
using FlowStudio.Infrastructure;
using Microsoft.EntityFrameworkCore;
namespace FlowStudio.Engine;

public class RunWorker(IDbContextFactory<FlowDbContext> factory, IMediaGenerator generator,
    BridgeOptions options, VideoComposer composer, IConfiguration config,
    ILogger<RunWorker> log) : BackgroundService
{
    // Assumes a single engine: runs left mid-way by a restart are queued again.
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var recovered = false;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                if (!recovered)
                {
                    await db.Runs.Where(r => r.Status == RunStatus.Running || r.Status == RunStatus.Composing)
                        .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RunStatus.Queued), ct);
                    recovered = true;
                }
                var run = await db.Runs.Where(r => r.Status == RunStatus.Queued)
                    .OrderBy(r => r.Id).FirstOrDefaultAsync(ct);
                if (run is not null) await ProcessAsync(db, run, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "Poll failed"); }
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
        }
    }

    private async Task ProcessAsync(FlowDbContext db, Run run, CancellationToken ct)
    {
        async Task SetAsync(RunStatus status, string? message = null)
        {
            (run.Status, run.Message) = (status, message);
            await db.SaveChangesAsync(ct);
        }
        try
        {
            await SetAsync(RunStatus.Running);
            var repo = new RunShotRepository(factory, run.Id);
            await new QueueProcessor(repo, generator, TimeSpan.FromSeconds(options.PaceSeconds))
                .RunAsync(new Progress<Shot>(), ct);

            var shots = await repo.ListAsync(ct);
            if (shots.Any(s => s.Status != ShotStatus.Done))
            {
                await SetAsync(RunStatus.NeedsAttention, "Some shots failed or need review.");
                return;
            }
            await SetAsync(RunStatus.Composing);
            var assets = await db.Assets.AsNoTracking().Where(a => a.ProjectId == run.ProjectId).ToListAsync(ct);
            var dir = Path.Combine(config["OutputDir"] ?? "runs", $"run-{run.Id}-{DateTime.Now:yyyyMMddHHmmss}");
            run.OutputPath = await composer.ComposeAsync(shots, assets, dir, ct);
            await SetAsync(RunStatus.Completed);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogError(ex, "Run {Id} stopped", run.Id);
            await SetAsync(RunStatus.NeedsAttention, ex.Message);
        }
    }
}
