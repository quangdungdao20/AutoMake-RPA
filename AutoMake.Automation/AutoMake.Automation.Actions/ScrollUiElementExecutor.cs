using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class ScrollUiElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.ScrollUiElement;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (error != null || element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }

        var pattern = element.Patterns.Scroll.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Control does not support ScrollPattern");
        }

        var horizontal = ParseAmount(UiControlActionHelper.Parameter(step, "horizontalAmount", "NoAmount"));
        var vertical = ParseAmount(UiControlActionHelper.Parameter(step, "verticalAmount", "LargeIncrement"));
        pattern.Scroll(horizontal, vertical);
        context.LiveLog?.Invoke($"[FlaUI] ScrollPattern applied to '{element.Name}' ({horizontal}, {vertical}).");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }

    private static ScrollAmount ParseAmount(string value)
    {
        return Enum.TryParse(value, true, out ScrollAmount amount) ? amount : ScrollAmount.NoAmount;
    }
}
