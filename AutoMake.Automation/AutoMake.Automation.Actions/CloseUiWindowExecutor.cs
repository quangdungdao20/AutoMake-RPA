using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class CloseUiWindowExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.CloseUiWindow;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI window not found");
        }
        var window = element.ControlType == ControlType.Window ? element : UiControlActionHelper.FindWindowAncestor(element);
        var pattern = window?.Patterns.Window.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose WindowPattern");
        }
        pattern.Close();
        context.LiveLog?.Invoke($"[FlaUI] Closed window '{window?.Name}' with WindowPattern.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
