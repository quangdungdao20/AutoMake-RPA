using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public class PasteToWindowExecutor : GetTriggerVariableExecutor
{
	public override StepType SupportedType => StepType.PasteToWindow;

	public PasteToWindowExecutor(IVariableService variables)
		: base(variables)
	{
	}
}
