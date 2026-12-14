using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class GetUiPropertiesExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.GetUiProperties;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }

        var bounds = element.BoundingRectangle;
        var properties = new Dictionary<string, object?>
        {
            ["name"] = element.Name,
            ["automationId"] = element.AutomationId,
            ["className"] = element.ClassName,
            ["controlType"] = element.ControlType.ToString(),
            ["frameworkId"] = element.Properties.FrameworkId.ValueOrDefault,
            ["processId"] = element.Properties.ProcessId.ValueOrDefault,
            ["isEnabled"] = element.IsEnabled,
            ["isOffscreen"] = element.IsOffscreen,
            ["x"] = bounds.X,
            ["y"] = bounds.Y,
            ["width"] = bounds.Width,
            ["height"] = bounds.Height
        };
        string output = JsonSerializer.Serialize(properties);
        string variableName = UiControlActionHelper.Parameter(step, "outputVariable", "uiProperties");
        variables.Set(variableName, output);
        var result = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
        result.Outputs[variableName] = output;
        context.LiveLog?.Invoke($"[FlaUI] Read properties for '{element.Name}'.");
        return result;
    }
}
