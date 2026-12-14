using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SelectUiOptionExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SelectUiOption;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		(AutomationElement, string) tuple = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
		if (tuple.Item2 != null)
		{
			return StepResult.Fail(step.Id, step.Name, tuple.Item2);
		}
		AutomationElement element = tuple.Item1;
		string option = variables.Resolve(UiControlActionHelper.Parameter(step, "option", ""));
		if (string.IsNullOrWhiteSpace(option))
		{
			return StepResult.Fail(step.Id, step.Name, "Tên lựa chọn không được để trống");
		}
		var expandCollapsePattern = element.Patterns.ExpandCollapse.PatternOrDefault;
		if (expandCollapsePattern != null)
		{
			expandCollapsePattern.Expand();
			await Task.Delay(150, ct);
		}
		var automationElement = element.FindFirstDescendant(cf => cf.ByName(option).And(cf.ByControlType(ControlType.ListItem)))
			?? element.Automation.GetDesktop().FindFirstDescendant(cf => cf.ByName(option).And(cf.ByControlType(ControlType.ListItem)));
		if (automationElement == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Không tìm thấy lựa chọn '" + option + "'");
		}
		var selectionItemPattern = automationElement.Patterns.SelectionItem.PatternOrDefault;
		if (selectionItemPattern == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Lựa chọn '" + option + "' không hỗ trợ SelectionItemPattern");
		}
		selectionItemPattern.Select();
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
