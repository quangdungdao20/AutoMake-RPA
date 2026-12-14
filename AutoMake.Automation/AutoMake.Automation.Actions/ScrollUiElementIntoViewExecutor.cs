using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class ScrollUiElementIntoViewExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.ScrollUiElementIntoView;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }
        var pattern = element.Patterns.ScrollItem.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose ScrollItemPattern");
        }
        pattern.ScrollIntoView();
        context.LiveLog?.Invoke($"[FlaUI] Scrolled '{element.Name}' into view.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
