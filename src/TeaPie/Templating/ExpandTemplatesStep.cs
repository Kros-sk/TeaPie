using Microsoft.Extensions.Logging;
using TeaPie.Pipelines;
using TeaPie.StructureExploration;
using TeaPie.TestCases;

namespace TeaPie.Templating;

internal sealed class ExpandTemplatesStep(
    ITestCaseExecutionContextAccessor testCaseExecutionContextAccessor,
    ITemplateExpander templateExpander,
    IExpandedContentDumper expandedContentDumper) : IPipelineStep
{
    public async Task Execute(ApplicationContext context, CancellationToken cancellationToken = default)
    {
        ExecutionContextValidator.Validate(
            testCaseExecutionContextAccessor, out TestCaseExecutionContext testCaseExecutionContext, "expand templates");
        ExecutionContextValidator.ValidateParameter(
            testCaseExecutionContext.RequestsFileContent, out string content, "expand templates", "the requests file's content");

        var directiveScan = TemplateDirective.Scan(content);
        WarnAboutMisplacedDirectives(context, testCaseExecutionContext.TestCase, directiveScan.MisplacedLineNumbers);

        if (!directiveScan.IsPresent)
        {
            WarnAboutTemplateTagsWithoutDirective(context, testCaseExecutionContext.TestCase, content);
            return;
        }

        var expansion = templateExpander.Expand(content, testCaseExecutionContext.TestCase.RequestsFile.RelativePath);
        var expandedContent = expansion.Content;
        testCaseExecutionContext.RequestsFileContent = expandedContent;

        if (!TemplateDetector.ContainsTemplateTag(content))
        {
            return;
        }

        testCaseExecutionContext.TemplatedRequestNames = expansion.RequestNames;
        testCaseExecutionContext.TemplateDataValues = expansion.DataValues;

        LogExpansionResult(context, testCaseExecutionContext, content, expandedContent);
        LogExpandedContent(context, testCaseExecutionContext, expandedContent);

        if (context.DumpExpandedContent)
        {
            expandedContentDumper.Dump(context, testCaseExecutionContext.TestCase, expandedContent);
        }

        await Task.CompletedTask;
    }

    private static void WarnAboutMisplacedDirectives(
        ApplicationContext context, TestCase testCase, IReadOnlyList<int> lineNumbers)
    {
        foreach (var lineNumber in lineNumbers)
        {
            if (testCase.IsFromTpFile)
            {
                context.Logger.LogWarning(
                    "'" + TemplateDirective.Text + "' on line {Line} of the '" + TpConstants.HttpMarker + "' section " +
                    "of test case '{Name}' in '{Path}' is ignored, because it must be the first non-empty line.",
                    lineNumber, testCase.Name, testCase.RequestsFile.RelativePath);
            }
            else
            {
                context.Logger.LogWarning(
                    "'" + TemplateDirective.Text + "' on line {Line} of '{Path}' is ignored, because it must be the " +
                    "first non-empty line.",
                    lineNumber, testCase.RequestsFile.RelativePath);
            }
        }
    }

    private static void WarnAboutTemplateTagsWithoutDirective(ApplicationContext context, TestCase testCase, string content)
    {
        if (!TemplateDetector.ContainsTemplateTag(content))
        {
            return;
        }

        if (testCase.IsFromTpFile)
        {
            context.Logger.LogWarning(
                "Test case '{Name}' in '{Path}' contains template tags in its '" + TpConstants.HttpMarker + "' " +
                "section, but the section's first line is not '" + TemplateDirective.Text + "', so it is sent " +
                "unchanged. To expand the templates, add '" + TemplateDirective.Text + "' as the first line of the '" +
                TpConstants.HttpMarker + "' section. If the tags are meant to be sent as data, no change is needed.",
                testCase.Name, testCase.RequestsFile.RelativePath);
        }
        else
        {
            context.Logger.LogWarning(
                "Requests file at '{Path}' contains template tags, but its first line is not '" +
                TemplateDirective.Text + "', so it is sent unchanged. To expand the templates, add '" +
                TemplateDirective.Text + "' as its first line. If the tags are meant to be sent as data, no change " +
                "is needed.",
                testCase.RequestsFile.RelativePath);
        }
    }

    private static void LogExpansionResult(
        ApplicationContext context, TestCaseExecutionContext testCaseExecutionContext, string originalContent,
        string expandedContent)
        => context.Logger.LogDebug(
            "Templates within the requests file at '{Path}' were expanded (content length {OriginalLength} -> " +
            "{ExpandedLength}, {Change}).",
            testCaseExecutionContext.TestCase.RequestsFile.RelativePath,
            originalContent.Length,
            expandedContent.Length,
            string.Equals(originalContent, expandedContent, StringComparison.Ordinal)
                ? "unchanged"
                : "template(s) expanded");

    private static void LogExpandedContent(
        ApplicationContext context, TestCaseExecutionContext testCaseExecutionContext, string expandedContent)
        => context.Logger.LogTrace(
            "Requests file at '{Path}' after template expansion:{NewLine}{Content}",
            testCaseExecutionContext.TestCase.RequestsFile.RelativePath,
            Environment.NewLine,
            expandedContent);
}
