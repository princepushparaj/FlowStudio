using FlowStudio.Domain;
namespace FlowStudio.Application;

public class QueueProcessor(IShotRepository repo, IMediaGenerator generator, TimeSpan pace)
{
    public async Task RunAsync(IProgress<Shot> progress, CancellationToken ct)
    {
        // A shot left Running by a crash may already have spent credits.
        foreach (var s in (await repo.ListAsync(ct)).Where(s => s.Status == ShotStatus.Running))
        {
            s.Fail("Interrupted. Check Flow before requeueing.", submitted: true);
            await repo.UpdateAsync(s, ct);
        }

        await using var session = await generator.OpenAsync(ct);
        while (await NextAsync(ct) is { } shot)
        {
            shot.Begin();
            await SaveAsync(shot, progress);
            try
            {
                shot.Complete(await session.GenerateAsync(shot, ct));
            }
            catch (BlockedException ex)   // circuit breaker: stop the whole queue
            {
                if (ex.Submitted) shot.Fail(ex.Message, true); else shot.Release();
                await SaveAsync(shot, progress);
                throw;
            }
            catch (GenerationException ex)
            {
                shot.Fail(ex.Message, ex.Submitted);
            }
            catch (OperationCanceledException)
            {
                shot.Fail("Stopped by user. Check Flow before requeueing.", true);
                await SaveAsync(shot, progress);
                throw;
            }
            await SaveAsync(shot, progress);
            await Task.Delay(pace, ct);   // rate limit
        }
    }

    private async Task<Shot?> NextAsync(CancellationToken ct) =>
        (await repo.ListAsync(ct)).FirstOrDefault(s => s.Status == ShotStatus.Pending);

    private async Task SaveAsync(Shot shot, IProgress<Shot> progress)
    {
        await repo.UpdateAsync(shot, CancellationToken.None);
        progress.Report(shot);
    }
}
