namespace FlowStudio.Domain;

public enum AssetKind { Intro, Outro, Logo, Subscribe }
public enum RunStatus { Queued, Running, Composing, Completed, NeedsAttention }

public class Project
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string StylePrompt { get; set; } = "";
    public List<Asset> Assets { get; set; } = [];
    public List<Run> Runs { get; set; } = [];
}
public class Asset
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public AssetKind Kind { get; set; }
    public required string Extension { get; set; }
    public required byte[] Data { get; set; }
}
public class Run
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public required string FileName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public RunStatus Status { get; set; }
    public string? Message { get; set; }
    public string? OutputPath { get; set; }
    public List<Shot> Shots { get; set; } = [];
}
