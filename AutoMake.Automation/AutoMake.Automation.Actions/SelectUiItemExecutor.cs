using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SelectUiItemExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.SelectUiItem;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI item not found");
        }
        var pattern = element.Patterns.SelectionItem.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose SelectionItemPattern");
        }
        var operation = UiControlActionHelper.Parameter(step, "operation", "Select");
        if (operation.Equals("Add", StringComparison.OrdinalIgnoreCase))
        {
            pattern.AddToSelection();
        }
        else if (operation.Equals("Remove", StringComparison.OrdinalIgnoreCase))
        {
            pattern.RemoveFromSelection();
        }
        else
        {
            pattern.Select();
        }
        context.LiveLog?.Invoke($"[FlaUI] SelectionItemPattern performed {operation} on '{element.Name}'.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
