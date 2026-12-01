using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TeaPie.StructureExploration;
using TeaPie.Templating;
using TeaPie.Tests.Http;
using TeaPie.TestCases;

namespace TeaPie.Tests.Templating;

public class ExpandTemplatesStepShould
{
    private const string Loop = "{% for i in (1..2) %}GET https://example.test/{{ i }}\n{% endfor %}";

    private const string HttpMissing = "Requests file at '{Path}' contains template tags, but its first line is not " +
        "'## TEMPLATE', so it is sent unchanged. To expand the templates, add '## TEMPLATE' as its first line. If the " +
        "tags are meant to be sent as data, no change is needed.";

    private const string HttpMisplaced =
        "'## TEMPLATE' on line {Line} of '{Path}' is ignored, because it must be the first non-empty line.";

    private const string TpMissing = "Test case '{Name}' in '{Path}' contains template tags in its '--- HTTP' section, " +
        "but the section's first line is not '## TEMPLATE', so it is sent unchanged. To expand the templates, add " +
        "'## TEMPLATE' as the first line of the '--- HTTP' section. If the tags are meant to be sent as data, no " +
        "change is needed.";

    private const string TpMisplaced = "'## TEMPLATE' on line {Line} of the '--- HTTP' section of test case '{Name}' " +
        "in '{Path}' is ignored, because it must be the first non-empty line.";

    public static TheoryData<string, string?, bool, string[]> RequestContents => new()
    {
        { "\n  \r\n##   TEMPLATE  \r\n" + Loop, null, true, [] },
        { Loop, null, false, [HttpMissing] },
        { "POST https://example.test\n\n{\"d\": \"{%Y-%m-%d}\"}", null, false, [] },
        { "## template\n" + Loop, null, false, [HttpMissing] },
        { "  ## TEMPLATE\n" + Loop, null, false, [HttpMissing] },
        { "# comment\n\n## TEMPLATE\n" + Loop, null, false, [HttpMisplaced.Replace("{Line}", "3"), HttpMissing] },
        { "## TEMPLATE\n" + Loop + "\n## TEMPLATE", null, true, [HttpMisplaced.Replace("{Line}", "4")] },
        { " \n\t\n", null, false, [] },
        {
            "GET https://example.test\n## TEMPLATE\n" + Loop, "Seed", false,
            [TpMisplaced.Replace("{Line}", "2"), TpMissing]
        }
    };

    [Theory]
    [MemberData(nameof(RequestContents))]
    public async Task ExpandOnlyContentStartingWithTemplateDirective(
        string content, string? tpTestCaseName, bool expanded, string[] expectedWarnings)
    {
        var context = CreateContext(content, tpTestCaseName);

        var warnings = await ExpandWithRealExpander(context);

        if (expanded)
        {
            context.RequestsFileContent.Should().NotBe(content);
        }
        else
        {
            context.RequestsFileContent.Should().BeSameAs(content);
        }

        warnings.Should().Equal(expectedWarnings.Select(warning => warning
            .Replace("{Path}", context.TestCase.RequestsFile.RelativePath)
            .Replace("{Name}", context.TestCase.Name)));
    }

    private static TestCaseExecutionContext CreateContext(string content, string? tpTestCaseName)
    {
        if (tpTestCaseName is null)
        {
            var context = RequestHelper.PrepareTestCaseContext(RequestsIndex.RequestWithFullStructure, false);
            context.RequestsFileContent = content;
            return context;
        }

        var file = RequestHelper.GetFile(Path.Combine(RequestsIndex.RootFolderFullPath, "seed.tp"));
        return new TestCaseExecutionContext(new TestCase(file) { Name = tpTestCaseName, IsFromTpFile = true })
        {
            RequestsFileContent = content
        };
    }

    private static async Task<List<string>> ExpandWithRealExpander(TestCaseExecutionContext context)
    {
        var logger = new RecordingLogger<ApplicationContext>();
        var appContext = new ApplicationContextBuilder()
            .WithPath(RequestsIndex.RootFolderFullPath)
            .WithLogger(logger)
            .Build();
        var step = new ExpandTemplatesStep(
            new TestCaseExecutionContextAccessor { Context = context },
            TemplatingTestHelpers.CreateExpander(),
            Substitute.For<IExpandedContentDumper>());

        await step.Execute(appContext);

        return logger.Entries.Where(entry => entry.Level == LogLevel.Warning).Select(entry => entry.Message).ToList();
    }

    [Theory]
    [InlineData("## TEMPLATE\n{% for x in Xs %}BODY{% endfor %}", true, true)]
    [InlineData("## TEMPLATE\n{% for x in Xs %}BODY{% endfor %}", false, true)]
    [InlineData("GET https://example.test/plain", true, false)]
    public async Task UseTheExpandedContentAndDumpItOnlyForATemplatedFile(
        string content, bool dumpRequested, bool templated)
    {
        var context = RequestHelper.PrepareTestCaseContext(RequestsIndex.RequestWithFullStructure, false);
        context.RequestsFileContent = content;
        var dataValues = new Dictionary<string, string> { ["__teapie_value_1"] = "a\nb" };

        var expander = Substitute.For<ITemplateExpander>();
        expander.Expand(content, context.TestCase.RequestsFile.RelativePath)
            .Returns(new TemplateExpansionResult(templated ? "EXPANDED" : content, TemplatedRequestNames.None)
            {
                DataValues = dataValues
            });

        var dumper = Substitute.For<IExpandedContentDumper>();
        var step = new ExpandTemplatesStep(new TestCaseExecutionContextAccessor { Context = context }, expander, dumper);

        var logger = Substitute.For<ILogger<ApplicationContext>>();
        var appContextBuilder = new ApplicationContextBuilder()
            .WithPath(RequestsIndex.RootFolderFullPath)
            .WithLogger(logger);
        if (dumpRequested)
        {
            appContextBuilder.WithExpandedContentDump();
        }

        var appContext = appContextBuilder.Build();

        await step.Execute(appContext);

        if (templated)
        {
            context.RequestsFileContent.Should().Be("EXPANDED");
            context.TemplateDataValues.Should().Equal(dataValues);
            dumper.ReceivedCalls().Should().HaveCount(dumpRequested ? 1 : 0);
            if (dumpRequested)
            {
                dumper.Received(1).Dump(appContext, context.TestCase, "EXPANDED");
            }
        }
        else
        {
            context.RequestsFileContent.Should().BeSameAs(content);
            dumper.ReceivedCalls().Should().BeEmpty();
            logger.DidNotReceive().Log(
                Arg.Is<LogLevel>(level => level == LogLevel.Debug || level == LogLevel.Trace),
                Arg.Any<EventId>(),
                Arg.Any<object>(),
                Arg.Any<Exception?>(),
                Arg.Any<Func<object, Exception?, string>>());
        }
    }
}
