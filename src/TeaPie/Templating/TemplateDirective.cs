using System.Text.RegularExpressions;
using TeaPie.Http.Parsing;

namespace TeaPie.Templating;

internal static class TemplateDirective
{
    public const string Name = "TEMPLATE";
    public const string Text = HttpFileParserConstants.HttpDirectivePrefix + Name;

    public static readonly string Pattern = HttpDirectivePatternBuilder.Create(Name).Build();

    public static bool IsDirectiveLine(string line)
        => line.TrimStart().StartsWith(HttpFileParserConstants.HttpDirectivePrefix, StringComparison.Ordinal)
            && Regex.IsMatch(line, Pattern);

    public static TemplateDirectiveScan Scan(string content)
    {
        var lines = content.Split('\n');
        var firstNonEmptyIndex = Array.FindIndex(lines, line => !string.IsNullOrWhiteSpace(line));
        var isPresent = firstNonEmptyIndex >= 0 && IsDirectiveLine(lines[firstNonEmptyIndex]);

        var misplacedLineNumbers = lines
            .Select((line, index) => (line, index))
            .Where(entry => entry.index != firstNonEmptyIndex && IsDirectiveLine(entry.line))
            .Select(entry => entry.index + 1)
            .ToList();

        return new TemplateDirectiveScan(isPresent, misplacedLineNumbers);
    }
}

internal sealed record TemplateDirectiveScan(bool IsPresent, IReadOnlyList<int> MisplacedLineNumbers);
