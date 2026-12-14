using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SetUiWindowStateExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.SetUiWindowState;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (error != null || element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI window not found");
        }

        var window = element.ControlType == ControlType.Window
            ? element
            : FindWindowAncestor(element);
        var pattern = window?.Patterns.Window.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose WindowPattern");
        }

        var requested = UiControlActionHelper.Parameter(step, "windowState", "Normal");
        var state = requested.Equals("Maximized", StringComparison.OrdinalIgnoreCase)
            ? WindowVisualState.Maximized
            : requested.Equals("Minimized", StringComparison.OrdinalIgnoreCase)
                ? WindowVisualState.Minimized
                : WindowVisualState.Normal;
        pattern.SetWindowVisualState(state);
        context.LiveLog?.Invoke($"[FlaUI] WindowPattern changed '{window?.Name}' to {state}.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }

    private static FlaUI.Core.AutomationElements.AutomationElement? FindWindowAncestor(
        FlaUI.Core.AutomationElements.AutomationElement element)
    {
        var current = element.Parent;
        for (var depth = 0; current != null && depth < 20; depth++)
        {
            if (current.ControlType == ControlType.Window)
            {
                return current;
            }
            current = current.Parent;
        }
        return null;
    }
}
