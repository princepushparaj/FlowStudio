using FlowStudio.Domain;
namespace FlowStudio.Application;

public interface IShotRepository
{
    Task<IReadOnlyList<Shot>> ListAsync(CancellationToken ct = default);
    Task UpdateAsync(Shot shot, CancellationToken ct = default);
}

public interface IMediaGenerator
{
    Task<IGenerationSession> OpenAsync(CancellationToken ct);
}

public interface IGenerationSession : IAsyncDisposable
{
    Task<string> GenerateAsync(Shot shot, CancellationToken ct);
}

/// Sign-in expired, unusual activity or no credits: a person must act.
public class BlockedException(string message, bool submitted = false) : Exception(message)
{
    public bool Submitted { get; } = submitted;
}

public class GenerationException(string message, bool submitted, Exception? inner = null)
    : Exception(message, inner)
{
    public bool Submitted { get; } = submitted;
}
