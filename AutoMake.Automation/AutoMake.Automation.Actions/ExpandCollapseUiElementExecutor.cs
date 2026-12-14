using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class ExpandCollapseUiElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.ExpandCollapseUiElement;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (error != null || element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }

        var pattern = element.Patterns.ExpandCollapse.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Control does not support ExpandCollapsePattern");
        }

        var state = UiControlActionHelper.Parameter(step, "state", "Toggle");
        if (state.Equals("Expanded", StringComparison.OrdinalIgnoreCase)
            || state.Equals("Expand", StringComparison.OrdinalIgnoreCase))
        {
            pattern.Expand();
        }
        else if (state.Equals("Collapsed", StringComparison.OrdinalIgnoreCase)
            || state.Equals("Collapse", StringComparison.OrdinalIgnoreCase))
        {
            pattern.Collapse();
        }
        else if (pattern.ExpandCollapseState == ExpandCollapseState.Expanded)
        {
            pattern.Collapse();
        }
        else
        {
            pattern.Expand();
        }

        context.LiveLog?.Invoke($"[FlaUI] ExpandCollapsePattern applied to '{element.Name}'.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
