using System.Globalization;
using System.Text.RegularExpressions;
using FlowStudio.Domain;
namespace FlowStudio.Application;

public static class TimelineCsv
{
    // start,end,type,prompt  (seconds; quote prompts that contain commas)
    public static List<Shot> Parse(IEnumerable<string> lines) =>
        lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(line =>
        {
            var c = Regex.Split(line, ",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)")
                .Select(v => v.Trim().Trim('"').Replace("\"\"", "\"")).ToArray();
            if (c.Length != 4) throw new FormatException($"Expected 4 columns: {line}");
            return new Shot(
                double.Parse(c[0], CultureInfo.InvariantCulture),
                double.Parse(c[1], CultureInfo.InvariantCulture),
                Enum.Parse<MediaType>(c[2], ignoreCase: true), c[3]);
        }).ToList();
}
