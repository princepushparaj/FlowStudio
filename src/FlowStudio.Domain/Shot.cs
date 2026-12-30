namespace FlowStudio.Domain;

public enum MediaType { Image, Video }
public enum ShotStatus { Pending, Running, Done, Failed, NeedsReview }

public class Shot
{
    public const int MaxAttempts = 3;
    private Shot() { }   // EF

    public Shot(double start, double end, MediaType type, string prompt)
    {
        if (start < 0 || end <= start) throw new ArgumentException("Invalid time range.");
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        (Start, End, Type, Prompt) = (start, end, type, prompt);
    }

    public int Id { get; private set; }
    public int RunId { get; private set; }
    public double Start { get; private set; }
    public double End { get; private set; }
    public MediaType Type { get; private set; }
    public string Prompt { get; private set; } = "";
    public ShotStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public string? OutputPath { get; private set; }
    public string? Error { get; private set; }

    public string FileStem => $"{Id:D4}_{Start:000.#}-{End:000.#}";

    public void Begin() { Status = ShotStatus.Running; Attempts++; Error = null; }
    public void Complete(string path) { Status = ShotStatus.Done; OutputPath = path; }
    public void Requeue() { Status = ShotStatus.Pending; Attempts = 0; Error = null; }

    // Safe to retry only if nothing was submitted (no credits spent).
    public void Fail(string error, bool submitted)
    {
        Error = error;
        Status = submitted ? ShotStatus.NeedsReview
               : Attempts < MaxAttempts ? ShotStatus.Pending : ShotStatus.Failed;
    }

    public void Release() { Status = ShotStatus.Pending; Attempts--; }
}
