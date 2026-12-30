using System.Diagnostics;
using System.Globalization;
using FlowStudio.Domain;
namespace FlowStudio.Engine;

// Joins intro + shots + outro, then burns in the logo and subscribe overlay.
public class VideoComposer(IConfiguration config)
{
    private static string N(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);

    public async Task<string> ComposeAsync(IReadOnlyList<Shot> shots,
        IReadOnlyList<Asset> assets, string dir, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        var files = new Dictionary<AssetKind, string>();
        foreach (var a in assets)
        {
            files[a.Kind] = Path.Combine(dir, a.Kind + a.Extension);
            await File.WriteAllBytesAsync(files[a.Kind], a.Data, ct);
        }

        var parts = shots.Select(s => (Path: s.OutputPath!, Seconds: s.End - s.Start)).ToList();
        if (files.TryGetValue(AssetKind.Intro, out var intro)) parts.Insert(0, (intro, 4));
        var hasOutro = files.TryGetValue(AssetKind.Outro, out var outro);
        if (hasOutro) parts.Add((outro!, 4));

        for (var i = 0; i < parts.Count; i++)
            await NormalizeAsync(parts[i].Path, parts[i].Seconds, $"seg{i}.mp4", dir, ct);
        await File.WriteAllLinesAsync(Path.Combine(dir, "list.txt"),
            parts.Select((_, i) => $"file 'seg{i}.mp4'"), ct);
        await RunAsync("Ffmpeg", dir, ct, "-y", "-f", "concat", "-i", "list.txt", "-c", "copy", "joined.mp4");

        var end = await DurationAsync("joined.mp4", dir, ct)
                  - (hasOutro ? await DurationAsync($"seg{parts.Count - 1}.mp4", dir, ct) : 0);
        var args = new List<string> { "-y", "-i", "joined.mp4" };
        var filter = "[0:v]null[v0]";
        var input = 0;
        if (files.TryGetValue(AssetKind.Logo, out var logo))
        {
            args.AddRange(["-i", logo]);
            filter += $";[{++input}:v]scale=200:-1[l];[v0][l]overlay=W-w-40:40[v1]";
        }
        else filter += ";[v0]null[v1]";
        if (files.TryGetValue(AssetKind.Subscribe, out var sub))
        {
            args.AddRange(["-i", sub]);
            filter += $";[{++input}:v]scale=640:-1[s];[v1][s]overlay=(W-w)/2:H-h-60:" +
                      $"enable='between(t,{N(Math.Max(0, end - 8))},{N(end)})'[v2]";
        }
        else filter += ";[v1]null[v2]";
        args.AddRange(["-filter_complex", filter, "-map", "[v2]", "-map", "0:a",
                       "-c:v", "libx264", "-c:a", "copy", "final.mp4"]);
        await RunAsync("Ffmpeg", dir, ct, [.. args]);
        return Path.Combine(dir, "final.mp4");
    }

    private async Task NormalizeAsync(string source, double seconds, string target,
        string dir, CancellationToken ct)
    {
        var image = Path.GetExtension(source).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg";
        var silent = image || string.IsNullOrWhiteSpace(await RunAsync("Ffprobe", dir, ct,
            "-v", "error", "-select_streams", "a", "-show_entries", "stream=index", "-of", "csv=p=0", source));
        var args = new List<string> { "-y" };
        if (image) args.AddRange(["-loop", "1", "-t", N(seconds)]);
        args.AddRange(["-i", source]);
        if (silent) args.AddRange(["-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo"]);
        args.AddRange(["-map", "0:v:0", "-map", silent ? "1:a" : "0:a:0",
            "-vf", "scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:-1:-1,setsar=1,fps=30",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-ar", "48000", "-ac", "2",
            "-shortest", target]);
        await RunAsync("Ffmpeg", dir, ct, [.. args]);
    }

    private async Task<double> DurationAsync(string file, string dir, CancellationToken ct) =>
        double.Parse(await RunAsync("Ffprobe", dir, ct, "-v", "error", "-show_entries",
            "format=duration", "-of", "csv=p=0", file), CultureInfo.InvariantCulture);

    private async Task<string> RunAsync(string tool, string dir, CancellationToken ct, params string[] args)
    {
        var info = new ProcessStartInfo(config[tool] ?? tool.ToLowerInvariant())
            { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync(ct);
        var error = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        var text = await error;
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"{tool}: {text[Math.Max(0, text.Length - 400)..]}");
        return (await output).Trim();
    }
}
