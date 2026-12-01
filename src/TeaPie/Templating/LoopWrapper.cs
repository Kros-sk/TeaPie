using System.Text.Encodings.Web;
using Fluid;
using Fluid.Ast;
using Fluid.Values;
using static TeaPie.Templating.TemplatingMessageText;

namespace TeaPie.Templating;

internal sealed class LoopWrapper : AstRewriter
{
    private readonly TemplatingLimits _limits;
    private readonly Action<int, int, int> _onProgress;
    private readonly Action<int, string, int> _onLoopRendered;
    private readonly List<string> _loopVariableNames = [];
    private int _depth;

    private LoopWrapper(
        TemplatingLimits limits, Action<int, int, int> onProgress, Action<int, string, int> onLoopRendered)
    {
        _limits = limits;
        _onProgress = onProgress;
        _onLoopRendered = onLoopRendered;
    }

    public static IFluidTemplate Wrap(
        IFluidTemplate template, IReadOnlyList<string> expectedLoopVariableNames, TemplatingLimits limits,
        Action<int, int, int> onProgress, Action<int, string, int> onLoopRendered)
    {
        var wrapper = new LoopWrapper(limits, onProgress, onLoopRendered);
        var wrapped = wrapper.VisitTemplate(template);

        if (!wrapper._loopVariableNames.SequenceEqual(expectedLoopVariableNames, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                "Templating error: internal error - the loops found in the template " +
                $"({string.Join(", ", wrapper._loopVariableNames)}) do not match the loops found by the scanner " +
                $"({string.Join(", ", expectedLoopVariableNames)}).");
        }

        return wrapped;
    }

    public override Statement Visit(Statement statement)
    {
        if (statement is not ForStatement loop)
        {
            return base.Visit(statement);
        }

        var isTopLevel = _depth == 0;
        var loopIndex = _loopVariableNames.Count;
        if (isTopLevel)
        {
            _loopVariableNames.Add(loop.Identifier);
        }

        _depth++;
        var rewritten = (ForStatement)base.Visit(loop);
        _depth--;

        var options = new LoopOptions(rewritten.Identifier, rewritten.Limit, rewritten.Offset, _limits.MaxLoopItems);
        var withoutOffset = ApplyOffsetToSource(rewritten);

        return isTopLevel
            ? new TopLevelLoopStatement(
                withoutOffset,
                options,
                (requestCount, length) => _onProgress(loopIndex, requestCount, length),
                (output, count) => _onLoopRendered(loopIndex, output, count))
            : new NestedLoopStatement(withoutOffset, options);
    }

    protected override Statement VisitCaptureStatement(CaptureStatement captureStatement)
        => new SizeCheckedCaptureStatement((CaptureStatement)base.VisitCaptureStatement(captureStatement), _limits);

    // Fluid's 'forloop' counts the items skipped by 'offset:'; skipping them in the source makes it count from 1.
    private static ForStatement ApplyOffsetToSource(ForStatement loop)
        => loop.Offset is null
            ? loop
            : new ForStatement(
                loop.Statements,
                loop.Identifier,
                new OffsetSourceExpression(loop.Source, loop.Offset),
                loop.Limit,
                offset: null,
                loop.Reversed,
                loop.Else);

    private static async ValueTask ValidateOptions(LoopOptions options, TemplateContext context)
    {
        await ValidateOption(options, "limit:", options.Limit, context);
        await ValidateOption(options, "offset:", options.Offset, context);
    }

    private static async ValueTask ValidateOption(
        LoopOptions options, string name, Expression? expression, TemplateContext context)
    {
        if (expression is null)
        {
            return;
        }

        var value = await expression.EvaluateAsync(context);
        if (value is not NumberValue || !ForTagSourceParser.IsValidOptionValue(value.ToNumberValue(), options.MaxValue))
        {
            throw new InvalidOperationException(
                $"Templating error: option '{name}' of the '{{% for {Shorten(options.Identifier)} %}}' loop must be a " +
                $"whole number from 0 to {options.MaxValue}, but is '{Shorten(value.ToStringValue())}'.");
        }
    }

    private sealed record LoopOptions(string Identifier, Expression? Limit, Expression? Offset, int MaxValue);

    private sealed class OffsetSourceExpression(Expression source, Expression offset) : Expression
    {
        public override async ValueTask<FluidValue> EvaluateAsync(TemplateContext context)
        {
            var items = await source.EvaluateAsync(context);
            var skipped = (int)(await offset.EvaluateAsync(context)).ToNumberValue();

            return new ArrayValue(items.Enumerate(context).Skip(skipped).ToArray());
        }
    }

    private sealed class TopLevelLoopStatement(
        ForStatement loop, LoopOptions options, Action<int, int> onProgress, Action<string, int> onRendered)
        : Statement
    {
        public override async ValueTask<Completion> WriteToAsync(
            TextWriter writer, TextEncoder encoder, TemplateContext context)
        {
            await ValidateOptions(options, context);

            using var loopWriter = new RequestCountingWriter(onProgress);
            var completion = await loop.WriteToAsync(loopWriter, encoder, context);
            loopWriter.Complete();
            var output = loopWriter.ToString();

            onRendered(output, loopWriter.RequestCount);
            await writer.WriteAsync(output);

            return completion;
        }
    }

    private sealed class NestedLoopStatement(ForStatement loop, LoopOptions options) : Statement
    {
        public override async ValueTask<Completion> WriteToAsync(
            TextWriter writer, TextEncoder encoder, TemplateContext context)
        {
            await ValidateOptions(options, context);
            return await loop.WriteToAsync(writer, encoder, context);
        }
    }

    private sealed class SizeCheckedCaptureStatement(CaptureStatement capture, TemplatingLimits limits) : Statement
    {
        public override async ValueTask<Completion> WriteToAsync(
            TextWriter writer, TextEncoder encoder, TemplateContext context)
        {
            var completion = await capture.WriteToAsync(writer, encoder, context);
            ValueSizeGuard.EnsureWithinLimits(
                context.GetValue(capture.Identifier), $"'{{% capture {Shorten(capture.Identifier)} %}}'", limits);

            return completion;
        }
    }
}
