using FlowStudio.Application;
using FlowStudio.Domain;
using FlowStudio.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
namespace FlowStudio.Web.Pages;

public record RunRow(int Id, string FileName, RunStatus Status, int Done, int Total);

[RequestSizeLimit(100_000_000)]
public class ProjectModel(FlowDbContext db) : PageModel
{
    public Project Project { get; private set; } = null!;
    public List<AssetKind> Kinds { get; private set; } = [];
    public List<RunRow> Runs { get; private set; } = [];
    [TempData] public string? Error { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (await db.Projects.FindAsync(id) is not { } project) return NotFound();
        Project = project;
        Kinds = await db.Assets.Where(a => a.ProjectId == id).Select(a => a.Kind).ToListAsync();
        Runs = await db.Runs.Where(r => r.ProjectId == id).OrderByDescending(r => r.Id)
            .Select(r => new RunRow(r.Id, r.FileName, r.Status,
                r.Shots.Count(s => s.Status == ShotStatus.Done), r.Shots.Count)).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostStyleAsync(int id, string? style)
    {
        if (await db.Projects.FindAsync(id) is not { } project) return NotFound();
        project.StylePrompt = style?.Trim() ?? "";
        await db.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAssetAsync(int id, AssetKind kind, IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        string[] allowed = kind is AssetKind.Intro or AssetKind.Outro
            ? [".mp4", ".png", ".jpg", ".jpeg"] : [".png"];
        if (!allowed.Contains(ext)) return BadRequest("Unsupported file type.");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        await db.Assets.Where(a => a.ProjectId == id && a.Kind == kind).ExecuteDeleteAsync();
        db.Add(new Asset { ProjectId = id, Kind = kind, Extension = ext, Data = memory.ToArray() });
        await db.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostImportAsync(int id, IFormFile file)
    {
        if (await db.Projects.FindAsync(id) is not { } project) return NotFound();
        try
        {
            var lines = new List<string>();
            using var reader = new StreamReader(file.OpenReadStream());
            while (await reader.ReadLineAsync() is { } line) lines.Add(line);
            // Style is copied into each shot, so later edits don't change old runs.
            var shots = TimelineCsv.Parse(lines).Select(s => new Shot(s.Start, s.End, s.Type,
                $"{s.Prompt} {project.StylePrompt}".Trim())).ToList();
            if (shots.Count == 0) throw new FormatException("The file has no shots.");
            db.Add(new Run { ProjectId = id, FileName = Path.GetFileName(file.FileName), Shots = shots });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException) { Error = ex.Message; }
        return RedirectToPage(new { id });
    }
}
