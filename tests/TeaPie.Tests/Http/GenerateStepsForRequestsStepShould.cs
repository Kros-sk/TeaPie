using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TeaPie.Http;
using TeaPie.Pipelines;
using TeaPie.TestCases;

namespace TeaPie.Tests.Http;

public class GenerateStepsForRequestsStepShould
{
    [Fact]
    public async Task ScheduleStepsForQueryRequest()
    {
        var accessor = new TestCaseExecutionContextAccessor()
        {
            Context = RequestHelper.PrepareTestCaseContext(RequestsIndex.PlainQueryRequestPath)
        };

        var services = new ServiceCollection();
        services.AddTeaPie(isCollectionRun: true, loggingConfiguration: () => { });

        var appContext = new ApplicationContextBuilder()
            .WithPath(RequestsIndex.RootFolderFullPath)
            .WithServiceProvider(services.BuildServiceProvider())
            .Build();

        var pipeline = Substitute.For<IPipeline>();
        var step = new GenerateStepsForRequestsStep(accessor, pipeline);

        await step.Execute(appContext);

        pipeline.Received(1).InsertSteps(
            step,
            Arg.Is<IPipelineStep[]>(steps => steps.OfType<ParseHttpRequestStep>().Count() == 1));
    }
}
